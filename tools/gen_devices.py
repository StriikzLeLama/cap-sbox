"""Generates the .prefab + .sent files of cap/devices/ from the table below.

Run: python tools/gen_devices.py   (rewrites only the files listed, then runs attach_models.py; GUIDs are derived from the name, so
re-running gives the same files). Each row: folder, file name, component class, title, description,
extra component properties.
"""
import json, os, uuid

ROOT = os.path.join(os.path.dirname(__file__), "..", "cap_sbox", "Assets", "cap", "devices")

D = [
    # ---- 1. Shields
    ("shields", "shield_generator", "CapShield", "Shield Generator", "Energy bubble. Press to engage. Size, strength level, frequency and containment in the C menu.", {}),
    ("shields", "shield_core", "CapShield", "Shield Core", "The Destiny emitter. Use it for its options: size, angle, position, shape, colour and strength of the bubble.", {"IsCore": True, "ConsumeMultiplier": 100, "Size": "600,600,300", "StrengthLevel": 2, "ShieldColor": "0.55,0.75,1,1"}),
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
    ("drones", "minidrone_platform", "DroneLauncher", "Minidrone Platform", "Use gives you its key; the key's primary fires small drones that follow your eyes.", {"Mini": True, "MaxDrones": 40, "DroneDamage": 75, "DroneRadius": 50, "DroneScale": 1, "DroneSpeed": 1000, "DroneRange": 10000, "LaunchInterval": 0.15, "Salvo": 1}),
    ("drones", "control_chair", "ControlChair", "Control Chair", "Sit, look at a target, primary fire to launch drones, secondary fire to detonate them.", "CHAIR"),
    # ---- 4. Bombs and big weapons
    # From the Lua: staff delay 0.4, railgun/shiprail/daedalus damage 10, 302 turret 60, 302 missile 150/200,
    # Ori satellite and AG-3 recharge 60 s. Every other fire interval, damage, radius, speed and charge time is a
    # tuning guess (CAP turrets fire energy_pulse/beam entities whose numbers depend on the shot size).
    ("bombs", "naquadah_bomb", "DeviceBomb", "Naquadah Bomb", "Press to arm (10 s). Destroys everything within its yield that no shield covers.", {"Kind": "Nuke", "Yield": 1500, "Timer": 10, "Color": "0.35,0.5,0.35,1"}),
    ("bombs", "gate_nuke", "DeviceBomb", "Gate Nuke", "Mark IX style nuke: a bigger naquadah blast. Press to arm.", {"Kind": "Nuke", "Yield": 3000, "Timer": 15, "Color": "0.5,0.5,0.3,1"}),
    ("bombs", "directional_nuke", "DeviceBomb", "Shaped Charge", "Directional charge: blasts forward. Press to arm.", {"Kind": "Explosive", "Timer": 10, "Color": "0.4,0.4,0.35,1"}),
    ("bombs", "wraith_bomb", "DeviceBomb", "Wraith Stun Bomb", "Stuns and knocks back the living around it. Press to arm.", {"Kind": "Stun", "Yield": 300, "Timer": 5, "Color": "0.3,0.4,0.3,1"}),
    ("bombs", "tac_bomb", "DeviceBomb", "Tac", "Ancient tac: once activated, shoots nearby players.", {"Kind": "Tac", "Color": "0.7,0.7,0.6,1"}),
    ("weapons", "ori_beam_cannon", "CapBeamWeapon", "Ori Beam Cannon", "Charges, then fires a killing beam. Use fires where you look; a nearby seat aims it.", {}),
    ("weapons", "ori_satellite", "CapBeamWeapon", "Ori Satellite", "Huge Ori beam weapon with its own shield (Shield signal).", {"ChargeTime": 60, "Scale": 2, "Width": 60,
        "_extra": [{"__type": "CapShield", "Size": "300,300,300", "DrawGenerator": False, "DisableUse": True, "ShieldColor": "1,0.85,0.5,1"}]}),
    ("weapons", "asuran_gate_weapon", "GateBeamWeapon", "Asuran Gate Weapon", "Face it at a stargate, arm it, dial out: the beam comes out of the other gate.", {}),
    ("weapons", "gate_overloader", "GateBeamWeapon", "Gate Overloader", "Face it at a stargate, arm it, dial out: the other gate overloads and explodes.", {"Overloader": True, "BeamColor": "1,0.4,0.2,1"}),
    ("weapons", "dakara_building", "DakaraWeapon", "Dakara Weapon", "Press to fire a wave out of this building and every stargate. Targets in the C menu.", {}),
    ("weapons", "staff_stationary", "CapTurret", "Stationary Staff Weapon", "Goa'uld staff cannon. Wire Fire/X/Y/Z or sit nearby to aim.", {"ShootSound": "pulse_weapon/staff_weapon.mp3", "HasHead": True, "StandModel": "models/iziraider/staffweapon/stand.vmdl", "TurnModel": "models/iziraider/staffweapon/socket.vmdl", "BarrelModel": "models/iziraider/staffweapon/weapon.vmdl", "BarrelPositions": ["-16,0,49"], "BarrelModelOffset": "16,0,-49", "Mode": "Bolt", "Damage": 50, "BlastRadius": 60, "FireInterval": 0.4, "BoltSpeed": 4000, "BoltColor": "1,0.6,0.2,1"}),
    ("weapons", "stationary_railgun", "CapTurret", "Stationary Railgun", "Tau'ri railgun. Sit on it to aim and fire.", {"ShotShake": "2,0.5,800", "ShootSound": "weapons/railgun_shoot.wav", "TurnYaw": 180, "Lift": 13, "SeatOffset": "18.5,-33,44", "SeatEyeOffset": "21.4,-33,88", "StandModel": "models/madman07/railgun/stand.vmdl", "TurnModel": "models/madman07/railgun/turn.vmdl", "BarrelModel": "models/madman07/railgun/cann.vmdl", "BarrelPositions": ["-11.5,0.61,48.44"], "Mode": "Hitscan", "Damage": 10, "FireInterval": 0.08, "BoltColor": "1,0.9,0.5,1"}),
    ("weapons", "302turret", "CapTurret", "302 Turret", "F-302 gun (invisible in CAP; shown with CAP's .60 cal).", {"ShootSound": "f302/f302_railgun.wav", "StandModel": "models/pg_props/pg_weapons/pg_60cal_gun.vmdl", "Lift": 29, "Mode": "Hitscan", "Damage": 60, "FireInterval": 0.1, "Scale": 0.6, "BoltColor": "1,0.9,0.5,1"}),
    ("weapons", "302missile", "CapTurret", "302 Missile Pod", "Fires homing F-302 missiles (Lock + X/Y/Z to guide them).", {"Mode": "Missile", "Damage": 150, "BlastRadius": 200, "FireInterval": 1, "BoltSpeed": 4000, "Scale": 0.7}),
    ("weapons", "sg_turret_destmain", "CapTurret", "Destiny Main Weapon", "Destiny's main gun.", {"ShotShake": "2,1,1500", "ShootSound": "weapons/dest_main_cannon.wav", "TurnYaw": 180, "StandModel": "models/madman07/main_weapon/main_stand.vmdl", "TurnModel": "models/madman07/main_weapon/main_turn.vmdl", "BarrelModel": "models/madman07/main_weapon/big_barrel.vmdl", "TurnPos": "0,0,17", "BarrelPositions": ["-20,0,70"], "Mode": "Bolt", "Damage": 400, "BlastRadius": 300, "FireInterval": 3, "BoltSpeed": 6000, "Scale": 3, "BoltColor": "0.8,0.9,1,1"}),
    ("weapons", "sg_turret_destmed", "CapTurret", "Destiny Medium Turret", "Destiny medium turret.", {"ShotShake": "2,1,1000", "ShootSound": "weapons/dest_single.wav", "BarrelYaw": 180, "StandModel": "models/madman07/middle_cannon/middle_stand.vmdl", "TurnModel": "models/madman07/middle_cannon/middle_turn.vmdl", "BarrelModel": "models/madman07/middle_cannon/middle_cann.vmdl", "TurnPos": "0,0,4.75", "BarrelPositions": ["0,20,20", "0,0,32", "0,-20,20"], "Mode": "Bolt", "Damage": 150, "BlastRadius": 150, "FireInterval": 1, "BoltSpeed": 5000, "Scale": 2, "BoltColor": "0.8,0.9,1,1"}),
    ("weapons", "sg_turret_destsmall", "CapTurret", "Destiny Small Turret", "Destiny small turret.", {"ShotShake": "2,1,700", "ShootSound": "weapons/dest_single.wav", "StandModel": "models/madman07/small_cannon/small_stand.vmdl", "TurnModel": "models/madman07/small_cannon/small_turn.vmdl", "BarrelModel": "models/madman07/small_cannon/small_cann.vmdl", "TurnPos": "0,0,6.5", "BarrelPositions": ["0,0,16.5"], "Mode": "Bolt", "Damage": 60, "BlastRadius": 80, "FireInterval": 0.3, "BoltSpeed": 5000, "Scale": 1.2, "BoltColor": "0.8,0.9,1,1"}),
    ("weapons", "sg_turret_shiprail", "CapTurret", "Ship Railgun", "Ship-mounted railgun.", {"ShotShake": "1,0.5,500", "ShootSound": "weapons/railgun_shoot.wav", "StandModel": "models/madman07/ship_rail/ship_stand.vmdl", "TurnModel": "models/madman07/ship_rail/ship_turn.vmdl", "BarrelModel": "models/madman07/ship_rail/ship_cann.vmdl", "TurnPos": "0,0,22.75", "BarrelPositions": ["0,0,16.5"], "Mode": "Hitscan", "Damage": 10, "FireInterval": 0.05, "Scale": 1.5, "BoltColor": "1,0.9,0.5,1"}),
    ("weapons", "sg_turret_tollan", "CapTurret", "Tollan Ion Cannon", "Tollan ion cannon.", {"ShootSound": "weapons/tollana_fire.wav", "StandModel": "models/iziraider/ioncannon/ioncannon_stand.vmdl", "TurnModel": "models/iziraider/ioncannon/ioncannon_turn.vmdl", "BarrelModel": "models/iziraider/ioncannon/ioncannon_cann.vmdl", "TurnPos": "0,0,22.5", "BarrelPositions": ["0,0,125"], "Mode": "Bolt", "Damage": 300, "BlastRadius": 200, "FireInterval": 2, "BoltSpeed": 5000, "Scale": 1.5, "BoltColor": "0.4,0.6,1,1"}),
    ("weapons", "sg_turret_daedalus", "CapTurret", "Daedalus Turret", "Daedalus railgun turret.", {"ShotShake": "1,0.5,500", "ShootSound": "weapons/railgun_shoot.wav", "StandModel": "models/madman07/daedalus/turret.vmdl", "Mode": "Hitscan", "Damage": 10, "FireInterval": 0.06, "Scale": 1.5, "BoltColor": "1,0.9,0.5,1"}),
    ("weapons", "asgard_beam", "CapBeamWeapon", "Asgard Beam Weapon", "Asgard plasma beam turret.", {"ChargeTime": 3, "BeamColor": "0.5,0.7,1,1", "Width": 16}),
    ("weapons", "ag_3", "CapBeamWeapon", "AG-3 Satellite", "Asgard weapons platform.", {"ChargeTime": 60, "Scale": 2, "Width": 40, "BeamColor": "0.6,0.8,1,1"}),
    ("weapons", "ashen_defence", "CapBeamWeapon", "Ashen Defence System", "Aschen defence satellite.", {"ChargeTime": 15, "Scale": 1.5, "Width": 30, "BeamColor": "0.6,1,0.6,1"}),
    # ---- 5. Props and small devices
    ("misc", "malp", "Malp", "MALP", "Mobile Analytic Laboratory Probe. Take control with the MALP remote: drive with WASD, aim the camera with the mouse, Use to let go.",
        {"CameraHead": {"_type": "gameobject", "go": str(uuid.uuid5(uuid.NAMESPACE_URL, "cap-model/devices/misc/malp/madjawa/malp/malpcam"))}}),
    ("misc", "gravity_controller", "GravityController", "Gravity Controller", "Weld it to a contraption and press it: gravity off for everything welded to it, airbrake, and hover mode (Wire).", {}),
    ("misc", "kino", "Kino", "Kino", "Flying camera. Fly it with the Kino remote: WASD along the view, jump/duck, sprint, Use to let go.", {}),
    ("misc", "kino_dispenser", "KinoDispenser", "Kino Dispenser", "Press to release a Kino (6 per player).",
        {"KinoPrefab": {"_type": "gameobject", "prefab": "cap/devices/misc/kino.prefab"}}),
    ("misc", "anti_prior", "AntiPrior", "Anti-Prior Device", "Press to switch on: nobody but you can noclip within 800 units.", {}),
    ("misc", "arthur_mantle", "ArthurMantle", "Arthur's Mantle", "Press to cloak yourself out of phase; press again to come back.", {}),
    ("misc", "call_forwarding_device", "CallForwardingDevice", "Call Forwarding Device", "Put it by a gate and switch it on: people dialling in bounce back.", {}),
    ("misc", "lantean_holo", "LanteanHolo", "Lantean Hologram", "Stand at it to show the star map.", {}),
    ("misc", "destiny_timer", "DestinyTimer", "Destiny Timer", "Counts down when the nearest gate opens and closes it at zero. Press to start/stop; time in the C menu.", {}),
    ("misc", "molecular_construction_device", "MolecularConstructionDevice", "Molecular Construction Device", "Press to build the item picked in the C menu (ZPM, generators, shield, cloak...).",
        {"Items": [{"_type": "gameobject", "prefab": "cap/power/zpm_mk3.prefab"}, {"_type": "gameobject", "prefab": "cap/power/naquadah_generator.prefab"}, {"_type": "gameobject", "prefab": "cap/power/naquadah_bottle.prefab"}, {"_type": "gameobject", "prefab": "cap/devices/misc/telchak.prefab"}, {"_type": "gameobject", "prefab": "cap/devices/misc/arthur_mantle.prefab"}, {"_type": "gameobject", "prefab": "cap/devices/shields/shield_generator.prefab"}, {"_type": "gameobject", "prefab": "cap/devices/cloaking/cloaking_generator.prefab"}, {"_type": "gameobject", "prefab": "cap/devices/cloaking/jamming_device.prefab"}]}),
    ("misc", "destiny_console", "DestinyConsole", "Destiny Console", "Buttons 1-8 toggle, A/B pulse, Screen 1/2 change page, Kino 1-4 fly your Kinos, DHD dials the nearest gate. Labels and alarm in the C menu.", {}),
    ("misc", "ship_hangar", "ShipHangar", "Ship Hangar", "Big hangar. Its panel picks and spawns a ship (F-302, Jumper, gliders, Dart); the red buttons open the doors.", {"Ships": [{"_type": "gameobject", "prefab": "cap/vehicles/f302.prefab"}, {"_type": "gameobject", "prefab": "cap/vehicles/puddle_jumper.prefab"}, {"_type": "gameobject", "prefab": "cap/vehicles/death_glider.prefab"}, {"_type": "gameobject", "prefab": "cap/vehicles/gate_glider.prefab"}, {"_type": "gameobject", "prefab": "cap/vehicles/dart.prefab"}]}),
    ("misc", "comstones_stone", "ComStone", "Communication Stone", "Use it to imprint yourself. Lay it on a tablet: you swap bodies with whoever's stone lies on a tablet of the same channel.", {}),
    ("misc", "comstones_tablet", "ComTablet", "Communication Tablet", "Holds communication stones. Set its channel (1-10) in the C menu.", {}),
    ("misc", "asuran_satellite", "AsuranSatellite", "Asuran Satellite", "Flying Atlantis gate. Fly it with the MALP remote: the gate aims where you look, R jumps through hyperspace, F raises the shield.", {"GatePrefab": {"_type": "gameobject", "prefab": "cap/stargate/stargate_atlantis.prefab"}}),
    ("misc", "apple_core", "AppleCore", "Apple Core", "The Destiny's core pillar, with its console.", {"ConsolePrefab": {"_type": "gameobject", "prefab": "cap/devices/misc/destiny_console.prefab"}}),
    ("misc", "tollan_disabler", "TollanDisabler", "Tollan Disabler", "While on, players inside its sphere can only hold tools (physgun, toolgun, remotes...). Size and immunity in the C menu.", {}),
    ("misc", "sgc_monitor", "SgcMonitor", "SGC Monitor", "Shows the nearest stargate: dialing computer, gate data, address book. Use to change screen.", {}),
    ("misc", "wraith_harvester", "WraithHarvester", "Wraith Harvester", "Culling beam: Use to start it, it takes props and players under it; Use again to stop, then to let them out.", {}),
    ("weapons", "horizon", "Horizon", "Horizon", "Ancient weapons platform. Use: the covers come off. Use again: six naquadah warheads go where you look, four decoys elsewhere. Engine signal input flies it forward.", {}),
    ("misc", "ramp", "CapRamp", "Ramp", "Gate ramp.", {"HasGateSlot": True, "GateOffset": "-240,0,128", "HasDhdSlot": True, "DhdOffset": "300,0,5", "DhdAngles": "15,0,0"}),
    ("misc", "ramp_2", "CapRamp", "Ramp 2", "Gate ramp, wide.", {"Size": "220,200,60", "HasGateSlot": True, "GateOffset": "-270,0,138", "HasDhdSlot": True, "DhdOffset": "318,0,30", "DhdAngles": "15,180,0"}),
    ("misc", "future_ramp", "CapRamp", "2010 Ramp", "Futuristic gate ramp.", {"Size": "240,160,60", "Color": "0.6,0.62,0.68,1", "HasGateSlot": True, "GateOffset": "0,0,0"}),
    ("misc", "goauld_ramp", "CapRamp", "Goa'uld Ramp", "Goa'uld gate steps.", {"Size": "200,160,50", "Color": "0.7,0.6,0.35,1", "HasGateSlot": True, "GateOffset": "0,0,146"}),
    ("misc", "icarus_ramp", "CapRamp", "Icarus Ramp", "Icarus base gate ramp.", {"Size": "300,200,70", "Color": "0.4,0.4,0.42,1", "HasGateSlot": True, "GateOffset": "-192,0,97.5"}),
    ("misc", "sgc_ramp", "CapRamp", "SGC Ramp", "Stargate Command embarkation ramp.", {"Size": "320,140,80", "Color": "0.35,0.36,0.38,1", "HasGateSlot": True, "GateOffset": "0,0,0"}),
    ("misc", "sgu_ramp", "CapRamp", "SGU Ramp", "Destiny gate ramp.", {"Size": "220,160,50", "Color": "0.3,0.3,0.3,1", "HasGateSlot": True, "GateOffset": "-105,0,96"}),
    ("misc", "atlantis_light", "CapLight", "Atlantis Light", "Lantean wall light. Use to switch; colour and size in the C menu.", {}),
    ("misc", "brazier", "CapLight", "Brazier", "Goa'uld fire bowl.", {"Brazier": True, "FirePrefab": {"_type": "gameobject", "prefab": "particles/fire.prefab"}, "LightColor": "1,0.55,0.2,1", "Size": 300}),
    ("misc", "cap_doors_frame", "CapDoor", "Doors", "Sliding door. Use or wire Toggle / Lockdown.", {}),
    ("misc", "cap_doors_contr", "CapConsole", "Door Controller", "Opens and closes the nearest door.", {"DoorRange": 500, "Size": "6,12,20"}),
    ("misc", "dakara_door", "CapDoor", "Dakara Door", "Heavy stone door that slides up.", {"Size": "20,210,170", "SlideUp": True, "OpenTime": 3, "Color": "0.7,0.65,0.55,1"}),
    ("misc", "cap_console", "CapConsole", "CAP Console", "A console button: Pressed pulse and Toggled outputs.", {}),
    ("misc", "control_panel", "CapConsole", "Control Panel", "A control panel button.", {"Size": "10,30,30", "Color": "0.4,0.4,0.45,1"}),
    ("misc", "ancient_control_panel", "AncientControlPanel", "Ancient Control Panel", "Dakara console: opens the Dakara weapon's control panel.", {}),
    ("misc", "ancient_obelisk", "AncientObelisk", "Ancient Obelisk", "Every minute, or on Use, the stargate beside it dials another obelisk's stargate and takes everyone around along. Needs two, each beside a stargate.", {}),
    ("misc", "sodan_obelisk", "SodanObelisk", "Sodan Obelisk", "Two of them pair up. Set the password with the PASS key, then type it on the keys: everyone around goes to the other one.", {}),
    ("misc", "telchak", "Telchak", "Tel'chak Healing Device", "Heals the players near it. Too much and they get sick.", {}),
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


# Devices you carry around or weld to things get a physics body (their colliders are built at runtime).
PORTABLE = {"horizon", "gravity_controller", "wraith_harvester", "sgc_monitor", "tollan_disabler", "asuran_satellite", "comstones_stone", "comstones_tablet", "shield_generator", "ship_shield_generator", "shield_identifier", "tokra_key", "cloaking_generator",
            "jamming_device", "naquadah_bomb", "gate_nuke", "directional_nuke", "wraith_bomb", "tac_bomb", "telchak",
            "malp", "kino", "kino_dispenser", "arthur_mantle", "call_forwarding_device", "destiny_timer", "anti_prior"}
RIGIDBODY = {"__type": "Sandbox.Rigidbody", "Gravity": True, "MotionEnabled": True}

for folder, name, comp, title, desc, props in D:
    if props == "CHAIR":
        props = chair(folder, name, "0,0,38", "0,0,74", "80,0,20")
    if name == "stationary_railgun":  # the gunner sits on the turn part (turn.mdl pelvis/head bones)
        seat = chair(folder, name, "0,0,40", "0,0,80", "0,-110,20")
        seat["_extra"][0].update(TooltipTitle="Man the railgun", TooltipIcon="gps_fixed", AllowWeapons=False)
        props = dict(props, **seat)
    if name in PORTABLE:
        props = dict(props, _extra=props.get("_extra", []) + [RIGIDBODY])
    base = os.path.join(ROOT, folder, name)
    write(base + ".prefab", prefab(folder, name, comp, props))
    write(base + ".sent", {"Prefab": f"cap/devices/{folder}/{name}.prefab", "Title": title,
                           "Description": desc, "Category": "Stargate", "__references": [], "__version": 0})
print(f"{len(D)} entities written")

# The prefabs were just rewritten: put CAP's models back on them.
import sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import attach_models
attach_models.main()
import add_bodies
add_bodies.main()
