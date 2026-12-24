using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace RedCore;

public partial class MainWindow : Window
{
    private static readonly Brush TabActiveBg = new SolidColorBrush(Color.FromRgb(0x24, 0x24, 0x26));
    private static readonly Brush TabActiveFg = new SolidColorBrush(Color.FromRgb(0xF2, 0xF2, 0xF0));
    private static readonly Brush TabIdleFg = new SolidColorBrush(Color.FromRgb(0x9A, 0x9A, 0x9C));
    private static readonly Brush ChipFg = new SolidColorBrush(Color.FromRgb(0x9A, 0x9A, 0x9C));
    private static readonly Brush Accent = MakeWarmGradient();

    private static Brush MakeWarmGradient()
    {
        var brush = new LinearGradientBrush(
            new GradientStopCollection
            {
                new GradientStop(Color.FromRgb(0xE5, 0x48, 0x4D), 0),
                new GradientStop(Color.FromRgb(0xFF, 0x8A, 0x5C), 0.55),
                new GradientStop(Color.FromRgb(0xFF, 0xC2, 0x4D), 1),
            },
            new Point(0, 0), new Point(1, 1));
        brush.Freeze();
        return brush;
    }
    private static readonly Brush TextFg = new SolidColorBrush(Color.FromRgb(0xF2, 0xF2, 0xF0));
    private static readonly Brush TrackBg = new SolidColorBrush(Color.FromRgb(0x2B, 0x2B, 0x2D));

    private sealed record LiveSnapshot(StatsSnapshot Pdh, MsrSample? Msr, List<SensorReading> Sensors, double[] CoreUsage);

    private sealed class CoreUi
    {
        public TextBlock Ghz = null!;
        public TextBlock Pct = null!;
        public ColumnDefinition Fill = null!;
        public ColumnDefinition Rest = null!;
    }

    private sealed class TempRowUi
    {
        public required string Key;
        public required Grid Row;
        public required TextBlock Value;
        public required ColumnDefinition Fill;
        public required ColumnDefinition Rest;
        public required Border FillBorder;
        public required double Limit;
    }

    private sealed class FanAnimator
    {
        public required Canvas Host;
        public required RotateTransform Rotor;
        public double TargetRpm;
        public double CurrentRpm;
        public double Angle;

        public void SetTarget(double rpm) => TargetRpm = Math.Max(0, rpm);

        public void Update(double dt)
        {
            if (dt <= 0) return;
            // inercia da ventoinha: acelera/desacelera gradualmente rumo ao RPM real
            double alpha = 1 - Math.Exp(-dt / 0.8);
            CurrentRpm += (TargetRpm - CurrentRpm) * alpha;
            if (TargetRpm == 0 && CurrentRpm < 1) CurrentRpm = 0;
            if (CurrentRpm <= 0) return; // parado: nenhum trabalho por frame
            // Curva visual anti-aliasing: proporcional ao RPM, saturando em ~3 voltas/s.
            // Assim o passo por frame fica abaixo de meio passo entre pas mesmo a 3.500+ RPM,
            // sem oscilacao nem rotacao aparente ao contrario.
            double visualRps = 3.2 * (1 - Math.Exp(-CurrentRpm / 1400.0));
            Angle += visualRps * 360 * dt;
            if (Angle > 3600) Angle -= 3600; // multiplo exato de 360: nenhum salto perceptivel
            Rotor.Angle = Angle;
        }
    }

    private sealed class Meter
    {
        public required ColumnDefinition Fill;
        public required ColumnDefinition Rest;
        public required Border FillBorder;

        public void Set(double pct, Brush color)
        {
            pct = Math.Clamp(pct, 0, 100);
            Fill.Width = new GridLength(Math.Max(0.001, pct), GridUnitType.Star);
            Rest.Width = new GridLength(Math.Max(0.001, 100 - pct), GridUnitType.Star);
            FillBorder.Background = color;
        }
    }

    private readonly StatsProvider _stats = new();
    private readonly AppSettings _settings = AppSettings.Load();
    private readonly System.Threading.Timer _bgTimer;
    private readonly DispatcherTimer _renderTimer;
    private volatile LiveSnapshot? _latest;
    private LhmSensors? _lhm;
    private readonly double[] _smoothGHz;
    private readonly CoreUi[] _coreUis;
    private double _smoothBig;
    private int _sampling;
    private double _gpuPowerMax;
    private double _gpuEnergyWh;
    private DateTime _lastEnergy = DateTime.UtcNow;
    private ImageSource? _cpuImg, _gpuImg;
    private HardwareLimits _limits = null!;
    private Meter? _mHomeCpuUsage, _mHomeCpuTemp, _mHomeGpuUsage, _mHomeGpuTemp;
    private Meter? _mCpuUsage, _mCpuTemp, _mGpuUsage, _mGpuTemp;
    private TempRowUi[] _gpuTempRows = Array.Empty<TempRowUi>();
    private readonly List<FanAnimator> _cpuFanAnimators = new();
    private readonly List<FanAnimator> _gpuFanAnimators = new();
    private readonly List<FanAnimator> _homeCpuFanAnimators = new();
    private readonly List<FanAnimator> _homeGpuFanAnimators = new();
    private TimeSpan _lastRenderTime = TimeSpan.Zero;
    private int _renderTick;

    public MainWindow()
    {
        InitializeComponent();

        CompositionTarget.Rendering += OnCompositionRendering;
        _limits = HardwareLimits.Detect(_stats.CpuName, _stats.GpuName, _settings);
        _mHomeCpuUsage = AddMeterTo(HomeCpuUsage);
        _mHomeCpuTemp = AddMeterTo(HomeCpuTemp);
        _mHomeGpuUsage = AddMeterTo(HomeGpuUsage);
        _mHomeGpuTemp = AddMeterTo(HomeGpuTemp);
        _mCpuUsage = AddMeterTo(DetailUsage);
        _mCpuTemp = AddMeterTo(DetailTemp);
        _mGpuUsage = AddMeterTo(GpuUsageBig);
        _mGpuTemp = AddMeterTo(GpuTempBig);

        _smoothGHz = new double[Environment.ProcessorCount];
        _coreUis = new CoreUi[Environment.ProcessorCount];
        _bgTimer = new System.Threading.Timer(_ => BackgroundSample(), null, 400, 500);
        _renderTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        _renderTimer.Tick += (_, _) => RenderLatest();
        _renderTimer.Start();

        Loaded += (_, _) => InitStatic();
        Closed += (_, _) =>
        {
            CompositionTarget.Rendering -= OnCompositionRendering;
            _renderTimer.Stop();
            _bgTimer.Dispose();
            _lhm?.Dispose();
            _stats.Dispose();
        };
        SelectTab(0);
    }

    private void BackgroundSample()
    {
        if (Interlocked.Exchange(ref _sampling, 1) == 1) return;
        try
        {
            var pdh = _stats.Sample();
            MsrSample? msr = null;
            try { msr = _stats.Msr.Sample(); } catch { }
            try { DeviceImages.EnsureDownloaded(_stats.CpuName, _stats.GpuName); } catch { }
            double[] cores;
            try { cores = _stats.SampleCoreUsage(); } catch { cores = Array.Empty<double>(); }
            List<SensorReading> sensors;
            try
            {
                _lhm ??= new LhmSensors();
                sensors = _lhm.Sample();
            }
            catch
            {
                sensors = new List<SensorReading>();
            }
            _latest = new LiveSnapshot(pdh, msr, sensors, cores);
        }
        catch
        {
            // nunca derrubar o app por causa de uma amostra
        }
        finally
        {
            Interlocked.Exchange(ref _sampling, 0);
        }
    }

    private void InitStatic()
    {
        HomeCpuName.Text = _stats.CpuName;
        CpuNameText.Text = _stats.CpuName;
        CpuSubText.Text = $"{Environment.ProcessorCount} threads · base {_stats.BaseMHz / 1000:0.0} GHz";
        HomeCpuSub.Text = CpuSubText.Text;
        HomeGpuName.Text = _stats.GpuName;
        GpuNameText.Text = _stats.GpuName;
        GpuSubText.Text = $"{_stats.GpuDriver} · {_stats.GpuMemory} VRAM · PCI {_stats.GpuPci}";
        HomeGpuSub.Text = GpuSubText.Text;
        AddStaticLine(FanLine, $"Tjmax {_stats.CpuName}: {_limits.CpuTjMax:0} °C (referência AMD)");
        GpuLimitsLine.Text = _limits.DescribeGpu();
        if (!_stats.Msr.Available)
        {
            ElevateBtn.Visibility = Visibility.Visible;
            ElevateBtn.ToolTip = _stats.Msr.UnavailableReason;
        }
        BuildCoreRows();
        BuildGpuTempRows();
        BuildFanVisuals();
        _ = Task.Run(() =>
        {
            var dimms = RamProvider.GetDimms();
            Dispatcher.BeginInvoke(() => ApplyDimms(dimms));
        });
        UpdateDeviceImages();
    }

    private void UpdateDeviceImages()
    {
        var cpu = DeviceImages.ForCpu(_stats.CpuName);
        if (!ReferenceEquals(cpu, _cpuImg))
        {
            _cpuImg = cpu;
            CpuImage.Source = cpu;
            CpuImage.Visibility = cpu is null ? Visibility.Collapsed : Visibility.Visible;
            HomeCpuImage.Source = cpu;
            HomeCpuImage.Visibility = cpu is null ? Visibility.Collapsed : Visibility.Visible;
        }
        var gpu = DeviceImages.ForGpu(_stats.GpuName);
        if (!ReferenceEquals(gpu, _gpuImg))
        {
            _gpuImg = gpu;
            GpuImage.Source = gpu;
            GpuImage.Visibility = gpu is null ? Visibility.Collapsed : Visibility.Visible;
            HomeGpuImage.Source = gpu;
            HomeGpuImage.Visibility = gpu is null ? Visibility.Collapsed : Visibility.Visible;
        }
    }

    private void ApplyDimms(List<RamDimm> dimms)
    {
        var style = (Style)FindResource("SecondaryCard");

        // Inicio: cards compactos (limite visual de 4). Aba RAM: um card por pente detectado.
        BuildDimmCards(RamDimms, dimms.Take(4).ToList(), style, detailed: false, minWidth: 168);
        BuildDimmCards(RamTabDimms, dimms, style, detailed: true, minWidth: 220);

        if (dimms.Count > 0)
        {
            double totalGb = dimms.Sum(d => d.CapacityBytes) / 1073741824.0;
            int maxSpeed = dimms.Max(d => d.SpeedMhz);
            var types = dimms.Select(d => d.Type).Where(t => t.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            var parts = new List<string>
            {
                $"{dimms.Count} {(dimms.Count == 1 ? "pente" : "pentes")}",
                $"{totalGb:0.#} GB instalados",
                types.Count > 0 ? string.Join("/", types) : "tipo indisponível",
                maxSpeed > 0 ? $"{maxSpeed} MHz" : "frequência indisponível",
            };
            RamTabSummary.Text = string.Join(" · ", parts);
            RamTabCountText.Text = dimms.Count.ToString();
        }
        else
        {
            RamTabSummary.Text = "pentes não detectados";
            RamTabCountText.Text = "--";
        }
    }

    private static void AddDimmField(StackPanel stack, string label, string value)
    {
        var tb = new TextBlock
        {
            FontSize = 11, Margin = new Thickness(0, 2, 0, 0), TextWrapping = TextWrapping.Wrap,
        };
        tb.Inlines.Add(new Run { Text = label + ": ", Foreground = ChipFg });
        tb.Inlines.Add(new Run { Text = value, Foreground = value == "indisponível" ? ChipFg : TextFg });
        stack.Children.Add(tb);
    }

    private void BuildDimmCards(WrapPanel container, List<RamDimm> dimmList, Style style, bool detailed, double minWidth)
    {
        container.Children.Clear();

        if (dimmList.Count == 0)
        {
            container.Children.Add(new Border
            {
                Style = style,
                Margin = new Thickness(0, 0, 8, 0),
                Child = new TextBlock { Text = "slots não detectados", Foreground = ChipFg, FontSize = 11 },
            });
            return;
        }

        var slotCounts = dimmList
            .GroupBy(d => d.Slot, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Count(), StringComparer.OrdinalIgnoreCase);

        for (int i = 0; i < dimmList.Count; i++)
        {
            var d = dimmList[i];
            var stack = new StackPanel();

            if (detailed)
            {
                // Identidade individual (Pente N) + slot; repeticao de nome de slot
                // nao colide porque cada pente recebe um numero unico.
                var slotTitle = d.Slot.Length > 0 ? d.Slot : "slot indisponível";
                stack.Children.Add(new TextBlock
                {
                    Text = $"{d.Identity} · {slotTitle}",
                    Foreground = TextFg, FontSize = 14, FontWeight = FontWeights.SemiBold,
                });
                AddDimmField(stack, "Slot", d.SlotDisplay);
                AddDimmField(stack, "Banco", d.BankDisplay);
                AddDimmField(stack, "Fabricante", d.ManufacturerDisplay);
                AddDimmField(stack, "Capacidade", $"{d.CapacityBytes / 1073741824.0:0.#} GB");
                AddDimmField(stack, "Tipo", d.TypeDisplay);
                AddDimmField(stack, "Frequência", d.SpeedDisplay);
            }
            else
            {
                var slotTitle = d.Slot.Length > 0 ? d.Slot : "DIMM";
                if (slotCounts.TryGetValue(d.Slot, out var same) && same > 1) slotTitle += $" · {d.Identity}";
                stack.Children.Add(new TextBlock
                {
                    Text = slotTitle,
                    Foreground = TextFg, FontSize = 12, FontWeight = FontWeights.SemiBold,
                });

                var capSpeed = $"{d.CapacityBytes / 1073741824.0:0.#} GB · {(d.SpeedMhz > 0 ? $"{d.SpeedMhz} MHz" : "—")}" +
                               (d.Type.Length > 0 ? $" · {d.Type}" : "");
                stack.Children.Add(new TextBlock
                {
                    Text = capSpeed,
                    Foreground = ChipFg,
                    FontSize = 11,
                    Margin = new Thickness(0, 2, 0, 0),
                });
                stack.Children.Add(new TextBlock
                {
                    Text = d.Manufacturer.Length > 0 ? d.Manufacturer : "fabricante indisponível",
                    Foreground = ChipFg, FontSize = 10, Margin = new Thickness(0, 1, 0, 0),
                });
            }

            container.Children.Add(new Border
            {
                Style = style,
                Margin = new Thickness(0, 0, 8, 8),
                MinWidth = minWidth,
                Child = stack,
            });
        }
    }

    private void BuildGpuTempRows()
    {
        var defs = new[]
        {
            ("core", "GPU Core", _limits.GpuEdgeMax),
            ("hotspot", "GPU Hot Spot", _limits.GpuHotspotMax),
            ("memory", "GPU Memory", _limits.GpuMemMax),
        };

        _gpuTempRows = defs.Select(def =>
        {
            var (key, label, limit) = def;
            var row = new Grid { Margin = new Thickness(0, 0, 0, 9) };
            row.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            row.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var name = new TextBlock
            {
                Text = label, Foreground = ChipFg, FontSize = 11, FontWeight = FontWeights.SemiBold,
            };
            var value = new TextBlock
            {
                Text = "--", Foreground = TextFg, FontSize = 12, FontWeight = FontWeights.Bold,
                TextAlignment = TextAlignment.Right,
            };

            var bar = new Grid { Height = 5, Margin = new Thickness(0, 4, 0, 0) };
            bar.Children.Add(new Border { Background = TrackBg, CornerRadius = new CornerRadius(2.5) });
            var inner = new Grid();
            var fill = new ColumnDefinition { Width = new GridLength(0.001, GridUnitType.Star) };
            var rest = new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) };
            inner.ColumnDefinitions.Add(fill);
            inner.ColumnDefinitions.Add(rest);
            var fillBorder = new Border { Background = Accent, CornerRadius = new CornerRadius(2.5) };
            inner.Children.Add(fillBorder);
            bar.Children.Add(inner);

            Grid.SetRow(name, 0);
            Grid.SetColumn(name, 0);
            Grid.SetRow(value, 0);
            Grid.SetColumn(value, 1);
            Grid.SetRow(bar, 1);
            Grid.SetColumnSpan(bar, 2);
            row.Children.Add(name);
            row.Children.Add(value);
            row.Children.Add(bar);
            GpuTempRows.Children.Add(row);

            return new TempRowUi
            {
                Key = key, Row = row, Value = value, Fill = fill, Rest = rest,
                FillBorder = fillBorder, Limit = limit,
            };
        }).ToArray();
    }

    private FanAnimator CreateFanAnimator(double size)
    {
        var host = new Canvas { Width = size, Height = size };
        double c = size / 2;

        // moldura quadrada da ventoinha de PC (cantos arredondados)
        var frame = new System.Windows.Shapes.Rectangle
        {
            Width = size - 2, Height = size - 2,
            RadiusX = size * 0.14, RadiusY = size * 0.14,
            Stroke = new SolidColorBrush(Color.FromRgb(0x3A, 0x3A, 0x3C)),
            StrokeThickness = Math.Max(1.2, size * 0.025),
            Fill = new SolidColorBrush(Color.FromRgb(0x1D, 0x1D, 0x1F)),
        };
        Canvas.SetLeft(frame, 1);
        Canvas.SetTop(frame, 1);
        host.Children.Add(frame);

        // furos de parafuso nos cantos
        double off = size * 0.13, screwD = size * 0.075;
        var screwBrush = new SolidColorBrush(Color.FromRgb(0x10, 0x11, 0x14));
        var screwStroke = new SolidColorBrush(Color.FromRgb(0x45, 0x45, 0x48));
        foreach (var (sx, sy) in new[] { (off, off), (size - off, off), (off, size - off), (size - off, size - off) })
        {
            var screw = new System.Windows.Shapes.Ellipse
            {
                Width = screwD, Height = screwD, Fill = screwBrush,
                Stroke = screwStroke, StrokeThickness = 1,
            };
            Canvas.SetLeft(screw, sx - screwD / 2);
            Canvas.SetTop(screw, sy - screwD / 2);
            host.Children.Add(screw);
        }

        // anel interno (recesso onde o rotor gira)
        double ringD = size * 0.92;
        var ring = new System.Windows.Shapes.Ellipse
        {
            Width = ringD, Height = ringD,
            Stroke = new SolidColorBrush(Color.FromRgb(0x34, 0x34, 0x38)),
            StrokeThickness = Math.Max(1.5, size * 0.035),
            Fill = new SolidColorBrush(Color.FromRgb(0x14, 0x15, 0x19)),
        };
        Canvas.SetLeft(ring, (size - ringD) / 2);
        Canvas.SetTop(ring, (size - ringD) / 2);
        host.Children.Add(ring);

        // pa aerodinamica: geometria unica (bezier), torcao para tras e vaos escuros entre pas
        Point P(double x, double y) => new(c + x, c + y);
        var bladeFig = new PathFigure { StartPoint = P(size * 0.16, size * 0.040) };
        bladeFig.Segments.Add(new BezierSegment(
            P(size * 0.22, size * 0.070), P(size * 0.27, size * 0.075),
            P(size * 0.33, size * 0.055), true));
        bladeFig.Segments.Add(new BezierSegment(
            P(size * 0.38, size * 0.030), P(size * 0.415, size * 0.010),
            P(size * 0.43, -size * 0.005), true));
        bladeFig.Segments.Add(new BezierSegment(
            P(size * 0.455, -size * 0.030), P(size * 0.445, -size * 0.075),
            P(size * 0.42, -size * 0.115), true));
        bladeFig.Segments.Add(new BezierSegment(
            P(size * 0.38, -size * 0.140), P(size * 0.31, -size * 0.115),
            P(size * 0.25, -size * 0.080), true));
        bladeFig.Segments.Add(new BezierSegment(
            P(size * 0.20, -size * 0.060), P(size * 0.17, -size * 0.045),
            P(size * 0.16, -size * 0.040), true));
        bladeFig.Segments.Add(new LineSegment(P(size * 0.16, size * 0.040), true));
        var bladeGeo = new PathGeometry();
        bladeGeo.Figures.Add(bladeFig);
        bladeGeo.Freeze();

        var bladeBrush = new SolidColorBrush(Color.FromRgb(0x5C, 0x5C, 0x60));
        var bladeStroke = new SolidColorBrush(Color.FromRgb(0x33, 0x33, 0x36));

        var rotorCanvas = new Canvas { Width = size, Height = size };
        var rotor = new RotateTransform { CenterX = c, CenterY = c };
        rotorCanvas.RenderTransform = rotor;

        for (int k = 0; k < 7; k++)
        {
            var blade = new System.Windows.Shapes.Path
            {
                Data = bladeGeo, Fill = bladeBrush, Stroke = bladeStroke,
                StrokeThickness = Math.Max(0.6, size * 0.012),
                RenderTransform = new RotateTransform { Angle = k * 360.0 / 7, CenterX = c, CenterY = c },
            };
            rotorCanvas.Children.Add(blade);
        }
        host.Children.Add(rotorCanvas);

        // eixo central (hub) bem definido, sobre a raiz das pas
        double hubD = size * 0.34;
        var hub = new System.Windows.Shapes.Ellipse
        {
            Width = hubD, Height = hubD,
            Fill = new SolidColorBrush(Color.FromRgb(0x24, 0x24, 0x26)),
            Stroke = new SolidColorBrush(Color.FromRgb(0x3E, 0x3E, 0x42)),
            StrokeThickness = Math.Max(1, size * 0.02),
        };
        Canvas.SetLeft(hub, c - hubD / 2);
        Canvas.SetTop(hub, c - hubD / 2);
        host.Children.Add(hub);

        double hubRingD = size * 0.17;
        var hubRing = new System.Windows.Shapes.Ellipse
        {
            Width = hubRingD, Height = hubRingD, Fill = Brushes.Transparent,
            Stroke = Accent, StrokeThickness = Math.Max(1, size * 0.022),
        };
        Canvas.SetLeft(hubRing, c - hubRingD / 2);
        Canvas.SetTop(hubRing, c - hubRingD / 2);
        host.Children.Add(hubRing);

        double dotD = size * 0.055;
        var dot = new System.Windows.Shapes.Ellipse { Width = dotD, Height = dotD, Fill = Accent };
        Canvas.SetLeft(dot, c - dotD / 2);
        Canvas.SetTop(dot, c - dotD / 2);
        host.Children.Add(dot);

        return new FanAnimator { Host = host, Rotor = rotor };
    }

    private void BuildFanVisuals()
    {
        CpuFanHosts.Children.Clear();
        _cpuFanAnimators.Clear();
        for (int i = 0; i < 1; i++)
        {
            var a = CreateFanAnimator(60);
            a.Host.Margin = new Thickness(0, 0, 8, 0);
            _cpuFanAnimators.Add(a);
            CpuFanHosts.Children.Add(a.Host);
        }

        GpuFanHosts.Children.Clear();
        _gpuFanAnimators.Clear();
        for (int i = 0; i < 3; i++)
        {
            var a = CreateFanAnimator(72);
            a.Host.Margin = new Thickness(0, 0, 10, 0);
            _gpuFanAnimators.Add(a);
            GpuFanHosts.Children.Add(a.Host);
        }

        HomeCpuFanHosts.Children.Clear();
        _homeCpuFanAnimators.Clear();
        for (int i = 0; i < 1; i++)
        {
            var a = CreateFanAnimator(56);
            a.Host.Margin = new Thickness(0, 0, 8, 0);
            _homeCpuFanAnimators.Add(a);
            HomeCpuFanHosts.Children.Add(a.Host);
        }

        HomeGpuFanHosts.Children.Clear();
        _homeGpuFanAnimators.Clear();
        for (int i = 0; i < 3; i++)
        {
            var a = CreateFanAnimator(52);
            a.Host.Margin = new Thickness(0, 0, 8, 0);
            _homeGpuFanAnimators.Add(a);
            HomeGpuFanHosts.Children.Add(a.Host);
        }
    }

    private void BuildCoreRows()
    {
        for (int i = 0; i < _coreUis.Length; i++)
        {
            bool rightColumn = i % 2 == 1;
            var row = new Grid { Margin = new Thickness(0, 0, rightColumn ? 0 : 18, 6) };
            row.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            row.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var left = new StackPanel { Orientation = Orientation.Horizontal };
            left.Children.Add(new TextBlock
            {
                Text = $"C{i}", Foreground = ChipFg, FontSize = 11, FontWeight = FontWeights.SemiBold,
            });
            left.Children.Add(new TextBlock
            {
                Text = " · ", Foreground = ChipFg, FontSize = 11,
            });
            var ghz = new TextBlock
            {
                Text = "--", Foreground = TextFg, FontSize = 11, FontWeight = FontWeights.SemiBold,
            };
            left.Children.Add(ghz);

            var pct = new TextBlock
            {
                Text = "--", Foreground = ChipFg, FontSize = 11,
                TextAlignment = TextAlignment.Right,
            };

            var bar = new Grid { Height = 5, Margin = new Thickness(0, 4, 0, 0) };
            bar.Children.Add(new Border { Background = TrackBg, CornerRadius = new CornerRadius(2.5) });
            var inner = new Grid();
            var fill = new ColumnDefinition { Width = new GridLength(0.001, GridUnitType.Star) };
            var rest = new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) };
            inner.ColumnDefinitions.Add(fill);
            inner.ColumnDefinitions.Add(rest);
            inner.Children.Add(new Border { Background = Accent, CornerRadius = new CornerRadius(2.5) });
            bar.Children.Add(inner);

            Grid.SetRow(left, 0);
            Grid.SetColumn(left, 0);
            Grid.SetRow(pct, 0);
            Grid.SetColumn(pct, 1);
            Grid.SetRow(bar, 1);
            Grid.SetColumnSpan(bar, 2);
            row.Children.Add(left);
            row.Children.Add(pct);
            row.Children.Add(bar);
            CoreRows.Children.Add(row);
            _coreUis[i] = new CoreUi { Ghz = ghz, Pct = pct, Fill = fill, Rest = rest };
        }
    }

    /// <summary>
    /// Ventoinha da CPU confirmada neste hardware: somente a Fan #2 (cooler do processador).
    /// A Fan #3 (auxiliar do gabinete) continua sendo coletada internamente, mas nao e
    /// exibida nem usada na aba CPU. Sem Fan #2 disponivel, nada e mostrado/inventado.
    /// </summary>
    private static SensorReading? PickCpuFan(IReadOnlyList<SensorReading> motherboardFans) =>
        motherboardFans.FirstOrDefault(x => x.Name.Contains("Fan #2", StringComparison.OrdinalIgnoreCase));

    // Animacao continua por frame (PresentationCore), independente da atualizacao dos cards.
    private void OnCompositionRendering(object? sender, EventArgs e)
    {
        if (e is not RenderingEventArgs rea) return;
        if (_lastRenderTime == TimeSpan.Zero)
        {
            _lastRenderTime = rea.RenderingTime;
            return;
        }
        double dt = Math.Clamp((rea.RenderingTime - _lastRenderTime).TotalSeconds, 0, 0.1);
        _lastRenderTime = rea.RenderingTime;
        if (dt <= 0) return;
        foreach (var a in _cpuFanAnimators) a.Update(dt);
        foreach (var a in _gpuFanAnimators) a.Update(dt);
        foreach (var a in _homeCpuFanAnimators) a.Update(dt);
        foreach (var a in _homeGpuFanAnimators) a.Update(dt);
    }

    private void RenderLatest()
    {
        var snap = _latest;
        if (snap is null) return;
        var s = snap.Pdh;
        var m = snap.Msr;

        double big = m is not null && m.AvgActive > 0 ? m.AvgActive : s.CurrentMHz / 1000.0;
        _smoothBig = _smoothBig <= 0 ? big : _smoothBig * 0.55 + big * 0.45;
        var ghzText = _smoothBig > 0 ? _smoothBig.ToString("0.0") : "--";
        HomeCpuGhz.Text = ghzText;
        DetailGhz.Text = ghzText;

        HomeCpuUsage.Text = $"{s.CpuUsage:0}";
        DetailUsage.Text = $"{s.CpuUsage:0}";

        var cpuTemps = snap.Sensors.Where(x => x.Category == "CPU" && x.Kind == "temp").ToList();
        var gpuTemps = snap.Sensors.Where(x => x.Category == "GPU" && x.Kind == "temp").ToList();
        var motherboardFans = snap.Sensors.Where(x => x.Category == "Placa-mãe" && x.Kind == "fan")
            .OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase).ToList();
        var motherboardPwms = snap.Sensors.Where(x => x.Category == "Placa-mãe" && x.Kind == "pwm").ToList();

        var mainTemp = cpuTemps.FirstOrDefault(x => x.Name.Contains("Tctl", StringComparison.OrdinalIgnoreCase))
                       ?? cpuTemps.FirstOrDefault();
        var tempText = mainTemp is not null ? mainTemp.Value.ToString("0") : "--";
        HomeCpuTemp.Text = tempText;
        DetailTemp.Text = tempText;

        var pickedCpuFan = PickCpuFan(motherboardFans);
        var fanText = pickedCpuFan is not null ? pickedCpuFan.Value.ToString("0") : "--";
        HomeCpuFan.Text = fanText;
        DetailFan.Text = fanText;

        var cpuVoltage = snap.Sensors.FirstOrDefault(x => x.Category == "CPU" && x.Kind == "voltage");
        DetailVoltage.Text = cpuVoltage is not null ? cpuVoltage.Value.ToString("0.00") : "--";
        var cpuPower = snap.Sensors.FirstOrDefault(x => x.Category == "CPU" && x.Kind == "power" &&
                                                       x.Name.Contains("Package", StringComparison.OrdinalIgnoreCase))
                       ?? snap.Sensors.FirstOrDefault(x => x.Category == "CPU" && x.Kind == "power");
        DetailPower.Text = cpuPower is not null ? cpuPower.Value.ToString("0") : "--";
        HomeCpuVoltage.Text = DetailVoltage.Text;
        HomeCpuPower.Text = DetailPower.Text;

        if (m is not null)
        {
            int maxIdx = 0;
            for (int i = 0; i < _coreUis.Length && i < m.ActiveGHz.Length; i++)
            {
                double raw = m.ActiveGHz[i];
                _smoothGHz[i] = _smoothGHz[i] <= 0 ? raw : _smoothGHz[i] * 0.55 + raw * 0.45;
                if (_smoothGHz[i] > _smoothGHz[maxIdx]) maxIdx = i;
            }
            for (int i = 0; i < _coreUis.Length && i < m.ActiveGHz.Length; i++)
            {
                _coreUis[i].Ghz.Text = $"{_smoothGHz[i]:0.0} GHz";
                _coreUis[i].Ghz.Foreground = i == maxIdx ? Accent : TextFg;
            }
        }

        for (int i = 0; i < _coreUis.Length; i++)
        {
            double usage = i < snap.CoreUsage.Length ? snap.CoreUsage[i] : 0;
            _coreUis[i].Pct.Text = snap.CoreUsage.Length > 0 ? $"{usage:0}%" : "--";
            _coreUis[i].Fill.Width = new GridLength(Math.Max(0.001, usage), GridUnitType.Star);
            _coreUis[i].Rest.Width = new GridLength(Math.Max(0.001, 100 - usage), GridUnitType.Star);
        }

        CpuTempLine.Text = cpuTemps.Count > 0
            ? string.Join("  ·  ", cpuTemps.Take(6).Select(x => $"{ShortName(x.Name)} {x.Value:0}°C"))
            : "";
        // aba CPU: uma unica ventoinha animada, a do sensor da CPU escolhido
        if (_cpuFanAnimators.Count > 0)
        {
            var a = _cpuFanAnimators[0];
            if (pickedCpuFan is not null)
            {
                a.Host.Visibility = Visibility.Visible;
                a.SetTarget(pickedCpuFan.Value);
            }
            else
            {
                a.Host.Visibility = Visibility.Collapsed;
                a.SetTarget(0);
            }
        }

        if (_homeCpuFanAnimators.Count > 0)
        {
            var ha = _homeCpuFanAnimators[0];
            if (pickedCpuFan is not null)
            {
                ha.Host.Visibility = Visibility.Visible;
                ha.SetTarget(pickedCpuFan.Value);
            }
            else
            {
                ha.Host.Visibility = Visibility.Collapsed;
                ha.SetTarget(0);
            }
        }
        HomeFanLine.Text = pickedCpuFan is not null
            ? $"Fan #2 {pickedCpuFan.Value:0} RPM"
            : "sensor indisponível";

        FanLine.Text = pickedCpuFan is not null
            ? "Ventoinha da CPU (Fan #2): " + $"{pickedCpuFan.Value:0} RPM" +
              (motherboardPwms.FirstOrDefault(p => p.Name == pickedCpuFan.Name) is { } pwm
                  ? $" · PWM {pwm.Value:0}%"
                  : "")
            : "Ventoinha da CPU: sensor indisponível";

        GpuDetailLine.Text = gpuTemps.Count > 0
            ? "GPU: " + string.Join("  ·  ", gpuTemps.Select(x => $"{ShortName(x.Name)} {x.Value:0}°C"))
            : "GPU: aguardando sensor";

        var gpuAll = snap.Sensors.Where(x => x.Category == "GPU").ToList();
        var gpuLoad = gpuAll.FirstOrDefault(x => x.Kind == "load" && x.Name.Contains("Core", StringComparison.OrdinalIgnoreCase))
                      ?? gpuAll.FirstOrDefault(x => x.Kind == "load");
        var gpuClock = gpuAll.FirstOrDefault(x => x.Kind == "clock" && x.Name.Contains("Core", StringComparison.OrdinalIgnoreCase))
                       ?? gpuAll.FirstOrDefault(x => x.Kind == "clock");
        var gpuMemClock = gpuAll.FirstOrDefault(x => x.Kind == "clock" && x.Name.Contains("Memory", StringComparison.OrdinalIgnoreCase));
        var gpuPower = gpuAll.FirstOrDefault(x => x.Kind == "power");
        var gpuFan = gpuAll.FirstOrDefault(x => x.Kind == "fan");
        var gpuPwm = gpuAll.FirstOrDefault(x => x.Kind == "pwm");
        var gpuFans = gpuAll.Where(x => x.Kind == "fan").ToList();
        var gpuPwms = gpuAll.Where(x => x.Kind == "pwm").ToList();
        var gpuVoltage = gpuAll.FirstOrDefault(x => x.Kind == "voltage");
        var gpuCoreTemp = gpuTemps.FirstOrDefault(x => x.Name.Contains("Core", StringComparison.OrdinalIgnoreCase))
                          ?? gpuTemps.FirstOrDefault();

        HomeGpuGhz.Text = gpuClock is not null ? gpuClock.Value.ToString("N0") : "--";
        HomeGpuUsage.Text = gpuLoad is not null ? gpuLoad.Value.ToString("0") : "--";
        HomeGpuTemp.Text = gpuCoreTemp is not null ? gpuCoreTemp.Value.ToString("0") : "--";

        GpuCoreClock.Text = gpuClock is not null ? gpuClock.Value.ToString("N0") : "--";
        GpuMemClock.Text = gpuMemClock is not null ? gpuMemClock.Value.ToString("N0") : "--";
        GpuTempBig.Text = gpuCoreTemp is not null ? gpuCoreTemp.Value.ToString("0") : "--";
        GpuUsageBig.Text = gpuLoad is not null ? gpuLoad.Value.ToString("0") : "--";
        GpuVoltage.Text = gpuVoltage is not null ? gpuVoltage.Value.ToString("0.00") : "--";
        GpuPowerBig.Text = gpuPower is not null ? gpuPower.Value.ToString("0") : "--";
        HomeGpuMemClock.Text = GpuMemClock.Text;
        HomeGpuVoltage.Text = GpuVoltage.Text;
        HomeGpuPower.Text = GpuPowerBig.Text;

        // barras: uso (vermelho da marca) e temperatura (cor conforme proximidade do limite real)
        _mHomeCpuUsage?.Set(s.CpuUsage, Accent);
        _mCpuUsage?.Set(s.CpuUsage, Accent);
        _mHomeGpuUsage?.Set(gpuLoad?.Value ?? 0, Accent);
        _mGpuUsage?.Set(gpuLoad?.Value ?? 0, Accent);

        double cpuTempVal = mainTemp?.Value ?? 0;
        _mHomeCpuTemp?.Set(cpuTempVal / _limits.CpuTjMax * 100, TempBrush(cpuTempVal, _limits.CpuTjMax));
        _mCpuTemp?.Set(cpuTempVal / _limits.CpuTjMax * 100, TempBrush(cpuTempVal, _limits.CpuTjMax));

        double gpuTempVal = gpuCoreTemp?.Value ?? 0;
        _mHomeGpuTemp?.Set(gpuTempVal / _limits.GpuEdgeMax * 100, TempBrush(gpuTempVal, _limits.GpuEdgeMax));
        _mGpuTemp?.Set(gpuTempVal / _limits.GpuEdgeMax * 100, TempBrush(gpuTempVal, _limits.GpuEdgeMax));

        var vram = gpuAll.FirstOrDefault(x => x.Kind is "smalldata" or "data" &&
                                              x.Name.Contains("Memory Used", StringComparison.OrdinalIgnoreCase));
        GpuVramBig.Text = vram is null ? "--" : (vram.Kind == "smalldata" ? vram.Value / 1024 : vram.Value).ToString("0.0");

        // energia acumulada / pico de potência
        var now = DateTime.UtcNow;
        double dt = (now - _lastEnergy).TotalSeconds;
        _lastEnergy = now;
        if (gpuPower is not null)
        {
            _gpuPowerMax = Math.Max(_gpuPowerMax, gpuPower.Value);
            if (dt is > 0 and < 5) _gpuEnergyWh += gpuPower.Value * dt / 3600.0;
        }

        // temperaturas detalhadas: cada sensor com a propria escala/limite; ausente = linha oculta
        bool anyTemp = false;
        foreach (var t in _gpuTempRows)
        {
            var sensor = t.Key switch
            {
                "core" => gpuTemps.FirstOrDefault(x => x.Name.Contains("Core", StringComparison.OrdinalIgnoreCase)),
                "hotspot" => gpuTemps.FirstOrDefault(x => x.Name.Contains("Hot Spot", StringComparison.OrdinalIgnoreCase)),
                "memory" => gpuTemps.FirstOrDefault(x => x.Name.Contains("Memory", StringComparison.OrdinalIgnoreCase)),
                _ => null,
            };
            if (sensor is null)
            {
                t.Row.Visibility = Visibility.Collapsed;
                continue;
            }
            anyTemp = true;
            t.Row.Visibility = Visibility.Visible;
            t.Value.Text = $"{sensor.Value:0} °C";
            double pct = t.Limit > 0 ? sensor.Value / t.Limit * 100 : 0;
            t.Fill.Width = new GridLength(Math.Max(0.001, pct), GridUnitType.Star);
            t.Rest.Width = new GridLength(Math.Max(0.001, 100 - pct), GridUnitType.Star);
            t.FillBorder.Background = TempBrush(sensor.Value, t.Limit);
        }
        GpuTempTitle.Visibility = anyTemp ? Visibility.Visible : Visibility.Collapsed;
        GpuTempRows.Visibility = anyTemp ? Visibility.Visible : Visibility.Collapsed;

        GpuEnergyBig.Text = gpuPower is not null ? _gpuEnergyWh.ToString("0.00") : "--";

        // Ventoinhas da GPU: a RX 7600 de referencia tem 3 helices fisicas e uma
        // unica leitura de RPM: as tres sao sincronizadas por esse mesmo sensor
        // (nenhuma velocidade individual inventada). Outras GPUs usam 1 rotor/sensor.
        var gpuFanSorted = gpuFans.OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase).ToList();
        bool isRx7600 = _stats.GpuName.Contains("7600", StringComparison.OrdinalIgnoreCase);
        int desiredGpuFans = gpuFanSorted.Count == 0 ? 0 : isRx7600 ? 3 : gpuFanSorted.Count;
        for (int i = 0; i < _gpuFanAnimators.Count; i++)
        {
            var a = _gpuFanAnimators[i];
            if (i < desiredGpuFans && gpuFanSorted.Count > 0)
            {
                a.Host.Visibility = Visibility.Visible;
                a.SetTarget(gpuFanSorted[Math.Min(i, gpuFanSorted.Count - 1)].Value);
            }
            else
            {
                a.Host.Visibility = Visibility.Collapsed;
                a.SetTarget(0);
            }
        }
        for (int i = 0; i < _homeGpuFanAnimators.Count; i++)
        {
            var a = _homeGpuFanAnimators[i];
            if (i < desiredGpuFans && gpuFanSorted.Count > 0)
            {
                a.Host.Visibility = Visibility.Visible;
                a.SetTarget(gpuFanSorted[Math.Min(i, gpuFanSorted.Count - 1)].Value);
            }
            else
            {
                a.Host.Visibility = Visibility.Collapsed;
                a.SetTarget(0);
            }
        }

        GpuFanLine.Text = gpuFans.Count > 0
            ? string.Join("  ·  ", gpuFans.Select(x =>
            {
                var pwm = gpuPwms.FirstOrDefault(p => p.Name == x.Name);
                var txt = $"{ShortName(x.Name)} {x.Value:0} RPM";
                return pwm is not null ? txt + $" · PWM {pwm.Value:0}%" : txt;
            }))
            : "ventoinha indisponível";
        HomeGpuFanLine.Text = GpuFanLine.Text;

        GpuLimitsLine.Text = _limits.DescribeGpu() + (_gpuPowerMax > 0 ? $" · máx {_gpuPowerMax:0} W" : "");

        var ram = RamProvider.SampleUsage();
        if (ram.TotalBytes > 0)
        {
            double usedGb = ram.UsedBytes / 1073741824.0;
            double totalGb = ram.TotalBytes / 1073741824.0;
            double availGb = ram.AvailableBytes / 1073741824.0;
            double pct = ram.UsedPercent;
            RamUsedText.Text = $"{usedGb:0.0}";
            RamTotalText.Text = $"/ {totalGb:0} GB";
            RamPctText.Text = $"{pct:0}% em uso · {availGb:0.0} GB livres";
            RamFillCol.Width = new GridLength(Math.Max(0.001, pct), GridUnitType.Star);
            RamRestCol.Width = new GridLength(Math.Max(0.001, 100 - pct), GridUnitType.Star);
            RamFillBorder.Background = TempBrush(pct, 100);

            // Aba RAM: memoria fisica (usada, total, disponivel, % e barra)
            RamTabUsedText.Text = RamUsedText.Text;
            RamTabTotalText.Text = RamTotalText.Text;
            RamTabSubText.Text = $"Disponível: {availGb:0.0} GB · Total: {totalGb:0.0} GB · {pct:0}% em uso";
            RamTabPctBig.Text = $"{pct:0}%";
            RamTabFillCol.Width = RamFillCol.Width;
            RamTabRestCol.Width = RamRestCol.Width;
            RamTabFillBorder.Background = RamFillBorder.Background;
            RamTabTotalCardText.Text = $"{totalGb:0.0}";
            RamTabAvailText.Text = $"{availGb:0.0}";

            // Aba RAM: memoria virtual (commit) — total, utilizada, disponivel e %
            if (ram.HasVirtual)
            {
                double vTotalGb = ram.VirtualTotalBytes / 1073741824.0;
                double vUsedGb = ram.VirtualUsedBytes / 1073741824.0;
                double vAvailGb = ram.VirtualAvailableBytes / 1073741824.0;
                RamTabVirtTotalText.Text = $"{vTotalGb:0.0}";
                RamTabVirtUsedText.Text = $"{vUsedGb:0.0}";
                RamTabVirtAvailText.Text = $"{vAvailGb:0.0}";
                RamTabVirtPctText.Text = $"{ram.VirtualUsedPercent:0}%";
            }
            else
            {
                RamTabVirtTotalText.Text = "--";
                RamTabVirtUsedText.Text = "--";
                RamTabVirtAvailText.Text = "--";
                RamTabVirtPctText.Text = "--";
            }
        }
        else
        {
            RamUsedText.Text = "--";
            RamTotalText.Text = "/ -- GB";
            RamPctText.Text = "uso de memória indisponível";
            RamTabUsedText.Text = "--";
            RamTabTotalText.Text = "/ -- GB";
            RamTabSubText.Text = "uso de memória indisponível";
            RamTabPctBig.Text = "--";
            RamTabTotalCardText.Text = "--";
            RamTabAvailText.Text = "--";
            RamTabVirtTotalText.Text = "--";
            RamTabVirtUsedText.Text = "--";
            RamTabVirtAvailText.Text = "--";
            RamTabVirtPctText.Text = "--";
        }

        // imagens de dispositivo: checa o cache local so a cada ~5 s (download termina em background)
        if (++_renderTick % 20 == 0) UpdateDeviceImages();
    }

    private static string ShortName(string n)
    {
        int i = n.IndexOf('(');
        int j = i >= 0 ? n.IndexOf(')', i + 1) : -1;
        return i >= 0 && j > i ? n[(i + 1)..j] : n;
    }

    private static Meter? AddMeterTo(FrameworkElement anchor)
    {
        if (anchor.Parent is not StackPanel inner || inner.Parent is not StackPanel outer) return null;
        var bar = new Grid { Height = 5, Margin = new Thickness(0, 6, 0, 0) };
        bar.Children.Add(new Border { Background = TrackBg, CornerRadius = new CornerRadius(2.5) });
        var innerGrid = new Grid();
        var fill = new ColumnDefinition { Width = new GridLength(0.001, GridUnitType.Star) };
        var rest = new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) };
        innerGrid.ColumnDefinitions.Add(fill);
        innerGrid.ColumnDefinitions.Add(rest);
        var fillBorder = new Border { CornerRadius = new CornerRadius(2.5), Background = Accent };
        innerGrid.Children.Add(fillBorder);
        bar.Children.Add(innerGrid);
        outer.Children.Add(bar);
        return new Meter { Fill = fill, Rest = rest, FillBorder = fillBorder };
    }

    private static Color Lerp(Color a, Color b, double t) => Color.FromRgb(
        (byte)(a.R + (b.R - a.R) * t),
        (byte)(a.G + (b.G - a.G) * t),
        (byte)(a.B + (b.B - a.B) * t));

    private static readonly Color ColAmber = Color.FromRgb(0xD9, 0xB4, 0x4A);
    private static readonly Color ColYellow = Color.FromRgb(0xFF, 0xC2, 0x4D);
    private static readonly Color ColOrange = Color.FromRgb(0xFF, 0x8A, 0x5C);
    private static readonly Color ColRed = Color.FromRgb(0xE5, 0x48, 0x4D);
    private static readonly Dictionary<Color, Brush> TempBrushCache = new();

    /// <summary>
    /// Cor termica progressiva e quente (ambar -> amarelo -> laranja -> vermelho)
    /// conforme a proximidade do limite do componente. Cache por cor quantizada:
    /// nao aloca um pincel novo a cada atualizacao.
    /// </summary>
    private static Brush TempBrush(double temp, double limit)
    {
        double p = limit > 0 ? Math.Clamp(temp / limit, 0, 1) : 0;
        Color c = p <= 0.55 ? Lerp(ColAmber, ColYellow, p / 0.55)
            : p <= 0.8 ? Lerp(ColYellow, ColOrange, (p - 0.55) / 0.25)
            : Lerp(ColOrange, ColRed, Math.Min(1, (p - 0.8) / 0.2));
        if (TempBrushCache.TryGetValue(c, out var cached)) return cached;
        var brush = new SolidColorBrush(c);
        brush.Freeze();
        TempBrushCache[c] = brush;
        return brush;
    }

    private void AddStaticLine(FrameworkElement after, string text)
    {
        if (after.Parent is not Panel p) return;
        p.Children.Insert(p.Children.IndexOf(after) + 1,
            new TextBlock { Text = text, Style = (Style)FindResource("SubLine") });
    }

    private void SelectTab(int index)
    {
        PanelHome.Visibility = index == 0 ? Visibility.Visible : Visibility.Collapsed;
        PanelCpu.Visibility = index == 1 ? Visibility.Visible : Visibility.Collapsed;
        PanelGpu.Visibility = index == 2 ? Visibility.Visible : Visibility.Collapsed;
        PanelRam.Visibility = index == 3 ? Visibility.Visible : Visibility.Collapsed;

        foreach (var (tab, i) in new[] { (TabHome, 0), (TabCpu, 1), (TabGpu, 2), (TabRam, 3) })
        {
            tab.Background = index == i ? TabActiveBg : Brushes.Transparent;
            tab.Foreground = index == i ? TabActiveFg : TabIdleFg;
        }
    }

    private void TabHome_Click(object sender, RoutedEventArgs e) => SelectTab(0);
    private void TabCpu_Click(object sender, RoutedEventArgs e) => SelectTab(1);
    private void TabGpu_Click(object sender, RoutedEventArgs e) => SelectTab(2);
    private void TabRam_Click(object sender, RoutedEventArgs e) => SelectTab(3);

    private void Elevate_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var exe = Environment.ProcessPath;
            if (exe is null) return;
            Process.Start(new ProcessStartInfo { FileName = exe, UseShellExecute = true, Verb = "runas" });
            Close();
        }
        catch
        {
            // usuário cancelou o UAC
        }
    }

    private void TitleBar_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left) return;
        try { DragMove(); } catch { }
    }

    private void Minimize_Click(object sender, RoutedEventArgs e)
    {
        WindowState = WindowState.Minimized;
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }
}
