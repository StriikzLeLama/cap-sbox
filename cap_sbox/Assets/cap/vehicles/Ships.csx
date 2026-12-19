// The CAP ships that are, for now, the shared flight model with their own numbers (from each
// ENT:Initialize, and the client's Dist/UDist for the camera) and their guns (FlightVehicle's GunMounts).
// Damage, gibs, engine sounds and the ship-specific extras are not ported; each class says what it leaves out.

/// <summary>reference/cap_lua/lua/entities/sg_vehicle_f302/. Homing missiles on attack2. Not ported:
/// cockpit canopy, landing gear wheels, eject seat, water stall, engine damage.</summary>
[Title( "F-302" ), Category( "CAP Ships" ), Icon( "flight" )]
public sealed class F302 : FlightVehicle
{
	public F302()
	{
		MaxHealth = 500; // not in CAP (no health there): as tough as a Dart
		EngineSound = "f302/f302_engine.wav";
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

	// FireMissiles: 302missile homing on the pilot's aim (damage 150, radius 200), one every 0.5 s from the four
	// rocket clamps under the wings; the clamps reload once all four are gone.
	[Property, ClientEditable, Group( "Input" )] public ClientInput Missiles { get; set; } = new() { Action = "attack2" };
	protected override void ShipKeys( List<string> lines ) => lines.Add( KeyLine( Missiles, "missiles" ) );
	static readonly Vector3[] Clamps = { new( 60, -95, -40 ), new( 60, 95, -40 ), new( 60, -125, -40 ), new( 60, 125, -40 ) };
	readonly List<GameObject> _missiles = new();
	TimeSince _sinceMissile;
	int _nextClamp;

	public Vector3 MissileTarget => AimPoint();

	protected override void OnPilotControl()
	{
		if ( !Missiles.Down() || _sinceMissile < 0.5f ) return;
		_missiles.RemoveAll( m => !m.IsValid() );
		if ( _nextClamp >= Clamps.Length )
		{
			if ( _missiles.Count > 0 ) return;
			_nextClamp = 0;
		}
		_sinceMissile = 0;
		var from = WorldTransform.PointToWorld( Clamps[_nextClamp++] );
		var d = DroneProjectile.Launch( this, from, WorldRotation.Forward, 1f, DroneProjectile.MissileModel );
		d.Damage = 150f;
		d.Radius = 200f;
		d.MaxVelocity = 6000f;
		_missiles.Add( d.GameObject );
		CapFx.BroadcastSound( "f302/missile_shoot_small.wav", from, 1f, 1f );
	}
}

/// <summary>reference/cap_lua/lua/entities/sg_vehicle_glider.lua.</summary>
[Title( "Death Glider" ), Category( "CAP Ships" ), Icon( "flight" )]
public sealed class DeathGlider : FlightVehicle
{
	public DeathGlider()
	{
		MaxHealth = 300;
		EngineSound = "glider/deathglideridleoutside.wav";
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
		MaxHealth = 300;
		EngineSound = "glider/deathglideridleoutside.wav";
		ForwardSpeed = 1500; BoostSpeed = 2000; BackwardSpeed = -750;
		StrafeSpeed = 750; ClimbSpeed = 600;
		ForwardAccel = 10 * LuaTickRate; StrafeAccel = ClimbAccel = 7 * LuaTickRate;
		CameraDistance = 750; CameraHeight = 120;
		GunMounts.Add( new Vector3( 60, -80, 0 ) );
		GunMounts.Add( new Vector3( 60, 80, 0 ) );
		GunDelay = 0.25f;
	}
}

/// <summary>reference/cap_lua/lua/entities/sg_vehicle_dart.lua: hold the culling beam key to take what is under the
/// dart, reload lets one thing out.</summary>
[Title( "Wraith Dart" ), Category( "CAP Ships" ), Icon( "flight" )]
public sealed class Dart : FlightVehicle
{
	[Property, ClientEditable, Group( "Input" )] public ClientInput CullingBeam { get; set; } = new() { Action = "attack2" };
	[Property, ClientEditable, Group( "Input" )] public ClientInput Release { get; set; } = new() { Action = "reload" };
	protected override void ShipKeys( List<string> lines ) { lines.Add( KeyLine( CullingBeam, "culling beam (take people in)" ) ); lines.Add( KeyLine( Release, "let one out" ) ); }

	[Sync( SyncFlags.FromHost )] public bool Beaming { get; set; }
	readonly CullBeam _beam = new();
	TimeSince _lastBeamKey = 10f;
	SoundHandle _beamLoop;

	// dart_harvester sits under the nose (the model's "Suck" attachment), beam pointing down.
	Vector3 BeamFrom => WorldTransform.PointToWorld( new Vector3( 60, 0, -40 ) );
	Vector3 BeamDir => -WorldRotation.Up;

	public Dart()
	{
		MaxHealth = 500;
		EngineSound = "vehicles/dartengine.wav";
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

	protected override void OnPilotControl()
	{
		if ( CullingBeam.Down() ) BeamKey();
		if ( Release.Pressed() ) SpitOne();
	}

	[Rpc.Host]
	void BeamKey()
	{
		if ( Pilot?.Network.Owner != Rpc.Caller ) return;
		_lastBeamKey = 0;
	}

	[Rpc.Host]
	void SpitOne()
	{
		if ( Pilot?.Network.Owner != Rpc.Caller ) return;
		_beam.Spit( GameObject, BeamFrom, BeamDir, false );
	}

	protected override void OnFixedUpdate()
	{
		base.OnFixedUpdate();
		if ( !Networking.IsHost ) return;
		Beaming = _lastBeamKey < 0.3f; // held: the pilot's machine sends it every frame
		if ( Beaming ) _beam.Suck( GameObject, BeamFrom, BeamDir );
	}

	protected override void OnUpdate()
	{
		base.OnUpdate();
		if ( Beaming && (!_beamLoop.IsValid() || !_beamLoop.IsPlaying) ) _beamLoop = Sound.PlayFile( SoundFile.Load( "sounds/tech/wraith_cullbeam.vsnd" ), 0.6f, 1f );
		else if ( !Beaming && _beamLoop.IsValid() && _beamLoop.IsPlaying ) _beamLoop.Stop( 0.5f );
		if ( _beamLoop.IsValid() ) _beamLoop.Position = WorldPosition;
	}

	protected override void OnDestroy()
	{
		base.OnDestroy();
		if ( _beamLoop.IsValid() ) _beamLoop.Stop( 0f );
		if ( Networking.IsHost ) _beam.Spit( GameObject, BeamFrom, BeamDir, true );
	}
}

/// <summary>reference/cap_lua/lua/entities/sg_vehicle_shuttle.lua (Destiny shuttle). The ship shield (orange,
/// offline below 150 health), a tenth of the damage. Not ported: the ten passenger seats, doors.</summary>
[Title( "Destiny Shuttle" ), Category( "CAP Ships" ), Icon( "flight" )]
public sealed class Shuttle : FlightVehicle
{
	public Shuttle()
	{
		MaxHealth = 2000;
		DamageScale = 0.1f; // OnTakeDamage: damage / 10
		EngineSound = "f302/f302_engine.wav";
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

/// <summary>reference/cap_lua/lua/entities/sg_vehicle_teltac.lua. Doors (ToggleDoors, SpawnDoor, SpawnButtons):
/// the outer door is the hull's "hide"/"unhide" sequence, the two inner doors are inner_door models; each is solid
/// only while closed. Cloak and the ring bay are ported. Not ported: hyperspace jump, gibs.</summary>
[Title( "Tel'tak" ), Category( "CAP Ships" ), Icon( "flight" )]
public sealed class Teltak : FlightVehicle
{
	protected override bool HasCloak => true;
	[Sync( SyncFlags.FromHost )] public bool OuterOpen { get; private set; }
	[Sync( SyncFlags.FromHost )] public bool FrontOpen { get; private set; }
	[Sync( SyncFlags.FromHost )] public bool RearOpen { get; private set; }

	SkinnedModelRenderer _hull, _front, _rear;
	Collider _outerCol, _frontCol, _rearCol;
	bool _shownOuter, _shownFront, _shownRear;
	TimeSince _sinceDoor = 10;

	public Teltak()
	{
		MaxHealth = 20000;
		EngineSound = "vehicles/alkeshengine.wav";
		ForwardSpeed = 1000; BoostSpeed = 1750; BackwardSpeed = -1000;
		StrafeSpeed = 750; ClimbSpeed = 750;
		ForwardAccel = 20 * LuaTickRate; StrafeAccel = ClimbAccel = 10 * LuaTickRate;
		HoverAlways = true; // "let me hover always :)"
		CanRoll = false;
		CameraDistance = 1150; CameraHeight = 400;
	}

	protected override void OnStart()
	{
		base.OnStart();
		if ( PlaceholderHull ) return;
		_hull = GameObject.Children.FirstOrDefault( c => c.Name == "model" )?.Components.Get<SkinnedModelRenderer>();
		// SpawnDoor: an invisible HL2 door (door01_left, 52 x 108) closes the side hatch.
		_outerCol = Box( "outer_door", new Vector3( 244, -170, 103 ), new Vector3( 52, 6, 108 ) );
		_front = InnerDoor( new Vector3( 300, 0, 0 ), out _frontCol );
		_rear = InnerDoor( new Vector3( -40, 0, 0 ), out _rearCol );
		HullRenderers.Add( _front );
		HullRenderers.Add( _rear );
		// SpawnButtons (Source right = -y): 1-2 front door, 3-4 rear door, 5 outer door.
		Button( new Vector3( 178, 35, 105 ), 1 );
		Button( new Vector3( 136, -35, 105 ), 1 );
		Button( new Vector3( -142, 30, 105 ), 2 );
		Button( new Vector3( -200, -30, 105 ), 2 );
		Button( new Vector3( 285, -149, 105 ), 0 );
	}

	Collider Box( string name, Vector3 at, Vector3 size )
	{
		var go = new GameObject( GameObject, true, name ) { NetworkMode = NetworkMode.Never, LocalPosition = at };
		var box = go.Components.Create<BoxCollider>();
		box.Scale = size;
		return box;
	}

	SkinnedModelRenderer InnerDoor( Vector3 at, out Collider col )
	{
		var go = new GameObject( GameObject, true, "inner_door" ) { NetworkMode = NetworkMode.Never, LocalPosition = at, LocalRotation = DeviceParts.ModelToSource };
		var r = go.Components.Create<SkinnedModelRenderer>();
		r.Model = Model.Load( "models/james/teltac/inner_door.vmdl" );
		var box = go.Components.Create<BoxCollider>();
		box.Center = r.Model.Bounds.Center;
		box.Scale = r.Model.Bounds.Size;
		col = box;
		return r;
	}

	void Button( Vector3 at, int door )
	{
		var go = new GameObject( GameObject, true, "door_button" ) { NetworkMode = NetworkMode.Never, LocalPosition = at };
		go.Components.Create<BoxCollider>().Scale = new Vector3( 8, 8, 8 );
		var b = go.Components.Create<TeltakButton>();
		b.Ship = this;
		b.Door = door;
	}

	/// <summary>0 outer, 1 front (CAP "inc"), 2 rear ("ine"). Host; 1 s between uses as CAP's buttons.</summary>
	[Rpc.Host]
	public void ToggleDoor( int door )
	{
		if ( _sinceDoor < 1f ) return;
		_sinceDoor = 0;
		if ( door == 0 ) OuterOpen = !OuterOpen;
		else if ( door == 1 ) FrontOpen = !FrontOpen;
		else RearOpen = !RearOpen;
		var open = door == 0 ? OuterOpen : door == 1 ? FrontOpen : RearOpen;
		var sound = door == 0 ? (open ? "teltak/teltak_outterdoor_close.wav" : "teltak/teltak_outterdoor_open.wav")
			: (open ? "teltak/teltak_centerdoor_open.wav" : "teltak/teltak_centerdoor_close.wav");
		CapFx.BroadcastSound( sound, WorldPosition, 0.8f, 1f );
	}

	protected override void OnUpdate()
	{
		base.OnUpdate();
		// CAP plays "hide" to open the outer door and, for the inner doors, "close" to open them.
		Sync( _hull, OuterOpen, ref _shownOuter, "hide", "unhide", 0.4f, _outerCol );
		Sync( _front, FrontOpen, ref _shownFront, "close", "open", 0.5f, _frontCol );
		Sync( _rear, RearOpen, ref _shownRear, "close", "open", 0.5f, _rearCol );
		ShowCloak();
	}

	protected override void OnPilotControl()
	{
		if ( Cloak.Pressed() ) ToggleCloak();
	}

	static void Sync( SkinnedModelRenderer r, bool open, ref bool shown, string opening, string closing, float rate, Collider col )
	{
		if ( col.IsValid() ) col.Enabled = !open;
		if ( !r.IsValid() || open == shown ) return;
		shown = open;
		r.Sequence.Looping = false;
		r.Sequence.Name = open ? opening : closing;
		r.Sequence.Time = 0;
		r.PlaybackRate = rate;
	}
}

/// <summary>reference/cap_lua/lua/entities/teltak_button.lua: Use toggles one of the Tel'tak's doors.</summary>
public sealed class TeltakButton : Component, Component.IPressable
{
	public Teltak Ship { get; set; }
	public int Door { get; set; }

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) =>
		new IPressable.Tooltip( Door == 0 ? "Outer door" : "Inner door", "door_front", null );
	bool IPressable.CanPress( IPressable.Event e ) => Ship.IsValid();
	bool IPressable.Press( IPressable.Event e )
	{
		Ship.ToggleDoor( Door );
		return true;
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
		MaxHealth = 50000; // not in CAP (it could not be destroyed)
		EngineSound = "ships/cargo_ship_interor_idle.wav";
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

	[Property, ClientEditable, Group( "Input" )] public ClientInput AsgardBeam { get; set; } = new() { Action = "attack2" };
	protected override void ShipKeys( List<string> lines ) => lines.Add( KeyLine( AsgardBeam, "Asgard beam" ) );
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
		CapFx.BroadcastEnergyImpact( to, (from - to).Normal, color, 6f );
		CapCombat.Blast( to, 300f, 1200f, GameObject, GameObject );
	}
}
