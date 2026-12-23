using System.Management;
using System.Runtime.InteropServices;

namespace RedCore;

public sealed record RamDimm(string Slot, string Manufacturer, long CapacityBytes, int SpeedMhz);

public sealed record RamUsage(long TotalBytes, long AvailableBytes)
{
    public long UsedBytes => Math.Max(0, TotalBytes - AvailableBytes);
    public double UsedPercent => TotalBytes > 0 ? UsedBytes * 100.0 / TotalBytes : 0;
}

/// <summary>
/// Memoria RAM: uso total via GlobalMemoryStatusEx e pentes (slots/capacidade/frequencia)
/// via WMI Win32_PhysicalMemory — nenhum sensor inventado quando o WMI nao responde.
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
                return new RamUsage((long)status.TotalPhys, (long)status.AvailPhys);
        }
        catch { }
        return new RamUsage(0, 0);
    }

    public static List<RamDimm> GetDimms()
    {
        var list = new List<RamDimm>();
        try
        {
            using var searcher = new ManagementObjectSearcher(
                "SELECT Capacity, Speed, ConfiguredClockSpeed, DeviceLocator, Manufacturer FROM Win32_PhysicalMemory");
            foreach (var obj in searcher.Get())
            {
                using (obj)
                {
                    long capacity = Convert.ToInt64(obj["Capacity"] ?? 0);
                    int speed = 0;
                    var configured = obj["ConfiguredClockSpeed"];
                    if (configured is not null) speed = Convert.ToInt32(configured);
                    if (speed <= 0 && obj["Speed"] is not null) speed = Convert.ToInt32(obj["Speed"]);
                    var slot = (obj["DeviceLocator"] as string) ?? string.Empty;
                    var maker = (obj["Manufacturer"] as string) ?? string.Empty;
                    if (capacity > 0)
                        list.Add(new RamDimm(slot.Replace('_', ' '), maker.Trim(), capacity, speed));
                }
            }
        }
        catch { }
        return list.OrderBy(d => d.Slot, StringComparer.OrdinalIgnoreCase).ToList();
    }
}
