"""Puts CAP's converted models on the prefabs listed below.

Run after tools/gen_devices.py (which rewrites the device prefabs): python tools/attach_models.py

Each prefab gets a child "model" holding a ModelRenderer, plus a ModelCollider when the model has a collision
(a <model>_phys.fbx next to it). The child is turned -90 degrees around Z: the converted models come out of the
FBX import turned 90 degrees from the Source entity frame (see tools/assets/README.md), so this puts them back
where CAP's Lua offsets expect them. Components skip their placeholder geometry when this child exists
(DeviceParts.HasModel). Re-running replaces the child; GUIDs are derived from the prefab path.

Entities that build or move several parts in code (turrets, rings, ships, DHD keys, gates) are not listed here:
their scripts load the models themselves.
"""
import json, math, os, uuid

ASSETS = os.path.join(os.path.dirname(__file__), "..", "cap_sbox", "Assets")

M = {
    "devices/bombs/directional_nuke": "madman07/directional_nuke/directional_nuke",
    "devices/bombs/naquadah_bomb": "markjaw/gate_buster",
    "devices/bombs/goauld_bomb": "boba_fett/props/goauldbomb/goauldbomb",
    "devices/bombs/lucian_bomb": "boba_fett/props/lucian_bomb/lucian_bomb",
    "devices/bombs/wraith_bomb": "assassin21/wraith_bomb/stunner_bomb",
    "devices/cloaking/jamming_device": "micropro/shield_gen",
    "devices/drones/launcher_drones": "madman07/drone_launcher/drone_launcher",
    "devices/drones/minidrone_platform": "madman07/minidrone_platform/platform",
    "devices/misc/kino": "boba_fett/kino/kino",
    "devices/misc/gravity_controller": "cebt/sga_pwnode",  # gravitycontroller tool list (SpacegatePowernode)
    # CAP spawned these as a model picked in the tool, mostly HL2 props; a CAP model from those lists instead:
    "devices/shields/shield_identifier": "micropro/shield_gen",  # stargate_shield_identifier tool list
    "devices/cloaking/cloaking_generator": "micropro/shield_gen",
    "devices/shields/shield_core_button": "boba_fett/props/buttons/atlantis_button",
    "stargate/mobile_dhd": "zsdaniel/atlantis-dhd/dhd",  # stargate_dhd tool list (MobileDHDModels)
    "devices/weapons/horizon": "iziraider/horizon/horizon",
    "devices/misc/wraith_harvester": "assassin21/wraith_bomb/stunner_bomb",  # CAP: a vase or another HL2 prop; the only Wraith thing we have
    "devices/misc/tollan_disabler": "iziraider/disabler/disabler",
    "devices/misc/apple_core": "assassin21/apple_core/core",
    "devices/misc/asuran_satellite": "iziraider/asuransat/asuran_sat",
    "devices/misc/comstones_stone": "madman07/com_device/stone",
    "devices/misc/comstones_tablet": "madman07/com_device/device",
    "devices/misc/ship_hangar": "iziraider/capbuild/hangar",
    "devices/misc/anti_prior": "madman07/anti_priest/anti_priest",
    "devices/misc/arthur_mantle": "markjaw/merlin_device",
    "devices/misc/call_forwarding_device": "assassin21/dial_device/dial_device",
    "devices/misc/lantean_holo": "markjaw/atlantis_holo/holo",
    "devices/misc/destiny_timer": "iziraider/destinytimer/timer",
    "devices/misc/molecular_construction_device": "markjaw/mcd/mcd",
    "devices/misc/kino_dispenser": "iziraider/kinodispenser/kinodispenser",
    "devices/misc/ancient_control_panel": "iziraider/dakara/console",
    "devices/misc/ancient_obelisk": "zsdaniel/ancient-obelisk/obelisk",
    "devices/misc/sodan_obelisk": "zsdaniel/ancient-obelisk/obelisk",
    "devices/misc/gate_bearing": "iziraider/gatebearing/bearing",
    "devices/misc/floor_chevron": "the_sniper_9/universe/stargate/floorchevron",
    "devices/weapons/staff_weapon_glider": "votekick/s_turret",
    "devices/misc/atlantis_light": "madman07/wall_decoration/decoration1",
    "devices/misc/brazier": "boba_fett/props/brazier",
    "devices/misc/cap_console": "markjaw/atlantis_console/console",
    "devices/misc/cap_doors_contr": "iziraider/destinybutton/destinybutton",
    "devices/misc/control_panel": "madman07/ring_panel/ancient_panel",
    "devices/misc/ramp": "iziraider/ramp1/ramp1",
    "devices/misc/ramp_2": "iziraider/ramp2/ramp2",
    "devices/misc/future_ramp": "markjaw/2010_ramp",
    "devices/misc/goauld_ramp": "boba_fett/ramps/ramp8",
    "devices/misc/icarus_ramp": "zsdaniel/icarus_ramp/icarus_ramp",
    "devices/misc/sgc_ramp": "zup/ramps/sgc_ramp",
    "devices/misc/sgu_ramp": "iziraider/sguramp/sgu_ramp",
    "devices/misc/telchak": "madman07/telchak/telchak",
    "devices/shields/shield_core": "madman07/destiny_emmiter/destiny_emmiter_anim",
    "devices/shields/shield_generator": "micropro/shield_gen",
    "devices/shields/ship_shield_generator": "micropro/shield_gen",
    "devices/shields/tokra_emmiter": "madman07/tokra_shield/generator",
    "devices/shields/tokra_key": "madman07/tokra_shield/controller",
    "devices/weapons/ag_3": "madman07/ag_3/ag_3",
    "devices/weapons/asgard_beam": "madman07/asgard_turret/asgard_turret",
    "devices/weapons/ashen_defence": "madman07/ashen_defence/ashen_defence",
    "devices/weapons/asuran_gate_weapon": "iziraider/gateweapon/gateweapon",
    "devices/weapons/dakara_building": "iziraider/dakara/dakara",
    "devices/weapons/gate_overloader": "pyro_overloader/overloader",
    "devices/weapons/ori_beam_cannon": "madman07/ori_main/ori_main",
    "devices/weapons/ori_satellite": "iziraider/ori_sat/ori_sat",
    "power/asuran_zpm_hub": "pg_props/pg_stargate/pg_asuran_hub",
    "power/naq_gen_mk2": "markjaw/naquadah_generator",
    "power/naquadah_bottle": "sandeno/naquadah_bottle",
    "power/naquadah_generator": "naquada-reactor",
    "power/sgc_zpm_hub": "micropro/zpmslot/zpm_slot",
    "power/tampered_zpm": "pg_props/pg_zpm/pg_zpm",
    "power/zpm_mk3": "pg_props/pg_zpm/pg_zpm",
    "power/zpmhub": "pg_props/pg_zpm/pg_zpm_hub",
    "rings/atlantis_transporter": "tiny/atl_transporter/atl_transporter",
    "rings/ring_panel_ancient": "madman07/ring_panel/ancient_panel",
    "rings/ring_panel_goauld": "madman07/ring_panel/goauld_panel",
    "rings/ring_panel_ori": "zsdaniel/ori-ringpanel/panel",
    "rings/transporter": "boba_fett/props/asgard_console/asgard_console",
    "stargate/goauld_dhd_prop": "boba_fett/portable_dhd/portable_dhd",
    "stargate/supergate_dhd": "madman07/supergate_dhd/supergate_dhd",
}

# Ships: model (+ extra models in the same frame), and where the pilot sits and looks from, in the Source frame
# of the hull (estimated from the model: CAP hides most pilots and flies them from a chase camera). The model's
# collision replaces the prefab's placeholder box colliders.
SHIPS = {
    "vehicles/puddle_jumper": (["iziraider/jumper/jumper"], "120,25,-45", "120,25,-5"),
    "vehicles/dart": (["madman07/wraith_dart/wraith_dart"], "100,0,-15", "100,0,15"),
    "vehicles/death_glider": (["iziraider/deathglider/deathglider"], "40,0,60", "40,0,100"),
    "vehicles/f302": (["madman07/f302/body", "madman07/f302/cocpit"], "140,0,5", "140,0,45"),
    "vehicles/gate_glider": (["iziraider/gateglider/gateglider"], "20,0,-10", "20,0,30"),
    "vehicles/shuttle": (["iziraider/shuttle/shuttle"], "120,0,-50", "120,0,-10"),
    "vehicles/teltak": (["james/teltac/teltac"], "0,0,7", "0,0,47"),  # the pilot's chair is the "pilot" child, see SEATS
    "vehicles/daedalus": (["madman07/daedalus/daedalus"], "1200,0,200", "1200,0,240"),
}

# CAP's SetModelScale (sg_vehicle_dart.lua: 0.65 "so it can go through the gate").
SCALE = {"vehicles/dart": 0.65, "devices/misc/wraith_harvester": 0.5}

# No CAP model (CAP spawns these as HL2/GMod props chosen in its tools): they keep their placeholder geometry.
# (the others CAP spawned as HL2 props use a CAP model from the same tool's list, see M)
NO_CAP_MODEL = ["stargate/iris_computer"]  # its script builds the SGC's monitor

YAW_M90 = "0,0,-0.7071068,0.7071068"

# More chairs on the ships: (x, y, z, yaw) in the Source frame, sitting height included. Whoever presses a ship with
# its pilot aboard takes the first free one (FlightVehicle). CAP: SpawnPassengerSeats / SpawnSeats.
SEATS = {
    "vehicles/puddle_jumper": [(51, -32.5, -40, 0)]
        + [(x, 40 * s, -48, -90 * s) for x in (-60, -95, -132, -165) for s in (-1, 1)],
    "vehicles/shuttle": [(x, 40 * s, -50, -90 * s) for x in (65, 30, -5, -35, -75) for s in (-1, 1)],
    "vehicles/f302": [(99, 0, -4, 0)],
}
# The pilot's chair on a child of its own: a chair on the root would take its passengers for the pilot (GetOccupant looks
# in the children). Its place, and for the ships entered from the chair only (the Tel'tak's cockpit) the box that takes
# the press; the others are pressed anywhere (FlightVehicle).
PILOT = {
    "vehicles/teltak": ((470, -30, 62, 0), "44,44,50"),
    "vehicles/puddle_jumper": ((51, 32.5, -40, 0), None),
    "vehicles/shuttle": ((140, 0, -50, 0), None),
    "vehicles/f302": ((136, 0, -8, 0), None),
}
# Where getting out of those puts you: on the cockpit floor.
EXITS = {"vehicles/teltak": ["420,20,48", "390,-20,48", "360,20,48"]}


def guid(*parts):
    return str(uuid.uuid5(uuid.NAMESPACE_URL, "cap-model/" + "/".join(parts)))


# Models whose scripts play their sequences (SkinnedModelRenderer without an animgraph).
ANIMATED = {"iziraider/jumper/jumper", "james/teltac/teltac", "madman07/f302/cocpit", "madman07/doors/dest_door", "iziraider/dakara/door_main", "markjaw/drone_chair/chair",
            "madman07/destiny_emmiter/destiny_emmiter_anim", "madman07/drone_launcher/drone_launcher", "naquada-reactor",
            "tiny/atl_transporter/atl_transporter", "iziraider/gateweapon/gateweapon", "iziraider/ori_sat/ori_sat", "iziraider/dakara/dakara", "iziraider/dakara/console"}
# Animated parts whose scripts give them their own collision (a .phy hull doesn't follow the animation).
NO_COLLIDER = {"madman07/doors/dest_door", "iziraider/dakara/door_main"}
# Further models that block too (the others only draw).
SOLID = {"markjaw/drone_chair/chair"}
# Prefabs made of several models: the first one as "model", the others (path or (path, position)) under it.
MULTI = {
    "devices/misc/cap_doors_frame": ["madman07/doors/dest_frame", "madman07/doors/dest_door"],
    "devices/misc/dakara_door": ["iziraider/dakara/door_main"],
    # malp.lua SpawnWheels / SpawnCamera offsets, in the model's turned frame: Source (fwd, left, up) -> (-left, fwd, up)
    "devices/misc/malp": ["madjawa/malp/malp", ("madjawa/malp/malpcamstand", "-15,32.5,35.5"), ("madjawa/malp/malpcam", "-15,32.5,35.5")]
        + [("madjawa/malp/malpwheel", f"{x},{y},0") for x in (-25, 25) for y in (-30, 0, 30)],
    "devices/misc/destiny_console": ["iziraider/destiny_dhd/body", ("iziraider/destiny_dhd/screen", "0,0,0.05")]
        + [f"iziraider/destiny_dhd/butt_{b}" for b in ("1", "2", "3", "4", "5", "6", "7", "8", "a", "b", "s1", "s2", "k1", "k2", "k3", "k4", "dhd")],
    "devices/drones/control_chair": ["markjaw/drone_chair/chair_base", ("markjaw/drone_chair/chair", "0,0,15")],
}
# Offsets of the "model" child: door_main is modelled where it sits in the Dakara building (CAP never spawns it
# alone); this stands it on the prefab's origin.
POS = {"devices/bombs/naquadah_bomb": "0,0,25", "devices/misc/dakara_door": "-567.7,-3.6,-212.7"}


def model_child(prefab, model, extras=()):
    path = f"models/{model}.vmdl"
    comps = [{
        "__type": "Sandbox.SkinnedModelRenderer" if model in ANIMATED else "Sandbox.ModelRenderer", "__guid": guid(prefab, "renderer"), "__enabled": True, "Flags": 0,
        "BodyGroups": 18446744073709551615, "CreateAttachments": False, "MaterialGroup": None,
        "MaterialOverride": None, "Model": path, "RenderType": "On", "Tint": "1,1,1,1",
    }]
    if model in ANIMATED:
        comps[0]["UseAnimGraph"] = False
    if model not in NO_COLLIDER and os.path.exists(os.path.join(ASSETS, f"models/{model}_phys.fbx")):
        comps.append({
            "__type": "Sandbox.ModelCollider", "__guid": guid(prefab, "collider"), "__enabled": True, "Flags": 0,
            "IsTrigger": False, "Model": path, "Static": False,
        })
    return {
        "__guid": guid(prefab, "model"), "__version": 2, "Flags": 0, "Name": "model",
        "Position": "0,0,0", "Rotation": YAW_M90, "Scale": "1,1,1", "Tags": "", "Enabled": True,
        "NetworkMode": 2, "NetworkFlags": 0, "NetworkOrphaned": 0, "NetworkTransmit": True, "OwnerTransfer": 1,
        "Components": comps, "Children": [extra_child(prefab, e, i) for i, e in enumerate(extras)],
    }


def extra_child(prefab, model, index=0):
    """A further model in the same (already turned) frame (the F-302 canopy, a door); only those of SOLID block.
    Repeated models (the MALP's wheels) get their index in the GUID."""
    model, pos = model if isinstance(model, tuple) else (model, "0,0,0")
    key = model + (f"#{index}" if model.endswith("wheel") else "")
    return {
        "__guid": guid(prefab, key), "__version": 2, "Flags": 0, "Name": model.split("/")[-1],
        "Position": pos, "Rotation": "0,0,0,1", "Scale": "1,1,1", "Tags": "", "Enabled": True,
        "NetworkMode": 2, "NetworkFlags": 0, "NetworkOrphaned": 0, "NetworkTransmit": True, "OwnerTransfer": 1,
        "Components": [{
            "__type": "Sandbox.SkinnedModelRenderer" if model in ANIMATED else "Sandbox.ModelRenderer",
            "__guid": guid(prefab, key, "renderer"), "__enabled": True, "Flags": 0,
            "BodyGroups": 18446744073709551615, "CreateAttachments": False, "MaterialGroup": None,
            "MaterialOverride": None, "Model": f"models/{model}.vmdl", "RenderType": "On", "Tint": "1,1,1,1",
            **({"UseAnimGraph": False} if model in ANIMATED else {}),
        }] + ([{
            "__type": "Sandbox.ModelCollider", "__guid": guid(prefab, key, "collider"), "__enabled": True, "Flags": 0,
            "IsTrigger": False, "Model": f"models/{model}.vmdl", "Static": False,
        }] if model in SOLID else []),
        "Children": [],
    }


def yaw_rotation(yaw):
    a = math.radians(yaw) / 2
    return f"0,0,{math.sin(a):.7f},{math.cos(a):.7f}"


def node(prefab, name, pos, yaw=0, comps=(), children=()):
    return {
        "__guid": guid(prefab, name), "__version": 2, "Flags": 0, "Name": name.split("/")[-1],
        "Position": pos, "Rotation": yaw_rotation(yaw), "Scale": "1,1,1", "Tags": "", "Enabled": True,
        "NetworkMode": 2, "NetworkFlags": 0, "NetworkOrphaned": 0, "NetworkTransmit": True, "OwnerTransfer": 1,
        "Components": list(comps), "Children": list(children),
    }


def seat(prefab, name, at, exits, title, box=None):
    """A chair of its own on a child, with its "sit" and "eye", leaving by the ship's exits."""
    x, y, z, yaw = at
    chair = {
        "__type": "Sandbox.BaseChair", "__guid": guid(prefab, name, "chair"), "__enabled": True, "Flags": 0,
        "SeatPosition": {"_type": "gameobject", "go": guid(prefab, name + "/sit")},
        "EyePosition": {"_type": "gameobject", "go": guid(prefab, name + "/eye")},
        "ExitPoints": exits, "PitchRange": "-89,89", "YawRange": "-180,180", "SitPose": "Chair", "SitHeight": 0,
        "TooltipTitle": title, "TooltipIcon": "airline_seat_recline_normal", "TooltipDescription": "",
    }
    comps = [chair]
    if box:
        comps.append({"__type": "Sandbox.BoxCollider", "__guid": guid(prefab, name, "box"), "__enabled": True, "Flags": 0,
                      "Center": "0,0,15", "Scale": box, "IsTrigger": False, "Static": False})
    return node(prefab, name, f"{x},{y},{z}", yaw, comps, [node(prefab, name + "/sit", "0,0,0"), node(prefab, name + "/eye", "0,0,40")])


def add_seats(prefab, root):
    root["Children"] = [c for c in root["Children"] if not (c["Name"].startswith("seat_") or c["Name"] == "pilot")]
    own = next((c for c in root["Components"] if c["__type"] == "Sandbox.BaseChair"), None)
    exits = own["ExitPoints"] if own else [{"_type": "gameobject", "go": c["__guid"]} for e in root["Children"] if e["Name"] == "exit" for c in e["Children"]]
    for i, at in enumerate(SEATS.get(prefab, [])):
        root["Children"].append(seat(prefab, f"seat_{i + 1}", at, exits, "Passenger seat"))
    for e in root["Children"]:
        if e["Name"] == "exit" and prefab in EXITS:
            for c, pos in zip(e["Children"], EXITS[prefab]):
                c["Position"] = pos
    if prefab in PILOT:
        at, box = PILOT[prefab]
        root["Children"].append(seat(prefab, "pilot", at, exits, "Pilot", box))
        root["Components"] = [c for c in root["Components"] if c["__type"] != "Sandbox.BaseChair"]


def attach(prefab, models, ship=None):
    p = os.path.join(ASSETS, "cap", prefab + ".prefab")
    d = json.load(open(p, encoding="utf-8"))
    root = d["RootObject"]
    child = model_child(prefab, models[0], models[1:])
    if prefab in POS:
        child["Position"] = POS[prefab]
    if prefab in SCALE:
        child["Scale"] = ",".join([str(SCALE[prefab])] * 3)
    root["Children"] = [c for c in root.get("Children", []) if c.get("Name") != "model"] + [child]
    if ship:
        sit, eye = ship
        root["Components"] = [c for c in root["Components"] if c["__type"] != "Sandbox.BoxCollider"]
        for c in root["Components"]:
            if "PlaceholderHull" in c or c["__type"] in ("CapPuddleJumper", "CapF302", "CapDeathGlider", "CapGateGlider", "CapDart", "CapShuttle", "CapTeltak", "CapDaedalus"):
                c["PlaceholderHull"] = False
        for c in root["Children"]:
            if c["Name"] == "sit":
                c["Position"] = sit
            elif c["Name"] == "eye":
                c["Position"] = eye
        add_seats(prefab, root)
    with open(p, "w", encoding="utf-8", newline="\n") as f:
        json.dump(d, f, indent=2)


def main():
    jobs = [(prefab, [model], None) for prefab, model in M.items()] + [(p, ms, None) for p, ms in MULTI.items()] + [(p, ms, (sit, eye)) for p, (ms, sit, eye) in SHIPS.items()]
    missing = []
    for prefab, models, ship in jobs:
        names = [m[0] if isinstance(m, tuple) else m for m in models]
        gone = [m for m in names if not os.path.exists(os.path.join(ASSETS, f"models/{m}.vmdl"))]
        if gone:
            missing += gone
            continue
        attach(prefab, models, ship)
    print(f"{len(jobs) - len(missing)} prefabs updated")
    for m in missing:
        print("not converted:", m)


if __name__ == "__main__":
    main()
