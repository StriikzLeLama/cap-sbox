"""CAP's animated textures as sheets: the event horizons for shaders/cap_horizon.shader (materials/cap/horizon/), and the
lights of a few models for shaders/cap_flipbook.shader (beside their .vmat, which this writes over convert.py's).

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

# material: (columns, rows, pixels a frame, frames a second, file kind)
MATERIALS = {
    "markjaw/2010/stairs_in": (4, 3, (512, 512), 6, "jpg"),
    "markjaw/2010/stairs_out": (4, 3, (512, 512), 6, "jpg"),
    "micropro/zpmslot/zpm_slot_buttons": (2, 5, (512, 64), 8, "png"),
    "madman07/anti_priest/light_on": (6, 4, (256, 256), 32, "png"),
}


def frames(rel):
    with open(os.path.join(CAP, "materials", rel + ".vtf"), "rb") as f:
        vtf = VTF.read(f)
        vtf.load()
    return [vtf.get(frame=i).to_PIL() for i in range(vtf.frame_count)]


def sheet(images, columns, rows, size, mode):
    assert len(images) <= columns * rows
    w, h = size if isinstance(size, tuple) else (size, size)
    out = Image.new(mode, (columns * w, rows * h))
    for i, im in enumerate(images):
        cell = im.convert(mode) if im.size == (w, h) else im.convert(mode).resize((w, h), Image.LANCZOS)
        out.paste(cell, (i % columns * w, i // columns * h))
    return out


def material(key):
    """Writes the sheet of one of MATERIALS and its .vmat. convert.py calls it for them once it has made the mask."""
    columns, rows, size, rate, kind = MATERIALS[key]
    images = frames(key)
    base = os.path.join(ROOT, "cap_sbox", "Assets", "materials", key)
    sheet(images, columns, rows, size, "RGB").save(base + "_sheet." + kind, **({"quality": 88, "subsampling": 0} if kind == "jpg" else {}), optimize=True)
    with open(base + ".vmat", "w", newline="\n") as f:
        f.write("""// CAP's materials/%s.vmt, whose picture moves: sheet by tools/assets/flipbook.py

Layer0
{
	shader "shaders/cap_flipbook.shader"

	TextureSheet "materials/%s_sheet.%s"
	TextureLight "materials/%s_selfillum.png"
	g_vCells "[%d.000 %d.000]"
	g_flFrames "%d.000"
	g_flRate "%d.000"
	g_flRough "0.600"

	SystemAttributes
	{
		PhysicsSurfaceProperties "metal"
	}
}
""" % (key, key, kind, key, columns, rows, len(images), rate))
    for left in ("", "_rough", "_metal"):  # what convert.py made for its own .vmat
        for end in (".png", ".png.meta"):
            if os.path.exists(base + left + end):
                os.remove(base + left + end)
    print(key, len(images), "frames", os.path.getsize(base + "_sheet." + kind) // 1024, "K")


if __name__ == "__main__":
    for key in MATERIALS:
        material(key)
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
