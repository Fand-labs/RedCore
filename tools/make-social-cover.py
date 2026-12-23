# Gera docs/assets/social-preview.png (1280x640) a partir do icone do RedCore.
# Uso: python tools\make-social-cover.py
from pathlib import Path

from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = Path(__file__).resolve().parent.parent
ICO = ROOT / "src" / "Assets" / "redcore.ico"
OUT = ROOT / "docs" / "assets" / "social-preview.png"
OUT.parent.mkdir(parents=True, exist_ok=True)

W, H = 1280, 640
TOP = (38, 38, 42)
BOT = (16, 16, 18)


def vgradient(size, top, bottom):
    img = Image.new("RGB", size)
    px = img.load()
    for y in range(size[1]):
        t = y / max(1, size[1] - 1)
        c = tuple(int(top[i] + (bottom[i] - top[i]) * t) for i in range(3))
        for x in range(size[0]):
            px[x, y] = c
    return img


def hgradient_bar(width, height):
    img = Image.new("RGB", (width, height))
    px = img.load()
    stops = [(229, 72, 77), (255, 138, 92), (255, 194, 77)]
    for x in range(width):
        t = x / max(1, width - 1)
        if t < 0.5:
            a, b, u = stops[0], stops[1], t / 0.5
        else:
            a, b, u = stops[1], stops[2], (t - 0.5) / 0.5
        c = tuple(int(a[i] + (b[i] - a[i]) * u) for i in range(3))
        for y in range(height):
            px[x, y] = c
    return img


def font(name, size):
    for p in [rf"C:\Windows\Fonts\{name}", rf"C:\Windows\Fonts\segoeuib.ttf",
              rf"C:\Windows\Fonts\seguisb.ttf", r"C:\Windows\Fonts\arial.ttf"]:
        try:
            return ImageFont.truetype(p, size)
        except Exception:
            continue
    return ImageFont.load_default()


img = vgradient((W, H), TOP, BOT).convert("RGBA")

# brilho vermelho suave no canto superior direito
glow = Image.new("RGBA", (W, H), (0, 0, 0, 0))
gd = ImageDraw.Draw(glow)
for i in range(60, 0, -2):
    a = int(2.2 * i * 0.55)
    gd.ellipse((W - i * 7, -i * 4, W + i * 3, H + i * 4), fill=(229, 72, 77, min(a, 60)))
img = Image.alpha_composite(img, glow.filter(ImageFilter.GaussianBlur(24)))

d = ImageDraw.Draw(img)

# icone (maior frame do .ico: 256)
icon = Image.open(ICO).convert("RGBA")
icon = icon.resize((200, 200), Image.LANCZOS)
img.alpha_composite(icon, (96, 72))
d = ImageDraw.Draw(img)

f_title = font("seguib.ttf", 80)
f_sub = font("segoeui.ttf", 30)
f_meta = font("segoeuib.ttf", 22)

red = (229, 72, 77, 255)
white = (242, 242, 240, 255)
gray = (154, 154, 156, 255)
orange = (255, 138, 92, 255)

d.text((88, 320), "RED", font=f_title, fill=red)
w_red = d.textlength("RED", font=f_title)
d.text((88 + w_red, 320), "CORE", font=f_title, fill=white)
d.text((92, 452), "Monitor de hardware AMD para Windows", font=f_sub, fill=gray)
d.text((92, 512), "Ryzen + Radeon · frequências reais · ventoinhas animadas", font=f_meta, fill=orange)

img.alpha_composite(hgradient_bar(W, 6).convert("RGBA"), (0, H - 6))
img.convert("RGB").save(OUT, "PNG")
print("gerado:", OUT)
