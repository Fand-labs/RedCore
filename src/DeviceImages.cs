using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using SkiaSharp;

namespace RedCore;

/// <summary>
/// Imagens dos componentes no estilo CPU-Z (sem fundo, com transparencia).
/// Prioridade: arquivo manual em %LOCALAPPDATA%\RedCore\images\&lt;slug&gt;.png
///   > download do CDN convertido (cache \&lt;slug&gt;.dl.png)
///   > imagem transparente embutida no exe (offline).
/// A tabela pode ser estendida sem recompilar em %LOCALAPPDATA%\RedCore\devices.json.
/// </summary>
internal static class DeviceImages
{
    private sealed record Entry(string Kind, string[] Tokens, string Url, string Resource);

    private sealed class ExternalEntry
    {
        public string Kind { get; set; } = "cpu";
        public string[] Tokens { get; set; } = Array.Empty<string>();
        public string Url { get; set; } = "";
    }

    private static readonly Entry[] BuiltIn =
    {
        new("cpu", new[] { "5500" }, "https://images.versus.io/objects/amd-ryzen-5-5500.front.master2x.1647858979875.webp", "cpu-amd-ryzen-5-5500.png"),
        new("cpu", new[] { "5600" }, "https://images.versus.io/objects/amd-ryzen-5-5600.front.master2x.1647856110695.webp", "cpu-amd-ryzen-5-5600.png"),
        new("gpu", new[] { "7600" }, "https://images.versus.io/objects/xfx-speedster-qick-308-radeon-rx-7600-black-edition.front.master2x.1741097826718.webp", "gpu-xfx-rx-7600.png"),
        new("gpu", new[] { "580" }, "https://images.versus.io/objects/amd-radeon-rx-580.front.master2x.1741097826718.webp", "gpu-amd-rx-580.png"),
    };

    private static readonly Dictionary<string, ImageSource?> Cache = new(StringComparer.OrdinalIgnoreCase);
    private static readonly object Sync = new();
    private static int _downloadStarted;

    public static string AppDataDir => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RedCore");

    public static string ImagesDir => Path.Combine(AppDataDir, "images");

    public static ImageSource? ForCpu(string name) => For("cpu", name);
    public static ImageSource? ForGpu(string name) => For("gpu", name);

    private static ImageSource? For(string kind, string name)
    {
        var slug = Slug(name);
        var key = kind + "/" + slug;
        lock (Sync)
        {
            var local = FindLocal(slug);
            if (local is not null)
            {
                var stamp = key + "|" + File.GetLastWriteTimeUtc(local).Ticks;
                if (Cache.TryGetValue(stamp, out var cached)) return cached;
                var img = LoadFile(local);
                Cache[stamp] = img;
                return img;
            }
            if (Cache.TryGetValue(key, out var fallback)) return fallback;
            var embedded = LoadEmbedded(Entries().FirstOrDefault(e =>
                e.Kind == kind && e.Resource.Length > 0 && Matches(e, slug))?.Resource);
            Cache[key] = embedded;
            return embedded;
        }
    }

    /// <summary>Baixa (uma vez por execução, em background) as imagens do CDN para o cache local.</summary>
    public static void EnsureDownloaded(string cpuName, string gpuName)
    {
        if (Interlocked.Exchange(ref _downloadStarted, 1) == 1) return;
        Task.Run(() =>
        {
            foreach (var (kind, name) in new[] { ("cpu", cpuName), ("gpu", gpuName) })
            {
                try
                {
                    var slug = Slug(name);
                    var downloaded = DownloadedPath(slug);
                    if (File.Exists(downloaded) || FindManual(slug) is not null) continue;
                    var entry = BestEntry(kind, slug);
                    if (entry is null || entry.Url.Length == 0) continue;
                    Directory.CreateDirectory(ImagesDir);
                    var webp = Path.Combine(ImagesDir, slug + ".webp");
                    using (var http = new HttpClient { Timeout = TimeSpan.FromSeconds(30) })
                        File.WriteAllBytes(webp, http.GetByteArrayAsync(entry.Url).GetAwaiter().GetResult());
                    ConvertToTransparent(webp, downloaded);
                    try { File.Delete(webp); } catch { }
                }
                catch
                {
                    // sem internet ou CDN fora: segue com o banner embutido
                }
            }
        });
    }

    /// <summary>Converte o webp do CDN em PNG transparente, recortado no conteudo visivel.</summary>
    private static void ConvertToTransparent(string webpPath, string pngPath)
    {
        using var src = SKBitmap.Decode(webpPath);
        if (src is null) return;

        int minX = src.Width, minY = src.Height, maxX = -1, maxY = -1;
        for (int y = 0; y < src.Height; y++)
        for (int x = 0; x < src.Width; x++)
        {
            if (src.GetPixel(x, y).Alpha == 0) continue;
            if (x < minX) minX = x;
            if (y < minY) minY = y;
            if (x > maxX) maxX = x;
            if (y > maxY) maxY = y;
        }
        if (maxX < 0)
        {
            minX = 0; minY = 0; maxX = src.Width - 1; maxY = src.Height - 1;
        }

        int w = maxX - minX + 1, h = maxY - minY + 1;
        using var surface = SKSurface.Create(new SKImageInfo(w, h, SKColorType.Bgra8888, SKAlphaType.Premul));
        var canvas = surface.Canvas;
        canvas.Clear(new SKColor(0, 0, 0, 0));
        using (var paint = new SKPaint { IsAntialias = true })
            canvas.DrawBitmap(src, new SKRect(-minX, -minY, src.Width - minX, src.Height - minY),
                new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear), paint);

        using var snapshot = surface.Snapshot();
        using var png = snapshot.Encode(SKEncodedImageFormat.Png, 100);
        using var fs = File.Create(pngPath);
        png.SaveTo(fs);
    }

    private static string DownloadedPath(string slug) => Path.Combine(ImagesDir, slug + ".dl.png");

    private static readonly Dictionary<string, (long Ticks, bool Legacy)> LegacyCache = new(StringComparer.OrdinalIgnoreCase);

    private static bool IsLegacyBanner(string path)
    {
        long ticks;
        try { ticks = File.GetLastWriteTimeUtc(path).Ticks; }
        catch { return false; }

        lock (Sync)
        {
            if (LegacyCache.TryGetValue(path, out var c) && c.Ticks == ticks) return c.Legacy;
        }

        bool legacy = false;
        try
        {
            using var bmp = SKBitmap.Decode(path);
            legacy = bmp is not null && bmp.Width == 640 && bmp.Height == 160;
        }
        catch { }

        lock (Sync) { LegacyCache[path] = (ticks, legacy); }
        return legacy;
    }

    private static Entry[]? _entries;

    private static Entry[] Entries()
    {
        if (_entries is not null) return _entries;
        var list = BuiltIn.ToList();
        try
        {
            var path = Path.Combine(AppDataDir, "devices.json");
            if (File.Exists(path))
                foreach (var x in JsonSerializer.Deserialize<ExternalEntry[]>(File.ReadAllText(path)) ?? Array.Empty<ExternalEntry>())
                    if (!string.IsNullOrWhiteSpace(x.Url) && x.Tokens.Length > 0)
                        list.Add(new Entry(x.Kind, x.Tokens, x.Url, ""));
        }
        catch { }
        return _entries = list.ToArray();
    }

    private static Entry? BestEntry(string kind, string slug)
    {
        var tokens = slug.Split('-', StringSplitOptions.RemoveEmptyEntries);
        return Entries()
            .Where(e => e.Kind == kind && e.Tokens.Length > 0 && e.Tokens.All(tk => tokens.Contains(tk, StringComparer.OrdinalIgnoreCase)))
            .OrderByDescending(e => e.Tokens.Length)
            .FirstOrDefault();
    }

    private static bool Matches(Entry e, string slug)
    {
        var tokens = slug.Split('-', StringSplitOptions.RemoveEmptyEntries);
        return e.Tokens.All(tk => tokens.Contains(tk, StringComparer.OrdinalIgnoreCase));
    }

    private static string? FindManual(string slug)
    {
        foreach (var ext in new[] { ".png", ".jpg", ".jpeg" })
        {
            var p = Path.Combine(ImagesDir, slug + ext);
            if (File.Exists(p) && !IsLegacyBanner(p)) return p;
        }
        return null;
    }

    private static string? FindLocal(string slug)
    {
        var manual = FindManual(slug);
        if (manual is not null) return manual;
        var downloaded = DownloadedPath(slug);
        return File.Exists(downloaded) ? downloaded : null;
    }

    private static string Slug(string name)
    {
        var sb = new StringBuilder();
        foreach (var ch in name.ToLowerInvariant())
        {
            if (char.IsLetterOrDigit(ch)) sb.Append(ch);
            else if (sb.Length > 0 && sb[^1] != '-') sb.Append('-');
        }
        return sb.ToString().Trim('-');
    }

    private static ImageSource? LoadFile(string path)
    {
        try
        {
            using var fs = File.OpenRead(path);
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.StreamSource = fs;
            bmp.EndInit();
            bmp.Freeze();
            return bmp;
        }
        catch { return null; }
    }

    private static ImageSource? LoadEmbedded(string? resource)
    {
        if (resource is null) return null;
        try
        {
            var bmp = new BitmapImage(new Uri("pack://application:,,,/Assets/Devices/" + resource, UriKind.Absolute));
            bmp.Freeze();
            return bmp;
        }
        catch { return null; }
    }
}
