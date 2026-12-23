"""The animated textures of the event horizon, as sheets for shaders/cap_horizon.shader (materials/cap/horizon/).

Source flips through a .vtf's frames ("AnimatedTexture" proxy); s&box has no such texture, so the frames go side by side on
one image, left to right and top to bottom. `python tools/assets/flipbook.py`
"""
import os

from PIL import Image
from srctools.vtf import VTF

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
CAP = os.environ.get("CAP_RESOURCES", os.path.join(ROOT, "reference", "cap_resources"))
OUT = os.path.join(ROOT, "cap_sbox", "Assets", "materials", "cap", "horizon")

# name: (vtf, columns, rows, pixels a frame)
SHEETS = {
    "sg1": ("sgorlin/horizon_new", 7, 7, 576),
    "universe": ("sgu/horizon_new", 10, 10, 400),
    "infinity": ("cos/stargate/horizon_new", 6, 5, 256),
    "supergate": ("sgs/supergate", 6, 5, 512),
}


def frames(rel):
    with open(os.path.join(CAP, "materials", rel + ".vtf"), "rb") as f:
        vtf = VTF.read(f)
        vtf.load()
    return [vtf.get(frame=i).to_PIL() for i in range(vtf.frame_count)]


def sheet(images, columns, rows, size, mode):
    assert len(images) <= columns * rows
    out = Image.new(mode, (columns * size, rows * size))
    for i, im in enumerate(images):
        cell = im.convert(mode) if im.size == (size, size) else im.convert(mode).resize((size, size), Image.LANCZOS)
        out.paste(cell, (i % columns * size, i // columns * size))
    return out


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    for name, (rel, columns, rows, size) in SHEETS.items():
        images = frames(rel)
        path = os.path.join(OUT, name + ".jpg")
        sheet(images, columns, rows, size, "RGB").save(path, quality=88, subsampling=0, optimize=True)
        print(name, len(images), "frames", os.path.getsize(path) // 1024, "K")
    # The burst that forms and swallows it: only its shape, which is in the alpha channel
    shape = [im.convert("RGBA").getchannel("A") for im in frames("zup/stargate/eh_closing")]
    path = os.path.join(OUT, "closing.png")
    sheet(shape, 5, 4, 256, "L").save(path, optimize=True)
    print("closing", len(shape), "frames", os.path.getsize(path) // 1024, "K")
    glow = frames("zup/stargate/eventhorizon_establish")[0].convert("RGB")
    glow.save(os.path.join(OUT, "glow.png"), optimize=True)
    print("glow", glow.size)
