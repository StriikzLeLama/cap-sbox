// The CAP ships that are, for now, the shared flight model with their own numbers (from each
// ENT:Initialize, and the client's Dist/UDist for the camera) and their guns (FlightVehicle's GunMounts).
// Damage, gibs, engine sounds and the ship-specific extras are not ported; each class says what it leaves out.

/// <summary>reference/cap_lua/lua/entities/sg_vehicle_f302/. Not ported: missiles,
/// cockpit canopy, landing gear wheels, eject seat, water stall, engine damage.</summary>
[Title( "F-302" ), Category( "CAP Ships" ), Icon( "flight" )]
public sealed class F302 : FlightVehicle
{
	public F302()
	{
		ForwardSpeed = 1500; BoostSpeed = 2500; BackwardSpeed = 0;
		ForwardAccel = 7 * LuaTickRate;
		Hover = false; // F-302s don't hover: below 200 u/s it falls
		CameraDistance = 850; CameraHeight = 250;
		// ponytail: CAP's two bullet turrets as small fast pulses; missiles not ported.
		GunMounts.Add( new Vector3( 150, -60, -20 ) );
		GunMounts.Add( new Vector3( 150, 60, -20 ) );
		GunsAlternate = true;
		GunDelay = 0.08f;
		GunPulseSize = 0.5f;
		GunSpeed = 20000f;
		GunColor = new Color( 1f, 0.6f, 0.2f );
		GunSound = "weapons/tac_shoot.wav";
	}
}

/// <summary>reference/cap_lua/lua/entities/sg_vehicle_glider.lua.</summary>
[Title( "Death Glider" ), Category( "CAP Ships" ), Icon( "flight" )]
public sealed class DeathGlider : FlightVehicle
{
	public DeathGlider()
	{
		ForwardSpeed = 2000; BoostSpeed = 2750; BackwardSpeed = 0;
		ForwardAccel = 20 * LuaTickRate;
		Hover = false;
		CameraDistance = 850; CameraHeight = 250;
		// FireBlast: a size 6 staff pulse from each wing.
		GunMounts.Add( new Vector3( 60, -130, 0 ) );
		GunMounts.Add( new Vector3( 60, 130, 0 ) );
		GunDelay = 0.25f;
	}
}

/// <summary>reference/cap_lua/lua/entities/sg_vehicle_gate_glider.lua.</summary>
[Title( "Gate Glider" ), Category( "CAP Ships" ), Icon( "flight" )]
public sealed class GateGlider : FlightVehicle
{
	public GateGlider()
	{
		ForwardSpeed = 1500; BoostSpeed = 2000; BackwardSpeed = -750;
		StrafeSpeed = 750; ClimbSpeed = 600;
		ForwardAccel = 10 * LuaTickRate; StrafeAccel = ClimbAccel = 7 * LuaTickRate;
		CameraDistance = 750; CameraHeight = 120;
		GunMounts.Add( new Vector3( 60, -80, 0 ) );
		GunMounts.Add( new Vector3( 60, 80, 0 ) );
		GunDelay = 0.25f;
	}
}

/// <summary>reference/cap_lua/lua/entities/sg_vehicle_dart.lua. Stubbed: culling beam. Not ported:
/// harvester.</summary>
[Title( "Wraith Dart" ), Category( "CAP Ships" ), Icon( "flight" )]
public sealed class Dart : FlightVehicle
{
	[Property, Group( "Input" )] public ClientInput CullingBeam { get; set; } = new() { Action = "attack2" };

	public Dart()
	{
		ForwardSpeed = 2000; BoostSpeed = 2500; BackwardSpeed = 0;
		StrafeSpeed = 750; ClimbSpeed = 750;
		ForwardAccel = 20 * LuaTickRate; StrafeAccel = ClimbAccel = 10 * LuaTickRate;
		CameraDistance = 650; CameraHeight = 190;
		// FireTurrets: a size 10 blue pulse, left and right cannons in turn.
		GunMounts.Add( new Vector3( 120, -45, -15 ) );
		GunMounts.Add( new Vector3( 120, 45, -15 ) );
		GunsAlternate = true;
		GunDelay = 0.15f;
		GunPulseSize = 10f;
		GunColor = new Color( 0f, 0.37f, 0.72f );
		GunSound = "weapons/wraith_dart_shoot.mp3";
	}

	protected override Color HullColor => new( 0.3f, 0.32f, 0.4f );

	// ponytail: stub; CAP's beam picks up players and props in front of the dart (dart_harvester.lua).
	protected override void OnPilotControl()
	{
		if ( !CullingBeam.Pressed() ) return;
		// TODO: the culling beam (dematerialise what's under the dart, store it, release it later).
	}
}

/// <summary>reference/cap_lua/lua/entities/sg_vehicle_shuttle.lua (Destiny shuttle). Not ported: the
/// ten passenger seats, shields, doors.</summary>
[Title( "Destiny Shuttle" ), Category( "CAP Ships" ), Icon( "flight" )]
public sealed class Shuttle : FlightVehicle
{
	public Shuttle()
	{
		ForwardSpeed = 1250; BoostSpeed = 1750; BackwardSpeed = -600;
		StrafeSpeed = 750; ClimbSpeed = 500;
		ForwardAccel = 20 * LuaTickRate; StrafeAccel = ClimbAccel = 8 * LuaTickRate;
		CameraDistance = 1150; CameraHeight = 400;
		// FireBlast: yellow size 6 pulses from both sides.
		GunMounts.Add( new Vector3( 0, -525, 0 ) );
		GunMounts.Add( new Vector3( 0, 525, 0 ) );
		GunDelay = 0.2f;
		GunColor = new Color( 1f, 1f, 0.4f );
		GunSound = "pulse_weapon/dexgun_flyby1.mp3";
	}
}

/// <summary>reference/cap_lua/lua/entities/sg_vehicle_teltac.lua. Not ported: hyperspace jump, cloak,
/// rings, doors, gibs.</summary>
[Title( "Tel'tak" ), Category( "CAP Ships" ), Icon( "flight" )]
public sealed class Teltak : FlightVehicle
{
	public Teltak()
	{
		ForwardSpeed = 1000; BoostSpeed = 1750; BackwardSpeed = -1000;
		StrafeSpeed = 750; ClimbSpeed = 750;
		ForwardAccel = 20 * LuaTickRate; StrafeAccel = ClimbAccel = 10 * LuaTickRate;
		HoverAlways = true; // "let me hover always :)"
		CanRoll = false;
		CameraDistance = 1150; CameraHeight = 400;
	}
}

/// <summary>reference/cap_lua/lua/entities/sg_vehicle_daedalus/. Flight only, on the shared model: CAP
/// turns it slowly (0.5° a tick) towards the aim and climbs straight up. Railguns are fixed mounts. Not ported:
/// missiles, shields, Asgard transporter, hyperdrive.</summary>
[Title( "Daedalus" ), Category( "CAP Ships" ), Icon( "flight" )]
public sealed class Daedalus : FlightVehicle
{
	public Daedalus()
	{
		ForwardSpeed = 2000; BoostSpeed = 3000; BackwardSpeed = -500;
		ClimbSpeed = 300;
		ForwardAccel = ClimbAccel = 10 * LuaTickRate;
		HoverAlways = true;
		CanRoll = false;
		TurnRate = 0.5f;
		CameraDistance = 4000; CameraHeight = 1200;
		// ponytail: the railgun turrets as fixed mounts firing small fast pulses.
		GunMounts.Add( new Vector3( 1800, -350, 200 ) );
		GunMounts.Add( new Vector3( 1800, 350, 200 ) );
		GunMounts.Add( new Vector3( 600, -700, 300 ) );
		GunMounts.Add( new Vector3( 600, 700, 300 ) );
		GunsAlternate = true;
		GunDelay = 0.06f;
		GunPulseSize = 1f;
		GunSpeed = 25000f;
		GunColor = new Color( 0.9f, 0.9f, 1f );
		GunSound = "weapons/railgun_shoot.wav";
	}

	protected override Color HullColor => new( 0.5f, 0.5f, 0.52f );

	[Property, Group( "Input" )] public ClientInput AsgardBeam { get; set; } = new() { Action = "attack2" };
	TimeSince _sinceBeam;

	// FireAsgard: an energy_beam2 "Asgard" from one of six emitters to the aim (1200 damage).
	protected override void OnPilotControl()
	{
		if ( !AsgardBeam.Down() || _sinceBeam < 1.5f ) return;
		_sinceBeam = 0;
		var from = WorldTransform.PointToWorld( new Vector3( 1200, Game.Random.Int( 0, 1 ) == 0 ? -500 : 500, 250 ) );
		var to = AimPoint();
		var color = new Color( 0.3f, 0.6f, 1f );
		CapFx.BroadcastBeam( from, to, color, 12f );
		CapFx.BroadcastSound( "weapons/asgard_beam.wav", from, 1f, 1f );
		CapCombat.Blast( to, 300f, 1200f, GameObject, GameObject );
	}
}
