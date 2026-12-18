"""CAP Source 1 assets -> s&box source assets (cap_sbox/Assets/{models,materials,sounds}).

  python tools/assets/convert.py models models/madman07/stargate/base.mdl ...   # or a folder, or --all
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
import mdl  # noqa: E402

REPO = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
CAP = os.environ.get("CAP_RESOURCES", r"S:\Logiciel\CodingProject\AllCodingProject\CAP_S&BOX\reference\cap_resources")
LUA = os.path.join(REPO, "reference", "cap_lua", "lua")
ASSETS = os.path.join(REPO, "cap_sbox", "Assets")
BLENDER = os.environ.get("BLENDER", r"G:\SteamLibrary\steamapps\common\Blender\blender.exe")
MANIFEST = os.path.join(os.path.dirname(__file__), "manifest.json")

IMPORT_SCALE = 1.0  # FBX is written in inches (see blender_fbx.py); 0.3937 if ModelDoc shows the gate 2.54x too big
IMPORT_ROTATION = [0.0, 0.0, 0.0]  # degrees; set if ModelDoc shows the models lying on their side
# Concave collision (walk-through gates). Everything else with a .phy gets one convex hull from the render mesh.
MESH_COLLISION = ("stargate/base", "stargate/ring", "stargate_ring", "/ring_")


# ---------------------------------------------------------------- small helpers

_index = None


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


def convert_material(vmt_rel, man):
    """materials/<vmt_rel>.vmt -> Assets/materials/<vmt_rel>.vmat (+ PNGs). Returns the vmat path."""
    key = vmt_rel.replace("\\", "/").lower()
    vmat_rel = "materials/%s.vmat" % key
    if key in man["materials"] and os.path.exists(os.path.join(ASSETS, vmat_rel)):
        return vmat_rel
    from srctools.vmt import Material
    src = find_cap("materials/%s.vmt" % key)
    with open(src, encoding="utf-8", errors="replace") as f:
        mat = Material.parse(f, src)
    p = {k.lower(): v for k, v in mat.items()}
    notes = []
    shader = mat.shader.lower()
    if mat.proxies:
        notes.append("proxies " + ",".join(px.name for px in mat.proxies) + ": not converted")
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
    if "$bumpmap" in p and not unlit:
        bump = p["$bumpmap"]
        normal, n = _tex_png(bump, "" if bump.lower().endswith("normal") else "_normal", "normal")
        notes += n
        lines.append('\tTextureNormal "%s"' % (normal or "materials/default/default_normal.tga"))
    else:
        lines.append('\tTextureNormal "materials/default/default_normal.tga"')
    lines.append('\tTextureRoughness "materials/default/default_rough.tga"')
    lines.append('\tg_flMetalness "0.000"')
    if flag("$translucent") or flag("$additive"):
        lines.append("\tF_TRANSLUCENT 1" if not flag("$additive") else "\tF_ADDITIVE_BLEND 1")
    if flag("$alphatest"):
        lines.append("\tF_ALPHA_TEST 1")
    if flag("$nocull"):
        lines.append("\tF_RENDER_BACKFACES 1")
    if (flag("$selfillum") or unlit) and color:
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
    man["materials"][key] = {"vmat": vmat_rel, "notes": notes}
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


def dump_job(m, rel, tmp, mat_names):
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
    path = os.path.join(tmp, base.replace("/", "_") + ".json")
    json.dump(job, open(path, "w"))
    return path, {"split": split, "objects": [(o[0], o[1], o[2]) for o in objects], "animated": animated}


def write_vmdl(m, rel, info, vmats, mat_names):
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
        children.append({"_class": "RenderMeshList", "children": [mesh_node(os.path.basename(base))]})

    if m["attachments"]:
        atts = []
        for a in m["attachments"]:
            mat = a["matrix"]
            bone = m["bones"][a["bone"]]["name"]
            if not info["animated"]:  # no skeleton in the FBX: put the attachment in model space
                mat, bone = mdl.mat_mul(m["ref_world"][a["bone"]], mat), ""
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

    if find_cap(rel[:-4] + ".phy"):
        mesh = any(k in base for k in MESH_COLLISION)
        shape = {"_class": "PhysicsMeshFile" if mesh else "PhysicsHullFile", "name": "collision",
                 "parent_bone": "", "surface_prop": "default", "collision_tags": "solid",
                 "recenter_on_parent_bone": False, "offset_origin": [0.0, 0.0, 0.0], "offset_angles": [0.0, 0.0, 0.0],
                 "align_origin_x_type": "None", "align_origin_y_type": "None", "align_origin_z_type": "None",
                 "filename": fbx_rel, "import_scale": IMPORT_SCALE}
        if not mesh:
            shape.update({"faceMergeAngle": 10.0, "maxHullVertices": 64, "import_mode": "SingleHull",
                          "optimization_algorithm": "QEM"})
        children.append({"_class": "PhysicsShapeList", "children": [shape]})

    root = {"rootNode": {"_class": "RootNode", "children": children, "model_archetype": "",
                         "primary_associated_entity": "", "anim_graph_name": "", "base_model_name": ""}}
    with open(out(base + ".vmdl"), "w", newline="\n") as f:
        f.write(KV3_HEADER + kv3(root) + "\n")


def convert_models(rels, force=False):
    """Skips models whose .vmdl already exists unless force (re-exported FBX differ byte-wise: no git churn)."""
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
                vmats.append(convert_material(vmt, man) if vmt else None)
                mat_names.append(os.path.basename(t.replace("\\", "/")).lower())
                if not vmt:
                    notes.append("missing material " + t)
            job, info = dump_job(m, rel, tmp, mat_names)
            jobs.append(job)
            pending.append((key, m, rel, info, vmats, mat_names, notes))
        except Exception as e:
            man["models"][key] = {"vmdl": None, "notes": ["read failed: %r" % e]}
            print("READ FAIL", rel, repr(e))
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
            write_vmdl(m, rel, info, vmats, mat_names)
            man["models"][key] = {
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
        if v.get("size"):
            extra.append("taille %s" % "×".join(str(s) for s in v["size"]))
        extra += v.get("notes", [])
        rows.append("| `%s` | %s | %s |" % (key, "`%s`" % v["vmdl"] if v["vmdl"] else "**échec**", "; ".join(extra)))
    mats = ["| `materials/%s.vmt` | `%s` | %s |" % (k, v["vmat"], "; ".join(v["notes"]))
            for k, v in sorted(man["materials"].items()) if v["notes"]]
    doc = open(os.path.join(os.path.dirname(__file__), "ASSETS_header.md"), encoding="utf-8").read()
    doc += "\n## Modèles (%d)\n\n| CAP | s&box | Notes |\n|---|---|---|\n%s\n" % (len(rows), "\n".join(rows))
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
    elif cmd == "sounds":
        convert_sounds()
    elif cmd == "docs":
        write_docs(load_manifest())
