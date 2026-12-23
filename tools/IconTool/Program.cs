using SkiaSharp;
using Svg.Skia;

// Converte o SVG canonico do icone (src/Assets/redcore.svg) para .ico multi-tamanho.
// Uso: dotnet run --project tools/IconTool -- <svg> <ico> [preview.png]
if (args.Length < 2)
{
    Console.Error.WriteLine("uso: IconTool <svg> <ico> [preview.png]");
    return 2;
}

var svg = new SKSvg();
var picture = svg.Load(args[0]);
if (picture is null)
{
    Console.Error.WriteLine("falha ao carregar o SVG");
    return 1;
}

var cull = picture.CullRect;
int[] sizes = { 16, 24, 32, 48, 64, 128, 256 };
var pngs = new List<(int Size, byte[] Data)>();

foreach (int size in sizes)
{
    using var surface = SKSurface.Create(new SKImageInfo(size, size, SKColorType.Bgra8888, SKAlphaType.Premul));
    var canvas = surface.Canvas;
    canvas.Clear(new SKColor(0, 0, 0, 0));
    float scale = size / cull.Width;
    canvas.Scale(scale);
    canvas.Translate(-cull.Left * 1f, -cull.Top * 1f);
    canvas.DrawPicture(picture);
    using var image = surface.Snapshot();
    using var png = image.Encode(SKEncodedImageFormat.Png, 100);
    using var ms = new MemoryStream();
    png.SaveTo(ms);
    pngs.Add((size, ms.ToArray()));
}

if (args.Length > 2)
    File.WriteAllBytes(args[2], pngs[^1].Data);

using (var fs = File.Create(args[1]))
using (var bw = new BinaryWriter(fs))
{
    bw.Write((ushort)0);
    bw.Write((ushort)1);
    bw.Write((ushort)pngs.Count);
    int offset = 6 + 16 * pngs.Count;
    foreach (var (size, data) in pngs)
    {
        bw.Write((byte)(size >= 256 ? 0 : size));
        bw.Write((byte)(size >= 256 ? 0 : size));
        bw.Write((byte)0);
        bw.Write((byte)0);
        bw.Write((ushort)1);
        bw.Write((ushort)32);
        bw.Write((uint)data.Length);
        bw.Write((uint)offset);
        offset += data.Length;
    }
    foreach (var (_, data) in pngs)
        bw.Write(data);
}

Console.WriteLine($"ico gerado: {args[1]}");
return 0;
