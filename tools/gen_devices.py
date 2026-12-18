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
    # ---- 3. Drones and the control chair
    ("drones", "launcher_drones", "DroneLauncher", "Drone Launcher", "Ancient drone launcher. Use it to fire a salvo where you look, or wire Launch/Lock/X/Y/Z.", {}),
    ("drones", "minidrone_platform", "DroneLauncher", "Minidrone Platform", "Small drone platform: weaker, smaller drones.", {"MaxDrones": 6, "DroneDamage": 40, "DroneRadius": 80, "DroneScale": 0.5, "DroneSpeed": 3000, "Salvo": 2}),
    ("drones", "control_chair", "ControlChair", "Control Chair", "Sit, look at a target, primary fire to launch drones, secondary fire to detonate them.", "CHAIR"),
]


def guid(*parts):
    return str(uuid.uuid5(uuid.NAMESPACE_URL, "cap/devices/" + "/".join(parts)))


def child(folder, name, cname, pos):
    return {"__guid": guid(folder, name, cname), "__version": 2, "Flags": 0, "Name": cname,
            "Position": pos, "Rotation": "0,0,0,1", "Scale": "1,1,1", "Tags": "", "Enabled": True,
            "NetworkMode": 2, "NetworkFlags": 0, "NetworkOrphaned": 0, "NetworkTransmit": True,
            "OwnerTransfer": 1, "Components": [], "Children": []}


def go_ref(folder, name, cname):
    return {"_type": "gameobject", "go": guid(folder, name, cname)}


def chair(folder, name, seat, eye, exit_):
    """An engine BaseChair with seat/eye/exit child objects (see the sandbox kickstool prefab)."""
    return {"_children": [("sit", seat), ("eye", eye), ("exit", exit_)],
            "_extra": [{"__type": "Sandbox.BaseChair", "SeatPosition": go_ref(folder, name, "sit"),
                        "EyePosition": go_ref(folder, name, "eye"), "ExitPoints": [go_ref(folder, name, "exit")],
                        "PitchRange": "-90,70", "YawRange": "-180,180", "SitPose": "Chair", "SitHeight": 0.2,
                        "TooltipTitle": "Sit", "TooltipIcon": "airline_seat_recline_normal", "TooltipDescription": ""}]}


def prefab(folder, name, comp, props):
    props = dict(props)
    children = [child(folder, name, n, p) for n, p in props.pop("_children", [])]
    extra = props.pop("_extra", [])
    c = {"__type": comp, "__guid": guid(folder, name, "c"), "__enabled": True, "Flags": 0}
    c.update(props)
    comps = [c] + [dict({"__guid": guid(folder, name, "x%d" % i), "__enabled": True, "Flags": 0}, **x) for i, x in enumerate(extra)]
    return {
        "RootObject": {
            "__guid": guid(folder, name), "__version": 2, "Flags": 0, "Name": name,
            "Position": "0,0,0", "Rotation": "0,0,0,1", "Scale": "1,1,1", "Tags": "cap",
            "Enabled": True, "NetworkMode": 2, "NetworkFlags": 0, "NetworkOrphaned": 0,
            "NetworkTransmit": True, "OwnerTransfer": 1, "Components": comps, "Children": children,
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
    if props == "CHAIR":
        props = chair(folder, name, "0,0,28", "0,0,64", "50,0,4")
    base = os.path.join(ROOT, folder, name)
    write(base + ".prefab", prefab(folder, name, comp, props))
    write(base + ".sent", {"Prefab": f"cap/devices/{folder}/{name}.prefab", "Title": title,
                           "Description": desc, "Category": "Stargate", "__references": [], "__version": 0})
print(f"{len(D)} entities written")
