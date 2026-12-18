// The CAP ships that are, for now, the shared flight model with their own numbers (from each
// ENT:Initialize, and the client's Dist/UDist for the camera). Weapons, damage, gibs, sounds and
// the ship-specific extras are not ported; each class says what it leaves out.

/// <summary>reference/cap_lua/lua/entities/sg_vehicle_f302/. Not ported: missiles and turret (weapons),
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
	}
}

/// <summary>reference/cap_lua/lua/entities/sg_vehicle_glider.lua. Not ported: staff cannons.</summary>
[Title( "Death Glider" ), Category( "CAP Ships" ), Icon( "flight" )]
public sealed class DeathGlider : FlightVehicle
{
	public DeathGlider()
	{
		ForwardSpeed = 2000; BoostSpeed = 2750; BackwardSpeed = 0;
		ForwardAccel = 20 * LuaTickRate;
		Hover = false;
		CameraDistance = 850; CameraHeight = 250;
	}
}

/// <summary>reference/cap_lua/lua/entities/sg_vehicle_gate_glider.lua. Not ported: staff cannons.</summary>
[Title( "Gate Glider" ), Category( "CAP Ships" ), Icon( "flight" )]
public sealed class GateGlider : FlightVehicle
{
	public GateGlider()
	{
		ForwardSpeed = 1500; BoostSpeed = 2000; BackwardSpeed = -750;
		StrafeSpeed = 750; ClimbSpeed = 600;
		ForwardAccel = 10 * LuaTickRate; StrafeAccel = ClimbAccel = 7 * LuaTickRate;
		CameraDistance = 750; CameraHeight = 120;
	}
}

/// <summary>reference/cap_lua/lua/entities/sg_vehicle_dart.lua. Stubbed: culling beam. Not ported:
/// energy cannons, harvester, model scale-down (the placeholder already fits the gate).</summary>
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
/// ten passenger seats, turrets, doors.</summary>
[Title( "Destiny Shuttle" ), Category( "CAP Ships" ), Icon( "flight" )]
public sealed class Shuttle : FlightVehicle
{
	public Shuttle()
	{
		ForwardSpeed = 1250; BoostSpeed = 1750; BackwardSpeed = -600;
		StrafeSpeed = 750; ClimbSpeed = 500;
		ForwardAccel = 20 * LuaTickRate; StrafeAccel = ClimbAccel = 8 * LuaTickRate;
		CameraDistance = 1150; CameraHeight = 400;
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
/// turns it slowly (0.5° a tick) towards the aim and climbs straight up. Not ported: railguns, Asgard
/// beams, missiles, shields, Asgard transporter, hyperdrive.</summary>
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
	}

	protected override Color HullColor => new( 0.5f, 0.5f, 0.52f );
}
