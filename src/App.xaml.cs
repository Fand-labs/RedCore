using System.Diagnostics;
using System.IO;
using System.Security.Principal;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace RedCore;

public partial class App : Application
{
    private const string MutexName = "RedCore.SingleInstance";
    private const string ActivateEventName = "RedCore.Activate";

    private Mutex? _instanceMutex;
    private EventWaitHandle? _activateEvent;
    private bool _ownsMutex;

    private static bool IsAdmin()
    {
        using var identity = WindowsIdentity.GetCurrent();
        return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Os modos headless (usados em teste/automacao) rodam sem elevacao.
        if (!e.Args.Contains("--dump") && !e.Args.Contains("--uitest") && !IsAdmin())
        {
            try
            {
                var exe = Environment.ProcessPath;
                if (exe is not null)
                    Process.Start(new ProcessStartInfo { FileName = exe, UseShellExecute = true, Verb = "runas" });
            }
            catch
            {
                // usuário cancelou o UAC
            }
            Shutdown(0);
            return;
        }

        if (e.Args.Contains("--dump"))
        {
            using var stats = new StatsProvider();
            Thread.Sleep(1200); // PDH precisa de duas leituras separadas no tempo
            var s = stats.Sample();
            Console.WriteLine($"CPU: {s.CpuName}");
            Console.WriteLine($"Base: {s.BaseMHz:0} MHz");
            Console.WriteLine($"PDH atual: {s.CurrentMHz:0} MHz");
            Console.WriteLine($"Uso: {s.CpuUsage:0.0}%");
            Console.WriteLine($"GPU: {s.GpuName} ({s.GpuMemory}) driver {s.GpuDriver}");
            var ramUsage = RamProvider.SampleUsage();
            Console.WriteLine($"RAM: {ramUsage.UsedBytes / 1073741824.0:0.0} GB de {ramUsage.TotalBytes / 1073741824.0:0.0} GB ({ramUsage.UsedPercent:0}%) | disponivel {ramUsage.AvailableBytes / 1073741824.0:0.0} GB");
            if (ramUsage.HasVirtual)
                Console.WriteLine($"Virtual (commit): usada {ramUsage.VirtualUsedBytes / 1073741824.0:0.0} GB de {ramUsage.VirtualTotalBytes / 1073741824.0:0.0} GB ({ramUsage.VirtualUsedPercent:0}%) | disponivel {ramUsage.VirtualAvailableBytes / 1073741824.0:0.0} GB");
            else
                Console.WriteLine("Virtual (commit): indisponivel");
            var dimms = RamProvider.GetDimms();
            Console.WriteLine($"Pentes: {dimms.Count}");
            foreach (var dimm in dimms)
                Console.WriteLine($"  {dimm.Identity}: slot={dimm.SlotDisplay}; banco={dimm.BankDisplay}; {dimm.CapacityBytes / 1073741824.0:0.#} GB; tipo={dimm.TypeDisplay}; freq={dimm.SpeedDisplay}; fabricante={dimm.ManufacturerDisplay}");
            var msr = stats.Msr;
            Console.WriteLine($"MSR disponível: {msr.Available}{(msr.Available ? "" : " - " + msr.UnavailableReason)}");
            if (msr.Available)
            {
                msr.Sample();
                Thread.Sleep(600);
                var m = msr.Sample();
                if (m is not null)
                {
                    Console.WriteLine($"MSR média: {m.AvgActive:0.000} GHz · máx: {m.MaxActive:0.000} GHz");
                    Console.WriteLine("Núcleos: " + string.Join("  ", m.ActiveGHz.Select((g, i) => $"C{i}:{g:0.00}")));
                }
            }
            using var lhm = new LhmSensors();
            var temps = lhm.Sample();
            Console.WriteLine($"Sensores: {temps.Count}");
            foreach (var x in temps)
                Console.WriteLine($"  [{x.Category}] {x.Hardware} · {x.Name}: {x.Value:0.0} " + x.Kind switch
                {
                    "fan" => "RPM",
                    "pwm" or "load" => "%",
                    "clock" => "MHz",
                    "power" => "W",
                    "voltage" => "V",
                    "smalldata" => "MB",
                    "data" => "GB",
                    _ => "°C",
                });

            Shutdown(0);
            return;
        }

        if (e.Args.Contains("--uitest"))
        {
            var shotDir = "";
            int shotIdx = Array.IndexOf(e.Args, "--screenshot");
            if (shotIdx >= 0 && shotIdx + 1 < e.Args.Length) shotDir = e.Args[shotIdx + 1];

            var w = new MainWindow();
            var hwnd = new WindowInteropHelper(w).EnsureHandle();
            w.Show();
            PumpDispatcher(TimeSpan.FromMilliseconds(1800));

            var tabs = new (string Name, Button Button, FrameworkElement Panel)[]
            {
                ("Início", w.TabHome, w.PanelHome),
                ("CPU", w.TabCpu, w.PanelCpu),
                ("GPU", w.TabGpu, w.PanelGpu),
                ("RAM", w.TabRam, w.PanelRam),
            };
            bool navOk = true;
            foreach (var t in tabs)
            {
                t.Button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                PumpDispatcher(TimeSpan.FromMilliseconds(80));
                foreach (var other in tabs)
                {
                    var expected = ReferenceEquals(other.Panel, t.Panel) ? Visibility.Visible : Visibility.Collapsed;
                    if (other.Panel.Visibility != expected) navOk = false;
                }
                Console.WriteLine($"TAB {t.Name}: visible={t.Panel.Visibility}");
                if (shotDir.Length > 0) SaveScreenshot(w, t.Name, shotDir);
            }
            Console.WriteLine($"UI OK hwnd=0x{hwnd:X} icon={(w.Icon is null ? "null" : "set")} nav={(navOk ? "ok" : "FAIL")}");
            Console.WriteLine($"CPU uso={w.HomeCpuUsage.Text}% temp={w.HomeCpuTemp.Text} freq={w.HomeCpuGhz.Text}GHz | GPU uso={w.HomeGpuUsage.Text}% temp={w.HomeGpuTemp.Text} core={w.HomeGpuGhz.Text}MHz");
            Console.WriteLine($"RAM inicio: {w.RamUsedText.Text}{w.RamTotalText.Text} | {w.RamPctText.Text}");
            Console.WriteLine($"RAM tab fisica: used={w.RamTabUsedText.Text}{w.RamTabTotalText.Text} pct={w.RamTabPctBig.Text} total={w.RamTabTotalCardText.Text} avail={w.RamTabAvailText.Text} | {w.RamTabSubText.Text}");
            Console.WriteLine($"RAM tab virtual: total={w.RamTabVirtTotalText.Text} usada={w.RamTabVirtUsedText.Text} disponivel={w.RamTabVirtAvailText.Text} pct={w.RamTabVirtPctText.Text}");
            Console.WriteLine($"RAM pentes: count={w.RamTabCountText.Text} cards={w.RamTabDimms.Children.Count} summary={w.RamTabSummary.Text}");
            w.Close();
            Shutdown(navOk ? 0 : 1);
            return;
        }

        // Instância única: se já existe uma aberta, ativa a janela dela e sai.
        _instanceMutex = new Mutex(false, MutexName);
        try { _ownsMutex = _instanceMutex.WaitOne(0); }
        catch (AbandonedMutexException) { _ownsMutex = true; }

        if (!_ownsMutex)
        {
            try { EventWaitHandle.OpenExisting(ActivateEventName).Set(); } catch { }
            Shutdown(0);
            return;
        }

        _activateEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ActivateEventName);
        var listener = new Thread(() =>
        {
            while (true)
            {
                try
                {
                    if (!_activateEvent.WaitOne()) break;
                }
                catch (ObjectDisposedException) { break; }
                Dispatcher.Invoke(() =>
                {
                    var w = MainWindow;
                    if (w is null) return;
                    if (!w.IsVisible) w.Show();
                    if (w.WindowState == WindowState.Minimized) w.WindowState = WindowState.Normal;
                    w.Activate();
                    w.Topmost = true;
                    w.Topmost = false;
                    w.Focus();
                });
            }
        })
        { IsBackground = true };
        listener.Start();

        new MainWindow().Show();
    }

    private static void PumpDispatcher(TimeSpan duration)
    {
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = duration };
        timer.Tick += (_, _) => { timer.Stop(); frame.Continue = false; };
        timer.Start();
        Dispatcher.PushFrame(frame);
    }

    private static void SaveScreenshot(Window w, string name, string dir)
    {
        try
        {
            Directory.CreateDirectory(dir);
            w.UpdateLayout();
            int width = Math.Max(1, (int)Math.Ceiling(w.ActualWidth));
            int height = Math.Max(1, (int)Math.Ceiling(w.ActualHeight));
            var rtb = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(w);
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(rtb));
            var safe = name == "Início" ? "inicio" : name.ToLowerInvariant();
            using var fs = File.Create(Path.Combine(dir, $"redcore-{safe}.png"));
            enc.Save(fs);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"SHOT FAIL {name}: {ex.Message}");
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        try { if (_ownsMutex) _instanceMutex?.ReleaseMutex(); } catch { }
        _instanceMutex?.Dispose();
        _activateEvent?.Dispose();
        base.OnExit(e);
    }
}
