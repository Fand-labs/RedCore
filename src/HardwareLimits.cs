using System.Text.RegularExpressions;

namespace RedCore;

/// <summary>
/// Limites térmicos de referência, específicos por hardware quando reconhecível.
///
/// Fontes dos valores:
///  - CPU AMD Ryzen (desktop): Tjmax = 95 °C (especificação da AMD para Ryzen 5000/7000).
///  - GPU Radeon RDNA2/RDNA3: junction (hotspot) ~110 °C; temperatura "edge" ~100 °C;
///    VRAM GDDR6: ~105 °C de junction. São referências de projeto - o driver pode
///    limitar antes disso (via ADLX, num próximo passo).
///
/// Qualquer valor pode ser sobrescrito em %APPDATA%\RedCore\settings.json.
/// </summary>
internal sealed record HardwareLimits(double CpuTjMax, double GpuEdgeMax, double GpuHotspotMax, double GpuMemMax)
{
    public static HardwareLimits Detect(string cpuName, string gpuName, AppSettings s)
    {
        double cpu = s.CpuTjMax > 0 ? s.CpuTjMax
            : cpuName.Contains("Ryzen", StringComparison.OrdinalIgnoreCase) ? 95
            : cpuName.Contains("Intel", StringComparison.OrdinalIgnoreCase) ? 100
            : 95;

        bool amdGpu = gpuName.Contains("Radeon", StringComparison.OrdinalIgnoreCase) ||
                      gpuName.Contains("AMD", StringComparison.OrdinalIgnoreCase);
        bool rdna3 = amdGpu && Regex.IsMatch(gpuName, @"RX\s*7\d{3}");
        bool rdna2 = amdGpu && Regex.IsMatch(gpuName, @"RX\s*6\d{3}");

        double edge = s.GpuEdgeMax > 0 ? s.GpuEdgeMax : rdna3 || rdna2 ? 100 : 95;
        double hotspot = s.GpuHotspotMax > 0 ? s.GpuHotspotMax : 110;
        double memory = s.GpuMemMax > 0 ? s.GpuMemMax : 105;

        return new HardwareLimits(cpu, edge, hotspot, memory);
    }

    public string Describe() =>
        $"Limites de referência: CPU {CpuTjMax:0} °C · GPU edge {GpuEdgeMax:0} °C · hotspot {GpuHotspotMax:0} °C · VRAM {GpuMemMax:0} °C";

    public string DescribeGpu() =>
        $"Limites GPU: edge {GpuEdgeMax:0} °C · hotspot {GpuHotspotMax:0} °C · VRAM {GpuMemMax:0} °C";
}
