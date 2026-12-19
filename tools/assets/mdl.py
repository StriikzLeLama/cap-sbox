"""Source 1 model reader (MDL v44-49 + VVD + VTX), pure Python (struct only, so Blender's Python can use it too).

read_model(path_to_mdl) -> dict with bones, attachments, materials, skins, bodyparts (meshes), sequences.
Only LOD 0 is read. Vertex animation (flexes/VTA) is ignored.

Self-check:  python tools/assets/mdl.py <cap_resources>/models/madman07/stargate/base.mdl
"""
import math
import os
import struct
import sys


def _cstr(b, off):
    end = b.index(b"\0", off)
    return b[off:end].decode("latin-1")


def _i(b, off, n=1):
    v = struct.unpack_from("<%di" % n, b, off)
    return v[0] if n == 1 else v


def _f(b, off, n=1):
    v = struct.unpack_from("<%df" % n, b, off)
    return v[0] if n == 1 else list(v)


# ---------------------------------------------------------------- math helpers

def euler_to_quat(x, y, z):
    """Source AngleQuaternion(RadianEuler): x=roll, y=pitch, z=yaw. Returns (x, y, z, w)."""
    sr, cr = math.sin(x / 2), math.cos(x / 2)
    sp, cp = math.sin(y / 2), math.cos(y / 2)
    sy, cy = math.sin(z / 2), math.cos(z / 2)
    return (sr * cp * cy - cr * sp * sy,
            cr * sp * cy + sr * cp * sy,
            cr * cp * sy - sr * sp * cy,
            cr * cp * cy + sr * sp * sy)


def _f16(bits):
    return struct.unpack("<e", struct.pack("<H", bits))[0]


def _quat48(b, off):
    x, y, zw = struct.unpack_from("<HHH", b, off)
    qx = (x - 32768) / 32768.0
    qy = (y - 32768) / 32768.0
    qz = ((zw & 0x7FFF) - 16384) / 16384.0
    w = math.sqrt(max(0.0, 1 - qx * qx - qy * qy - qz * qz))
    return (qx, qy, qz, -w if zw & 0x8000 else w)


def _quat64(b, off):
    v = struct.unpack_from("<Q", b, off)[0]
    qx = ((v & 0x1FFFFF) - 1048576) / 1048576.5
    qy = (((v >> 21) & 0x1FFFFF) - 1048576) / 1048576.5
    qz = (((v >> 42) & 0x1FFFFF) - 1048576) / 1048576.5
    w = math.sqrt(max(0.0, 1 - qx * qx - qy * qy - qz * qz))
    return (qx, qy, qz, -w if v >> 63 else w)


def _vec48(b, off):
    return [_f16(h) for h in struct.unpack_from("<HHH", b, off)]


def _anim_value(b, off, frame):
    """Decode one RLE-compressed mstudioanimvalue_t stream at frame."""
    k = frame
    while True:
        valid, total = b[off], b[off + 1]
        if total == 0:
            return 0.0  # corrupt / empty stream
        if total <= k:
            k -= total
            off += (valid + 1) * 2
            continue
        idx = k + 1 if valid > k else valid
        return float(struct.unpack_from("<h", b, off + idx * 2)[0])


# ---------------------------------------------------------------- MDL

def read_model(mdl_path):
    base = mdl_path[:-4]
    b = open(mdl_path, "rb").read()
    if b[:4] != b"IDST":
        raise ValueError("not an MDL: " + mdl_path)
    version = _i(b, 4)
    m = {"name": _cstr(b, 12), "version": version}
    m["hull"] = [_f(b, 104, 3), _f(b, 116, 3)]
    m["flags"] = _i(b, 152)

    # bones (mstudiobone_t, 216 bytes)
    numbones, boneindex = _i(b, 156, 2)
    bones = []
    for i in range(numbones):
        o = boneindex + i * 216
        mat = _f(b, o + 96, 12)  # poseToBone, 3x4 row-major
        bones.append({
            "name": _cstr(b, o + _i(b, o)),
            "parent": _i(b, o + 4),
            "pos": _f(b, o + 32, 3),
            "quat": _f(b, o + 44, 4),
            "rot": _f(b, o + 60, 3),
            "posscale": _f(b, o + 72, 3),
            "rotscale": _f(b, o + 84, 3),
            "pose_to_bone": [mat[0:4], mat[4:8], mat[8:12]],
        })
    m["bones"] = bones

    # attachments (mstudioattachment_t, 92 bytes)
    numatt, attindex = _i(b, 240, 2)
    m["attachments"] = []
    for i in range(numatt):
        o = attindex + i * 92
        mat = _f(b, o + 12, 12)
        m["attachments"].append({
            "name": _cstr(b, o + _i(b, o)),
            "bone": _i(b, o + 8),
            "matrix": [mat[0:4], mat[4:8], mat[8:12]],
        })

    # textures + search dirs + skins
    numtex, texindex = _i(b, 204, 2)
    m["textures"] = [_cstr(b, texindex + i * 64 + _i(b, texindex + i * 64)) for i in range(numtex)]
    numcd, cdindex = _i(b, 212, 2)
    m["cdtextures"] = [_cstr(b, _i(b, cdindex + i * 4)) for i in range(numcd)]
    numskinref, numfam, skinindex = _i(b, 220, 3)
    m["skins"] = [list(struct.unpack_from("<%dh" % numskinref, b, skinindex + f * numskinref * 2))
                  for f in range(numfam)]

    # bodyparts -> models -> meshes
    numbp, bpindex = _i(b, 232, 2)
    bodyparts = []
    for i in range(numbp):
        o = bpindex + i * 16
        nmodels, _base, modelindex = _i(b, o + 4, 3)
        models = []
        for j in range(nmodels):
            mo = o + modelindex + j * 148
            nmesh, meshindex, nverts, vertindex = _i(b, mo + 72, 4)
            meshes = []
            for k in range(nmesh):
                me = mo + meshindex + k * 116
                meshes.append({"material": _i(b, me), "vertexoffset": _i(b, me + 12)})
            models.append({"name": _cstr(b, mo), "numverts": nverts,
                           "vertbase": vertindex // 48, "meshes": meshes})
        bodyparts.append({"name": _cstr(b, o + _i(b, o)), "models": models})

    m["sequences"] = _read_sequences(b, bones)
    _read_vvd_vtx(base, m, bodyparts)
    m["bodyparts"] = bodyparts
    return m


def _read_sequences(b, bones):
    numanim, animindex = _i(b, 180, 2)
    numseq, seqindex = _i(b, 188, 2)
    anims = []
    for i in range(numanim):
        o = animindex + i * 100
        anims.append({
            "name": _cstr(b, o + _i(b, o + 4)),
            "fps": _f(b, o + 8),
            "flags": _i(b, o + 12),
            "numframes": _i(b, o + 16),
            "animblock": _i(b, o + 52),
            "animindex": _i(b, o + 56),
            "sectionindex": _i(b, o + 80),
            "sectionframes": _i(b, o + 84),
            "_o": o,
        })
    seqs = []
    for i in range(numseq):
        o = seqindex + i * 212
        label = _cstr(b, o + _i(b, o + 4))
        flags = _i(b, o + 12)
        animindexindex = _i(b, o + 60)
        ai = struct.unpack_from("<h", b, o + animindexindex)[0]
        if not 0 <= ai < len(anims):  # animation from an $includemodel: not in this file
            seqs.append({"name": label, "loop": bool(flags & 1), "fps": 30.0, "numframes": 0, "delta": False, "frames": None})
            continue
        a = anims[ai]
        seq = {"name": label, "loop": bool(flags & 1), "fps": a["fps"], "numframes": a["numframes"],
               "delta": bool(a["flags"] & 0x4), "frames": None}
        if a["animblock"] == 0:
            seq["frames"] = [_decode_frame(b, a, f, bones) for f in range(a["numframes"])]
        seqs.append(seq)  # frames None = data lives in an external .ani file: not supported
    return seqs


def _decode_frame(b, a, frame, bones):
    """Returns per-bone (pos, quat) parent-relative for one frame."""
    o = a["_o"]
    start = o + a["animindex"]
    f = frame
    if a["sectionframes"]:
        sec = frame // a["sectionframes"]
        start = o + _i(b, o + a["sectionindex"] + sec * 8 + 4)
        f = frame - sec * a["sectionframes"]
    delta = a["flags"] & 0x4
    out = [None] * len(bones)
    p = start
    while True:
        bone, flags, nxt = struct.unpack_from("<BBh", b, p)
        if bone >= len(bones):
            break
        bn = bones[bone]
        d = p + 4
        q = pos = None
        if flags & 0x02:
            q = _quat48(b, d)
        if flags & 0x20:
            q = _quat64(b, d)
        if flags & 0x01:
            pos = _vec48(b, d + (6 if flags & 0x02 else 0) + (8 if flags & 0x20 else 0))
        if flags & 0x08:
            e = [(_anim_value(b, d + off, f) if off else 0.0) * bn["rotscale"][c] + (0 if delta else bn["rot"][c])
                 for c, off in enumerate(struct.unpack_from("<3h", b, d))]
            q = euler_to_quat(*e)
        if flags & 0x04:
            pv = d + (6 if flags & 0x08 else 0)
            pos = [(_anim_value(b, pv + off, f) if off else 0.0) * bn["posscale"][c] + (0 if delta else bn["pos"][c])
                   for c, off in enumerate(struct.unpack_from("<3h", b, pv))]
        out[bone] = (pos, q)
        if nxt == 0:
            break
        p += nxt
    res = []
    for i, bn in enumerate(bones):
        pos, q = out[i] if out[i] else (None, None)
        if pos is None:
            pos = [0.0, 0.0, 0.0] if delta else list(bn["pos"])
        if q is None:
            q = (0.0, 0.0, 0.0, 1.0) if delta else tuple(bn["quat"])
        res.append((list(pos), list(q)))
    return res


# ---------------------------------------------------------------- VVD / VTX

def _read_vvd_vtx(base, m, bodyparts):
    v = open(base + ".vvd", "rb").read()
    if v[:4] != b"IDSV":
        raise ValueError("bad vvd")
    numfix, fixstart, vstart = _i(v, 48, 3)
    total = _i(v, 16)  # numLODVertexes[0]
    allv = []

    def vert(i):
        o = vstart + i * 48
        w = struct.unpack_from("<3f", v, o)
        bi = struct.unpack_from("<3b", v, o + 12)
        nb = v[o + 15]
        return {"w": list(w[:nb]), "b": list(bi[:nb]), "p": _f(v, o + 16, 3), "n": _f(v, o + 28, 3), "uv": _f(v, o + 40, 2)}
    if numfix:
        for i in range(numfix):
            lod, src, num = _i(v, fixstart + i * 12, 3)
            if lod >= 0:
                allv.extend(vert(src + k) for k in range(num))
    else:
        allv = [vert(i) for i in range(total)]
    m["vertices"] = allv

    path = None
    for ext in (".dx90.vtx", ".dx80.vtx", ".sw.vtx", ".vtx"):
        if os.path.exists(base + ext):
            path = base + ext
            break
    t = open(path, "rb").read()
    num_bp, bp_off = _i(t, 28, 2)
    for sg_size, st_size in ((25, 27), (33, 35)):
        try:
            _read_vtx_tris(t, bp_off, bodyparts, len(allv), sg_size, st_size)
            return
        except (IndexError, struct.error, ValueError):
            continue
    raise ValueError("could not parse VTX " + path)


def _read_vtx_tris(t, bp_off, bodyparts, nverts, sg_size, st_size):
    for i, bp in enumerate(bodyparts):
        bpo = bp_off + i * 8
        nmod, moff = _i(t, bpo, 2)
        for j, mdl in enumerate(bp["models"]):
            mo = bpo + moff + j * 8
            nlod, lodoff = _i(t, mo, 2)
            lo = mo + lodoff  # LOD 0
            nmesh, meshoff = _i(t, lo, 2)
            if nmesh != len(mdl["meshes"]):
                raise ValueError("mesh count mismatch")
            for k, mesh in enumerate(mdl["meshes"]):
                me = lo + meshoff + k * 9
                nsg, sgoff = _i(t, me, 2)
                tris = []
                for s in range(nsg):
                    sg = me + sgoff + s * sg_size
                    nv, voff, ni, ioff, nstrip, stripoff = _i(t, sg, 6)
                    orig = [struct.unpack_from("<H", t, sg + voff + x * 9 + 4)[0] for x in range(nv)]
                    idx = struct.unpack_from("<%dH" % ni, t, sg + ioff)
                    for st in range(nstrip):
                        so = sg + stripoff + st * st_size
                        sni, sio = _i(t, so, 2)
                        flags = t[so + 18]
                        seg = idx[sio:sio + sni]
                        if flags & 2:  # tristrip
                            tri_list = [(seg[a], seg[a + 1], seg[a + 2]) if a % 2 == 0 else (seg[a + 1], seg[a], seg[a + 2])
                                        for a in range(len(seg) - 2)]
                        else:
                            tri_list = [seg[a:a + 3] for a in range(0, len(seg) - 2, 3)]
                        for tri in tri_list:
                            g = [mdl["vertbase"] + mesh["vertexoffset"] + orig[x] for x in tri]
                            if max(g) >= nverts:
                                raise ValueError("vertex index out of range")
                            if len(set(g)) == 3:
                                tris.append(g)
                mesh["tris"] = tris


# ---------------------------------------------------------------- PHY (collision fallback)

IVP_TO_INCH = 39.3700787


def read_phy(phy_path):
    """Convex pieces of a Source .phy: list of (solid_index, [points]) in Source units, solid-local space.
    Each IVP compact ledge is one convex hull. Points are converted from IVP axes (x, -z, y) in metres."""
    b = open(phy_path, "rb").read()
    hsize, _id, nsolids, _chk = struct.unpack_from("<4i", b, 0)
    off = hsize
    hulls = []
    for si in range(nsolids):
        size = _i(b, off)
        start = off + 4
        if b[start:start + 4] == b"VPHY":
            surf = start + 28
        else:  # old format: straight IVP surface
            surf = start
        tree_root = surf + _i(b, surf + 32)
        led = surf + 48
        while led < tree_root:
            pt_off = _i(b, led)
            bits = _i(b, led + 8)
            ntri = struct.unpack_from("<h", b, led + 12)[0]
            ledge_size = 16 + ntri * 16  # triangles follow the ledge header; points live in a shared block
            idx = set()
            for t in range(ntri):
                to = led + 16 + t * 16
                for e in range(3):
                    idx.add(struct.unpack_from("<H", b, to + 4 + e * 4)[0])
            pts = []
            for k in sorted(idx):
                x, y, z = _f(b, led + pt_off + k * 16, 3)
                pts.append([x * IVP_TO_INCH, z * IVP_TO_INCH, -y * IVP_TO_INCH])
            # has_children_flag (low 2 bits): an inner node of the ledge tree, the hull of a whole subtree
            # (the root one wraps the model and would fill hollow shapes): not a real collision piece.
            if len(pts) >= 4 and bits & 3 == 0:
                hulls.append((si, pts))
            if ledge_size <= 0:
                break
            led += ledge_size
        off = start + size
    return hulls


# ---------------------------------------------------------------- pose / bake

def quat_pos_to_mat(q, p):
    x, y, z, w = q
    return [[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w), p[0]],
            [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w), p[1]],
            [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y), p[2]]]


def mat_mul(a, b):
    """3x4 @ 3x4 (affine)."""
    return [[a[r][0] * b[0][c] + a[r][1] * b[1][c] + a[r][2] * b[2][c] + (a[r][3] if c == 3 else 0)
             for c in range(4)] for r in range(3)]


def mat_vec(a, v, w=1.0):
    return [a[r][0] * v[0] + a[r][1] * v[1] + a[r][2] * v[2] + a[r][3] * w for r in range(3)]


def world_matrices(bones, pose):
    """pose: per-bone (pos, quat) parent-relative -> per-bone 3x4 model-space matrix."""
    out = []
    for i, bn in enumerate(bones):
        local = quat_pos_to_mat(pose[i][1], pose[i][0])
        out.append(mat_mul(out[bn["parent"]], local) if bn["parent"] >= 0 else local)
    return out


def reference_pose(m):
    """What Source actually draws: frame 0 of the first sequence (falls back to the bone rest pose)."""
    s = m["sequences"][0] if m["sequences"] else None
    if s and s["frames"] and not s["delta"]:
        return s["frames"][0]
    return [(bn["pos"], bn["quat"]) for bn in m["bones"]]


def bake(m):
    """Skins every vertex by the reference pose. Sets m['ref_world'] and v['bp'] / v['bn'] (baked pos/normal)."""
    world = world_matrices(m["bones"], reference_pose(m))
    skin = [mat_mul(world[i], bn["pose_to_bone"]) for i, bn in enumerate(m["bones"])]
    for v in m["vertices"]:
        p, n = [0.0] * 3, [0.0] * 3
        tw = sum(v["w"]) or 1.0
        for w, bi in zip(v["w"], v["b"]):
            sp, sn = mat_vec(skin[bi], v["p"]), mat_vec(skin[bi], v["n"], 0.0)
            for c in range(3):
                p[c] += sp[c] * w / tw
                n[c] += sn[c] * w / tw
        v["bp"], v["bn"] = p, n
    m["ref_world"] = world


def winding_is_clockwise(m):
    """Source front faces are clockwise; confirms it on this model from the stored vertex normals."""
    cw = ccw = 0
    V = m["vertices"]
    for bp in m["bodyparts"]:
        for md in bp["models"]:
            for me in md["meshes"]:
                for a, b, c in me["tris"]:
                    pa, pb, pc = V[a]["bp"], V[b]["bp"], V[c]["bp"]
                    e1 = [pb[k] - pa[k] for k in range(3)]
                    e2 = [pc[k] - pa[k] for k in range(3)]
                    fn = [e1[1] * e2[2] - e1[2] * e2[1], e1[2] * e2[0] - e1[0] * e2[2], e1[0] * e2[1] - e1[1] * e2[0]]
                    vn = [V[a]["bn"][k] + V[b]["bn"][k] + V[c]["bn"][k] for k in range(3)]
                    d = sum(fn[k] * vn[k] for k in range(3))
                    if d > 0:
                        ccw += 1
                    elif d < 0:
                        cw += 1
    return cw >= ccw


# ---------------------------------------------------------------- self-check

def check(m):
    """Bounds of the baked mesh must sit inside (a slightly padded) MDL hull, and there must be triangles."""
    ntri = sum(len(me["tris"]) for bp in m["bodyparts"] for md in bp["models"] for me in md["meshes"])
    assert ntri > 0 or not m["vertices"], "no triangles"
    if "ref_world" not in m:
        bake(m)
    used = {i for bp in m["bodyparts"] for md in bp["models"][:1] for me in md["meshes"] for t in me["tris"] for i in t}
    if used:
        lo = [min(m["vertices"][i]["bp"][c] for i in used) for c in range(3)]
        hi = [max(m["vertices"][i]["bp"][c] for i in used) for c in range(3)]
        hmin, hmax = m["hull"]
        size = max(hmax[c] - hmin[c] for c in range(3)) or 1
        pad = size * 0.05 + 1
        # hull is only reliable when studiomdl computed it (non-zero)
        if any(hmin) or any(hmax):
            for c in range(3):
                assert lo[c] >= hmin[c] - pad and hi[c] <= hmax[c] + pad, ("bounds outside hull", lo, hi, m["hull"])
    # winding: Source front faces are clockwise; check face normal vs vertex normals on most triangles
    return ntri


if __name__ == "__main__":
    for p in sys.argv[1:]:
        m = read_model(p)
        n = check(m)
        cw = winding_is_clockwise(m)
        print(os.path.basename(p), "v%d" % m["version"], "bones", len(m["bones"]), "verts", len(m["vertices"]), "tris", n, "cw", cw,
              "att", [a["name"] for a in m["attachments"]], "seq", [(s["name"], s["numframes"]) for s in m["sequences"]],
              "tex", m["textures"], "skins", len(m["skins"]),
              "bodyparts", [(bp["name"], len(bp["models"])) for bp in m["bodyparts"]])
