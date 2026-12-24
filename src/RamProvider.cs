using System.Management;
using System.Runtime.InteropServices;

namespace RedCore;

public sealed record RamDimm(string Slot, string Bank, string Manufacturer, long CapacityBytes, int SpeedMhz, string Type)
{
    public int Index { get; init; }
    public string Identity => Index > 0 ? $"Pente {Index}" : "Pente";
    public string SlotDisplay => Slot.Length > 0 ? Slot : "indisponível";
    public string BankDisplay => Bank.Length > 0 ? Bank : "indisponível";
    public string ManufacturerDisplay => Manufacturer.Length > 0 ? Manufacturer : "indisponível";
    public string TypeDisplay => Type.Length > 0 ? Type : "indisponível";
    public string SpeedDisplay => SpeedMhz > 0 ? $"{SpeedMhz} MHz" : "indisponível";
}

public sealed record RamUsage(long TotalBytes, long AvailableBytes)
{
    public long UsedBytes => Math.Max(0, TotalBytes - AvailableBytes);
    public double UsedPercent => TotalBytes > 0 ? UsedBytes * 100.0 / TotalBytes : 0;
    // Memória virtual no sentido do Gerenciador de Tarefas: limite de commit
    // (RAM + arquivo de paginação) e commit disponível (GlobalMemoryStatusEx).
    public long VirtualTotalBytes { get; init; }
    public long VirtualAvailableBytes { get; init; }
    public long VirtualUsedBytes => Math.Max(0, VirtualTotalBytes - VirtualAvailableBytes);
    public bool HasVirtual => VirtualTotalBytes > 0;
    public double VirtualUsedPercent => VirtualTotalBytes > 0
        ? Math.Clamp(VirtualUsedBytes * 100.0 / VirtualTotalBytes, 0, 100)
        : 0;
}

/// <summary>
/// Memoria RAM: uso total via GlobalMemoryStatusEx e pentes (slot/banco/capacidade/frequencia/
/// fabricante/tipo) via WMI Win32_PhysicalMemory — nenhum sensor inventado quando o WMI nao responde.
/// </summary>
internal static class RamProvider
{
    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatusEx
    {
        public uint Length;
        public uint MemoryLoad;
        public ulong TotalPhys;
        public ulong AvailPhys;
        public ulong TotalPageFile;
        public ulong AvailPageFile;
        public ulong TotalVirtual;
        public ulong AvailVirtual;
        public ulong AvailExtendedVirtual;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatusEx lpBuffer);

    public static RamUsage SampleUsage()
    {
        try
        {
            var status = new MemoryStatusEx { Length = (uint)Marshal.SizeOf<MemoryStatusEx>() };
            if (GlobalMemoryStatusEx(ref status))
                return new RamUsage((long)status.TotalPhys, (long)status.AvailPhys)
                {
                    // TotalPageFile/AvailPageFile = limite e disponibilidade de commit
                    // (o que o Windows chama de "memoria virtual" no Gerenciador de Tarefas).
                    VirtualTotalBytes = (long)status.TotalPageFile,
                    VirtualAvailableBytes = (long)status.AvailPageFile,
                };
        }
        catch { }
        return new RamUsage(0, 0);
    }

    public static List<RamDimm> GetDimms()
    {
        var raw = new List<RamDimm>();
        try
        {
            using var searcher = new ManagementObjectSearcher(
                "SELECT Capacity, Speed, ConfiguredClockSpeed, DeviceLocator, BankLabel, Manufacturer, " +
                "MemoryType, SMBIOSMemoryType FROM Win32_PhysicalMemory");
            foreach (var obj in searcher.Get())
            {
                using (obj)
                {
                    long capacity = ReadLong(obj, "Capacity");
                    if (capacity <= 0) continue;

                    int speed = ReadInt(obj, "ConfiguredClockSpeed");
                    if (speed <= 0) speed = ReadInt(obj, "Speed");

                    var slot = ReadString(obj, "DeviceLocator").Replace('_', ' ');
                    var bank = ReadString(obj, "BankLabel").Replace('_', ' ');
                    var maker = ReadString(obj, "Manufacturer");
                    int smbiosType = ReadInt(obj, "SMBIOSMemoryType");
                    int memType = ReadInt(obj, "MemoryType");
                    var type = FormatMemoryType(smbiosType, memType);

                    raw.Add(new RamDimm(slot, bank, maker, capacity, speed, type));
                }
            }
        }
        catch { }

        // Ordena por slot/banco e atribui um numero individual (Pente 1, 2, ...),
        // garantindo identidade unica mesmo quando o firmware repete o nome do slot.
        var ordered = raw
            .OrderBy(d => d.Slot, StringComparer.OrdinalIgnoreCase)
            .ThenBy(d => d.Bank, StringComparer.OrdinalIgnoreCase)
            .ThenBy(d => d.CapacityBytes)
            .ToList();
        for (int i = 0; i < ordered.Count; i++)
            ordered[i] = ordered[i] with { Index = i + 1 };
        return ordered;
    }

    // SMBIOSMemoryType e mais confiavel que MemoryType: em muitos firmwares
    // MemoryType=0 e o tipo real so aparece em SMBIOSMemoryType (ex.: 26 = DDR4).
    private static string FormatMemoryType(int smbiosType, int memoryType)
    {
        int code = smbiosType > 0 ? smbiosType : memoryType;
        return code switch
        {
            20 => "DDR",
            21 => "DDR2",
            22 => "DDR2 FB-DIMM",
            24 => "DDR3",
            26 => "DDR4",
            27 => "LPDDR",
            28 => "LPDDR2",
            29 => "LPDDR3",
            30 => "LPDDR4",
            34 => "DDR5",
            35 => "LPDDR5",
            36 => "LPDDR5X",
            > 0 => $"tipo SMBIOS {code}",
            _ => string.Empty,
        };
    }

    private static object? Raw(ManagementBaseObject obj, string name)
    {
        try { return obj[name]; } catch { return null; }
    }

    private static string ReadString(ManagementBaseObject obj, string name)
    {
        var value = Raw(obj, name);
        return value?.ToString()?.Trim() ?? string.Empty;
    }

    private static long ReadLong(ManagementBaseObject obj, string name)
    {
        var value = Raw(obj, name);
        if (value is null) return 0;
        try { return Convert.ToInt64(value); } catch { return 0; }
    }

    private static int ReadInt(ManagementBaseObject obj, string name)
    {
        var value = Raw(obj, name);
        if (value is null) return 0;
        try { return Convert.ToInt32(value); } catch { return 0; }
    }
}
