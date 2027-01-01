"""CAP Source 1 assets -> s&box source assets (cap_sbox/Assets/{models,materials,sounds}).

  python tools/assets/convert.py models models/madman07/stargate/base.mdl ...   # or a folder, or --all
  python tools/assets/convert.py phys [models...]                               # closer collisions only
  python tools/assets/convert.py materials effects/shielda ...                  # materials no model carries
  python tools/assets/convert.py textures particle/smoke01_l ...                 # a .vtf alone, for sprites
  python tools/assets/convert.py sounds
  python tools/assets/convert.py docs                                           # rewrite docs/ASSETS.md

Models: mdl.py reads MDL/VVD/VTX, a background Blender (-b --factory-startup, never the user's session)
writes the FBX, this script writes the .vmdl next to it. Materials used by a model are converted with it
(VTF -> PNG through srctools, VMT -> .vmat). The editor compiles everything when it opens the project.
See tools/assets/README.md.
"""
import json
import math
import os
import shutil
import subprocess
import sys
import tempfile
import time

sys.path.insert(0, os.path.dirname(__file__))
import flipbook  # noqa: E402
import mdl  # noqa: E402
import pbr  # noqa: E402

REPO = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
CAP = os.environ.get("CAP_RESOURCES", os.path.join(REPO, "reference", "cap_resources"))
LUA = os.path.join(REPO, "reference", "cap_lua", "lua")
ASSETS = os.path.join(REPO, "cap_sbox", "Assets")
BLENDER = os.environ.get("BLENDER", r"G:\SteamLibrary\steamapps\common\Blender\blender.exe")
MANIFEST = os.path.join(os.path.dirname(__file__), "manifest.json")

IMPORT_SCALE = 1.0  # FBX is written in inches (see blender_fbx.py); 0.3937 if ModelDoc shows the gate 2.54x too big
IMPORT_ROTATION = [0.0, 0.0, 0.0]  # degrees; set if ModelDoc shows the models lying on their side
CACHE = os.path.join(os.path.dirname(__file__), ".cache")


# ---------------------------------------------------------------- small helpers

_index = None



# Stock Valve textures CAP's models use but don't ship, mapped to a CAP material that looks the part.
STOCK_STANDINS = {"v_hand_sheet": "materials/models/v_zat_tauri/hand.vmat",  # CS:S view-model hands
                  "mouth": "materials/tiny/prior_pm/head4.vmat",  # HL2 citizens' mouth, on the Prior
                  "body": "materials/iziraider/capbuild/hangar/building.vmat"}  # the hangar's walls, left out of CAP

def find_cap(rel):
    """Case-insensitive lookup of a path under cap_resources; returns the real path or None."""
    global _index
    if _index is None:
        _index = {}
        for root, _dirs, files in os.walk(CAP):
            for f in files:
                full = os.path.join(root, f)
                _index[os.path.relpath(full, CAP).replace("\\", "/").lower()] = full
    return _index.get(rel.replace("\\", "/").lower().lstrip("/"))


def out(rel):
    p = os.path.join(ASSETS, rel.lower())
    os.makedirs(os.path.dirname(p), exist_ok=True)
    return p


def kv3(v, ind=0):
    t = "\t" * ind
    if isinstance(v, dict):
        return "{\n" + "".join("%s\t%s = %s\n" % (t, k, kv3(x, ind + 1)) for k, x in v.items()) + t + "}"
    if isinstance(v, list):
        if not v:
            return "[ ]"
        return "[\n" + "".join("%s\t%s,\n" % (t, kv3(x, ind + 1)) for x in v) + t + "]"
    if isinstance(v, bool):
        return "true" if v else "false"
    if isinstance(v, float):
        return repr(round(v, 6))
    if isinstance(v, int):
        return str(v)
    return '"%s"' % v


KV3_HEADER = ("<!-- kv3 encoding:text:version{e21c7f3c-8a33-41c5-9977-a76d3a32aa0d} "
              "format:modeldoc29:version{3cec427c-1b0e-4d48-a90a-0436f33a6041} -->\n")


def load_manifest():
    return json.load(open(MANIFEST)) if os.path.exists(MANIFEST) else {"models": {}, "materials": {}}


def save_manifest(man):
    json.dump(man, open(MANIFEST, "w"), indent=1, sort_keys=True)


# ---------------------------------------------------------------- materials

def _tex_png(vtf_rel, suffix="", mode=None):
    """Converts materials/<vtf_rel>.vtf to a PNG under Assets/materials. Returns (asset path, notes)."""
    from srctools.vtf import VTF
    src = find_cap("materials/%s.vtf" % vtf_rel)
    if not src:
        return None, ["missing texture " + vtf_rel]
    rel = "materials/%s%s.png" % (vtf_rel.replace("\\", "/").lower(), suffix)
    notes = []
    dst = out(rel)
    if not os.path.exists(dst):
        with open(src, "rb") as f:
            vtf = VTF.read(f)
            if vtf.frame_count > 1:
                notes.append("animated VTF (%d frames): frame 0 only" % vtf.frame_count)
            img = vtf.get(frame=0).to_PIL()
        if mode == "normal":  # Source normal maps are DirectX style (Y-): flip green for s&box
            from PIL import ImageOps, Image
            r, g, b, _a = img.convert("RGBA").split()
            img = Image.merge("RGB", (r, ImageOps.invert(g), b))
        elif mode == "alpha":  # alpha channel as a grey mask (Source $selfillum)
            img = img.convert("RGBA").split()[3]
        img.save(dst, optimize=True)
    else:
        with open(src, "rb") as f:
            if VTF.read(f, header_only=True).frame_count > 1:
                notes.append("animated VTF: frame 0 only")
    return rel, notes


_img_cache = {}


def load_vtf(vtf_rel):
    """materials/<vtf_rel>.vtf -> PIL RGBA image (frame 0), or None."""
    k = vtf_rel.replace("\\", "/").lower()
    if k not in _img_cache:
        from srctools.vtf import VTF
        src = find_cap("materials/%s.vtf" % k)
        img = None
        if src:
            with open(src, "rb") as f:
                img = VTF.read(f).get(frame=0).to_PIL().convert("RGBA")
        if len(_img_cache) > 32:
            _img_cache.clear()
        _img_cache[k] = img
    return _img_cache[k]


HAND_WRITTEN = {"markjaw/lsd/screen"}  # screens a script draws on: shaders/cap_screen.shader
# CAP's inventory pictures of the weapons without a model, which gen_weapon_prefabs.py puts on a card: cut out, both sides.
CUT_OUT = {"vgui/weapons/atanik_inventory", "vgui/weapons/nox_hands", "vgui/weapons/wraith_hands"}


# Unlit in CAP, but the light on them makes a shield's bubble look like glass: kept
KEPT_LIT = {"effects/shielda", "effects/shieldb", "iziraider/supergate/electric"}


def convert_material(vmt_rel, man, force=False):
    """materials/<vmt_rel>.vmt -> Assets/materials/<vmt_rel>.vmat (+ PNGs). Returns the vmat path."""
    key = vmt_rel.replace("\\", "/").lower()
    vmat_rel = "materials/%s.vmat" % key
    if key in HAND_WRITTEN:
        return vmat_rel
    if not force and key in man["materials"] and os.path.exists(os.path.join(ASSETS, vmat_rel)):
        return vmat_rel
    from srctools.vmt import Material
    src = find_cap("materials/%s.vmt" % key)
    with open(src, encoding="utf-8", errors="replace") as f:
        mat = Material.parse(f, src)
    p = {k.lower(): v for k, v in mat.items()}
    notes = []
    shader = mat.shader.lower()
    lost = [px.name for px in mat.proxies if px.name.lower() != "texturescroll"]
    if lost:
        notes.append("proxies " + ",".join(lost) + ": not converted")
    if shader not in ("vertexlitgeneric", "unlitgeneric", "lightmappedgeneric"):
        notes.append("shader " + mat.shader + ": approximated")
    lines = ['\tshader "standard.vfx"', ""]
    flag = lambda k: p.get(k, "0").strip() not in ("0", "")  # noqa: E731
    unlit = shader in ("unlitgeneric", "sprite", "unlittwotexture")
    color = None
    if "$basetexture" in p:
        color, n = _tex_png(p["$basetexture"])
        notes += n
    lines.append('\tTextureColor "%s"' % (color or "materials/default/default_color.tga"))
    pbr_lines, images, summary = pbr.build(key, p, shader, load_vtf)
    for rel, img in images:
        img.save(out(rel), optimize=True)
    if "$bumpmap" in p and not unlit:
        bump = p["$bumpmap"]
        normal, n = _tex_png(bump, "" if bump.lower().endswith("normal") else "_normal", "normal")
        notes += n
        lines.append('\tTextureNormal "%s"' % (normal or "materials/default/default_normal.tga"))
    else:
        lines.append('\tTextureNormal "%s"' % summary.get("generated_normal", "materials/default/default_normal.tga"))
    lines += pbr_lines
    for px in mat.proxies:
        if px.name.lower() == "texturescroll":  # turns per second along an angle -> u and v speeds
            a = {c.name: float(c.value) for c in px if c.name in ("texturescrollrate", "texturescrollangle")}
            rate, angle = a.get("texturescrollrate", 0), math.radians(a.get("texturescrollangle", 0))
            lines.append('\tg_vTexCoordScrollSpeed "[%.4f %.4f]"' % (rate * math.cos(angle), rate * math.sin(angle)))
    if (flag("$translucent") or flag("$alphatest") or key in CUT_OUT) and color:
        # s&box ignores the alpha of TextureColor: opacity is an input of its own
        mask, n = _tex_png(p["$basetexture"], "_alpha", "alpha")
        notes += n
        lines.append('\tTextureTranslucency "%s"' % mask)
    if float(p.get("$alpha", "1")) < 1:
        lines.append('\tg_flOpacityScale "%.3f"' % float(p["$alpha"]))
    if key in CUT_OUT:
        lines.append('\tF_ALPHA_TEST 1\n\tg_flAlphaTestReference "0.400"')
        lines.append("\tF_RENDER_BACKFACES 1")
    elif flag("$translucent") or flag("$additive"):
        # additive alone draws with the opaque things: anything faded or behind it shows black
        lines.append("\tF_TRANSLUCENT 1")
        if flag("$additive"): lines.append("\tF_ADDITIVE_BLEND 1")
    if flag("$alphatest"):
        lines.append("\tF_ALPHA_TEST 1")
    if flag("$nocull"):
        lines.append("\tF_RENDER_BACKFACES 1")
    if unlit and flag("$additive") and key not in KEPT_LIT:
        # only its colours, added to what is behind: a lit one also mirrors the light over its whole black surface
        lines.append("\tF_UNLIT 1")
    elif (flag("$selfillum") or unlit) and color:
        # Source: $selfillum masks with the base alpha; unlit materials glow with their whole colour
        mask = color
        if flag("$selfillum") and not unlit:
            mask, n = _tex_png(p["$basetexture"], "_selfillum", "alpha")
            notes += n
        lines += ["\tF_SELF_ILLUM 1", '\tTextureSelfIllumMask "%s"' % mask, '\tg_flSelfIllumBrightness "0.000"',
                  '\tg_flSelfIllumScale "1.000"']
    surf = p.get("$surfaceprop")
    body = "// Converted from CAP materials/%s.vmt by tools/assets/convert.py\n\nLayer0\n{\n%s\n" % (key, "\n".join(lines))
    if surf:
        body += '\n\tSystemAttributes\n\t{\n\t\tPhysicsSurfaceProperties "%s"\n\t}\n' % surf.lower()
    with open(out(vmat_rel), "w", newline="\n") as f:
        f.write(body + "}\n")
    if key in flipbook.MATERIALS:
        flipbook.material(key)
        notes = [n for n in notes if "AnimatedTexture" not in n]
    man["materials"][key] = {"vmat": vmat_rel, "notes": notes, "pbr": summary,
                             "before": {"normal": "normal map CAP" if "$bumpmap" in p and not unlit else "aucune",
                                        "roughness": "défaut", "metalness": "0"}}
    return vmat_rel


def resolve_texture(tex, cdtextures):
    for d in cdtextures:
        rel = (d + tex).replace("\\", "/").strip("/")
        if find_cap("materials/%s.vmt" % rel):
            return rel
    return None


# ---------------------------------------------------------------- models

def _angles(m):
    """3x3 (rows of a 3x4) -> Source QAngle [pitch, yaw, roll] in degrees (mathlib MatrixAngles)."""
    f = [m[0][0], m[1][0], m[2][0]]
    xy = math.hypot(f[0], f[1])
    if xy > 0.001:
        yaw, roll = math.atan2(f[1], f[0]), math.atan2(m[2][1], m[2][2])
    else:
        yaw, roll = math.atan2(-m[0][1], m[1][1]), 0.0
    return [math.degrees(a) for a in (math.atan2(-f[2], xy), yaw, roll)]


# ---------------------------------------------------------------- collision

def _render_tris(m):
    return [t for bp in m["bodyparts"] for md in bp["models"][:1] for me in md["meshes"] for t in me["tris"]]


def _decompose(args):
    """Worker: coacd convex decomposition (seed 0: same input, same hulls)."""
    key, verts, tris, params = args
    import numpy as np
    import coacd
    coacd.set_log_level("error")
    try:
        parts = coacd.run_coacd(coacd.Mesh(np.array(verts, dtype=np.float64), np.array(tris, dtype=np.int32)),
                                seed=0, decimate=True, **params)
        return key, [{"v": v.tolist(), "f": f.tolist()} for v, f in parts], None
    except Exception as e:  # noqa: BLE001 - any failure falls back to the .phy
        return key, None, repr(e)


def _decompose_to(args, path):
    json.dump(_decompose(args), open(path + ".tmp", "w"))
    os.replace(path + ".tmp", path)


def _decompose_timed(todo, workers, seconds=60):
    """{key: hulls}. coacd can take minutes on a bad mesh: past `seconds` a model is retried with looser settings."""
    from multiprocessing import Process
    os.environ["OMP_NUM_THREADS"] = "4"
    ease = [{}, {"threshold": 0.05, "preprocess_resolution": 40, "mcts_iterations": 40, "mcts_nodes": 10, "max_convex_hull": 40},
            {"threshold": 0.08, "preprocess_resolution": 30, "mcts_iterations": 20, "mcts_nodes": 6, "max_convex_hull": 24}]
    done, tmp = {}, tempfile.mkdtemp()
    queue = [(sorted(todo, key=lambda t: len(t[2]))[i], 0) for i in range(len(todo))]
    running = []
    while queue or running:
        while queue and len(running) < workers:
            (key, v, t, c), level = queue.pop(0)
            path = os.path.join(tmp, "%s_%d.json" % (key.replace("/", "_"), level))
            pr = Process(target=_decompose_to, args=((key, v, t, {**c, **ease[level]}), path))
            pr.start()
            running.append((pr, time.time(), (key, v, t, c), level, path))
        time.sleep(0.2)
        for r in list(running):
            pr, since, task, level, path = r
            if pr.is_alive() and time.time() - since < seconds:
                continue
            running.remove(r)
            late = pr.is_alive()
            if late:
                pr.kill()
            hulls = None if late or not os.path.exists(path) else json.load(open(path))[1]
            print("%-50s level %d %4.0f s  %s" % (task[0], level, time.time() - since, "%d hulls" % len(hulls) if hulls else "too long" if late else "failed"), flush=True)
            if hulls:
                done[task[0]] = hulls
            elif level + 1 < len(ease):
                queue.append((task, level + 1))
    shutil.rmtree(tmp, ignore_errors=True)
    return done


def collisions(models, fine=False):
    """{key: (m, rel)} for models CAP made physical (.phy) -> {key: (hulls, source)}.
    hulls: [{"v": points, "f": faces or None}] in model space; f None = Blender builds the convex hull.
    fine: always decompose, with the closer settings of "collision_fine"."""
    import hashlib
    from concurrent.futures import ProcessPoolExecutor
    c = dict(pbr.cfg()["collision"])
    if fine:
        c.update({k: v for k, v in pbr.cfg()["collision_fine"].items() if k not in ("_doc", "models")})
    c.pop("_doc", None)
    limit, workers = c.pop("max_triangles"), c.pop("workers")
    skip, prefer_phy = c.pop("skip"), c.pop("prefer_phy_when_animated")
    models = {k: v for k, v in models.items() if not any(w in k for w in skip)}
    own_phy = {}
    for key in [k for k in models if k in pbr.cfg()["collision_phy"]["models"]]:
        phy = mdl.read_phy(find_cap(models.pop(key)[1][:-4] + ".phy"))
        own_phy[key] = ([{"v": h, "f": None} for _s, h in phy], "enveloppes du .phy CAP (%d)" % len(phy))
    tag = hashlib.sha1(json.dumps(c, sort_keys=True).encode()).hexdigest()[:8]
    os.makedirs(os.path.join(CACHE, "collision"), exist_ok=True)
    result, todo = {}, []
    for key, (m, rel) in models.items():
        if prefer_phy and len(m["bones"]) > 1:
            continue
        cache = os.path.join(CACHE, "collision", "%s_%s.json" % (key[:-4].replace("/", "__"), tag))
        if os.path.exists(cache):
            result[key] = tuple(json.load(open(cache)))
            continue
        tris = _render_tris(m)
        if len(tris) <= limit:
            todo.append((key, [v["bp"] for v in m["vertices"]], tris, c))
    if todo and fine:
        for key, hulls in _decompose_timed(todo, workers).items():
            src = "décomposition convexe (%d pièces)" % len(hulls)
            json.dump([hulls, src], open(os.path.join(CACHE, "collision", "%s_%s.json" % (key[:-4].replace("/", "__"), tag)), "w"))
            result[key] = (hulls, src)
    elif todo:
        print("convex decomposition of", len(todo), "models...")
        with ProcessPoolExecutor(max_workers=workers) as ex:
            for key, hulls, err in ex.map(_decompose, todo):
                if hulls:
                    src = "décomposition convexe (%d pièces)" % len(hulls)
                    json.dump([hulls, src], open(os.path.join(CACHE, "collision", "%s_%s.json" % (key[:-4].replace("/", "__"), tag)), "w"))
                    result[key] = (hulls, src)
    for key, (m, rel) in models.items():
        if key in result:
            continue
        # fallback 1: the CAP .phy pieces, if they sit where the render mesh is
        V = [m["vertices"][i]["bp"] for t in _render_tris(m) for i in t]
        lo = [min(v[k] for v in V) for k in range(3)]
        hi = [max(v[k] for v in V) for k in range(3)]
        pad = [(hi[k] - lo[k]) * 0.1 + 2 for k in range(3)]
        try:
            phy = mdl.read_phy(find_cap(rel[:-4] + ".phy"))
        except Exception:  # noqa: BLE001
            phy = []
        pts = [q for _s, h in phy for q in h]
        if pts and all(lo[k] - pad[k] <= min(q[k] for q in pts) and max(q[k] for q in pts) <= hi[k] + pad[k] for k in range(3)):
            why = "modèle animé" if prefer_phy and len(m["bones"]) > 1 else "repli"
            result[key] = ([{"v": h, "f": None} for _s, h in phy], "%s : enveloppes du .phy CAP (%d)" % (why, len(phy)))
        else:  # fallback 2: one hull of the whole render mesh
            result[key] = ([{"v": V, "f": None}], "repli : une enveloppe du mesh de rendu")
        if fine:  # too long to decompose: don't try again next time
            json.dump(result[key], open(os.path.join(CACHE, "collision", "%s_%s.json" % (key[:-4].replace("/", "__"), tag)), "w"))
    floors = pbr.cfg()["collision_floor"]
    result = {k: ([h for h in (cut_below(h, floors[k]) for h in hulls) if h], src) if k in floors else (hulls, src) for k, (hulls, src) in result.items()}
    return {**result, **own_phy}


def cut_below(hull, floor):
    """The part of a convex hull above a height, or None: its points up there, and where its edges cross the floor."""
    up, down = [p for p in hull["v"] if p[2] >= floor], [p for p in hull["v"] if p[2] < floor]
    if not down:
        return hull
    if not up or max(p[2] for p in up) - floor < 0.5:
        return None
    cross = []
    for a in up:
        for b in down:
            t = (a[2] - floor) / (a[2] - b[2])
            cross.append([a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t, floor])
    return {"v": up + cross, "f": None}


def refine_collisions(rels):
    """Rebuilds only the collision (<model>_phys.fbx and its shape in the .vmdl) of already converted models."""
    man = load_manifest()
    models = {}
    for rel in rels:
        if rel.lower() not in man["models"]:
            print("not converted, skipped:", rel)
            continue
        m = mdl.read_model(find_cap(rel))
        mdl.bake(m)
        models[rel.lower()] = (m, rel)
    cols = collisions(models, fine=True)
    tmp = tempfile.mkdtemp()
    jobs = []
    for key, (hulls, src) in cols.items():
        path = os.path.join(tmp, "%d.json" % len(jobs))
        json.dump({"only_collision": True, "fbx": key, "collision": {"fbx": out(key[:-4] + "_phys.fbx"), "hulls": hulls}}, open(path, "w"))
        jobs.append(path)
    jl = os.path.join(tmp, "jobs.json")
    json.dump(jobs, open(jl, "w"))
    r = subprocess.run([BLENDER, "-b", "--factory-startup", "--python", os.path.join(os.path.dirname(__file__), "blender_fbx.py"), "--", jl],
                       capture_output=True, text=True, errors="replace")
    print("\n".join(ln for ln in (r.stdout + r.stderr).splitlines() if ln.startswith("FBX")))
    for key, (hulls, src) in cols.items():
        man["models"][key]["collision"] = src
        vmdl = out(key[:-4] + ".vmdl")
        text = open(vmdl, encoding="utf-8").read()
        if "PhysicsShapeList" not in text:
            cut = text.index("\t\t]\n\t\tmodel_archetype")
            text = text[:cut] + "\t\t\t" + kv3(phys_shapes(key[:-4]), 3).strip() + ",\n" + text[cut:]
            open(vmdl, "w", encoding="utf-8", newline="\n").write(text)
    shutil.rmtree(tmp, ignore_errors=True)
    save_manifest(man)
    write_docs(man)


def dump_job(m, rel, tmp, mat_names, collision=None):
    """Writes the JSON blender_fbx.py reads. Returns (job path, vmdl info)."""
    base = rel[:-4].lower()  # models/xxx/yyy
    animated = len(m["bones"]) > 1 or any(s["numframes"] > 1 for s in m["sequences"])
    verts, tris, objects = [], [], []
    # one Blender object per bodygroup choice when the model has real bodygroups, else everything in one mesh
    split = any(len(bp["models"]) > 1 for bp in m["bodyparts"])
    jobs = []
    for bi, bp in enumerate(m["bodyparts"]):
        for ci, md in enumerate(bp["models"]):
            if not split and ci > 0:
                continue
            ts = [(t[0], t[2], t[1], me["material"]) for me in md["meshes"] for t in me["tris"]]  # CW -> CCW
            if ts:
                objects.append(("%s_%d" % (bp["name"] or "body", ci) if split else os.path.basename(base), bi, ci, ts))
    V = m["vertices"]
    used = sorted({i for o in objects for t in o[3] for i in t[:3]})
    remap = {old: new for new, old in enumerate(used)}
    for i in used:
        v = V[i]
        verts.append({"p": v["bp"], "n": v["bn"], "uv": v["uv"], "w": v["w"], "b": v["b"]})
    mats = sorted({t[3] for o in objects for t in o[3]})
    mremap = {old: new for new, old in enumerate(mats)}
    job_objects = [{"name": name, "tris": [[remap[t[0]], remap[t[1]], remap[t[2]], mremap[t[3]]] for t in ts]}
                   for name, _bi, _ci, ts in objects]
    fbx = out(base + ".fbx")
    anims = []
    if animated:
        for s in m["sequences"]:
            if s["frames"] and not s["delta"]:
                anims.append({"name": s["name"], "fps": s["fps"], "loop": s["loop"], "frames": s["frames"],
                              "fbx": out("%s_anims/%s.fbx" % (base, s["name"]))})
    job = {"name": os.path.basename(base), "fbx": fbx, "armature": animated, "verts": verts, "objects": job_objects,
           "materials": [mat_names[m["skins"][0][i]] if m["skins"] else "material%d" % i for i in mats],
           "bones": [{"name": b["name"], "parent": b["parent"], "world": m["ref_world"][i]} for i, b in enumerate(m["bones"])],
           "anims": anims}
    if collision:
        job["collision"] = {"fbx": out(base + "_phys.fbx"), "hulls": collision[0]}
    path = os.path.join(tmp, "%d.json" % len(os.listdir(tmp)))  # "a/b_c" and "a_b/c" must not collide
    json.dump(job, open(path, "w"))
    return path, {"split": split, "objects": [(o[0], o[1], o[2]) for o in objects], "animated": animated}


def phys_shapes(base):
    """Every connected piece of <model>_phys.fbx is one convex hull: hollow shapes (gate ring) stay hollow."""
    shape = {"_class": "PhysicsHullFile", "name": "collision", "parent_bone": "", "surface_prop": "default",
             "collision_tags": "solid", "recenter_on_parent_bone": False, "offset_origin": [0.0, 0.0, 0.0],
             "offset_angles": [0.0, 0.0, 0.0], "align_origin_x_type": "None", "align_origin_y_type": "None",
             "align_origin_z_type": "None", "filename": base + "_phys.fbx", "import_scale": IMPORT_SCALE,
             "faceMergeAngle": 10.0, "maxHullVertices": 64, "import_mode": "HullPerElement",
             "optimization_algorithm": "QEM"}
    return {"_class": "PhysicsShapeList", "children": [shape]}


def write_vmdl(m, rel, info, vmats, mat_names, collision=None):
    base = rel[:-4].lower()
    fbx_rel = base + ".fbx"
    children = []
    # materials: FBX material names -> vmat; extra skin families as material groups
    skins = m["skins"] or [list(range(len(m["textures"])))]
    used = sorted(set(skins[0]))
    remaps = [{"from": mat_names[i] + ".vmat", "to": vmats[i]} for i in used if vmats[i]]
    groups = [{"_class": "DefaultMaterialGroup", "remaps": remaps, "use_global_default": False,
               "global_default_material": "materials/default.vmat"}]
    for fi, fam in enumerate(skins[1:], 1):
        r = [{"from": vmats[skins[0][s]], "to": vmats[fam[s]]} for s in range(len(fam))
             if fam[s] != skins[0][s] and vmats[fam[s]] and vmats[skins[0][s]]]
        groups.append({"_class": "MaterialGroup", "name": "skin%d" % fi, "remaps": r})
    children.append({"_class": "MaterialGroupList", "children": groups})

    def mesh_node(name, only=None):
        n = {"_class": "RenderMeshFile", "name": name, "filename": fbx_rel,
             "import_translation": [0.0, 0.0, 0.0], "import_rotation": IMPORT_ROTATION, "import_scale": IMPORT_SCALE,
             "align_origin_x_type": "None", "align_origin_y_type": "None", "align_origin_z_type": "None",
             "parent_bone": ""}
        if only:
            n["import_filter"] = {"exclude_by_default": True, "exception_list": [only]}
        return n
    if info["split"]:
        children.append({"_class": "RenderMeshList", "children": [mesh_node(o[0], o[0]) for o in info["objects"]]})
        bgs = []
        for bi, bp in enumerate(m["bodyparts"]):
            choices = [{"_class": "BodyGroupChoice", "meshes": [o[0] for o in info["objects"] if o[1] == bi and o[2] == ci]}
                       for ci in range(len(bp["models"]))]
            bgs.append({"_class": "BodyGroup", "name": bp["name"] or "body%d" % bi, "children": choices})
        children.append({"_class": "BodyGroupList", "children": bgs})
    else:
        children.append({"_class": "RenderMeshList", "children": [mesh_node(os.path.basename(base).replace("-", "_"))]})  # ModelDoc refuses "-" in node names

    if m["attachments"]:
        atts = []
        for a in m["attachments"]:
            mat = a["matrix"]
            bone = m["bones"][a["bone"]]["name"]
            if not info["animated"]:  # no skeleton in the FBX: put the attachment in model space
                mat, bone = mdl.mat_mul(m["ref_world"][a["bone"]], mat), ""
            # s&box imports the FBX bones with "_" for anything else ("LeftEngine1.Bone"): match it, or the attachment is lost
            bone = "".join(ch if ch.isalnum() else "_" for ch in bone)
            atts.append({"_class": "Attachment", "name": a["name"], "parent_bone": bone,
                         "relative_origin": [mat[0][3], mat[1][3], mat[2][3]], "relative_angles": _angles(mat),
                         "weight": 1.0, "ignore_rotation": False})
        children.append({"_class": "AttachmentList", "children": atts})

    if info["animated"]:
        anims = [{"_class": "AnimFile", "name": s["name"], "activity_name": "", "activity_weight": 1,
                  "weight_list_name": "", "fade_in_time": 0.2, "fade_out_time": 0.2, "looping": s["loop"],
                  "delta": False, "worldSpace": False, "hidden": False, "anim_markup_ordered": False,
                  "disable_compression": False, "disable_interpolation": False, "enable_scale": False,
                  "source_filename": "%s_anims/%s.fbx" % (base, s["name"].lower()), "start_frame": -1,
                  "end_frame": -1, "framerate": -1.0, "take": 0, "reverse": False}
                 for s in m["sequences"] if s["frames"] and not s["delta"]]
        children.append({"_class": "AnimationList", "children": anims})

    if collision:
        children.append(phys_shapes(base))

    if base in pbr.cfg()["mirrored"]["models"]:
        children.append({"_class": "ModelModifierList", "children": [
            {"_class": "ModelModifier_ScaleAndMirror", "scale": 1.0, "mirror_x": True, "mirror_y": False, "mirror_z": False,
             "flip_bone_forward": False, "swap_left_and_right_bones": False}]})

    root = {"rootNode": {"_class": "RootNode", "children": children, "model_archetype": "",
                         "primary_associated_entity": "", "anim_graph_name": "", "base_model_name": ""}}
    with open(out(base + ".vmdl"), "w", newline="\n") as f:
        f.write(KV3_HEADER + kv3(root) + "\n")


def lengthen_arms(m, rel):
    """CAP's view models end their arms short, in the open: the sleeve goes on, along the forearm, off the screen
    ("arms" in pbr_config.json). Only where an arm ends, not where a glove opens around it."""
    import numpy as np
    rules = pbr.cfg()["arms"]
    if rel[:-4].lower() not in rules["models"]:
        return
    V, weld, edges = m["vertices"], {}, {}
    same = [weld.setdefault(tuple(round(c, 2) for c in v["p"]), i) for i, v in enumerate(V)]
    arm = {i for i, t in enumerate(m["textures"]) if os.path.basename(t.replace("\\", "/")).lower() in rules["materials"]}
    meshes = [me for bp in m["bodyparts"] for md in bp["models"][:1] for me in md["meshes"] if me["material"] in arm]
    for me in meshes:
        for t in me["tris"]:
            for a, b in ((t[0], t[1]), (t[1], t[2]), (t[2], t[0])):
                edges.setdefault(tuple(sorted((same[a], same[b]))), []).append((a, b, me))
    links = {}
    for (a, b), e in edges.items():
        if len(e) == 1:
            links.setdefault(a, set()).add(b)
            links.setdefault(b, set()).add(a)
    limb = sorted({same[i] for me in meshes for t in me["tris"] for i in t})
    owner = {i: max(zip(V[i]["w"], V[i]["b"]))[1] for i in limb}
    at = np.array([V[i]["p"] for i in limb])
    own = np.array([owner[i] for i in limb])
    joints = [np.linalg.inv(np.array([*b["pose_to_bone"], [0, 0, 0, 1]]))[:3, 3] for b in m["bones"]]
    done, longer = set(), {}
    for start in links:
        loop, stack = [], [start]
        while stack:
            i = stack.pop()
            if i not in done:
                done.add(i)
                loop.append(i)
                stack += links[i]
        pts = np.array([V[i]["p"] for i in loop])
        if len(loop) < 5 or np.ptp(pts, axis=0).max() < 1.5:
            continue
        owners = [owner[i] for i in loop]
        bone = max(set(owners), key=owners.count)
        if "hand" in m["bones"][bone]["name"].lower() and m["bones"][bone]["parent"] in own:
            continue  # a glove around the forearm
        end = pts.mean(0)
        hand = [i for i, b in enumerate(m["bones"]) if b["parent"] == bone and "hand" in b["name"].lower()]
        # HL2's arms are half shells, open all along: the bones say which way they go
        way = joints[bone] - joints[hand[0]] if hand else end - at[(own == bone) & (np.linalg.norm(at - end, axis=1) < 12)].mean(0)
        way /= np.linalg.norm(way)
        ahead = (at - end) @ way
        aside = np.linalg.norm(at - end - np.outer(ahead, way), axis=1)
        if ((ahead > ((pts - end) @ way).max() + 2) & (aside < 9)).any():
            continue
        print("  ", os.path.basename(rel), "arm of", m["bones"][bone]["name"], "goes on from", end.round(1))
        for i in loop:
            longer[i] = (way * rules["length"], bone)
    new = {}

    def far(i):
        if i not in new:
            way, bone = longer[same[i]]
            new[i] = len(V)
            V.append(dict(V[i], p=[float(c) for c in np.array(V[i]["p"]) + way], w=[1.0], b=[bone]))
        return new[i]
    for (a, b), e in edges.items():
        if len(e) == 1 and a in longer and b in longer:
            i, j, me = e[0]
            me["tris"] += [[j, i, far(i)], [j, far(i), far(j)]]
    mdl.bake(m)


def convert_models(rels, force=False, fit=None):
    """Skips models whose .vmdl already exists unless force (re-exported FBX differ byte-wise: no git churn).
    fit changes each model once read (bodies.py); it then has no collision."""
    man = load_manifest()
    tmp = tempfile.mkdtemp(prefix="cap_fbx_")
    jobs, pending = [], []
    for rel in rels:
        rel = rel.replace("\\", "/")
        key = rel.lower()
        if not force and os.path.exists(os.path.join(ASSETS, key[:-4] + ".vmdl")):
            continue
        try:
            m = mdl.read_model(find_cap(rel))
            notes = []
            try:
                mdl.check(m)
            except AssertionError as e:
                notes.append("bounds differ from the MDL hull (check in ModelDoc)")
            if not mdl.winding_is_clockwise(m):
                notes.append("normals disagree with winding (check faces in ModelDoc)")
            if any(s["frames"] is None for s in m["sequences"]):
                notes.append("some sequences live in an external .ani or an $includemodel: skipped")
            if any(s["delta"] for s in m["sequences"]):
                notes.append("delta (additive) sequences skipped: " + ", ".join(s["name"] for s in m["sequences"] if s["delta"]))
            vmats, mat_names = [], []
            for t in m["textures"]:
                vmt = resolve_texture(t, m["cdtextures"])
                vmats.append(convert_material(vmt, man, force) if vmt else STOCK_STANDINS.get(os.path.basename(t.replace("\\", "/")).lower()))
                mat_names.append(os.path.basename(t.replace("\\", "/")).lower())
                if not vmt:
                    notes.append("missing material " + t)
            if fit:
                fit(m)
            else:
                lengthen_arms(m, key)
            pending.append([key, m, rel, None, vmats, mat_names, notes])
        except Exception as e:
            man["models"][key] = {"vmdl": None, "notes": ["read failed: %r" % e]}
            print("READ FAIL", rel, repr(e))
    cols = {} if fit else collisions({e[0]: (e[1], e[2]) for e in pending if find_cap(e[2][:-4] + ".phy")})
    for e in pending:
        job, e[3] = dump_job(e[1], e[2], tmp, e[5], cols.get(e[0]))
        jobs.append(job)
    if jobs:
        started = time.time() - 1
        jl = os.path.join(tmp, "jobs.json")
        json.dump(jobs, open(jl, "w"))
        r = subprocess.run([BLENDER, "-b", "--factory-startup", "--python",
                            os.path.join(os.path.dirname(__file__), "blender_fbx.py"), "--", jl],
                           capture_output=True, text=True, errors="replace")
        log = r.stdout + r.stderr
        ok = False
        for key, m, rel, info, vmats, mat_names, notes in pending:
            fbx = out(rel[:-4].lower() + ".fbx").lower()
            if not os.path.exists(fbx) or os.path.getmtime(fbx) < started:
                fail = [ln for ln in log.splitlines() if ln.startswith("FBX FAIL") and fbx in ln.lower()]
                man["models"][key] = {"vmdl": None, "notes": ["fbx export failed " + (fail[0] if fail else "")]}
                print("FBX FAIL", rel)
                continue
            write_vmdl(m, rel, info, vmats, mat_names, cols.get(key))
            man["models"][key] = {
                "collision": cols[key][1] if key in cols else None,
                "materials": sorted({v[len("materials/"):-5] for v in vmats if v}),
                "vmdl": rel[:-4].lower() + ".vmdl", "notes": notes,
                "bones": len(m["bones"]), "sequences": [s["name"] for s in m["sequences"] if s["frames"]] if info["animated"] else [],
                "attachments": [a["name"] for a in m["attachments"]], "skins": len(m["skins"]),
                "bodygroups": [bp["name"] for bp in m["bodyparts"] if len(bp["models"]) > 1],
                "size": [round(m["hull"][1][c] - m["hull"][0][c], 1) for c in range(3)],
            }
            print("OK", rel)
            ok = True
        if not ok:
            print(log[-3000:])
    shutil.rmtree(tmp, ignore_errors=True)
    save_manifest(man)
    write_docs(man)


# ---------------------------------------------------------------- sounds

SOUND_DIRS = ("entities/stargate_", "entities/dhd_", "entities/event_horizon", "entities/stargate_iris")


def convert_sounds():
    """Copies every wav/mp3, then writes a .sound event next to each sound the gate/DHD/iris Lua plays."""
    import re
    n = 0
    for root, _d, files in os.walk(os.path.join(CAP, "sound")):
        for f in files:
            if f.lower().endswith((".wav", ".mp3")):
                src = os.path.join(root, f)
                # a.wav and a.mp3 would both compile to a.vsnd_c: CAP's Lua plays the .wav
                if f.lower().endswith(".mp3") and f[:-4].lower() + ".wav" in {x.lower() for x in files}:
                    continue
                dst = out("sounds/" + os.path.relpath(src, os.path.join(CAP, "sound")).replace("\\", "/"))
                if not os.path.exists(dst):
                    shutil.copyfile(src, dst)
                    n += 1
    names = set()
    for root, _d, files in os.walk(os.path.join(LUA, "entities")):
        rel = os.path.relpath(root, LUA).replace("\\", "/") + "/"
        for f in files:
            if f.endswith(".lua") and any((rel + f).startswith(d) for d in SOUND_DIRS):
                txt = open(os.path.join(root, f), encoding="utf-8", errors="replace").read()
                names.update(s.replace("\\", "/").lower() for s in re.findall(r'"([^"]+\.(?:wav|mp3))"', txt))
    events = []
    for s in sorted(names):
        if not os.path.exists(os.path.join(ASSETS, "sounds", s)):
            continue  # a stock HL2/GMod sound, not shipped by CAP
        ev = {"UI": False, "Volume": "1", "Pitch": "1", "Decibels": 90, "SelectionMode": "Random",
              "Sounds": ["sounds/%s.vsnd" % s.rsplit(".", 1)[0]], "Occlusion": True, "AirAbsorption": True,
              "Transmission": True, "OcclusionRadius": 64, "DistanceAttenuation": True, "Distance": 15000,
              "__references": [], "__version": 1}
        p = out("sounds/%s.sound" % s.rsplit(".", 1)[0])
        json.dump(ev, open(p, "w", newline="\n"), indent=2)
        events.append(s)
    print("copied", n, "sound files;", len(events), ".sound events")
    return events


# ---------------------------------------------------------------- docs

def write_docs(man):
    rows = []
    for key, v in sorted(man["models"].items()):
        extra = []
        if v.get("sequences"):
            extra.append("anims: " + ", ".join(v["sequences"]))
        if v.get("attachments"):
            extra.append("attachments: " + ", ".join(v["attachments"]))
        if v.get("skins", 0) > 1:
            extra.append("%d skins (groupes skin1..skin%d)" % (v["skins"], v["skins"] - 1))
        if v.get("bodygroups"):
            extra.append("bodygroups: " + ", ".join(v["bodygroups"]))
        if v.get("collision"):
            extra.append("collision : " + v["collision"])
        if v.get("size"):
            extra.append("taille %s" % "×".join(str(s) for s in v["size"]))
        extra += v.get("notes", [])
        rows.append("| `%s` | %s | %s |" % (key, "`%s`" % v["vmdl"] if v["vmdl"] else "**échec**", "; ".join(extra)))
    mats = ["| `materials/%s.vmt` | `%s` | %s |" % (k, v["vmat"], "; ".join(v["notes"]))
            for k, v in sorted(man["materials"].items()) if v["notes"]]
    doc = open(os.path.join(os.path.dirname(__file__), "ASSETS_header.md"), encoding="utf-8").read()
    doc += "\n## Modèles (%d)\n\n| CAP | s&box | Notes |\n|---|---|---|\n%s\n" % (len(rows), "\n".join(rows))
    showcase = [k for k in ("models/madman07/stargate/base.mdl", "models/madman07/stargate/ring_sg1.mdl",
                            "models/madman07/stargate/chevron.mdl", "models/zup/stargate/iris.mdl",
                            "models/markjaw/dhd_new/dhd_base.mdl", "models/markjaw/dhd_new/buttons/b1.mdl",
                            "models/markjaw/dhd_new/buttons/dialorb.mdl") if k in man["models"]]
    rows = []
    for mk in showcase:
        for k in man["models"][mk].get("materials", []):
            v = man["materials"].get(k, {})
            if not v.get("pbr"):
                continue
            b, a = v["before"], v["pbr"]
            rows.append("| `%s` | %s | rugosité %s ; métal %s ; normale %s | rugosité %s ; métal %s ; normale %s ; AO %s |" % (
                k, os.path.basename(mk)[:-4], b["roughness"], b["metalness"], b["normal"],
                a["roughness"], a["metalness"], a["normal"], a["ao"]))
    seen, uniq = set(), []
    for r in rows:
        if r.split("|")[1] not in seen:
            seen.add(r.split("|")[1])
            uniq.append(r)
    colls = ["| `%s` | %s |" % (mk, man["models"][mk].get("collision") or "aucune (pas de .phy dans CAP, ou exclu)")
             for mk in showcase + ["models/zup/stargate/stargate_horizon.mdl"] if mk in man["models"]]
    doc += ("\n## Avant / après : porte SG-1, DHD, iris\n\nRègles : `tools/assets/pbr_config.json`. "
            "« Avant » = la première conversion (copie Source 1 : rugosité par défaut, métal 0, enveloppe unique).\n\n"
            "| Modèle | Collision après |\n|---|---|\n%s\n\n| Matériau | Modèle | Avant | Après |\n|---|---|---|---|\n%s\n"
            % ("\n".join(colls), "\n".join(uniq)))
    doc += ("\n## Matériaux à reprendre à la main (%d sur %d convertis)\n\n| CAP | s&box | Pourquoi |\n|---|---|---|\n%s\n"
            % (len(mats), len(man["materials"]), "\n".join(mats)))
    with open(os.path.join(REPO, "docs", "ASSETS.md"), "w", encoding="utf-8", newline="\n") as f:
        f.write(doc)


# ---------------------------------------------------------------- cli

def model_list(args):
    if args == ["--all"]:
        args = ["models"]
    rels = []
    for a in args:
        a = a.replace("\\", "/").strip("/")
        full = find_cap(a)
        if full:
            rels.append(a)
            continue
        d = os.path.join(CAP, a)
        for root, _dirs, files in os.walk(d):
            rels += [os.path.relpath(os.path.join(root, f), CAP).replace("\\", "/") for f in files if f.endswith(".mdl")]
    return sorted(rels)


if __name__ == "__main__":
    cmd, args = sys.argv[1], sys.argv[2:]
    if cmd == "models":
        force = "--force" in args
        convert_models(model_list([a for a in args if a != "--force"]), force)
    elif cmd == "materials":  # materials effects/shielda ...: .vmt without a model, for the effects
        man = load_manifest()
        for a in args:
            print(convert_material(a, man, True))
        save_manifest(man)
        write_docs(man)
    elif cmd == "textures":  # textures particle/smoke01_l ...: a .vtf alone to PNG, for sprites
        for a in args:
            print(_tex_png(a))
    elif cmd == "phys":  # phys [models...]: closer collisions, the list of pbr_config.json by default
        refine_collisions(model_list(args or pbr.cfg()["collision_fine"]["models"]))
    elif cmd == "sounds":
        convert_sounds()
    elif cmd == "docs":
        write_docs(load_manifest())
