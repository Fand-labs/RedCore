using System.Runtime.InteropServices;

namespace RedCore;

/// <summary>
/// Frequência atual da CPU via PDH ("% Processor Performance" x base, ou "Processor Frequency"),
/// que é a mesma fonte usada pelo Task Manager - o registro/WMI só tem o valor fixo.
/// </summary>
public sealed class CpuFrequencyCounter : IDisposable
{
    private IntPtr _query;
    private readonly IntPtr _perfCounter;
    private readonly IntPtr _freqCounter;
    private readonly double _baseMHz;

    [StructLayout(LayoutKind.Sequential)]
    private struct PdhValue
    {
        public uint Status;
        public double Value;
    }

    [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
    private static extern uint PdhOpenQueryW(string? dataSource, IntPtr userData, out IntPtr query);

    [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
    private static extern uint PdhAddEnglishCounterW(IntPtr query, string path, IntPtr userData, out IntPtr counter);

    [DllImport("pdh.dll")]
    private static extern uint PdhCollectQueryData(IntPtr query);

    [DllImport("pdh.dll")]
    private static extern uint PdhGetFormattedCounterValue(IntPtr counter, uint format, out uint type, out PdhValue value);

    [DllImport("pdh.dll")]
    private static extern uint PdhCloseQuery(IntPtr query);

    private const uint PdhFmtDouble = 0x200;

    public CpuFrequencyCounter(double baseMHz)
    {
        _baseMHz = baseMHz;
        if (PdhOpenQueryW(null, IntPtr.Zero, out _query) != 0)
        {
            _query = IntPtr.Zero;
            return;
        }
        _ = PdhAddEnglishCounterW(_query, @"\Processor Information(_Total)\% Processor Performance", IntPtr.Zero, out _perfCounter);
        if (PdhAddEnglishCounterW(_query, @"\Processor Information(_Total)\Processor Frequency", IntPtr.Zero, out _freqCounter) != 0)
            _freqCounter = IntPtr.Zero;
        PdhCollectQueryData(_query);
    }

    public bool TryReadNow(out double mhz)
    {
        mhz = 0;
        if (_query == IntPtr.Zero) return false;
        if (PdhCollectQueryData(_query) != 0) return false;

        if (_freqCounter != IntPtr.Zero &&
            PdhGetFormattedCounterValue(_freqCounter, PdhFmtDouble, out _, out var fv) == 0 &&
            fv.Status == 0 && fv.Value > 0)
        {
            mhz = fv.Value;
            return true;
        }

        if (_perfCounter != IntPtr.Zero &&
            PdhGetFormattedCounterValue(_perfCounter, PdhFmtDouble, out _, out var pv) == 0 &&
            pv.Status == 0 && pv.Value > 0)
        {
            mhz = _baseMHz * pv.Value / 100.0;
            return true;
        }
        return false;
    }

    public void Dispose()
    {
        if (_query != IntPtr.Zero)
        {
            PdhCloseQuery(_query);
            _query = IntPtr.Zero;
        }
    }
}
