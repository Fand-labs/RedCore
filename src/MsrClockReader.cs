using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

namespace RedCore;

public sealed record MsrSample(double[] ActiveGHz, double[] EffectiveGHz)
{
    public double AvgActive => ActiveGHz.Length == 0 ? 0 : ActiveGHz.Average();
    public double MaxActive => ActiveGHz.Length == 0 ? 0 : ActiveGHz.Max();
}

/// <summary>
/// Lê APERF/MPERF por núcleo via driver PawnIO (mesma fonte do HWiNFO - requer admin).
/// active = base x dAPERF/dMPERF ; effective = dAPERF / tempo
/// </summary>
public sealed class MsrClockReader : IDisposable
{
    private const ulong Aperf = 0xC00000E8;
    private const ulong Mperf = 0xC00000E7;

    /// <summary>Procura o PawnIO na pasta do app (distribuível junto) e depois na instalação padrão.</summary>
    private static (string Lib, string Module)? FindPawnIo()
    {
        foreach (var dir in new[] { AppContext.BaseDirectory, @"C:\Program Files\PawnIO" })
        {
            var lib = Path.Combine(dir, "PawnIOLib.dll");
            var module = Path.Combine(dir, "AMDFamily17.bin");
            if (File.Exists(lib) && File.Exists(module)) return (lib, module);
        }
        return null;
    }

    private IntPtr _handle;
    private IntPtr _library;
    private readonly double _baseGHz;
    private readonly int _cores;
    private readonly ulong[] _prevA;
    private readonly ulong[] _prevM;
    private readonly long[] _prevTs;
    private readonly double _tsToSec;
    private bool _hasPrev;

    public bool Available { get; }
    public string? UnavailableReason { get; }

    private delegate int PaxOpen(out IntPtr handle);
    private delegate int PaxLoad(IntPtr handle, byte[] blob, nuint size);
    private delegate int PaxExecute(IntPtr handle, [MarshalAs(UnmanagedType.LPStr)] string name,
        ulong[] input, nuint inSize, ulong[] output, nuint outSize, out nuint returned);
    private delegate int PaxClose(IntPtr handle);

    private readonly PaxExecute? _execute;
    private readonly PaxClose? _close;

    public MsrClockReader(double baseMHz)
    {
        _baseGHz = baseMHz / 1000.0;
        _cores = Environment.ProcessorCount;
        _prevA = new ulong[_cores];
        _prevM = new ulong[_cores];
        _prevTs = new long[_cores];
        _tsToSec = 1.0 / Stopwatch.Frequency;

        try
        {
            var files = FindPawnIo();
            if (files is null)
            {
                UnavailableReason = "PawnIO não encontrado (instale em pawnio.eu) - modo básico";
                return;
            }
            var (libPath, modulePath) = files.Value;

            _library = NativeLibrary.Load(libPath);
            var open = Marshal.GetDelegateForFunctionPointer<PaxOpen>(NativeLibrary.GetExport(_library, "pawnio_open"));
            var load = Marshal.GetDelegateForFunctionPointer<PaxLoad>(NativeLibrary.GetExport(_library, "pawnio_load"));
            _execute = Marshal.GetDelegateForFunctionPointer<PaxExecute>(NativeLibrary.GetExport(_library, "pawnio_execute"));
            _close = Marshal.GetDelegateForFunctionPointer<PaxClose>(NativeLibrary.GetExport(_library, "pawnio_close"));

            var module = File.ReadAllBytes(modulePath);
            int hr = open(out _handle);
            if (hr < 0)
            {
                UnavailableReason = $"pawnio_open falhou (0x{hr:X8}) - modo básico";
                return;
            }
            hr = load(_handle, module, (nuint)module.Length);
            if (hr < 0)
            {
                UnavailableReason = $"pawnio_load falhou (0x{hr:X8})";
                return;
            }
            Available = true;
        }
        catch (Exception ex)
        {
            UnavailableReason = ex.Message;
        }
    }

    public MsrSample? Sample()
    {
        if (!Available) return null;

        var active = new double[_cores];
        var effective = new double[_cores];
        long now = Stopwatch.GetTimestamp();
        var thread = GetCurrentThread();
        var original = SetThreadAffinityMask(thread, new UIntPtr(1));
        if (original == UIntPtr.Zero) return null;

        try
        {
            for (int i = 0; i < _cores; i++)
            {
                SetThreadAffinityMask(thread, new UIntPtr(1UL << i));
                ulong a = ReadMsr(Aperf);
                ulong m = ReadMsr(Mperf);

                if (_hasPrev)
                {
                    ulong da = unchecked(a - _prevA[i]);
                    ulong dm = unchecked(m - _prevM[i]);
                    double elapsed = (now - _prevTs[i]) * _tsToSec;
                    active[i] = dm > 0 ? _baseGHz * da / (double)dm : 0;
                    effective[i] = elapsed > 0 ? da / elapsed / 1e9 : 0;
                }

                _prevA[i] = a;
                _prevM[i] = m;
                _prevTs[i] = now;
            }
            _hasPrev = true;
        }
        finally
        {
            SetThreadAffinityMask(thread, original);
        }

        return new MsrSample(active, effective);
    }

    private ulong ReadMsr(ulong msr)
    {
        var input = new[] { msr };
        var output = new ulong[1];
        int hr = _execute!(_handle, "ioctl_read_msr", input, 1, output, 1, out _);
        if (hr < 0) throw new InvalidOperationException($"MSR 0x{msr:X} falhou: 0x{hr:X8}");
        return output[0];
    }

    public void Dispose()
    {
        try { if (_handle != IntPtr.Zero && _close is not null) _close(_handle); } catch { }
        _handle = IntPtr.Zero;
        if (_library != IntPtr.Zero)
        {
            NativeLibrary.Free(_library);
            _library = IntPtr.Zero;
        }
    }

    [DllImport("kernel32.dll")]
    private static extern IntPtr GetCurrentThread();

    [DllImport("kernel32.dll")]
    private static extern UIntPtr SetThreadAffinityMask(IntPtr thread, UIntPtr mask);
}
