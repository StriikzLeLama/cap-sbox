"""Generate the .prefab and .sent of every CAP weapon in cap_sbox/Assets/cap/weapons/.

Run: python tools/gen_weapon_prefabs.py   (idempotent: GUIDs are derived from the file name)

View and world models borrow Sandbox's own weapons as placeholders until the assets session converts
CAP's models; swap the paths in WEAPONS when they exist.
"""
import json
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
    "AttackSound": {"Path": "weapons/mp5/sounds/mp5_shoot.sound"},
    "DryFireSound": {"Path": "sounds/dry_fire.sound"},
    "PrimaryAmmoType": {"Path": "ammo/9mm.ammo"},
    "UsesAmmo": True,
    "ClipMaxSize": 50,
    "StartingAmmo": 300,
    "ReloadTime": 2.0,
    "Ballistics": {"Damage": 20, "Pellets": 1, "Range": 8192, "Radius": 1, "Force": 300,
                   "SpreadBase": "0.15,0.15", "SpreadGrowth": "1.2,1.2", "SpreadRecovery": 0.2},
}

# file stem, component class, title, description, spawn-menu category, models, preferred slot
WEAPONS = [
    ("zat", "ZatWeapon", "Zat'nik'tel", "First shot stuns, second kills, third disintegrates.", "Weapon/CAP", PISTOL, 1),
    ("staff", "StaffWeapon", "Staff Weapon", "Goa'uld staff. Primary fires a plasma bolt, secondary opens/closes the head.", "Weapon/CAP", RIFLE, 2),
    ("ori_staff", "OriStaffWeapon", "Ori Staff", "Fires a heavy blue plasma bolt.", "Weapon/CAP", RIFLE, 2),
    ("asuran_gun", "AsuranWeapon", "Asuran Gun", "Fast, light energy bolts.", "Weapon/CAP", PISTOL, 1),
    ("wraith_stunner", "WraithBlasterWeapon", "Wraith Stunner", "Primary: energy bolt. Secondary: stun bolt (10 s).", "Weapon/CAP", RIFLE, 2),
    ("dexgun", "DexGunWeapon", "Ronon's Gun", "Energy pistol. Secondary switches between kill and stun.", "Weapon/CAP", PISTOL, 1),
    ("p90", "P90Weapon", "FN P90", "SGC submachine gun. Secondary aims down sights.", "Weapon/CAP", SMG, 2, P90),
    ("dagger", "DaggerWeapon", "Dagger", "Primary: slash. Secondary: stab.", "Weapon/Melee", MELEE, 0),
    ("atanik_armband", "AtanikArmbandWeapon", "Atanik Armband", "Superhuman punches and 200 armour while worn.", "Weapon/Melee", HANDS, 0),
    ("wraith_grenade", "WraithGrenadeWeapon", "Wraith Grenade", "Primary: throw a grenade. Secondary: drop a proximity mine (Use to take it back).", "Weapon/CAP", GRENADE, 4),
    ("tac", "TacWeapon", "TAC", "Throwable kill/stun/smoke device. Secondary: mode. Primary again: trigger.", "Weapon/CAP", GRENADE, 4),
    ("wraith_hand", "WraithHandWeapon", "Wraith Hand", "Primary: strike. Hold secondary on someone to feed on them.", "Weapon/Melee", HANDS, 0),
    ("ringcaller", "RingCallerWeapon", "Ring Caller", "Primary: call the nearest rings. Secondary: ring address window.", "Weapon/Utility", TOOL, 3),
    ("hand_device", "HandDeviceWeapon", "Goa'uld Hand Device", "Secondary: mode (push, kill beam, call rings, ring window). Primary: use.", "Weapon/CAP", HANDS, 3),
    ("nox_hands", "NoxHandsWeapon", "Nox Hands", "Primary: dial the nearest gate. Hold secondary: heal who you look at.", "Weapon/Utility", HANDS, 3),
    ("kino_remote", "KinoRemoteWeapon", "Kino Remote", "Secondary: mode (fly Kino, dial gate, rings). Primary: use.", "Weapon/Utility", TOOL, 3),
    ("malp_remote", "MalpRemoteWeapon", "MALP Remote", "Primary: control your MALPs. Secondary: release them.", "Weapon/Utility", TOOL, 3),
    ("jumper_remote", "JumperRemoteWeapon", "Jumper Remote", "Primary: shield/cloak. Secondary: door. Reload: self-destruct.", "Weapon/Utility", TOOL, 3),
    ("gdo", "GdoWeapon", "GDO", "Sends your iris code (console: cap_gdo_code) through your open gate.", "Weapon/Utility", TOOL, 3),
    ("goauld_dhd", "GoauldDhdWeapon", "Portable DHD", "Primary on a stargate: place a DHD. Primary again: take it back.", "Weapon/Utility", TOOL, 3),
    ("virus", "VirusWeapon", "Gate Virus", "Plant the Ancient virus on a stargate. Use on it to take it back.", "Weapon/Utility", TOOL, 3),
    ("lucian_door_opener", "LucianDoorOpenerWeapon", "Lucian Door Opener", "Opens or closes the CAP door you look at.", "Weapon/Utility", TOOL, 3),
    ("minidrone_key", "MinidroneKeyWeapon", "Minidrone Key", "Fires your minidrone platform at what you look at.", "Weapon/Utility", TOOL, 3),
    ("personal_shield", "PersonalShieldWeapon", "Personal Shield", "Primary: shield on. Secondary: off.", "Weapon/Utility", HANDS, 5),
    ("sodan_cloak", "SodanCloakWeapon", "Sodan Cloak", "Primary: cloak. Secondary: uncloak. Hurts a little over time.", "Weapon/Utility", HANDS, 5),
    ("adrenaline", "AdrenalineWeapon", "Adrenaline", "Single-use boost up to 200 HP. Too much kills.", "Weapon/Utility", HANDS, 5),
    ("medkit", "MedkitWeapon", "Atlantis Medkit", "Primary: heal yourself. Secondary: give an adrenaline shot.", "Weapon/Utility", HANDS, 5),
    ("lsd", "LifeSignsDetectorWeapon", "Life Signs Detector", "Shows players and NPCs around you.", "Weapon/Utility", TOOL, 5),
]


def guid(*parts):
    return str(uuid.uuid5(uuid.NAMESPACE_URL, "cap_sbox/weapons/" + "/".join(parts)))


def prefab_ref(path):
    return {"_type": "gameobject", "prefab": path} if path else None


def write_prefab(stem, cls, title, models, slot, extra=None):
    vm, wm = models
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
                **(extra or {}),
            }
        ],
        "Children": [],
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
