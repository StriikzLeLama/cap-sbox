"""CAP's NPC bodies (ValveBiped skeletons) -> clothes for s&box's human.

  python tools/assets/bodies.py            # all of them; python tools/assets/bodies.py scout_tau ... for some

s&box's NPCs and players are animated on models/citizen_human/human.vmdl, and what they wear is bone-merged onto it by
bone name. So each body is put in the human's bind pose (human_skeleton.json: name, parent, position, rotation of each
bone, from Model.GetBoneTransform) and its weights go to the human's bones. Bone by bone: moved to the human's joint,
turned to the human's limb, stretched to its length. The torso is one piece, scaled to the human's height.
"""
import json
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(__file__))
import convert  # noqa: E402
import mdl  # noqa: E402

BODIES = {
    "scout_tau": "models/viktork/player/scout_tau.mdl",
    "anubis": "models/viktork/player/anubis.mdl",
    "prior_pm": "models/tiny/playermodels/prior_pm.mdl",
    "pg_wraith_test": "models/pg_props/pg_charaktere/pg_wraith_test.mdl",
}

TORSO = {"Pelvis": "pelvis", "Spine": "spine_0", "Spine1": "spine_1", "Spine2": "spine_2", "Spine4": "spine_2"}
# ValveBiped bone -> (human bone, the bone its limb points at)
LIMBS = {"Clavicle": ("clavicle", "UpperArm"), "UpperArm": ("arm_upper", "Forearm"), "Forearm": ("arm_lower", "Hand"),
         "Hand": ("hand", "Finger2"), "Thigh": ("leg_upper", "Calf"), "Calf": ("leg_lower", "Foot"),
         "Foot": ("ankle", "Toe0"), "Toe0": ("ball", None)}
FINGERS = ["thumb", "index", "middle", "ring", "pinky"]
for _i, _f in enumerate(FINGERS):
    LIMBS["Finger%d" % _i] = ("finger_%s_0" % _f, "Finger%d1" % _i)
    LIMBS["Finger%d1" % _i] = ("finger_%s_1" % _f, "Finger%d2" % _i)
    LIMBS["Finger%d2" % _i] = ("finger_%s_2" % _f, None)


def unit(v):
    return v / (np.linalg.norm(v) or 1.0)


def turn(a, b):
    """The smallest rotation from direction a to direction b."""
    a, b = unit(a), unit(b)
    v, c = np.cross(a, b), float(np.dot(a, b))
    k = np.array([[0, -v[2], v[1]], [v[2], 0, -v[0]], [-v[1], v[0], 0]])
    return np.eye(3) + k + k @ k / (1 + c) if c > -0.9999 else -np.eye(3)


def frame(along, side):
    x = unit(along)
    z = unit(np.cross(x, side))
    return np.stack([x, np.cross(z, x), z], axis=1)


def fit(m):
    """Puts the model in the human's bind pose, on the human's bones (m is changed in place)."""
    human = json.load(open(os.path.join(os.path.dirname(__file__), "human_skeleton.json")))
    H = {n: np.array(p) for n, _, p, _ in human}
    forward = np.array([[0.0, -1, 0], [1, 0, 0], [0, 0, 1]])  # Source's characters face -Y, s&box's +X
    short = [b["name"].replace("ValveBiped.", "").replace("Bip01_", "") for b in m["bones"]]
    S = {}
    for n, b in zip(short, m["bones"]):
        a = np.array(b["pose_to_bone"])
        S[n] = forward @ (-a[:, :3].T @ a[:, 3])

    # torso: one piece, from the pelvis to the neck
    low, high = S["Pelvis"], S["Neck1"]
    k = (H["neck_0"][2] - H["pelvis"][2]) / (high[2] - low[2])

    def torso(p):
        t = (p[2] - low[2]) / (high[2] - low[2])
        shift = (H["pelvis"] - low) * (1 - t) + (H["neck_0"] - high) * t
        return np.array([p[0] + shift[0], p[1], H["pelvis"][2] + (p[2] - low[2]) * k])

    target, place, spin = {}, {}, {}
    for i, n in enumerate(short):
        side, name = (n[0], n[2:]) if n[:2] in ("L_", "R_") else ("", n)
        if n in TORSO:
            target[i], place[i], spin[i] = TORSO[n], torso, np.eye(3)
            continue
        if n in ("Neck1", "Head1"):
            target[i], rot, stretch, end = {"Neck1": "neck_0", "Head1": "head"}[n], np.eye(3), 1.0, None
        elif name in LIMBS:
            bone, end = LIMBS[name]
            target[i], stretch = bone + "_" + side, 1.0
            head = H[target[i]]
            parent = m["bones"][i]["parent"]
            rot = spin[parent] if parent in spin and (name.startswith("Finger") or name == "Toe0") else np.eye(3)
            if end and side + "_" + end in S:
                a = S[side + "_" + end] - S[n]
                b = H[LIMBS[end][0] + "_" + side] - head
                stretch = np.linalg.norm(b) / np.linalg.norm(a)
                if name == "Hand":  # fingers and palm; a model without the ring finger only gets the direction
                    index, ring = side + "_Finger1", side + "_Finger3"
                    rot = (frame(b, H["finger_ring_0_" + side] - H["finger_index_0_" + side]) @ frame(a, S[ring] - S[index]).T
                           if ring in S else turn(a, b))
                    stretch = 1.0
                elif name == "Foot":
                    up = np.array([0.0, 0, 1])
                    rot = frame(b, up) @ frame(a, up).T
                    stretch = 1.0
                else:
                    rot = turn(rot @ a, b) @ rot
        else:  # helpers: with their parent
            p = m["bones"][i]["parent"]
            target[i], place[i], spin[i] = (target[p], place[p], spin[p]) if p in target else ("pelvis", torso, np.eye(3))
            continue
        axis = unit(S[side + "_" + end] - S[n]) if end and side + "_" + end in S else np.zeros(3)
        A = rot @ (np.eye(3) + (stretch - 1) * np.outer(axis, axis))
        spin[i] = rot
        place[i] = lambda p, A=A, s=S[n], h=H[target[i]]: h + A @ (p - s)

    index = {n: i for i, (n, _, _, _) in enumerate(human)}
    for v in m["vertices"]:
        p, n = forward @ np.array(v["p"]), forward @ np.array(v["n"])
        total = sum(v["w"]) or 1.0
        at, nm, weights = np.zeros(3), np.zeros(3), {}
        for w, b in zip(v["w"], v["b"]):
            if w <= 0:
                continue
            at += place[b](p) * w / total
            nm += spin[b] @ n * w / total
            weights[index[target[b]]] = weights.get(index[target[b]], 0) + w / total
        v["bp"], v["bn"] = at.tolist(), unit(nm).tolist()
        v["b"], v["w"] = list(weights), list(weights.values())
    m["bones"] = [{"name": n, "parent": index[p] if p else -1} for n, p, _, _ in human]
    m["ref_world"] = [mdl.quat_pos_to_mat(q, p) for _, _, p, q in human]
    m["sequences"], m["attachments"] = [], []


if __name__ == "__main__":
    convert.convert_models([BODIES[n] for n in sys.argv[1:] or BODIES], force=True, fit=fit)
