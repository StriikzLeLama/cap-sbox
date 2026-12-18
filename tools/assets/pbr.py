"""Deterministic PBR inputs from a Source 1 VMT (rules in pbr_config.json). No AI, native resolution.

build(key, params, load) -> (vmat_lines, images, summary)
  key     material path without .vmt, lower case (e.g. "madman07/stargate/side_sg1")
  params  VMT keys lower-cased -> values
  load    function(vtf_rel) -> PIL image (RGBA) or None
images is a list of (asset_rel_path, PIL image) for the caller to save.

Self-check: python tools/assets/pbr.py
"""
import json
import math
import os

import numpy as np
from PIL import Image

CONFIG = os.path.join(os.path.dirname(__file__), "pbr_config.json")
_cfg = None


def cfg():
    global _cfg
    if _cfg is None:
        _cfg = json.load(open(CONFIG, encoding="utf-8"))
    return _cfg


def phong_roughness(n):
    """Blinn-Phong exponent -> perceptual GGX roughness (alpha = sqrt(2/(n+2)), roughness = sqrt(alpha))."""
    return math.sqrt(math.sqrt(2.0 / (max(n, 0.0) + 2.0)))


def _flag(p, k):
    return p.get(k, "0").strip() not in ("0", "")


def _num(p, k, d):
    try:
        return float(str(p.get(k, d)).strip().strip('"[]{}').split()[0])
    except (ValueError, IndexError):
        return d


def _vec_lum(p, k, d):
    v = str(p.get(k, "")).strip().strip("[]{}").split()
    try:
        r, g, b = (float(x) for x in v[:3])
        if "{" in str(p.get(k)):
            r, g, b = r / 255, g / 255, b / 255
        return 0.2126 * r + 0.7152 * g + 0.0722 * b
    except ValueError:
        return d


def material_type(key):
    for t in cfg()["material_types"]:
        if any(m in key for m in t["match"]):
            return t
    return None


def height_normal(img, strength, blur):
    """Sobel on luminance -> OpenGL-style (Y+) tangent-space normal, RGB uint8. Edges wrap (tiling textures)."""
    a = np.asarray(img.convert("RGB"), dtype=np.float32) / 255.0
    h = a @ np.array([0.2126, 0.7152, 0.0722], dtype=np.float32)
    for _ in range(blur):
        h = sum(np.roll(np.roll(h, dy, 0), dx, 1) for dy in (-1, 0, 1) for dx in (-1, 0, 1)) / 9.0
    r = lambda dy, dx: np.roll(np.roll(h, dy, 0), dx, 1)  # noqa: E731  value at (row-dy, col-dx)
    gx = (r(1, -1) + 2 * r(0, -1) + r(-1, -1)) - (r(1, 1) + 2 * r(0, 1) + r(-1, 1))   # d/dcol
    gy = (r(-1, 1) + 2 * r(-1, 0) + r(-1, -1)) - (r(1, 1) + 2 * r(1, 0) + r(1, -1))   # d/drow
    n = np.stack([-gx * strength, gy * strength, np.ones_like(h)], -1)
    n /= np.linalg.norm(n, axis=-1, keepdims=True)
    return Image.fromarray(((n * 0.5 + 0.5) * 255 + 0.5).astype(np.uint8), "RGB")


def build(key, p, shader, load):
    c = cfg()
    ov = c["overrides"].get(key, {})
    mtype = material_type(key)
    unlit = shader in ("unlitgeneric", "sprite", "unlittwotexture")
    lines, images, summary = [], [], {"type": mtype["name"] if mtype else None}
    if unlit:  # glows, no lighting model to feed
        summary.update(roughness="défaut (unlit)", metalness="0 (unlit)", normal="aucune (unlit)")
        return ['\tTextureRoughness "materials/default/default_rough.tga"', '\tg_flMetalness "0.000"'], images, summary

    base = load(p["$basetexture"]) if "$basetexture" in p else None
    bump = load(p["$bumpmap"]) if "$bumpmap" in p else None

    def alpha(img):
        return np.asarray(img.convert("RGBA"), dtype=np.float32)[..., 3] / 255.0 if img is not None else None

    # ---- roughness
    rc = c["roughness"]
    phong = _flag(p, "$phong")
    if phong:
        target = phong_roughness(_num(p, "$phongexponent", rc["default_phong_exponent"]))
        if _flag(p, "$basemapalphaphongmask"):
            mask, src = alpha(base), "alpha de la base"
        else:  # Source default: the phong mask is the normal map alpha
            mask, src = alpha(bump), "alpha de la normal map"
        how = "phong exp %g → %.2f" % (_num(p, "$phongexponent", rc["default_phong_exponent"]), target)
    elif "$envmap" in p:
        target, mask, src, how = rc["envmap_only"], None, None, "envmap sans phong"
    else:
        target, mask, src, how = rc["no_phong"], None, None, "ni phong ni envmap"
    scale = mtype.get("roughness_scale", 1.0) if mtype else 1.0
    fixed = ov.get("roughness", mtype.get("roughness") if mtype else None)
    if fixed is not None:
        lines.append('\tTextureRoughness "[%.3f %.3f %.3f 0.000]"' % ((fixed,) * 3))
        summary["roughness"] = "%.2f (type « %s »)" % (fixed, mtype["name"]) if "roughness" not in ov else "%.2f (override)" % fixed
    elif mask is not None and float(mask.min()) < 0.99 and np.ptp(
            rough := np.clip((rc["unmasked"] + (target - rc["unmasked"]) * mask) * scale, rc["min"], rc["max"])) >= 0.03:
        rel = "materials/%s_rough.png" % key
        images.append((rel, Image.fromarray((rough * 255 + 0.5).astype(np.uint8), "L")))
        lines.append('\tTextureRoughness "%s"' % rel)
        summary["roughness"] = "carte : %s, masque = %s" % (how, src)
    else:
        if mask is not None:  # a mask that is (nearly) uniform: use its mean, no image
            target = rc["unmasked"] + (target - rc["unmasked"]) * float(mask.mean())
            how += ", masque uniforme (%s)" % src
        v = min(max(target * scale, rc["min"]), rc["max"])
        lines.append('\tTextureRoughness "[%.3f %.3f %.3f 0.000]"' % ((v,) * 3))
        summary["roughness"] = "%.2f (%s)" % (v, how)

    # ---- metalness
    envmask, esrc = None, None
    if "$envmap" in p:
        if _flag(p, "$basealphaenvmapmask"):
            envmask, esrc = alpha(base), "alpha de la base"
        elif _flag(p, "$normalmapalphaenvmapmask"):
            envmask, esrc = alpha(bump), "alpha de la normal map"
        elif "$envmapmask" in p and load(p["$envmapmask"]) is not None:
            envmask = np.asarray(load(p["$envmapmask"]).convert("L"), dtype=np.float32) / 255.0
            esrc = "$envmapmask"
    if "metalness" in ov:
        metal, msrc = ov["metalness"], "override"
    elif mtype and "metalness" in mtype:
        metal, msrc = mtype["metalness"], "type « %s »" % mtype["name"]
    elif "$envmap" in p:
        mc = c["metalness"]
        metal = min(mc["max_from_envmap"], _vec_lum(p, "$envmaptint", 1.0) * mc["envmap_tint_scale"])
        msrc = "teinte de l'envmap"
    else:
        metal, msrc = 0.0, "ni envmap ni type"
    typed = "metalness" in ov or (mtype and "metalness" in mtype)  # a known material type is uniform metal/non-metal
    if metal > 0 and not typed and envmask is not None and float(envmask.min()) < 0.99:
        rel = "materials/%s_metal.png" % key
        images.append((rel, Image.fromarray((np.clip(envmask * metal, 0, 1) * 255 + 0.5).astype(np.uint8), "L")))
        lines += ["\tF_METALNESS_TEXTURE 1", '\tTextureMetalness "%s"' % rel]
        summary["metalness"] = "carte : %.2f × masque envmap (%s), %s" % (metal, esrc, msrc)
    else:
        lines.append('\tg_flMetalness "%.3f"' % metal)
        summary["metalness"] = "%.2f (%s)" % (metal, msrc)

    # ---- normal from height when the VMT has none
    nc = c["normal_from_height"]
    summary["normal"] = "normal map CAP" if bump is not None else "aucune"
    if bump is None and base is not None and nc["enabled"] and ov.get("normal_from_height", True):
        skip = [w for w in nc["skip_match"] if w in key or w in p.get("$basetexture", "").lower()]
        if skip:
            summary["normal"] = "aucune (texte/glyphes/décor : « %s »)" % skip[0]
        elif nc["skip_unlit"] and _flag(p, "$selfillum"):
            summary["normal"] = "aucune (self-illum)"
        elif nc["skip_translucent"] and (_flag(p, "$translucent") or _flag(p, "$additive") or _flag(p, "$alphatest")):
            summary["normal"] = "aucune (transparent)"
        else:
            rel = "materials/%s_gennormal.png" % key
            images.append((rel, height_normal(base, nc["strength"], nc["blur"])))
            summary["normal"] = "générée (Sobel, force %g)" % nc["strength"]
            summary["generated_normal"] = rel
    summary["albedo"] = "texture de base CAP telle quelle"
    summary["ao"] = "aucune (pas de masque AO dans CAP)"
    return lines, images, summary


if __name__ == "__main__":
    assert abs(phong_roughness(0) - 1.0) < 1e-9 and phong_roughness(22) < phong_roughness(5) < 1
    flat = height_normal(Image.new("RGB", (8, 8), (128, 128, 128)), 2.0, 1)
    assert np.all(np.asarray(flat)[..., 2] == 255) and np.all(np.abs(np.asarray(flat)[..., :2].astype(int) - 128) <= 1)
    # brightness rising to the right (+u) -> normal leans to -X (red < 128)
    ramp = Image.fromarray(np.tile(np.linspace(0, 255, 16, dtype=np.uint8), (16, 1)), "L")
    assert np.asarray(height_normal(ramp, 2.0, 0))[8, 8, 0] < 128
    # brightness rising downward (rows) = falling toward +V -> normal leans to +Y (green > 128)
    assert np.asarray(height_normal(ramp.transpose(Image.TRANSPOSE), 2.0, 0))[8, 8, 1] > 128
    print("pbr self-check ok")
