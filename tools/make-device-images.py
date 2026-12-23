# Gera as imagens dos componentes em src\Assets\Devices (fundo transparente).
# CPU: remove o fundo cinza do logo via flood-fill a partir das bordas.
# GPU: a imagem do CDN ja vem com transparencia; so recorta no conteudo.
# Uso: python tools\make-device-images.py
from io import BytesIO
from pathlib import Path
from urllib.request import urlopen, Request

from PIL import Image, ImageDraw

OUT = Path(__file__).resolve().parent.parent / "src" / "Assets" / "Devices"
OUT.mkdir(parents=True, exist_ok=True)

ITEMS = {
    "cpu-amd-ryzen-5-5500.png": "https://images.versus.io/objects/amd-ryzen-5-5500.front.master2x.1647858979875.webp",
    "cpu-amd-ryzen-5-5600.png": "https://images.versus.io/objects/amd-ryzen-5-5600.front.master2x.1647856110695.webp",
    "gpu-xfx-rx-7600.png": "https://images.versus.io/objects/xfx-speedster-qick-308-radeon-rx-7600-black-edition.front.master2x.1741097826718.webp",
    "gpu-amd-rx-580.png": "https://images.versus.io/objects/amd-radeon-rx-580.front.master2x.1741097826718.webp",
}

MAGIC = (255, 0, 255, 255)


def download(url: str) -> Image.Image:
    req = Request(url, headers={"User-Agent": "Mozilla/5.0"})
    with urlopen(req, timeout=30) as r:
        return Image.open(BytesIO(r.read())).convert("RGBA")


def remove_bg(im: Image.Image, thresh: int = 36) -> Image.Image:
    for seed in ((0, 0), (im.width - 1, 0), (0, im.height - 1), (im.width - 1, im.height - 1)):
        ImageDraw.floodfill(im, seed, MAGIC, thresh=thresh)
    out = Image.new("RGBA", im.size)
    out.putdata([(r, g, b, 0) if (r, g, b) == MAGIC[:3] else (r, g, b, a)
                 for r, g, b, a in im.getdata()])
    return out


def crop_content(im: Image.Image) -> Image.Image:
    bbox = im.getchannel("A").getbbox()
    return im.crop(bbox) if bbox else im


for name, url in ITEMS.items():
    im = download(url)
    if name.startswith("cpu"):
        im = remove_bg(im)
    im = crop_content(im)
    im.save(OUT / name, "PNG")
    print(f"{name}: {im.width}x{im.height}")
