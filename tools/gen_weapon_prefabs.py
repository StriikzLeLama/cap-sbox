"""Generate the .prefab and .sent of every CAP weapon in cap_sbox/Assets/cap/weapons/.

Run: python tools/gen_weapon_prefabs.py   (idempotent: GUIDs are derived from the file name)

Weapons listed in CAP_MODELS get their own view/world model prefabs in weapons/models/, built on CAP's
converted v_ and w_ models (tools/assets/convert.py models ...). The others borrow Sandbox's weapons.
"""
import json
import math
import uuid
from pathlib import Path

OUT = Path(__file__).resolve().parent.parent / "cap_sbox" / "Assets" / "cap" / "weapons"

# Sandbox placeholder models: (view model prefab, world model prefab)
PISTOL = ("weapons/usp/usp_vm.prefab", "weapons/usp/usp_wm.prefab")
SMG = ("weapons/mp5/mp5_vm.prefab", "weapons/mp5/mp5_wm.prefab")
RIFLE = ("weapons/shotgun/shotgun_vm.prefab", "weapons/shotgun/shotgun_wm.prefab")
GRENADE = ("weapons/grenade/grenade_vm.prefab", "weapons/grenade/grenade_wm.prefab")
MELEE = ("weapons/crowbar/crowbar_vm.prefab", "weapons/crowbar/crowbar_wm.prefab")
HANDS = ("weapons/fists/fists_vm.prefab", None)
TOOL = ("weapons/toolgun/toolgun_vm.prefab", "weapons/toolgun/toolgun_wm.prefab")

# Extra weapon component values
P90 = {
    "AttackSound": {"Path": "cap/weapons/p90_shoot.sound"},
    "DryFireSound": {"Path": "sounds/dry_fire.sound"},
    "PrimaryAmmoType": {"Path": "ammo/9mm.ammo"},
    "UsesAmmo": True,
    "ClipMaxSize": 50,
    "StartingAmmo": 300,
    "ReloadTime": 3.4,
    "Ballistics": {"Damage": 20, "Pellets": 1, "Range": 8192, "Radius": 1, "Force": 300,
                   "SpreadBase": "0.15,0.15", "SpreadGrowth": "1.2,1.2", "SpreadRecovery": 0.2},
}

# Converted models face +Y (Source +X); this turns them back to face +X.
TO_SOURCE = "0,0,-0.7071068,0.7071068"
# Where a CAP w_ model sits on Sandbox's hold_R bone (CAP's are authored on Source's right-hand attachment).
HOLD_POS, HOLD_ROT = "0,0,0", TO_SOURCE

# CAP's own models, from each SWEP's ViewModel/WorldModel/ViewModelFOV (GMod's default FOV is 62; Source counts it on a
# 4:3 screen and Sandbox on a 16:9 one: see sandbox_fov).
# v/w None: keep the Sandbox placeholder (CAP uses a stock GMod model there). Sequence names are the v_ model's;
# None where the model has no such sequence.
# vm_offset is the SWEP's GetViewModelPosition: p + up*U + forward*F + right*R, then
# RotateAroundAxis(Right, A) and RotateAroundAxis(Up, B), given here as (F, R, U, A, B).
# hold is the w_ model's offset on the hand: needed where the mesh sits far from the model origin
# (models bone-merged on Source's hand bone, which s&box can't do).
# muzzle is where the shots leave the w_ model (its attachment, else its tip): NPCs aim from there.
# hand is the w_ model's own right hand (its ValveBiped.Bip01_R_Hand, which Source merges on the holder's), in model
# space: (forward, up, position). It says which way the weapon is held; hold is then unused and muzzle is in model space.
# CAP's arms stop short: convert.py makes longer those that would end on the screen ("arms" in pbr_config.json: up to
# 21:9, in every sequence, with Sandbox's sway at its largest).
# glove: the v_ model has no arm (CAP drew the player's own, SWEP.UseHands), so it is held by the glove below.
def cap(v, w, fov=62, attack=None, attack2=None, idle="idle", draw="draw", vm_offset=(0, 0, 0, 0, 0), hold=HOLD_POS, sound=None, flip=False, muzzle=None, hand=None, vm_muzzle=None, muzzle_bone=None, glove=False):
    return dict(glove=glove, muzzle_bone=muzzle_bone, muzzle=muzzle, hand=hand, vm_muzzle=vm_muzzle, v=v, w=w, fov=fov, attack=attack, attack2=attack2, idle=idle, draw=draw, vm_offset=vm_offset, hold=hold,
                sound=sound, flip=flip)


def sandbox_fov(fov):
    return round(2 * math.degrees(math.atan(math.tan(math.radians(fov) / 2) * 4 / 3)), 1)


def qmul(a, b):
    ax, ay, az, aw = a
    bx, by, bz, bw = b
    return (aw * bx + ax * bw + ay * bz - az * by, aw * by - ax * bz + ay * bw + az * bx,
            aw * bz + ax * by - ay * bx + az * bw, aw * bw - ax * bx - ay * by - az * bz)


def qaxis(axis, degrees):
    h = math.radians(degrees) / 2
    return tuple(c * math.sin(h) for c in axis) + (math.cos(h),)


# Source's hand bone is at the wrist, s&box's hold_R in the palm: this far from it (forward, left, up), measured on the pistols' grips.
PALM = (4.9, 0.7, 1.8)


def wm_transform(c):
    """The world model child's position and rotation under hold_R, and the muzzle's position."""
    if not c["hand"]:
        return c["hold"], HOLD_ROT, c["muzzle"]
    fwd, up, pos = c["hand"]
    left = (up[1] * fwd[2] - up[2] * fwd[1], up[2] * fwd[0] - up[0] * fwd[2], up[0] * fwd[1] - up[1] * fwd[0])
    rows = (fwd, left, up)  # model space -> hand space

    def place(p):
        return ",".join(f"{sum(rows[i][k] * (p[k] - pos[k]) for k in range(3)) - PALM[i]:.4g}" for i in range(3))

    w = math.sqrt(max(0.0, 1 + rows[0][0] + rows[1][1] + rows[2][2])) / 2
    if w > 0.01:
        q = ((rows[2][1] - rows[1][2]) / 4 / w, (rows[0][2] - rows[2][0]) / 4 / w, (rows[1][0] - rows[0][1]) / 4 / w, w)
    else:  # half a turn: about the axis that stays
        axis = [math.sqrt(max(0.0, (1 + rows[i][i]) / 2)) for i in range(3)]
        big = axis.index(max(axis))
        q = tuple(math.copysign(a, rows[big][i] + rows[i][big]) if i != big else a for i, a in enumerate(axis)) + (0.0,)
    q = qmul(q, (0, 0, -0.7071068, 0.7071068))
    return place((0, 0, 0)), ",".join(f"{v:.7g}" for v in q), c["muzzle"] and place([float(v) for v in c["muzzle"].split(",")])


def vm_transform(offset):
    """Source's GetViewModelPosition as the model child's local position and rotation (x fwd, y left, z up)."""
    f, r, u, a, b = offset
    q = qmul(qmul(qaxis((0, -1, 0), a), qaxis((0, 0, 1), b)), (0, 0, -0.7071068, 0.7071068))
    return f"{f},{-r},{u}", ",".join(f"{c:.7g}" for c in q)


# The life signs detector's glove without its detector (body and screen take a clear material), on the first bone of
# the model it holds: a disc as thick as the detector, whose button faces the thumb's side.
CLEAR = "materials/boba_fett/p90/attachments/kull-zapper/kull-off.vmat"


def glove(stem):
    r = renderer((stem, "vm", "glove_r"), "models/markjaw/lsd/lsd_v.vmdl", False)
    r["Materials"] = {"indexed": {str(i): {"Path": CLEAR} for i in (1, 2)}}
    return go("glove", (stem, "vm", "glove"), "1.84,15.0991,-12.4934", "0,-0.3826834,-0.9238795,0", [r])


TEMPLATE_HAND = ((0, 1, 0), (1, 0, 0), (-1.2, -4.1, -1.85))  # the zat's, reused by other weapons of CAP
REMOTE = cap("models/iziraider/remote/v_remote.vmdl", "models/iziraider/remote/w_remote.vmdl",
             attack="primary", attack2="secondary", idle=None, draw=None, hold="-20.2,8.6,4.6")
CAP_MODELS = {
    "zat": cap("models/v_zat_tauri.vmdl", "models/w_zat.vmdl", attack="shoot", vm_offset=(-1, -4, 1, 0, 0),
                 sound="zat/zat_engage.mp3", muzzle="6.6,2.9,-0.7", hand=TEMPLATE_HAND),
    "staff": cap("models/zup/staff/v_staff.vmdl", "models/zup/staff/w_staff.vmdl", attack="shoot1", attack2="disengage", sound="pulse_weapon/staff_engage.mp3",
                   vm_offset=(-13, 2, -70, 5, 5), muzzle="-41,1,-0.3", hand=((-1, 0, 0), (0, 0, 1), (16.7, 0.3, 0.3))),
    "ori_staff": cap("models/boba_fett/ori_staff/v_ori_staff.vmdl", "models/boba_fett/ori_staff/w_ori_staff.vmdl", draw=None, muzzle="34.8,0,0", vm_muzzle="44,-2.7,-2.8",
                     hand=((1, 0, 0), (0, 0, -1), (3, 0.5, 0))),
    "asuran_gun": cap("models/micropro/asuragun/v_asugun/v_asugun.vmdl", "models/micropro/asuragun/w_asugun/w_asugun.vmdl", attack="fire",
                      sound="pulse_weapon/asuran_hand_deploy.wav", muzzle="5.1,1.2,-0.3",
                      hand=((1, 0, 0), (0, 0, 1), (-8, 0, -1.6))),
    "wraith_stunner": cap("models/pg_props/pg_weapons/pg_wraithblaster_viewmodel.vmdl", "models/pg_props/pg_weapons/pg_test_weapon_w.vmdl",
                          attack="fire01", idle="idle01", muzzle="-4.2,15.4,-1.7", muzzle_bone="Cylinder06",
                          hand=((0, 1, 0), (-1, 0, 0), (0.5, -6.3, -1.9))),
    "dexgun": cap("models/weapons/v_dexgun.vmdl", "models/w_dexgun.vmdl", attack="fire", idle="idle01",
                  sound="pulse_weapon/dexgun_engage.mp3", muzzle="2.8,10.3,-0.6", hand=TEMPLATE_HAND),
    "dagger": cap("models/weapons/v_knife_d.vmdl", "models/weapons/w_knife_d.vmdl", 70, "midslash1", "stab", sound="dagger/knife_deploy1.wav",
                  hand=((0, 1, 0), (0, 0, 1), (1.5, 0, -2.2))),
    "wraith_grenade": cap("models/pg_props/pg_weapons/pg_wraith_hands_granate.vmdl", "models/pg_props/pg_weapons/pg_wraith_hands_granate_w.vmdl",
                          65, "attack01", "attack02"),
    "tac": cap("models/boba_fett/tac/tac.vmdl", "models/boba_fett/tac/w_tac.vmdl", 60, "throw"),
    "wraith_hand": cap("models/pg_props/pg_weapons/pg_wraith_hands.vmdl", None, attack="attackRight", attack2="attackRight2", idle="idle01"),
    "ringcaller": REMOTE,
    "malp_remote": REMOTE,
    "jumper_remote": REMOTE,
    "hand_device": cap("models/weapons/v_models/v_hdevice.vmdl", "models/w_hdevice.vmdl", attack="shoot1", attack2="shoot2",
                         vm_offset=(-6, 1, -7, 20, 5), hand=TEMPLATE_HAND),
    "kino_remote": cap("models/iziraider/kinoremote/v_kinoremote.vmdl", "models/iziraider/kinoremote/w_kinoremote.vmdl", 90, "press", draw=None, vm_offset=(-6, 1, -10, 32, 4),
                       hold="-23.6,-0.7,4.9"),
    "gdo": cap("models/madman07/gdo/gdo_v.vmdl", "models/madman07/gdo/gdo_w.vmdl", 80, "primaryattack", draw=None, vm_offset=(-6, 6, -5, 30, 5)),
    "goauld_dhd": cap("models/boba_fett/portable_dhd/v_portable_dhd.vmdl", "models/boba_fett/portable_dhd/portable_dhd.vmdl", 90, draw=None, vm_offset=(-6, 1, -10, 30, 5)),
    "virus": cap("models/assassin21/agv/v_agv.vmdl", "models/assassin21/agv/agv.vmdl", 100, idle=None, draw=None, vm_offset=(-6, 1, -8, 30, 5)),
    "lucian_door_opener": cap("models/gmod4phun/c_lucian_door_opener.vmdl", "models/gmod4phun/lucian_door_opener.vmdl", 54,
                              "c_lucian_apply_device", idle="c_lucian_idle", draw="c_lucian_draw", vm_offset=(0, 4.5, -3, 0, 0), glove=True),
    "minidrone_key": cap("models/madman07/minidrone_platform/key_v.vmdl", "models/madman07/minidrone_platform/key_w.vmdl", 90, draw=None),
    "personal_shield": cap(None, "models/roltzy/w_sodan.vmdl"),
    "sodan_cloak": cap(None, "models/roltzy/w_sodan.vmdl"),
    "adrenaline": cap("models/pg_props/pg_weapons/pg_shot_v.vmdl", "models/pg_props/pg_stargate/pg_shot.vmdl", 64, "heal"),
    "medkit": cap("models/pg_props/pg_weapons/pg_healthkit_v.vmdl", "models/pg_props/pg_weapons/pg_healthkit_w.vmdl", 64, "healself", "giveshot"),
    "lsd": cap("models/markjaw/lsd/lsd_v.vmdl", "models/markjaw/lsd/lsd_w.vmdl", 90, draw=None, vm_offset=(-6, 1, -10, 30, 5)),
    # A CS:S view model: SWEP.ViewModelFlip mirrors it into the right hand.
    "p90": cap("models/boba_fett/p90/v_smg_p90.vmdl", "models/boba_fett/p90/w_smg_p90.vmdl", 73, "shoot1", idle="idle", draw="draw",
               flip=False, muzzle="11.6,0.5,4.5"),
}
# ponytail: the armband (stock V_hands) keeps Sandbox's model.



def go(name, key, pos="0,0,0", rot="0,0,0,1", components=(), children=(), enabled=True):
    return {"__guid": guid(*key), "__version": 2, "Flags": 0, "Name": name, "Position": pos, "Rotation": rot,
            "Scale": "1,1,1", "Tags": "", "Enabled": enabled, "NetworkMode": 2, "NetworkFlags": 0,
            "NetworkOrphaned": 0, "NetworkTransmit": True, "OwnerTransfer": 1,
            "Components": list(components), "Children": list(children)}


def renderer(key, model, attachments=True):
    return {"__type": "Sandbox.SkinnedModelRenderer", "__guid": guid(*key), "__enabled": True, "Flags": 0,
            "Model": model, "UseAnimGraph": False, "CreateAttachments": attachments, "RenderType": "On",
            "Tint": "1,1,1,1", "Sequence": {"Name": None, "Looping": True, "Blending": False}}


def renderer_ref(key, go_key):
    return {"_type": "component", "component_id": guid(*key), "go": guid(*go_key),
            "component_type": "SkinnedModelRenderer"}


def write_doc(path, root):
    doc = {"RootObject": root, "ResourceVersion": 2, "ShowInMenu": False, "MenuPath": None, "MenuIcon": None,
           "DontBreakAsTemplate": False, "__references": [], "__version": 2}
    path.parent.mkdir(exist_ok=True)
    path.write_text(json.dumps(doc, indent=2), encoding="utf-8")


def write_cap_models(stem, models):
    """Writes weapons/models/<stem>_vm.prefab and/or _wm.prefab; returns (vm, wm) prefab paths, placeholders kept."""
    c = CAP_MODELS[stem]
    vm, wm = models
    if c["v"]:
        root = go(f"{stem}_vm", (stem, "vm"), components=[{
            "__type": "CapViewModel", "__guid": guid(stem, "vm", "c"), "__enabled": True, "Flags": 0,
            "Renderer": renderer_ref((stem, "vm", "r"), (stem, "vm", "model")), "FieldOfView": sandbox_fov(c["fov"]),
            "MovementBob": True, "LookInertia": True,
            "AttackSequence": c["attack"], "Attack2Sequence": c["attack2"],
            "IdleSequence": c["idle"], "DrawSequence": c["draw"], "DrawSound": c["sound"],
            **({"MuzzleGameObject": {"_type": "gameobject", "go": guid(stem, "vm", "muzzle")}} if c["vm_muzzle"] else {}),
            **({"MuzzleBone": c["muzzle_bone"]} if c["muzzle_bone"] else {}),
            **({"Hand": {"_type": "gameobject", "go": guid(stem, "vm", "glove")}} if c["glove"] else {})}],
            children=[dict(go("model", (stem, "vm", "model"), *vm_transform(c["vm_offset"]), components=[renderer((stem, "vm", "r"), c["v"])]),
                           Scale="-1,1,1" if c["flip"] else "1,1,1")]
                     + ([go("muzzle", (stem, "vm", "muzzle"), c["vm_muzzle"])] if c["vm_muzzle"] else [])
                     + ([glove(stem)] if c["glove"] else []))
        write_doc(OUT / "models" / f"{stem}_vm.prefab", root)
        vm = f"cap/weapons/models/{stem}_vm.prefab"
    if c["w"]:
        hold, turn, muzzle = wm_transform(c)
        root = go(f"{stem}_wm", (stem, "wm"), components=[{
            "__type": "Sandbox.BaseWeaponModel", "__guid": guid(stem, "wm", "c"), "__enabled": True, "Flags": 0,
            "Renderer": renderer_ref((stem, "wm", "r"), (stem, "wm", "model")),
            **({"MuzzleGameObject": {"_type": "gameobject", "go": guid(stem, "wm", "muzzle")}} if muzzle else {})}],
            children=[go("model", (stem, "wm", "model"), hold, turn, [renderer((stem, "wm", "r"), c["w"])])]
                     + ([go("muzzle", (stem, "wm", "muzzle"), muzzle)] if muzzle else []))
        write_doc(OUT / "models" / f"{stem}_wm.prefab", root)
        wm = f"cap/weapons/models/{stem}_wm.prefab"
    return vm, wm


# file stem, component class, title, description, spawn-menu category, models, preferred slot
WEAPONS = [
    ("zat", "CapZatWeapon", "Zat'nik'tel", "First shot stuns, second kills, third disintegrates.", "Weapon/Stargate", PISTOL, 1),
    ("staff", "CapStaffWeapon", "Staff Weapon", "Goa'uld staff. Primary fires a plasma bolt, secondary opens/closes the head.", "Weapon/Stargate", RIFLE, 2),
    ("ori_staff", "CapOriStaffWeapon", "Ori Staff", "Fires a heavy blue plasma bolt.", "Weapon/Stargate", RIFLE, 2),
    ("asuran_gun", "CapAsuranWeapon", "Asuran Gun", "Fast, light energy bolts.", "Weapon/Stargate", PISTOL, 1),
    ("wraith_stunner", "CapWraithBlasterWeapon", "Wraith Stunner", "Primary: energy bolt. Secondary: stun bolt (10 s).", "Weapon/Stargate", RIFLE, 2),
    ("dexgun", "CapDexGunWeapon", "Ronon's Gun", "Energy pistol. Secondary switches between kill and stun.", "Weapon/Stargate", PISTOL, 1),
    ("p90", "CapP90Weapon", "FN P90", "SGC submachine gun. Secondary aims down sights.", "Weapon/Stargate", SMG, 2, P90),
    ("dagger", "CapDaggerWeapon", "Dagger", "Primary: slash. Secondary: stab.", "Weapon/Stargate", MELEE, 0),
    ("atanik_armband", "CapAtanikArmbandWeapon", "Atanik Armband", "Superhuman punches and 200 armour while worn.", "Weapon/Stargate", HANDS, 0),
    ("wraith_grenade", "CapWraithGrenadeWeapon", "Wraith Grenade", "Primary: throw a grenade. Secondary: drop a proximity mine (Use to take it back).", "Weapon/Stargate", GRENADE, 4),
    ("tac", "CapTacWeapon", "TAC", "Throwable kill/stun/smoke device. Secondary: mode. Primary again: trigger.", "Weapon/Stargate", GRENADE, 4),
    ("wraith_hand", "CapWraithHandWeapon", "Wraith Hand", "Primary: strike. Hold secondary on someone to feed on them.", "Weapon/Stargate", HANDS, 0),
    ("ringcaller", "CapRingCallerWeapon", "Ring Caller", "Primary: call the nearest rings. Secondary: ring address window.", "Weapon/Stargate", TOOL, 3),
    ("hand_device", "CapHandDeviceWeapon", "Goa'uld Hand Device", "Secondary: mode (push, cook brain, call rings, ring dial menu). Primary: use.", "Weapon/Stargate", HANDS, 3),
    ("nox_hands", "CapNoxHandsWeapon", "Nox Hands", "Primary: dial the nearest gate. Hold secondary: heal who you look at.", "Weapon/Stargate", HANDS, 3),
    ("kino_remote", "CapKinoRemoteWeapon", "Kino Remote", "Secondary: mode (fly Kino, dial gate, rings). Primary: use.", "Weapon/Stargate", TOOL, 3),
    ("malp_remote", "CapMalpRemoteWeapon", "MALP Remote", "Primary: control your MALPs. Secondary: release them.", "Weapon/Stargate", TOOL, 3),
    ("jumper_remote", "CapJumperRemoteWeapon", "Jumper Remote", "Primary: cloak (or drop the shield). Use + primary: shield. Secondary: door. Reload: self-destruct.", "Weapon/Stargate", TOOL, 3),
    ("gdo", "CapGdoWeapon", "GDO", "Primary: send your iris code through your open gate. Secondary: type the code.", "Weapon/Stargate", TOOL, 3),
    ("goauld_dhd", "CapGoauldDhdWeapon", "Portable DHD", "Primary on a stargate: place a DHD. Primary again: take it back.", "Weapon/Stargate", TOOL, 3, {"DhdPrefab": {"_type": "gameobject", "prefab": "cap/stargate/goauld_dhd_prop.prefab"}}),
    ("virus", "CapVirusWeapon", "Gate Virus", "Plant the Ancient virus on a stargate. Use on it to take it back.", "Weapon/Stargate", TOOL, 3),
    ("lucian_door_opener", "CapLucianDoorOpenerWeapon", "Lucian Door Opener", "Goes on the locks of a Destiny door, even one in lockdown: Use opens it, hold Use to take it back. Opens and closes CAP's other doors.", "Weapon/Stargate", TOOL, 3),
    ("minidrone_key", "CapMinidroneKeyWeapon", "Minidrone Key", "Fires your minidrone platform at what you look at.", "Weapon/Stargate", TOOL, 3),
    ("personal_shield", "CapPersonalShieldWeapon", "Personal Shield", "Primary: shield on. Secondary: off.", "Weapon/Stargate", HANDS, 5),
    ("sodan_cloak", "CapSodanCloakWeapon", "Sodan Cloak", "Primary: cloak. Secondary: uncloak. Hurts a little over time.", "Weapon/Stargate", HANDS, 5),
    ("adrenaline", "CapAdrenalineWeapon", "Adrenaline", "Single-use boost up to 200 HP. Too much kills.", "Weapon/Stargate", HANDS, 5),
    ("medkit", "CapMedkitWeapon", "Atlantis Medkit", "Primary: heal yourself. Secondary: throw an adrenaline shot.", "Weapon/Stargate", HANDS, 5, {"ShotPrefab": {"_type": "gameobject", "prefab": "cap/weapons/adrenaline.prefab"}}),
    ("lsd", "CapLifeSignsDetectorWeapon", "Life Signs Detector", "Shows players and NPCs around you.", "Weapon/Stargate", TOOL, 5),
]


def guid(*parts):
    return str(uuid.uuid5(uuid.NAMESPACE_URL, "cap_sbox/weapons/" + "/".join(parts)))


CARDS = {"atanik_armband": "atanik_inventory", "nox_hands": "nox_hands", "wraith_hand": "wraith_hands"}


def prefab_ref(path):
    return {"_type": "gameobject", "prefab": path} if path else None


def write_prefab(stem, cls, title, models, slot, extra=None):
    vm, wm = write_cap_models(stem, models) if stem in CAP_MODELS else models
    dropped = None
    w = CAP_MODELS.get(stem, {}).get("w")
    if w:  # what lies on the ground when dropped: the w_ model, with its collision
        dropped = go("standalone_wm", (stem, "dropped"), rot=TO_SOURCE, components=[
            renderer((stem, "dropped", "r"), w, False),
            {"__type": "Sandbox.ModelCollider", "__guid": guid(stem, "dropped", "col"), "__enabled": True,
             "Flags": 0, "Model": w, "Static": False}])
    elif stem in CARDS:  # no model in CAP: its inventory picture on a card, for the spawn menu and the ground
        card = renderer((stem, "dropped", "r"), "models/dev/plane.vmdl", False)
        card["MaterialOverride"] = f"materials/vgui/weapons/{CARDS[stem]}.vmat"
        dropped = go("standalone_wm", (stem, "dropped"), rot="0,0.7071068,0,0.7071068", components=[
            card, {"__type": "Sandbox.BoxCollider", "__guid": guid(stem, "dropped", "col"), "__enabled": True,
                   "Flags": 0, "Center": "0,0,0", "Scale": "100,60,2", "Static": False}])
        dropped["Scale"] = "0.12,0.24,1"
    root = {
        "__guid": guid(stem, "root"),
        "__version": 2,
        "Flags": 0,
        "Name": stem,
        "Position": "0,0,0",
        "Rotation": "0,0,0,1",
        "Scale": "1,1,1",
        "Tags": "cap",
        "Enabled": True,
        "NetworkMode": 2,
        "NetworkFlags": 0,
        "NetworkOrphaned": 0,
        "NetworkTransmit": True,
        "OwnerTransfer": 1,
        "Components": [
            {
                "__type": cls,
                "__guid": guid(stem, "weapon"),
                "__enabled": True,
                "Flags": 0,
                "DisplayName": title,
                "PreferredSlot": slot,
                "ViewModelPrefab": prefab_ref(vm),
                "WorldModelPrefab": prefab_ref(wm),
                **({"DroppedGameObject": {"_type": "gameobject", "go": guid(stem, "dropped")}} if dropped else {}),
                **(extra or {}),
            }
        ]
        # falls when dropped; Sandbox turns it off while the weapon is held
        + ([{"__type": "Sandbox.Rigidbody", "__guid": guid(stem, "body"), "__enabled": True, "Flags": 0,
             "Gravity": True, "MotionEnabled": True, "MassOverride": 4}] if dropped else []),
        "Children": [dropped] if dropped else [],
        "__variables": [],
    }
    doc = {
        "RootObject": root,
        "ResourceVersion": 2,
        "ShowInMenu": False,
        "MenuPath": None,
        "MenuIcon": None,
        "DontBreakAsTemplate": False,
        "__references": [],
        "__version": 2,
    }
    (OUT / f"{stem}.prefab").write_text(json.dumps(doc, indent=2), encoding="utf-8")


def write_sent(stem, title, description, category):
    doc = {
        "Prefab": f"cap/weapons/{stem}.prefab",
        "Title": title,
        "Description": description,
        "Category": category,
        "__references": [],
        "__version": 0,
    }
    (OUT / f"{stem}.sent").write_text(json.dumps(doc, indent=2), encoding="utf-8")


if __name__ == "__main__":
    for stem, cls, title, desc, cat, models, slot, *extra in WEAPONS:
        write_prefab(stem, cls, title, models, slot, extra[0] if extra else None)
        write_sent(stem, title, desc, cat)
    print(f"{len(WEAPONS)} weapons written to {OUT}")
