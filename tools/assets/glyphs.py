"""Draws the Milky Way ring's symbols as pictures: python tools/assets/glyphs.py

CAP writes them with a font that has no licence. The ring of its own Stargate model has them in relief, so they are
taken from there: every raised piece of models/madman07/stargate/ring_sg1.mdl, seen from the front, turned so that it
stands at the top, in white on transparent. One picture holds the 40 of them, 8 a row, in the ring's order
(GateRing.MilkyWay: a symbol every 9 degrees).
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(__file__))
import mdl  # noqa: E402
from convert import find_cap, out  # noqa: E402

CELL, ROW, FINE = 128, 8, 4  # pixels of a symbol, symbols in a row, supersampling
SHOWN = 15.0  # units of the ring that fill a cell


def pieces(m):
    """The mesh's triangles grouped by the points they share."""
    verts, tris = m["vertices"], m["bodyparts"][0]["models"][0]["meshes"][0]["tris"]
    point = [tuple(round(c, 2) for c in v["p"]) for v in verts]
    group = {}

    def find(p):
        while group.setdefault(p, p) != p:
            group[p] = group[group[p]]
            p = group[p]
        return p
    for t in tris:
        a = find(point[t[0]])
        for i in t[1:]:
            group[find(point[i])] = a
    found = {}
    for t in tris:
        found.setdefault(find(point[t[0]]), []).append([verts[i]["p"] for i in t])
    return list(found.values())


def main():
    from PIL import Image, ImageDraw
    m = mdl.read_model(find_cap("models/madman07/stargate/ring_sg1.mdl"))
    size = CELL * FINE
    cells = [Image.new("L", (size, size)) for _ in range(40)]
    for tris in pieces(m):
        points = [p for t in tris for p in t]
        x, z = sum(p[0] for p in points) / len(points), sum(p[2] for p in points) / len(points)
        if math.hypot(x, z) < 60:
            continue  # the ring itself
        turn = math.degrees(math.atan2(x, z)) % 360
        slot = round(turn / 9)
        if abs(turn - slot * 9) > 3.2:
            continue  # a divider between two symbols
        a = math.radians(slot * 9)
        draw = ImageDraw.Draw(cells[slot % 40])
        for t in tris:
            flat = []
            for p in t:
                u, v = p[0] * math.cos(a) - p[2] * math.sin(a), p[0] * math.sin(a) + p[2] * math.cos(a)
                flat.append((size * (0.5 + u / SHOWN), size * (0.5 - (v - 117.0) / SHOWN)))
            draw.polygon(flat, fill=255)
    sheet = Image.new("RGBA", (CELL * ROW, CELL * 5), (255, 255, 255, 0))
    for i, c in enumerate(cells):
        a = c.resize((CELL, CELL), Image.LANCZOS)
        g = Image.new("RGBA", (CELL, CELL), (255, 255, 255, 255))
        g.putalpha(a)
        sheet.paste(g, (i % ROW * CELL, i // ROW * CELL))
    dst = out("materials/cap/glyphs_sg1.png")
    sheet.save(dst, optimize=True)
    print(dst, os.path.getsize(dst))


if __name__ == "__main__":
    main()
