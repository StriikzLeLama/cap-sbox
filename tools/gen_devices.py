"""Generates the .prefab + .sent files of cap/devices/ from the table below.

Run: python tools/gen_devices.py   (rewrites only the files listed, then runs attach_models.py; GUIDs are derived from the name, so
re-running gives the same files). Each row: folder, file name, component class, title, description,
extra component properties.
"""
import json, os, uuid

ROOT = os.path.join(os.path.dirname(__file__), "..", "cap_sbox", "Assets", "cap", "devices")

D = [
    # ---- 1. Shields
    ("shields", "shield_generator", "CapShield", "Shield Generator", "Energy bubble. Press to engage. Size, strength level, colour, immunity and the rest with Alt + Use.", {"ShieldColor": "1,1,1,1"}),
    ("shields", "shield_core", "CapShield", "Shield Core", "The Destiny emitter. Use it for its options: size, angle, position, shape, colour and strength of the bubble.", {"IsCore": True, "ConsumeMultiplier": 100, "Size": "600,600,300", "StrengthLevel": 2, "ShieldColor": "0.667,0.741,1,1"}),
    ("shields", "shield_core_button", "CapShieldButton", "Shield Core Button", "Switches the nearest shield or shield core.", {}),
    ("shields", "ship_shield_generator", "CapShield", "Ship Shield Generator", "Ship shield: weld it to a hull. Moving shields are weaker than stationary ones.", {"Size": "400,250,150", "ShieldColor": "0.5,0.85,1,1"}),
    ("shields", "shield_identifier", "CapShieldIdentifier", "Shield Identifier", "Lets its carrier (and what it is mounted on) through shields on the same frequency.", {}),
    ("shields", "tokra_emmiter", "CapTokraEmitter", "Tok'ra Shield Emitter", "Spawn two close together, then use a Tok'ra Key to raise the wall between them.", {}),
    ("shields", "tokra_key", "CapTokraKey", "Tok'ra Shield Key", "Raises or lowers the Tok'ra shields within 1000 units.", {}),
    # ---- 2. Cloaking and jamming
    ("cloaking", "cloaking_generator", "CapCloak", "Cloaking Generator", "Hides what is welded to it and everything in its field from anyone outside it. Alt + Use for its options.", {}),
    ("cloaking", "jamming_device", "CapJammingDevice", "Jamming Device", "Blocks rings, transporters and beaming in its radius.", {}),
    # ---- 3. Drones and the control chair
    ("drones", "launcher_drones", "CapDroneLauncher", "Drone Launcher", "Ancient drone launcher. Use it to fire a salvo where you look, or wire Launch/Lock/X/Y/Z.", {}),
    ("drones", "minidrone_platform", "CapDroneLauncher", "Minidrone Platform", "Use gives you its key; the key's primary fires small drones that follow your eyes.", {"Mini": True, "MaxDrones": 40, "DroneDamage": 75, "DroneRadius": 50, "DroneScale": 1, "DroneSpeed": 1000, "DroneRange": 10000, "LaunchInterval": 0.15, "Salvo": 1}),
    ("drones", "control_chair", "CapControlChair", "Control Chair", "Sit, look at a target, primary fire to launch drones, secondary fire to detonate them.", "CHAIR"),
    # ---- 4. Bombs and big weapons
    # Speeds in degrees a second, stops in degrees (negative is up), muzzles in the barrel model's own space.
    ("bombs", "naquadah_bomb", "CapNaquadahBomb", "Naquadah Bomb", "The Tau'ri gate buster on its cart. Use: enter its code, or set its yield, charge time and codes.", {"Kind": "GateBuster", "_extra": [{"__type": "CapHealth", "MaxHealth": 100}]}),
    ("bombs", "goauld_bomb", "CapNaquadahBomb", "Goa'uld Naquadah Bomb", "Use: enter its code, or set its yield, charge time and codes.", {"Kind": "Goauld", "_extra": [{"__type": "CapHealth", "MaxHealth": 100}]}),
    ("bombs", "lucian_bomb", "CapNaquadahBomb", "Lucian Alliance Bomb", "Use: enter its code, or set its yield, charge time and codes.", {"Kind": "Lucian", "_extra": [{"__type": "CapHealth", "MaxHealth": 100}]}),
    ("bombs", "directional_nuke", "CapShapedCharge", "Shaped Charge", "Blows forward when its timer runs out, and makes the wormhole of a gate beside it jump. Use: set the timer.", {}),
    ("bombs", "wraith_bomb", "CapWraithBomb", "Wraith Stun Bomb", "Stuns everyone in its bubble. Yield, power and timer in the C menu.", {}),
    ("weapons", "ori_beam_cannon", "CapBeamWeapon", "Ori Beam Cannon", "Charges for eight seconds, then fires a killing beam where you look. A seat or a ship that touches it aims it.", {"BeamColor": "0.94,0.78,0.47,1"}),
    ("weapons", "ori_satellite", "CapWeaponSatellite", "Ori Satellite", "Goes up to its orbit by itself, charges for a minute, then fires a beam that nothing survives where you look. Its shield holds two minutes.", {"Swarm": False, "Altitude": 800, "BeamColor": "0.94,0.78,0.47,1", "Width": 60, "_extra": [{"__type": "CapHealth", "MaxHealth": 500, "BlastRadius": 200, "BlastDamage": 100}, {"__type": "CapShield", "Size": "240,240,240", "Offset": "0,0,-50", "DrawGenerator": False, "DisableUse": True, "ShieldColor": "1,0.85,0.5,1"}]}),
    ("weapons", "asuran_gate_weapon", "CapGateBeamWeapon", "Asuran Gate Weapon", "Set it upright, facing the front of a stargate, arm it and dial out: its beam comes out of the other gate.", {"BeamColor": "1,0.2,0.2,1", "Emitter": "-40,0,89", "SubEmitters": ["52,-22,103", "52,22,103", "52,22,77", "52,-22,77"]}),
    ("weapons", "gate_overloader", "CapGateBeamWeapon", "Gate Overloader", "Set it upright, facing the front of a stargate, arm it and dial out: it fills the other gate with energy until it explodes. Speed in the C menu.", {"Overloader": True, "BeamColor": "0.6,0.6,1,1", "Emitter": "130,0,80", "SubEmitters": ["21.1,-26.2,97.1", "21.4,-26.4,83.5", "22,-25.7,69.9", "20.4,25.3,96.3", "20.5,24,82.6", "20.9,22.7,69"], "_extra": [{"__type": "CapHealth", "MaxHealth": 300, "BlastRadius": 200, "BlastDamage": 100}]}),
    ("weapons", "dakara_building", "CapDakaraWeapon", "Dakara Weapon", "The Ancient superweapon, 2000 units away: go in, open the doors with the buttons and set it off from its console.", {}),
    ("weapons", "staff_stationary", "CapTurret", "Stationary Staff Weapon", "Goa'uld staff cannon. Take it with Use: right click opens its head, left click fires. A seat or a ship that touches it aims it too, and so does the wire.", {"ShootSound": "pulse_weapon/staff_weapon.mp3", "HasHead": True, "StandModel": "models/iziraider/staffweapon/stand.vmdl", "TurnModel": "models/iziraider/staffweapon/socket.vmdl", "BarrelModel": "models/iziraider/staffweapon/weapon.vmdl", "BarrelPositions": ["-16,0,49"], "BarrelModelOffset": "16,0,-49", "Mode": "Bolt", "PulseSize": 10, "FireInterval": 0.4, "BoltColor": "0.95,0.78,0.47,1", "ShotShake": "2,1,700", "PitchMin": -45, "PitchMax": 10, "YawLimit": 60, "RestPitch": 10, "Muzzles": ["40,0,56"]}),
    ("weapons", "stationary_railgun", "CapTurret", "Stationary Railgun", "Tau'ri railgun. Sit on it to aim and fire.", {"ShotShake": "2,0.5,800", "ShootSound": "weapons/railgun_shoot.wav", "TurnYaw": 180, "SeatOffset": "18.5,-33,44", "SeatEyeOffset": "21.4,-33,88", "SightOffset": "-60,0,137", "AmmoScreen": "56.72,-4.29,84.44", "AmmoScreenYaw": 120, "StandModel": "models/madman07/railgun/stand.vmdl", "TurnModel": "models/madman07/railgun/turn.vmdl", "BarrelModel": "models/madman07/railgun/cann.vmdl", "BarrelPositions": ["-11.5,0.61,48.44"], "Mode": "Hitscan", "Damage": 10, "FireInterval": 0.08, "Scale": 1.4, "BoltColor": "0.39,0.37,0.86,1", "MaxRounds": 1000, "TurnSpeed": 33, "PitchMin": -85, "PitchMax": 15, "YawLimit": 160, "Muzzles": ["-175,10,0"], "FireSequences": "Fire"}),
    ("weapons", "302turret", "CapTurret", "302 Turret", "F-302 gun (invisible in CAP; shown with CAP's .60 cal on its stand). Take it with Use.", {"ShootSound": "f302/f302_railgun.wav", "StandModel": "models/pg_props/pg_weapons/pg_60cal_stand.vmdl", "BarrelModel": "models/pg_props/pg_weapons/pg_60cal_gun.vmdl", "BarrelPositions": ["0,0,51"], "BarrelModelYaw": -90, "Muzzles": ["53.7,0,5.6"], "PitchMin": -60, "PitchMax": 25, "Mode": "Hitscan", "Damage": 60, "FireInterval": 0.2, "Scale": 0.6, "BoltColor": "1,0.74,0.38,1", "Volley": 3, "MachineGun": True, "Spread": 0.01}),
    ("weapons", "302missile", "CapTurret", "302 Missile Pod", "Two F-302 missiles on a stand. Take it with Use; they fly where you look, or to X/Y/Z with Lock.", {"StandModel": "models/pg_props/pg_weapons/pg_60cal_stand.vmdl", "BarrelModel": "models/madman07/f302/missile.vmdl", "BarrelPositions": ["0,12,61", "0,-12,61"], "Muzzles": ["0,0,0"], "PitchMin": -60, "PitchMax": 20, "Mode": "Missile", "Damage": 150, "BlastRadius": 200, "FireInterval": 1, "BoltSpeed": 6000, "Scale": 0.7}),
    ("weapons", "sg_turret_destmain", "CapTurret", "Destiny Main Weapon", "Destiny's main gun: three big barrels and a small one, that light up before each shot.", {"ShotShake": "2,1,1500", "ShootSound": "weapons/dest_main_cannon.wav", "TurnYaw": 180, "StandModel": "models/madman07/main_weapon/main_stand.vmdl", "TurnModel": "models/madman07/main_weapon/main_turn.vmdl", "BarrelModel": "models/madman07/main_weapon/big_barrel.vmdl", "TurnPos": "0,0,17", "BarrelPositions": ["-20,-60,70", "-20,0,70", "-20,60,70", "-20,0,144"], "Mode": "Bolt", "PulseSize": 20, "ChargeDelay": 0.5, "FireInterval": 1.8, "FireIntervalMax": 2.4, "BoltColor": "1,1,0.4,1", "TurnSpeed": 13.2, "PitchMin": -20, "PitchMax": 0, "LastBarrelModel": "models/madman07/main_weapon/small_barrel.vmdl", "Muzzles": ["-691,0,0"], "LastMuzzle": "-313,0,0", "FireSequences": "fire", "LastShootSound": "weapons/dest_main_cannon2.wav"}),
    ("weapons", "sg_turret_destmed", "CapTurret", "Destiny Medium Turret", "Destiny medium turret.", {"ShotShake": "2,1,1000", "ShootSound": "weapons/dest_single.wav", "BarrelYaw": 180, "StandModel": "models/madman07/middle_cannon/middle_stand.vmdl", "TurnModel": "models/madman07/middle_cannon/middle_turn.vmdl", "BarrelModel": "models/madman07/middle_cannon/middle_cann.vmdl", "TurnPos": "0,0,4.75", "BarrelPositions": ["0,20,20", "0,0,32", "0,-20,20"], "Mode": "Bolt", "PulseSize": 15, "FireInterval": 1, "FireIntervalMax": 1.6, "BoltColor": "1,1,0.4,1", "TurnSpeed": 33, "PitchMin": -35, "PitchMax": -10, "RestPitch": -25, "Muzzles": ["-225,0,0"], "LaunchCloud": True, "FireSequences": "Fire"}),
    ("weapons", "sg_turret_destsmall", "CapTurret", "Destiny Small Turret", "Destiny small turret.", {"ShotShake": "2,1,700", "ShootSound": "weapons/dest_single.wav", "StandModel": "models/madman07/small_cannon/small_stand.vmdl", "TurnModel": "models/madman07/small_cannon/small_turn.vmdl", "BarrelModel": "models/madman07/small_cannon/small_cann.vmdl", "TurnPos": "0,0,6.5", "BarrelPositions": ["0,0,16.5"], "Mode": "Bolt", "PulseSize": 10, "FireInterval": 0.8, "FireIntervalMax": 1.2, "BoltColor": "1,1,0.4,1", "TurnSpeed": 33, "PitchMin": -35, "PitchMax": 0, "RestPitch": -25, "Muzzles": ["96,0,7.4", "106,0,-7.5"], "LaunchCloud": True, "FireSequences": "FireTop|FireBottom"}),
    ("weapons", "sg_turret_shiprail", "CapTurret", "Ship Railgun", "Ship-mounted railgun.", {"SightOffset": "-150,0,135", "ShotShake": "1,0.5,500", "ShootSound": "weapons/railgun_shoot.wav", "StandModel": "models/madman07/ship_rail/ship_stand.vmdl", "TurnModel": "models/madman07/ship_rail/ship_turn.vmdl", "BarrelModel": "models/madman07/ship_rail/ship_cann.vmdl", "TurnPos": "0,0,22.75", "BarrelPositions": ["0,0,16.5"], "Mode": "Hitscan", "Damage": 10, "FireInterval": 0.03, "Spread": 0.01, "Scale": 1.5, "BoltColor": "0.92,0.84,0.51,1", "TurnSpeed": 33, "PitchMin": -50, "PitchMax": -5, "RestPitch": -25, "Muzzles": ["100,0,0"], "FireSequences": "Fire"}),
    ("weapons", "sg_turret_tollan", "CapTurret", "Tollan Ion Cannon", "Tollan ion cannon: its four barrels fire together.", {"ShootSound": "weapons/tollana_fire.wav", "StandModel": "models/iziraider/ioncannon/ioncannon_stand.vmdl", "TurnModel": "models/iziraider/ioncannon/ioncannon_turn.vmdl", "BarrelModel": "models/iziraider/ioncannon/ioncannon_cann.vmdl", "TurnPos": "0,0,22.5", "BarrelPositions": ["0,0,125"], "Mode": "Bolt", "PulseSize": 30, "Volley": 4, "ChargeDelay": 0.3, "FireInterval": 2, "FireIntervalMax": 4, "BoltColor": "0.2,0.35,1,1", "TurnSpeed": 16.5, "PitchMin": -60, "PitchMax": 0, "Muzzles": ["437,-13,23", "437,13,23", "401,-13,-3", "401,13,-3"], "FireSequences": "Fire"}),
    ("weapons", "sg_turret_daedalus", "CapTurret", "Daedalus Turret", "Daedalus railgun turret.", {"ShotShake": "1,0.5,500", "ShootSound": "weapons/railgun_shoot.wav", "Mode": "Hitscan", "Damage": 10, "FireInterval": 0.1, "Spread": 0.01, "Scale": 1.5, "BoltColor": "0.92,0.84,0.51,1", "Volley": 2, "TurnSpeed": 33, "PitchMin": -60, "PitchMax": 60, "BarrelModel": "models/madman07/daedalus/turret.vmdl", "Muzzles": ["64.4,-15.7,15.8", "64.4,-29.1,15.8"]}),
    ("weapons", "asgard_beam", "CapBeamWeapon", "Asgard Beam Weapon", "Asgard plasma beam. Fires where you look; a seat or a ship that touches it aims it.", {"MuzzleHeight": 70, "BeamColor": "0.47,0.69,1,1", "ShootSound": "weapons/asgard_beam.wav"}),
    ("weapons", "ag_3", "CapWeaponSatellite", "AG-3 Satellite", "Defence satellite. Up to six of them fly in formation, join their lasers and fire one shot, that sets off a shock wave where it hits.", {"Swarm": True, "Altitude": 500, "BeamColor": "1,0.5,0.15,1", "Width": 30, "_extra": [{"__type": "CapHealth", "MaxHealth": 500, "BlastRadius": 200, "BlastDamage": 100}]}),
    ("weapons", "ashen_defence", "CapAshenDefence", "Ashen Defence System", "Shoots the nearest living thing it sees within its range. Its owner is spared.", {"_extra": [{"__type": "CapHealth", "MaxHealth": 100}]}),
    # ---- 5. Props and small devices
    ("misc", "malp", "CapMalp", "MALP", "Mobile Analytic Laboratory Probe. It comes with its remote: drive with WASD, aim the camera with the mouse, Use to let go. Sends back what it reads, through a stargate too.",
        {"CameraHead": {"_type": "gameobject", "go": str(uuid.uuid5(uuid.NAMESPACE_URL, "cap-model/devices/misc/malp/madjawa/malp/malpcam"))}, "_extra": [{"__type": "CapHealth", "MaxHealth": 2000}]}),
    ("misc", "gravity_controller", "CapGravityController", "Gravity Controller", "Weld it to a contraption and press it: gravity off for everything welded to it, airbrake, and hover mode (Wire).", {}),
    ("misc", "kino", "CapKino", "Kino", "Flying camera. It comes with its remote: WASD along the view, jump/duck, sprint, R zooms, F is its night vision, Use to let go.", {"_extra": [{"__type": "CapHealth", "MaxHealth": 10}]}),
    ("misc", "kino_dispenser", "CapKinoDispenser", "Kino Dispenser", "Press to release a Kino (4 per player) and get its remote.",
        {"KinoPrefab": {"_type": "gameobject", "prefab": "cap/devices/misc/kino.prefab"}}),
    ("misc", "anti_prior", "CapAntiPrior", "Anti-Prior Device", "Press to switch on: nobody but you can noclip within 800 units.", {}),
    ("misc", "arthur_mantle", "CapArthurMantle", "Arthur's Mantle", "Press to cloak yourself out of phase; press again to come back.", {}),
    ("misc", "call_forwarding_device", "CapCallForwardingDevice", "Call Forwarding Device", "Put it by a gate and switch it on: people dialling in bounce back.", {}),
    ("misc", "lantean_holo", "CapLanteanHolo", "Lantean Hologram", "Stand at it to show the star map.", {}),
    ("misc", "destiny_timer", "CapDestinyTimer", "Destiny Timer", "Counts down when the nearest gate opens and closes it at zero. Use it to set it.", {}),
    ("misc", "molecular_construction_device", "CapMolecularConstructionDevice", "Molecular Construction Device", "Builds what you pick in its menu: ZPM, generators, shield, cloak, weapons...",
        {"Items": [{"_type": "gameobject", "prefab": "cap/power/zpm_mk3.prefab"}, {"_type": "gameobject", "prefab": "cap/power/naquadah_generator.prefab"}, {"_type": "gameobject", "prefab": "cap/power/naquadah_bottle.prefab"}, {"_type": "gameobject", "prefab": "cap/devices/misc/telchak.prefab"}, {"_type": "gameobject", "prefab": "cap/devices/misc/arthur_mantle.prefab"}, {"_type": "gameobject", "prefab": "cap/devices/shields/shield_generator.prefab"}, {"_type": "gameobject", "prefab": "cap/devices/cloaking/cloaking_generator.prefab"}, {"_type": "gameobject", "prefab": "cap/devices/cloaking/jamming_device.prefab"}, {"_type": "gameobject", "prefab": "cap/devices/misc/tollan_disabler.prefab"}, {"_type": "gameobject", "prefab": "cap/weapons/p90.prefab"}, {"_type": "gameobject", "prefab": "cap/weapons/asuran_gun.prefab"}, {"_type": "gameobject", "prefab": "cap/weapons/zat.prefab"}, {"_type": "gameobject", "prefab": "cap/weapons/medkit.prefab"}],
         "Names": ["ZPM", "Naquadah Generator", "Naquadah Bottle", "Telchak", "Arthur's Mantle", "Shield Generator", "Cloaking Generator", "Jamming Device", "Tollan Weapon Disabler", "FN P90", "Asuran Gun", "Zat'nik'tel", "Medkit"]}),
    ("misc", "destiny_console", "CapDestinyConsole", "Destiny Console", "Buttons 1-8 toggle, A/B pulse, Screen 1/2 change page, Kino 1-4 fly your Kinos, DHD dials the nearest gate. Labels and alarm in the C menu.", {}),
    ("misc", "ship_hangar", "CapShipHangar", "Ship Hangar", "Big hangar. Its panel picks and spawns a ship (F-302, Jumper, gliders, Dart), and locks the doors; the lit buttons beside the doors open them.", {"Ships": [{"_type": "gameobject", "prefab": "cap/vehicles/f302.prefab"}, {"_type": "gameobject", "prefab": "cap/vehicles/puddle_jumper.prefab"}, {"_type": "gameobject", "prefab": "cap/vehicles/death_glider.prefab"}, {"_type": "gameobject", "prefab": "cap/vehicles/gate_glider.prefab"}, {"_type": "gameobject", "prefab": "cap/vehicles/dart.prefab"}]}),
    ("misc", "comstones_stone", "CapComStone", "Communication Stone", "Use it to imprint yourself. Lay it on a tablet: you swap bodies with whoever's stone lies on a tablet of the same channel.", {}),
    ("misc", "comstones_tablet", "CapComTablet", "Communication Tablet", "Holds communication stones. Use it to set its channel (1-10).", {}),
    ("misc", "asuran_satellite", "CapAsuranSatellite", "Asuran Satellite", "Flying Atlantis gate. Fly it with the MALP remote: the gate aims where you look, R jumps through hyperspace, F raises the shield.", {"_extra": [{"__type": "CapHealth", "MaxHealth": 1000}], "GatePrefab": {"_type": "gameobject", "prefab": "cap/stargate/stargate_atlantis.prefab"}}),
    ("misc", "apple_core", "CapAppleCore", "Apple Core", "The Destiny's core pillar, with its console.", {"ConsolePrefab": {"_type": "gameobject", "prefab": "cap/devices/misc/destiny_console.prefab"}}),
    ("misc", "tollan_disabler", "CapTollanDisabler", "Tollan Disabler", "While on, players inside its sphere can only hold tools (physgun, toolgun, remotes...). Size and immunity with Alt + Use.", {}),
    ("misc", "sgc_server", "CapSgcServer", "SGC Server", "The SGC's computer: watches the nearest stargate, iris and naquadah bomb for every SGC monitor near it. Use: on, hold: off. Its codes and options with Alt + Use.", {}),
    ("misc", "sgc_monitor", "CapSgcMonitor", "SGC Monitor", "Eleven screens of the SGC's computer, with a keyboard: dialing computer, address book, gate data, galaxy map, self-destruct, MALP... Needs an SGC Server within 2000 units.", {}),
    ("misc", "sgc_keyboard", "CapSgcKeyboard", "SGC Keyboard", "Types on the nearest SGC Monitor that has none. Use it, then Ctrl for the programs, Escape to stop.", {}),
    ("misc", "wraith_harvester", "CapWraithHarvester", "Wraith Harvester", "Culling beam: Use to start it, it takes props and players under it; Use again to stop, then to let them out.", {}),
    ("weapons", "horizon", "CapHorizon", "Horizon", "Ancient weapons platform. Use: the covers come off. Use again: six naquadah warheads go where you look, four decoys elsewhere. Engine signal input flies it forward.", {}),
    ("misc", "ramp", "CapRamp", "Ramp", "Gate ramp.", {"HasGateSlot": True, "GateOffset": "-240,0,128", "HasDhdSlot": True, "DhdOffset": "300,0,5", "DhdAngles": "15,0,0"}),
    ("misc", "ramp_2", "CapRamp", "Ramp 2", "Gate ramp, wide.", {"Size": "220,200,60", "HasGateSlot": True, "GateOffset": "-270,0,138", "_extra": [{"__type": "CapRampSkins", "Idle": "skin1", "Dialling": "default", "Incoming": "skin3", "Outgoing": "skin2"}], "HasDhdSlot": True, "DhdOffset": "318,0,30", "DhdAngles": "15,180,0"}),
    ("misc", "future_ramp", "CapRamp", "2010 Ramp", "Futuristic gate ramp.", {"Size": "240,160,60", "Color": "0.6,0.62,0.68,1", "HasGateSlot": True, "GateOffset": "0,0,0", "_extra": [{"__type": "CapRampSkins"}]}),
    ("misc", "goauld_ramp", "CapRamp", "Goa'uld Ramp", "Goa'uld gate steps.", {"Size": "200,160,50", "Color": "0.7,0.6,0.35,1", "HasGateSlot": True, "GateOffset": "0,0,146", "_extra": [{"__type": "CapRampFires", "FirePrefab": {"_type": "gameobject", "prefab": "particles/fire.prefab"}}]}),
    ("misc", "icarus_ramp", "CapRamp", "Icarus Ramp", "Icarus base gate ramp.", {"Size": "300,200,70", "Color": "0.4,0.4,0.42,1", "HasGateSlot": True, "GateOffset": "-192,0,97.5", "_extra": [{"__type": "CapIcarusRampEffects"}]}),
    ("misc", "sgc_ramp", "CapRamp", "SGC Ramp", "Stargate Command embarkation ramp.", {"Size": "320,140,80", "Color": "0.35,0.36,0.38,1", "HasGateSlot": True, "GateOffset": "0,0,0", "_extra": [{"__type": "CapSgcRampEffects"}]}),
    ("misc", "sgu_ramp", "CapRamp", "SGU Ramp", "Destiny gate ramp.", {"Size": "220,160,50", "Color": "0.3,0.3,0.3,1", "HasGateSlot": True, "GateOffset": "-105,0,96", "_extra": [{"__type": "CapRampSkins", "Idle": "skin1", "Dialling": "default", "Incoming": "default", "Outgoing": "default"}]}),
    ("misc", "atlantis_light", "CapLight", "Atlantis Light", "Lantean wall light. Use to switch; colour and size in the C menu.", {}),
    ("misc", "brazier", "CapLight", "Brazier", "Goa'uld fire bowl.", {"Brazier": True, "FirePrefab": {"_type": "gameobject", "prefab": "particles/fire.prefab"}, "LightColor": "1,0.5,0,1", "Brightness": 2, "Size": 200}),
    ("misc", "cap_doors_frame", "CapDoor", "Doors", "Sliding door: Destiny's or Atlantis's (Alt + Use). Use, its key or a wire works it.", {"Changeable": True}),
    ("misc", "gate_bearing", "CapGateLight", "Universe Gate Bearing", "Set it at the foot of a Universe gate: it lights with each chevron.", {}),
    ("misc", "floor_chevron", "CapGateLight", "Universe Floor Chevron", "Set it before a Universe gate: it lights once the address is locked.", {"Look": "Chevron"}),
    ("weapons", "staff_weapon_glider", "CapGliderCannon", "Glider Staff Cannon", "The death glider's cannon, to weld to anything. It fires along itself: Use, its key or a wire. Colour and the rest with Alt + Use.", {}),
    ("misc", "cap_doors_contr", "CapConsole", "Door Controller", "Opens and closes the nearest door.", {"DoorRange": 1000, "Size": "6,12,20"}),
    ("misc", "dakara_door", "CapDoor", "Dakara Door", "Heavy stone door that slides up.", {"Size": "20,210,170", "SlideUp": True, "OpenTime": 3, "Color": "0.7,0.65,0.55,1", "OpenSound": "dakara/dakara_door.wav", "CloseSound": "dakara/dakara_door.wav", "Shakes": True}),
    ("misc", "cap_console", "CapConsole", "CAP Console", "A console button: Pressed pulse and Toggled outputs.", {"LightRange": 400}),
    ("misc", "control_panel", "CapControlPanel", "Control Panel", "A keypad for wires: an output per key, the number pressed, and inputs to press keys and to say whether it was right. Alt + Use to pick its model.", {}),
    ("misc", "ancient_control_panel", "CapAncientControlPanel", "Ancient Control Panel", "Dakara console: opens the Dakara weapon's control panel.", {}),
    ("misc", "ancient_obelisk", "CapAncientObelisk", "Ancient Obelisk", "Every minute, or on Use, the stargate beside it dials another obelisk's stargate and takes everyone around along. Needs two, each beside a stargate.", {}),
    ("misc", "sodan_obelisk", "CapSodanObelisk", "Sodan Obelisk", "Two of them pair up. Set the password with the PASS key, then type it on the keys: everyone around goes to the other one.", {}),
    ("misc", "telchak", "CapTelchak", "Tel'chak Healing Device", "Heals the players near it. Too much and they get sick.", {}),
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
PORTABLE = {"gate_bearing", "floor_chevron", "staff_weapon_glider", "horizon", "gravity_controller", "wraith_harvester", "sgc_server", "sgc_monitor", "sgc_keyboard", "tollan_disabler", "asuran_satellite", "comstones_stone", "comstones_tablet", "shield_generator", "ship_shield_generator", "shield_identifier", "tokra_key", "cloaking_generator",
            "jamming_device", "naquadah_bomb", "goauld_bomb", "lucian_bomb", "directional_nuke", "wraith_bomb", "telchak",
            "malp", "kino", "kino_dispenser", "arthur_mantle", "call_forwarding_device", "destiny_timer", "anti_prior"}
RIGIDBODY = {"__type": "Sandbox.Rigidbody", "Gravity": True, "MotionEnabled": True}
# CAP spawns these frozen, to stay where they are put; the physgun frees them.
FROZEN = {"kino_dispenser", "arthur_mantle", "directional_nuke", "sgc_server", "sgc_monitor", "sgc_keyboard", "gate_bearing", "floor_chevron", "staff_weapon_glider", "anti_prior", "destiny_timer", "shield_identifier", "comstones_stone", "comstones_tablet"}

for folder, name, comp, title, desc, props in D:
    if props == "CHAIR":
        props = chair(folder, name, "0,0,38", "0,0,74", "80,0,20")
    if name == "stationary_railgun":  # the gunner sits on the turn part (turn.mdl pelvis/head bones)
        seat = chair(folder, name, "0,0,40", "0,0,80", "0,-110,20")
        seat["_extra"][0].update(TooltipTitle="Man the railgun", TooltipIcon="gps_fixed", AllowWeapons=False)
        props = dict(props, **seat)
    if name in PORTABLE:
        props = dict(props, _extra=props.get("_extra", []) + [dict(RIGIDBODY, MotionEnabled=name not in FROZEN)])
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
