using System.Diagnostics;
using System.Security.Principal;
using System.Windows;
using System.Windows.Interop;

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
            Console.WriteLine($"RAM: {ramUsage.UsedBytes / 1073741824.0:0.0} GB de {ramUsage.TotalBytes / 1073741824.0:0} GB ({ramUsage.UsedPercent:0}%)");
            foreach (var dimm in RamProvider.GetDimms())
                Console.WriteLine($"  {dimm.Slot}: {dimm.CapacityBytes / 1073741824.0:0} GB @ {dimm.SpeedMhz} MHz ({dimm.Manufacturer})");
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
            var w = new MainWindow();
            var hwnd = new WindowInteropHelper(w).EnsureHandle();
            Console.WriteLine($"UI OK hwnd=0x{hwnd:X} icon={(w.Icon is null ? "null" : "set")}");
            w.Close();
            Shutdown(0);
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

    protected override void OnExit(ExitEventArgs e)
    {
        try { if (_ownsMutex) _instanceMutex?.ReleaseMutex(); } catch { }
        _instanceMutex?.Dispose();
        _activateEvent?.Dispose();
        base.OnExit(e);
    }
}
