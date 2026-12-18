"""Generates the .prefab + .sent files of cap/devices/ from the table below.

Run: python tools/gen_devices.py   (rewrites only the files listed; GUIDs are derived from the name, so
re-running gives the same files). Each row: folder, file name, component class, title, description,
extra component properties.
"""
import json, os, uuid

ROOT = os.path.join(os.path.dirname(__file__), "..", "cap_sbox", "Assets", "cap", "devices")

D = [
    # ---- 1. Shields
    ("shields", "shield_generator", "CapShield", "Shield Generator", "Energy bubble. Press to engage. Size, strength level, frequency and containment in the C menu.", {}),
    ("shields", "shield_core", "CapShield", "Shield Core", "Large ellipsoid city shield (Atlantis style). Pair with a Shield Button.", {"Size": "600,600,300", "StrengthLevel": 2, "ShieldColor": "0.55,0.75,1,1"}),
    ("shields", "shield_core_button", "ShieldButton", "Shield Core Button", "Switches the nearest shield or shield core.", {}),
    ("shields", "ship_shield_generator", "CapShield", "Ship Shield Generator", "Ship shield: weld it to a hull. Moving shields are weaker than stationary ones.", {"Size": "400,250,150", "ShieldColor": "0.5,0.85,1,1"}),
    ("shields", "shield_identifier", "ShieldIdentifier", "Shield Identifier", "Lets its carrier (and what it is mounted on) through shields on the same frequency.", {}),
    ("shields", "tokra_emmiter", "TokraEmitter", "Tok'ra Shield Emitter", "Spawn two close together, then use a Tok'ra Key to raise the wall between them.", {}),
    ("shields", "tokra_key", "TokraKey", "Tok'ra Shield Key", "Raises or lowers the Tok'ra shields within 1000 units.", {}),
    # ---- 2. Cloaking and jamming
    ("cloaking", "cloaking_generator", "CapCloak", "Cloaking Generator", "Hides itself and everything in its field from anyone outside it. Size in the C menu.", {}),
    ("cloaking", "jamming_device", "JammingDevice", "Jamming Device", "Blocks rings, transporters and beaming in its radius.", {}),
]


def guid(*parts):
    return str(uuid.uuid5(uuid.NAMESPACE_URL, "cap/devices/" + "/".join(parts)))


def prefab(folder, name, comp, props):
    c = {"__type": comp, "__guid": guid(folder, name, "c"), "__enabled": True, "Flags": 0}
    c.update(props)
    return {
        "RootObject": {
            "__guid": guid(folder, name), "__version": 2, "Flags": 0, "Name": name,
            "Position": "0,0,0", "Rotation": "0,0,0,1", "Scale": "1,1,1", "Tags": "cap",
            "Enabled": True, "NetworkMode": 2, "NetworkFlags": 0, "NetworkOrphaned": 0,
            "NetworkTransmit": True, "OwnerTransfer": 1, "Components": [c], "Children": [],
            "__variables": [],
        },
        "ResourceVersion": 2, "ShowInMenu": False, "MenuPath": None, "MenuIcon": None,
        "DontBreakAsTemplate": False, "__references": [], "__version": 2,
    }


def write(path, data):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "w", encoding="utf-8", newline="\n") as f:
        json.dump(data, f, indent=2)


for folder, name, comp, title, desc, props in D:
    base = os.path.join(ROOT, folder, name)
    write(base + ".prefab", prefab(folder, name, comp, props))
    write(base + ".sent", {"Prefab": f"cap/devices/{folder}/{name}.prefab", "Title": title,
                           "Description": desc, "Category": "Stargate", "__references": [], "__version": 0})
print(f"{len(D)} entities written")
