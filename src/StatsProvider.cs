using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace RedCore;

public sealed record StatsSnapshot(
    string CpuName, double BaseMHz, double CurrentMHz, double CpuUsage,
    string GpuName, string GpuDriver, string GpuMemory, string GpuPci);

/// <summary>Coleta dados de hardware: CPU via registro/PDH, GPU via registro de drivers.</summary>
public sealed class StatsProvider : IDisposable
{
    private readonly CpuFrequencyCounter? _freq;
    private ulong _prevIdle, _prevKernel, _prevUser;
    private bool _hasPrev;

    public string CpuName { get; }
    public double BaseMHz { get; }
    public string GpuName { get; }
    public string GpuDriver { get; }
    public string GpuMemory { get; }
    public string GpuPci { get; }

    public StatsProvider()
    {
        (CpuName, BaseMHz) = ReadCpu();
        _freq = new CpuFrequencyCounter(BaseMHz);
        Msr = new MsrClockReader(BaseMHz);
        (GpuName, GpuDriver, GpuMemory, GpuPci) = ReadGpu();
        SampleUsage(); // linha de base
    }

    public MsrClockReader Msr { get; }

    public StatsSnapshot Sample()
    {
        double mhz = 0;
        _freq?.TryReadNow(out mhz);
        return new StatsSnapshot(CpuName, BaseMHz, mhz, SampleUsage(), GpuName, GpuDriver, GpuMemory, GpuPci);
    }

    private static (string Name, double BaseMHz) ReadCpu()
    {
        try
        {
            using var k = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0");
            var name = (k?.GetValue("ProcessorNameString") as string)?.Trim() ?? "CPU desconhecida";
            double mhz = k?.GetValue("~MHz") is int m ? m : 0;
            return (name, mhz);
        }
        catch
        {
            return ("CPU desconhecida", 0);
        }
    }

    private static (string Name, string Driver, string Memory, string Pci) ReadGpu()
    {
        try
        {
            using var root = Registry.LocalMachine.OpenSubKey(
                @"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}");
            if (root is null) return ("GPU desconhecida", "-", "-", "-");
            foreach (var sub in root.GetSubKeyNames().OrderBy(x => x))
            {
                using var k = root.OpenSubKey(sub);
                var desc = (k?.GetValue("DriverDesc") as string)?.Trim();
                if (string.IsNullOrEmpty(desc)) continue;
                if (desc.Contains("Microsoft Basic", StringComparison.OrdinalIgnoreCase) ||
                    desc.Contains("Remote Display", StringComparison.OrdinalIgnoreCase) ||
                    desc.Contains("Meta Virtual", StringComparison.OrdinalIgnoreCase)) continue;
                var ver = k?.GetValue("DriverVersion") as string ?? "-";
                long mem = 0;
                if (k?.GetValue("HardwareInformation.qwMemorySize") is long q) mem = q;
                else if (k?.GetValue("HardwareInformation.MemorySize") is int i) mem = i;
                var memStr = mem > 0 ? $"{mem / 1024.0 / 1024.0 / 1024.0:0.#} GB" : "-";

                var pci = "-";
                if (k?.GetValue("MatchingDeviceId") is string matchId)
                {
                    var mm = Regex.Match(matchId, @"VEN_([0-9A-Fa-f]{4})&DEV_([0-9A-Fa-f]{4})");
                    if (mm.Success) pci = $"{mm.Groups[1].Value.ToUpperInvariant()}:{mm.Groups[2].Value.ToUpperInvariant()}";
                }

                return (desc, ver, memStr, pci);
            }
        }
        catch { }
        return ("GPU desconhecida", "-", "-", "-");
    }

    private double SampleUsage()
    {
        if (!GetSystemTimes(out var idle, out var kernel, out var user)) return 0;
        ulong i = ToU64(idle), k = ToU64(kernel), u = ToU64(user);
        if (!_hasPrev)
        {
            _prevIdle = i; _prevKernel = k; _prevUser = u; _hasPrev = true;
            return 0;
        }
        ulong di = i - _prevIdle, dk = k - _prevKernel, du = u - _prevUser;
        _prevIdle = i; _prevKernel = k; _prevUser = u;
        ulong total = dk + du;
        if (total == 0) return 0;
        return Math.Clamp(100.0 * (total - di) / total, 0, 100);
    }

    /// <summary>Uso por núcleo lógico via NtQuerySystemInformation (mesma fonte do Gerenciador de Tarefas).</summary>
    public double[] SampleCoreUsage()
    {
        int n = Environment.ProcessorCount;
        int size = Marshal.SizeOf<ProcessorPerformanceInfo>() * n;
        if (_corePerfBuffer == IntPtr.Zero || _corePerfBufferSize < size)
        {
            if (_corePerfBuffer != IntPtr.Zero) Marshal.FreeHGlobal(_corePerfBuffer);
            _corePerfBuffer = Marshal.AllocHGlobal(size);
            _corePerfBufferSize = size;
        }
        var ptr = _corePerfBuffer;

        if (NtQuerySystemInformation(8 /* SystemProcessorPerformanceInformation */, ptr, size, out _) != 0)
            return Array.Empty<double>();

        if (_prevCoreIdle.Length != n)
        {
            _prevCoreIdle = new long[n];
            _prevCoreTotal = new long[n];
        }

        var result = new double[n];
        int structSize = Marshal.SizeOf<ProcessorPerformanceInfo>();
        for (int i = 0; i < n; i++)
        {
            var info = Marshal.PtrToStructure<ProcessorPerformanceInfo>(ptr + i * structSize);
            long total = info.KernelTime + info.UserTime;
            long idle = info.IdleTime;
            long dTotal = total - _prevCoreTotal[i];
            long dIdle = idle - _prevCoreIdle[i];
            result[i] = dTotal > 0 ? Math.Clamp(100.0 * (dTotal - dIdle) / dTotal, 0, 100) : 0;
            _prevCoreTotal[i] = total;
            _prevCoreIdle[i] = idle;
        }
        return result;
    }

    private long[] _prevCoreIdle = Array.Empty<long>();
    private long[] _prevCoreTotal = Array.Empty<long>();
    private IntPtr _corePerfBuffer;
    private int _corePerfBufferSize;

    [StructLayout(LayoutKind.Sequential)]
    private struct ProcessorPerformanceInfo
    {
        public long IdleTime;
        public long KernelTime;
        public long UserTime;
        public long DpcTime;
        public long InterruptTime;
        public uint InterruptCount;
    }

    [DllImport("ntdll.dll")]
    private static extern int NtQuerySystemInformation(int systemInformationClass, IntPtr systemInformation,
        int systemInformationLength, out int returnLength);

    public void Dispose()
    {
        _freq?.Dispose();
        Msr.Dispose();
        if (_corePerfBuffer != IntPtr.Zero)
        {
            Marshal.FreeHGlobal(_corePerfBuffer);
            _corePerfBuffer = IntPtr.Zero;
            _corePerfBufferSize = 0;
        }
    }

    private static ulong ToU64(FileTime ft) => ((ulong)ft.High << 32) | ft.Low;

    [StructLayout(LayoutKind.Sequential)]
    private struct FileTime { public uint Low; public uint High; }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetSystemTimes(out FileTime idle, out FileTime kernel, out FileTime user);
}
