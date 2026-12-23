using System.IO;
using System.Text.Json;

namespace RedCore;

internal sealed class AppSettings
{
    /// <summary>Limite de potência da GPU em watts (0 = desativado).</summary>
    public double GpuPowerLimitW { get; set; }

    /// <summary>Limites térmicos (0 = automático, detectado pelo hardware).</summary>
    public double CpuTjMax { get; set; }
    public double GpuEdgeMax { get; set; }
    public double GpuHotspotMax { get; set; }
    public double GpuMemMax { get; set; }

    public static string Dir => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "RedCore");

    private static string FilePath => Path.Combine(Dir, "settings.json");

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath)) ?? new();
            var s = new AppSettings();
            Directory.CreateDirectory(Dir);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(s, new JsonSerializerOptions { WriteIndented = true }));
            return s;
        }
        catch
        {
            return new AppSettings();
        }
    }
}
