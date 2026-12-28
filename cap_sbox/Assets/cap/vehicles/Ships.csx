// The CAP ships on the shared flight model (FlightVehicle.csx): their numbers from each ENT:Initialize, the client's
// Dist/UDist for the camera, their weapons and what only they can do. Each class says what it leaves out.
// Positions are in the ship's Source frame: x forward, y left, z up (Source right = -y).

/// <summary>reference/cap_lua/lua/entities/sg_vehicle_f302/. The wing guns, four homing missiles on their clamps, the
/// rocket booster, the airbrake, flares, the ejection seat, the wheels and the canopy. The missiles, then the guns, then
/// the engine give out as the hull goes. It stalls in water.</summary>
[Title( "F-302" ), Category( "CAP Ships" ), Icon( "flight" )]
public sealed class CapF302 : CapFlightVehicle
{
	[Property, ClientEditable, Group( "Input" )] public ClientInput Missiles { get; set; } = new() { Action = "attack2" };
	[Property, ClientEditable, Group( "Input" )] public ClientInput RocketKey { get; set; } = new() { Action = "Flashlight" };
	[Property, ClientEditable, Group( "Input" )] public ClientInput BrakeKey { get; set; } = new() { Action = "Jump" };
	[Property, ClientEditable, Group( "Input" )] public ClientInput FlareKey { get; set; } = new() { Action = "Walk" };
	[Property, ClientEditable, Group( "Input" )] public ClientInput EjectKey { get; set; } = new() { Action = "Slot2" };
	[Property, ClientEditable, Group( "Input" )] public ClientInput WheelKey { get; set; } = new() { Action = "Duck" };
	[Property, ClientEditable, Group( "Input" )] public ClientInput CanopyKey { get; set; } = new() { Action = "Slot4" };

	/// <summary>The hull at which the missiles stop working (MissileDisable), before the guns do.</summary>
	const float MissilesFailAt = 250f;
	const float RocketSpeed = 4500f, RocketSeconds = 5f, RocketRest = 30f;

	public CapF302()
	{
		MaxHealth = 500;
		DamageScale = 0.2f; // OnTakeDamage: damage / 5
		WeaponsFailAt = 200;
		EngineFailsAt = 125;
		EngineSound = "f302/f302_engine.wav";
		ForwardSpeed = 1500; BoostSpeed = 2500; BackwardSpeed = 0;
		ForwardAccel = 7 * LuaTickRate;
		BlowsDust = true;
		Hover = false; // F-302s don't hover: below 200 u/s it falls
		CameraDistance = 850; CameraHeight = 250;
		CockpitEye = new Vector3( 130, 0, 40 );
		// 302turret: 3 bullets of 60 from each wing on every Think, five times a second
		GunMounts.Add( new Vector3( 205, 365, -80 ) );
		GunMounts.Add( new Vector3( 205, -365, -80 ) );
		GunDelay = 0.2f;
		GunColor = new Color( 1f, 0.74f, 0.38f ); // a machine gun's: CAP's AR2Tracer looked like a laser here
		// f302 cl_init Effects: fire clouds at both engines, the big one behind with the rocket
		Jets.Add( new CapJetSpec { At = new Vector3( -200, 120, -5 ), Size = 46f, Color = new Color( 0.93f, 0.93f, 0.73f ) } );
		Jets.Add( new CapJetSpec { At = new Vector3( -230, 0, 10 ), Size = 90f, Color = new Color( 1f, 0.75f, 0.4f ), BoostOnly = true } );
		Jets.Add( new CapJetSpec { At = new Vector3( -200, -120, -5 ), Size = 46f, Color = new Color( 0.93f, 0.93f, 0.73f ) } );
		foreach ( var part in new[] { "cocpit", "missile", "seat1", "seat2", "wheels" } ) Wreckage.Add( $"models/madman07/f302/{part}.vmdl" );
	}

	public override void EachKey( Func<string, ClientInput, ClientInput> f )
	{
		base.EachKey( f );
		Missiles = f( "Missiles", Missiles );
		RocketKey = f( "RocketKey", RocketKey );
		BrakeKey = f( "BrakeKey", BrakeKey );
		FlareKey = f( "FlareKey", FlareKey );
		WheelKey = f( "WheelKey", WheelKey );
		CanopyKey = f( "CanopyKey", CanopyKey );
		EjectKey = f( "EjectKey", EjectKey );
	}

	public override void ShipKeys( List<string> lines )
	{
		lines.Add( KeyLine( Missiles, "missiles" ) );
		lines.Add( KeyLine( RocketKey, "rocket booster (5 s, then 30 s to recharge)" ) );
		lines.Add( KeyLine( BrakeKey, "airbrake and turn about" ) );
		lines.Add( KeyLine( FlareKey, "flares against missiles and drones behind you" ) );
		lines.Add( KeyLine( WheelKey, "wheels" ) + "     " + KeyLine( CanopyKey, "canopy" ) );
		lines.Add( KeyLine( EjectKey, "EJECT" ) );
	}

	public override void ShipStatus( List<string> lines )
	{
		lines.Add( RocketLeft > 0f ? $"ROCKET  {RocketLeft:0.0} s" : RocketWait > 0f ? $"ROCKET READY IN  {RocketWait:0} s" : "ROCKET READY" );
	}

	// cl_init F302Hud: the panel along the bottom, or along the top from the cockpit; red for what is broken
	float _panelUp;

	protected override float DrawPanel()
	{
		_panelUp = _panelUp.Approach( View == 1 ? 1f : 0f, Time.Delta * 3f );
		// narrower from outside, clear of Sandbox's own health readout
		var size = 0.79f + 0.21f * _panelUp;
		var w = Screen.Width * size;
		var h = Screen.Height * size;
		var x = (Screen.Width - w) / 2f;
		var y = Screen.Height - h - 0.7f * h * _panelUp;
		PanelArt( "f302_hud/f302_hud", new Rect( x, y, w, h ), 0.6f );
		PanelText( x + w * 0.375f, y + h * 0.875f, "Missiles", h * 0.045f, Failing( MissilesFailAt ) ? PanelBad : PanelGood );
		PanelText( x + w * 0.625f, y + h * 0.875f, "Turrets", h * 0.045f, WeaponsOut ? PanelBad : PanelGood );
		PanelText( x + w * 0.5f, y + h * 0.82f, "Engine", h * 0.045f, EngineOut ? PanelBad : new Color( 0.4f, 0.7f, 1f ) );
		PanelText( x + w * 0.1125f, y + h * 0.8f, "Hull", h * 0.045f, Color.White );
		PanelText( x + w * 0.1125f, y + h * 0.86f, $"{Health / MaxHealth * 100f:0}%", h * 0.055f, Color.White );
		PanelText( x + w * 0.8875f, y + h * 0.83f, $"{Clamps.Length - MissilesFired} / {Clamps.Length}", h * 0.055f, Color.White );
		return Screen.Height * (0.8f + 0.16f * _panelUp);
	}

	// ---- Guns and missiles ---------------------------------------------------------------------------

	public override void FireGuns()
	{
		GunsFired();
		var target = AimPoint();
		foreach ( var mount in GunMounts )
		{
			var from = WorldTransform.PointToWorld( mount );
			for ( var i = 0; i < 3; i++ ) CapFx.Bullet( GameObject, Pilot?.GameObject, from, (target - from).Normal + Vector3.Random * 0.01f, 60f, GunColor, 2f, wait: i * 0.066f );
		}
		CapFx.BroadcastSound( "f302/f302_railgun.wav", WorldPosition, 1f, Game.Random.Float( 0.96f, 1.04f ) );
	}

	// FireMissiles: a 302missile homing on the pilot's aim (150 damage, 200 radius), one every 0.5 s from the clamps under
	// the wings (the clamp model's Rocket4, 1, 3, 2, in CAP's order); four new ones once all four are gone.
	static readonly Vector3[] Clamps = { new( 35, 241, -56 ), new( 35, -241.5f, -56 ), new( 16, 160, -29 ), new( 16, -160, -29 ) };
	[Sync( SyncFlags.FromHost )] public int MissilesFired { get; private set; }
	readonly List<GameObject> _flying = new();
	readonly List<GameObject> _hung = new();
	TimeSince _sinceMissile = 10;

	public Vector3 MissileTarget => _wired == Vector3.Zero ? AimPoint() : _wired;

	/// <summary>A wired place the missiles fly to instead of the pilot's aim; all zero: the aim (CAP: X, Y, Z).</summary>
	Vector3 _wired;
	[SignalInput( Id = nameof( TargetXInput ) ), Title( "Target X" )]
	public void TargetXInput( float v ) { if ( Networking.IsHost ) _wired.x = v; }
	[SignalInput( Id = nameof( TargetYInput ) ), Title( "Target Y" )]
	public void TargetYInput( float v ) { if ( Networking.IsHost ) _wired.y = v; }
	[SignalInput( Id = nameof( TargetZInput ) ), Title( "Target Z" )]
	public void TargetZInput( float v ) { if ( Networking.IsHost ) _wired.z = v; }

	void FireMissile()
	{
		_sinceMissile = 0;
		var from = WorldTransform.PointToWorld( Clamps[MissilesFired++] );
		var d = CapDroneProjectile.Launch( this, from, WorldRotation.Forward, 1f, CapDroneProjectile.MissileModel );
		d.Damage = 150f;
		d.Radius = 200f;
		d.MaxVelocity = 6000f;
		_flying.Add( d.GameObject );
		CapFx.BroadcastSound( "f302/missile_shoot_small.wav", from, 1f, 1f );
	}

	// ---- Rocket booster, airbrake, flares -------------------------------------------------------------

	/// <summary>Seconds of rocket left, and until it can be used again.</summary>
	[Sync( SyncFlags.FromHost )] public float RocketLeft { get; private set; }
	[Sync( SyncFlags.FromHost )] public float RocketWait { get; private set; }
	TimeSince _sinceBrake = 10, _sinceFlares = 10;

	protected override bool IsBoosting => RocketLeft > 0f;
	protected override float WantedSpeed => InWater ? 0f : RocketLeft > 0f && !EngineOut ? RocketSpeed : base.WantedSpeed;

	// Flares: every drone and missile within 1500 of a point well behind the ship goes off on them.
	void DropFlares()
	{
		_sinceFlares = 0;
		var at = WorldPosition - WorldRotation.Forward * 1250f;
		ShowFlares( WorldPosition - WorldRotation.Forward * 200f, -WorldRotation.Forward );
		foreach ( var d in Scene.GetAllComponents<CapDroneProjectile>().Where( d => d.Source != this && d.WorldPosition.Distance( at ) < 1500f ).ToList() )
		{
			CapFx.BroadcastGlow( d.WorldPosition, new Color( 1f, 0.7f, 0.3f ), 80f, 0.4f );
			CapFx.BroadcastSound( "jumper/jumperexplosion.mp3", d.WorldPosition, 0.8f, Game.Random.Float( 0.9f, 1.1f ) );
			d.GameObject.Destroy();
		}
	}

	[Rpc.Broadcast( NetFlags.HostOnly )]
	void ShowFlares( Vector3 at, Vector3 way )
	{
		for ( var i = 0; i < 14; i++ )
		{
			var v = way * Game.Random.Float( 300f, 900f ) + Vector3.Random * 350f + Vector3.Down * 120f;
			CapFx.Puff( at, v, new Color( 1f, 0.85f, 0.55f ), 26f, 6f, Game.Random.Float( 1f, 2f ) );
			CapFx.Puff( at, v * 0.8f, new Color( 0.6f, 0.6f, 0.6f, 0.4f ), 12f, 60f, Game.Random.Float( 1.5f, 2.5f ) );
		}
		CapFx.Glow( at, new Color( 1f, 0.85f, 0.6f ), 90f, 0.6f );
		CapFx.Sound( "f302/missilefire.wav", at, 0.8f, 1.3f );
	}

	// ---- Ejection seat, wheels, canopy ------------------------------------------------------------------

	[Sync( SyncFlags.FromHost )] public bool WheelsDown { get; private set; } = true;
	[Sync( SyncFlags.FromHost )] public bool CanopyOpen { get; private set; }
	/// <summary>The canopy went with the ejection seat.</summary>
	[Sync( SyncFlags.FromHost )] public bool CanopyGone { get; private set; }
	TimeSince _sinceWheels = 10, _sinceCanopy = 10, _ejected;

	// EjectorSeat: the pilot is shot out in their seat, the empty ship blows up 3 s later.
	void EjectPilot()
	{
		if ( CanopyGone || Pilot is not { } pilot ) return;
		CanopyGone = true;
		_ejected = 0;
		CapShipDebris.Throw( "models/madman07/f302/cocpit.vmdl", WorldPosition, WorldRotation, Body.Velocity );
		CapFx.BroadcastSound( "f302/missilefire.wav", WorldPosition, 1f, 0.8f );
		Seat.Eject( pilot );
		CapEjectionSeat.Launch( pilot, WorldTransform.PointToWorld( new Vector3( 95, 0, 90 ) ), WorldRotation, Body.Velocity );
	}

	SkinnedModelRenderer _wheels, _canopy;
	BoxCollider _wheelCollider;
	bool _shownWheels = true, _shownCanopy;

	protected override void OnStart()
	{
		base.OnStart();
		if ( PlaceholderHull ) return;
		AddPart( "clamps", "models/madman07/f302/rocket_clamp.vmdl", Vector3.Zero );
		AddPart( "seat1", "models/madman07/f302/seat1.vmdl", Vector3.Zero );
		AddPart( "seat2", "models/madman07/f302/seat2.vmdl", Vector3.Zero );
		_wheels = AddPart( "wheels", "models/madman07/f302/wheels.vmdl", Vector3.Zero );
		PlayOnce( _wheels, "Open", 50f );
		_wheelCollider = _wheels.GameObject.Parent.Components.Create<BoxCollider>();
		_wheelCollider.Flags |= ComponentFlags.NotSaved;
		_wheelCollider.Center = new Vector3( 80, 0, -98 );
		_wheelCollider.Scale = new Vector3( 180, 200, 24 );
		_canopy = HullRenderers.FirstOrDefault( r => r.IsValid() && r.GameObject.Name == "cocpit" ) as SkinnedModelRenderer;
		foreach ( var at in Clamps ) _hung.Add( CapDeviceParts.CapModel( GameObject, "missile", CapDroneProjectile.MissileModel, at, false ).GameObject );
	}

	protected override void OnUpdate()
	{
		base.OnUpdate();
		if ( _shownWheels != WheelsDown ) { _shownWheels = WheelsDown; PlayOnce( _wheels, WheelsDown ? "Open" : "Close" ); }
		if ( _wheelCollider.IsValid() ) _wheelCollider.Enabled = WheelsDown;
		if ( _shownCanopy != CanopyOpen ) { _shownCanopy = CanopyOpen; PlayOnce( _canopy, CanopyOpen ? "Open" : "Close" ); }
		if ( _canopy.IsValid() ) _canopy.Enabled = !CanopyGone;
		for ( var i = 0; i < _hung.Count; i++ ) _hung[i].Enabled = i >= MissilesFired;
	}

	// ---- Host --------------------------------------------------------------------------------------------

	protected override void OnFlightChanged( bool flying )
	{
		CanopyOpen = !flying; // shut on getting in, open on getting out
		if ( flying ) CapFx.BroadcastSound( "f302/f302_startup.wav", WorldPosition, 0.8f, 1f );
	}

	protected override void OnPilotControl()
	{
		if ( Missiles.Down() && _sinceMissile > 0.5f && MissilesFired < Clamps.Length && !Failing( MissilesFailAt ) ) FireMissile();
		if ( RocketKey.Pressed() && RocketWait <= 0f && !EngineOut )
		{
			RocketLeft = RocketSeconds;
			RocketWait = RocketRest;
			Throttle = RocketSpeed;
			CapFx.BroadcastSound( "f302/missilefire.wav", WorldPosition, 1f, 0.7f );
		}
		if ( BrakeKey.Pressed() && _sinceBrake > 1f && Throttle > 200f )
		{
			_sinceBrake = 0;
			RocketLeft = 0;
			Throttle = 200f;
			FlipAim();
		}
		if ( FlareKey.Pressed() && _sinceFlares > 3f ) DropFlares();
		if ( WheelKey.Pressed() && _sinceWheels > 1f ) { _sinceWheels = 0; WheelsDown = !WheelsDown; }
		if ( CanopyKey.Pressed() && _sinceCanopy > 1f && Throttle < 200f ) { _sinceCanopy = 0; CanopyOpen = !CanopyOpen; }
		if ( EjectKey.Pressed() ) EjectPilot();
	}

	protected override void OnFixedUpdate()
	{
		base.OnFixedUpdate();
		if ( !Networking.IsHost || !IsValid ) return;
		if ( RocketLeft > 0f ) RocketLeft = MathF.Max( 0f, RocketLeft - Time.Delta );
		if ( RocketWait > 0f ) RocketWait = MathF.Max( 0f, RocketWait - Time.Delta );
		if ( InFlight && CanopyOpen && Throttle > 200f ) CanopyOpen = false;
		if ( MissilesFired >= Clamps.Length )
		{
			_flying.RemoveAll( m => !m.IsValid() );
			if ( _flying.Count == 0 ) MissilesFired = 0;
		}
		if ( CanopyGone && _ejected > 3f ) Bang( null );
	}
}

/// <summary>The F-302's ejection seat (EjectorSeat): thrown up out of the ship with its pilot, comes down slowly, gone
/// once they get out of it.</summary>
[Hide]
public sealed class CapEjectionSeat : Component
{
	TimeSince _born, _empty;
	Rigidbody _body;
	BaseChair _chair;

	/// <summary>Host.</summary>
	public static void Launch( PlayerController pilot, Vector3 at, Rotation rotation, Vector3 velocity )
	{
		if ( !Networking.IsHost || !pilot.IsValid() ) return;
		var go = pilot.Scene.CreateObject();
		go.Name = "ejection_seat";
		go.WorldPosition = at;
		go.WorldRotation = Rotation.FromYaw( rotation.Yaw() );
		var box = go.Components.Create<BoxCollider>();
		box.Center = Vector3.Up * 16f;
		box.Scale = new Vector3( 26, 22, 32 );
		var body = go.Components.Create<Rigidbody>();
		// The seat model keeps its place in the ship: brought back over this object
		var model = new GameObject( go, true, "model" ) { LocalPosition = new Vector3( -95, 0, -17.5f ), LocalRotation = CapDeviceParts.ModelToSource };
		model.Components.Create<ModelRenderer>().Model = Model.Load( "models/madman07/f302/seat1.vmdl" );
		var chair = go.Components.Create<BaseChair>();
		chair.SeatPosition = new GameObject( go, true, "sit" ) { LocalPosition = new Vector3( 0, 0, 8 ) };
		chair.EyePosition = new GameObject( go, true, "eye" ) { LocalPosition = new Vector3( 0, 0, 48 ) };
		chair.TooltipTitle = "Ejection seat";
		go.Components.Create<CapEjectionSeat>();
		go.NetworkSpawn();
		body.Velocity = velocity * 0.5f + Vector3.Up * 900f;
		chair.Sit( pilot );
	}

	protected override void OnStart()
	{
		_born = _empty = 0;
		_body = GetComponent<Rigidbody>();
		_chair = GetComponent<BaseChair>();
	}

	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost || !_body.IsValid() ) return;
		if ( _chair.IsValid() && _chair.IsOccupied ) _empty = 0;
		if ( _empty > 1f && _born > 2f ) { GameObject.Destroy(); return; }
		if ( _body.Velocity.z < -320f ) _body.Velocity = _body.Velocity.WithZ( -320f );
		_body.AngularVelocity = Vector3.Zero;
	}
}

/// <summary>reference/cap_lua/lua/entities/sg_vehicle_glider.lua.</summary>
[Title( "Death Glider" ), Category( "CAP Ships" ), Icon( "flight" )]
public sealed class CapDeathGlider : CapFlightVehicle
{
	protected override bool HidesPilot => true;
	public CapDeathGlider()
	{
		MaxHealth = 300;
		EngineSound = "glider/deathglideridleoutside.wav";
		ForwardSpeed = 2000; BoostSpeed = 2750; BackwardSpeed = 0;
		ForwardAccel = 20 * LuaTickRate;
		Hover = false;
		CameraDistance = 850; CameraHeight = 250;
		// FireBlast: a size 6 staff pulse from each wing, on every fourth Think (Delay: 0, 3, 6, 9, 10), five a second
		GunMounts.Add( new Vector3( 60, -130, 0 ) );
		GunMounts.Add( new Vector3( 60, 130, 0 ) );
		GunDelay = 0.8f;
	}
}

/// <summary>reference/cap_lua/lua/entities/sg_vehicle_gate_glider.lua.</summary>
[Title( "Gate Glider" ), Category( "CAP Ships" ), Icon( "flight" )]
public sealed class CapGateGlider : CapFlightVehicle
{
	protected override bool HidesPilot => true;
	public CapGateGlider()
	{
		MaxHealth = 300;
		EngineSound = "glider/deathglideridleoutside.wav";
		ForwardSpeed = 1500; BoostSpeed = 2000; BackwardSpeed = -750;
		StrafeSpeed = 750; ClimbSpeed = 600;
		ForwardAccel = 10 * LuaTickRate; StrafeAccel = ClimbAccel = 7 * LuaTickRate;
		CameraDistance = 750; CameraHeight = 120;
		GunMounts.Add( new Vector3( 60, -80, 0 ) );
		GunMounts.Add( new Vector3( 60, 80, 0 ) );
		GunDelay = 0.8f; // like the death glider
	}
}

/// <summary>reference/cap_lua/lua/entities/sg_vehicle_dart.lua and dart_harvester.lua: hold the culling beam key to take
/// what is under the dart, the release key lets one thing out. Its hull grows back.</summary>
[Title( "Wraith Dart" ), Category( "CAP Ships" ), Icon( "flight" )]
public sealed class CapDart : CapFlightVehicle
{
	protected override bool HidesPilot => true;
	[Property, ClientEditable, Group( "Input" )] public ClientInput CullingBeam { get; set; } = new() { Action = "attack2" };
	[Property, ClientEditable, Group( "Input" )] public ClientInput Release { get; set; } = new() { Action = "Walk" };
	public override void EachKey( Func<string, ClientInput, ClientInput> f )
	{
		base.EachKey( f );
		CullingBeam = f( "CullingBeam", CullingBeam );
		Release = f( "Release", Release );
	}

	public override void ShipKeys( List<string> lines ) { lines.Add( KeyLine( CullingBeam, "culling beam (take people in)" ) ); lines.Add( KeyLine( Release, "let one out" ) ); }
	public override void ShipStatus( List<string> lines ) => lines.Add( Beaming ? $"CULLING BEAM  ·  HOLD {Stored} / {MaxStored}" : $"HOLD  {Stored} / {MaxStored}" );

	/// <summary>dart_harvester: MaxEnts.</summary>
	const int MaxStored = 10;

	[Sync( SyncFlags.FromHost )] public bool Beaming { get; set; }
	[Sync( SyncFlags.FromHost )] public int Stored { get; private set; }
	readonly CapCullBeam _beam = new() { MaxEnts = MaxStored };
	SoundHandle _beamLoop;

	// dart_harvester sits under the nose (the model's "Suck" attachment, at the ship's 0.65 scale), beam pointing down.
	Vector3 BeamFrom => WorldTransform.PointToWorld( new Vector3( 50.7f, 0, -20.8f ) );
	Vector3 BeamDir => -WorldRotation.Up;

	public CapDart()
	{
		MaxHealth = 500;
		BlowsDust = true;
		EngineSound = "vehicles/dartengine.wav";
		ForwardSpeed = 2000; BoostSpeed = 2500; BackwardSpeed = 0;
		StrafeSpeed = 750; ClimbSpeed = 750;
		ForwardAccel = 20 * LuaTickRate; StrafeAccel = ClimbAccel = 10 * LuaTickRate;
		CameraDistance = 650; CameraHeight = 190;
		CockpitEye = new Vector3( 40, 0, 16 );
		// FireTurrets: a size 10 blue pulse, the model's FireR and FireL in turn.
		GunMounts.Add( new Vector3( 71.5f, -19.5f, -8 ) );
		GunMounts.Add( new Vector3( 71.5f, 19.5f, -8 ) );
		GunsAlternate = true;
		GunDelay = 0.5f;
		GunPulseSize = 10f;
		GunColor = new Color( 0f, 0.37f, 0.72f );
		GunSound = "weapons/wraith_dart_shoot.mp3";
		Jets.Add( new CapJetSpec { At = new Vector3( -86, 0, 12 ), Size = 44f, Color = new Color( 0f, 0.45f, 0.75f ) } );
	}

	protected override Color HullColor => new( 0.3f, 0.32f, 0.4f );

	bool _held;

	protected override void OnPilotControl()
	{
		_held = CullingBeam.Down();
		if ( Release.Pressed() ) _beam.Spit( GameObject, BeamFrom, BeamDir, false );
	}

	protected override void OnFixedUpdate()
	{
		base.OnFixedUpdate();
		if ( !Networking.IsHost || !IsValid ) return;
		if ( !InFlight ) _held = false;
		Beaming = _held;
		_beam.Carry( BeamFrom );
		if ( Beaming ) _beam.Suck( GameObject, BeamFrom, BeamDir );
		Stored = _beam.Count;
		Repair( 2.5f * Time.Delta ); // Think: +0.5 every 0.2 s
	}

	protected override void OnUpdate()
	{
		base.OnUpdate();
		if ( Beaming && (!_beamLoop.IsValid() || !_beamLoop.IsPlaying) ) _beamLoop = CapFx.Play( "tech/wraith_cullbeam", WorldPosition, 0.6f, 1f );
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
/// offline below 150 health), a tenth of the damage, guns that overheat, ten passenger seats.</summary>
[Title( "Destiny Shuttle" ), Category( "CAP Ships" ), Icon( "flight" )]
public sealed class CapShuttle : CapFlightVehicle
{
	/// <summary>FireBlast's BlastCount: ten shots, two a volley, then the guns must cool right down.</summary>
	const float MaxHeat = 5f, CoolRate = 2.5f;
	[Sync( SyncFlags.FromHost )] public float Heat { get; private set; }
	[Sync( SyncFlags.FromHost )] public bool Overheated { get; private set; }

	public CapShuttle()
	{
		CockpitEye = new Vector3( 160, 0, 40 );
		CabinLight = new Vector3( 200, 0, 45 ); // its hull is dark: lit from the pilot's seat, right to the back
		CabinRadius = 600f;
		CabinBrightness = 8f;
		MaxHealth = 2000;
		DamageScale = 0.1f; // OnTakeDamage: damage / 10
		WeaponsFailAt = 250;
		ShieldFailsAt = 150;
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
		// Effects: the four nozzles, two more on each side with the boost
		var fire = new Color( 0.93f, 0.93f, 0.6f );
		foreach ( var side in new[] { -1f, 1f } )
		{
			Jets.Add( new CapJetSpec { At = new Vector3( -390, 270 * side, 40 ), Size = 70f, Color = fire } );
			Jets.Add( new CapJetSpec { At = new Vector3( -390, 190 * side, 67.5f ), Size = 60f, Color = fire } );
			Jets.Add( new CapJetSpec { At = new Vector3( -390, 365 * side, 20 ), Size = 45f, Color = fire, BoostOnly = true } );
			Jets.Add( new CapJetSpec { At = new Vector3( -390, 430 * side, 0 ), Size = 35f, Color = fire, BoostOnly = true } );
		}
	}

	public override void ShipStatus( List<string> lines )
	{
		var bars = (int)MathF.Round( Heat / MaxHeat * 10f );
		lines.Add( $"{(Overheated ? "GUNS OVERHEATED" : "GUN HEAT")}  {new string( '█', bars )}{new string( '░', 10 - bars )}" );
	}

	public override void FireGuns()
	{
		if ( Overheated ) return;
		base.FireGuns();
		Heat = MathF.Min( MaxHeat, Heat + 1f );
		if ( Heat >= MaxHeat ) Overheated = true;
		_sinceBlast = 0;
	}
	TimeSince _sinceBlast = 10;

	protected override void OnFixedUpdate()
	{
		base.OnFixedUpdate();
		if ( !Networking.IsHost || Heat <= 0f || !Overheated && _sinceBlast < 0.5f ) return;
		Heat = MathF.Max( 0f, Heat - CoolRate * Time.Delta );
		if ( Heat <= 0f ) Overheated = false;
	}
}

/// <summary>reference/cap_lua/lua/entities/sg_vehicle_teltac.lua. Doors (ToggleDoors, SpawnDoor, SpawnButtons):
/// the outer door is the hull's "hide"/"unhide" sequence, the two inner doors are inner_door models; each is solid
/// only while closed. The cloak, the ring bay (busy in flight except in landing mode), the short hyperspace jump, and
/// the ring laser fired at the ground in landing mode, and the second rings under the belly: dialled from the bay, they
/// put people down on the ground below (not once the ship stands on it). Not ported: life support.</summary>
[Title( "Tel'tak" ), Category( "CAP Ships" ), Icon( "flight" )]
public sealed class CapTeltak : CapFlightVehicle
{
	[Property, ClientEditable, Group( "Input" )] public ClientInput DoorKey { get; set; } = new() { Action = "Slot2" };
	[Property, ClientEditable, Group( "Input" )] public ClientInput JumpKey { get; set; } = new() { Action = "reload" };

	protected override bool HasCloak => true;
	protected override bool CockpitOnly => true;
	protected override bool CanDial => false; // R is the hyperdrive, and it's far too big for a gate
	[Sync( SyncFlags.FromHost )] public bool OuterOpen { get; private set; }
	[Sync( SyncFlags.FromHost )] public bool FrontOpen { get; private set; }
	[Sync( SyncFlags.FromHost )] public bool RearOpen { get; private set; }

	SkinnedModelRenderer _hull, _front, _rear;
	Collider _outerCol, _frontCol, _rearCol;
	bool _shownOuter, _shownFront, _shownRear;
	TimeSince _sinceDoor = 10;

	public CapTeltak()
	{
		MaxHealth = 20000;
		WeaponsFailAt = 1500;
		CloakFailsAt = 1000;
		Cabin = new BBox( new Vector3( -480, -170, 44 ), new Vector3( 600, 170, 245 ) );
		JoltOver = 0;
		KillRadius = 600;
		EngineSound = "vehicles/alkeshengine.wav";
		ForwardSpeed = 1000; BoostSpeed = 1750; BackwardSpeed = -1000;
		StrafeSpeed = 750; ClimbSpeed = 750;
		ForwardAccel = 20 * LuaTickRate; StrafeAccel = ClimbAccel = 10 * LuaTickRate;
		HoverAlways = true; // "let me hover always :)"
		CanRoll = false;
		CameraDistance = 1150; CameraHeight = 400;
		CabinLight = new Vector3( 380, 0, 150 );
		CabinRadius = 380f;
		CockpitEye = new Vector3( 500, -30, 130 );
		BlowsDust = true;
		OwnerGift = "cap/weapons/ringcaller.prefab";
		foreach ( var part in new[] { "chair", "engine", "panel1", "panel2", "wing1", "wing2" } ) Wreckage.Add( $"models/james/teltac/gib_{part}.vmdl" );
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
		// SpawnButtons (Source right = -y): 1-2 front door, 3-4 rear door, 5 outer door.
		Button( new Vector3( 178, 35, 105 ), 1 );
		Button( new Vector3( 136, -35, 105 ), 1 );
		Button( new Vector3( -142, 30, 105 ), 2 );
		Button( new Vector3( -200, -30, 105 ), 2 );
		Button( new Vector3( 285, -149, 105 ), 0 );
	}

	Collider Box( string name, Vector3 at, Vector3 size )
	{
		var go = new GameObject( GameObject, true, name ) { NetworkMode = NetworkMode.Never, Flags = GameObjectFlags.NotSaved, LocalPosition = at };
		var box = go.Components.Create<BoxCollider>();
		box.Scale = size;
		return box;
	}

	SkinnedModelRenderer InnerDoor( Vector3 at, out Collider col )
	{
		var r = AddPart( "inner_door", "models/james/teltac/inner_door.vmdl", at );
		var box = r.GameObject.Components.Create<BoxCollider>();
		box.Center = r.Model.Bounds.Center;
		box.Scale = r.Model.Bounds.Size;
		col = box;
		return r;
	}

	void Button( Vector3 at, int door )
	{
		var go = new GameObject( GameObject, true, "door_button" ) { NetworkMode = NetworkMode.Never, Flags = GameObjectFlags.NotSaved, LocalPosition = at };
		go.Components.Create<BoxCollider>().Scale = new Vector3( 8, 8, 8 );
		var b = go.Components.Create<CapTeltakButton>();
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
		// "hide" opens the outer door. CAP plays "close" to open the inner ones: they showed shut when open, and open when shut.
		ShowDoor( _hull, OuterOpen, ref _shownOuter, "hide", "unhide", 0.4f, _outerCol );
		ShowDoor( _front, FrontOpen, ref _shownFront, "open", "close", 0.5f, _frontCol );
		ShowDoor( _rear, RearOpen, ref _shownRear, "open", "close", 0.5f, _rearCol );
	}

	static void ShowDoor( SkinnedModelRenderer r, bool open, ref bool shown, string opening, string closing, float rate, Collider col )
	{
		if ( col.IsValid() ) col.Enabled = !open;
		if ( open == shown ) return;
		shown = open;
		PlayOnce( r, open ? opening : closing, rate );
	}

	protected override void OnFlightChanged( bool flying )
	{
		Charge = 0;
		if ( flying && OuterOpen ) { _sinceDoor = 10; ToggleDoor( 0 ); }
	}

	// ---- Views: the cockpit, and straight down through the ring bay (CAP: for landing and the laser) ----

	public override int Views => 2;
	public override void SetView( CameraComponent camera, int view, Rotation aim )
	{
		if ( view < 2 ) { base.SetView( camera, view, aim ); return; }
		camera.WorldPosition = WorldTransform.PointToWorld( new Vector3( 0, 0, -115 ) );
		camera.WorldRotation = Rotation.LookAt( -WorldRotation.Up, WorldRotation.Forward );
	}

	// ---- Hyperspace jump (HyperSpace, HYPERSPACE key) ---------------------------------------------------

	const float MaxCharge = 15000f, ChargeRate = 3500f, JumpFailsAt = 500f;
	[Sync( SyncFlags.FromHost )] public float Charge { get; private set; }

	/// <summary>Where the jump goes: a wired place, or ahead by the charge when nothing is wired.</summary>
	[Sync( SyncFlags.FromHost )] public Vector3 Destination { get; private set; }
	[SignalInput( Id = nameof( JumpXInput ) ), Title( "Hyperspace X" )]
	public void JumpXInput( float v ) { if ( Networking.IsHost ) Destination = Destination.WithX( v ); }
	[SignalInput( Id = nameof( JumpYInput ) ), Title( "Hyperspace Y" )]
	public void JumpYInput( float v ) { if ( Networking.IsHost ) Destination = Destination.WithY( v ); }
	[SignalInput( Id = nameof( JumpZInput ) ), Title( "Hyperspace Z" )]
	public void JumpZInput( float v ) { if ( Networking.IsHost ) Destination = Destination.WithZ( v ); }

	void Hyperspace()
	{
		var to = Destination;
		if ( to == Vector3.Zero )
		{
			// Not into the map: CAP's ship went through anything, and out of the world with it
			to = WorldPosition + WorldRotation.Forward * Charge;
			var wall = Scene.Trace.Sphere( 300f, WorldPosition, to ).IgnoreDynamic().IgnoreKeyframed().IgnoreGameObjectHierarchy( GameObject ).Run();
			if ( wall.Hit ) to = wall.EndPosition;
		}
		var by = to - WorldPosition;
		var hull = GameObject.GetBounds();
		// Whoever stands inside comes along
		foreach ( var p in Scene.GetAllComponents<Player>().Where( p => p.GameObject.Root != GameObject && hull.Contains( p.WorldPosition ) ).ToList() )
			CapFx.BroadcastPlace( p.GameObject, p.WorldPosition + by );
		ShowJump( WorldPosition, to );
		WorldPosition = to;
		Transform.ClearInterpolation();
	}

	[Rpc.Broadcast( NetFlags.HostOnly )]
	void ShowJump( Vector3 from, Vector3 to )
	{
		var blue = new Color( 0.45f, 0.65f, 1f );
		foreach ( var at in new[] { from, to } )
		{
			CapFx.Glow( at, blue, 500f, 0.9f );
			CapFx.Glow( at, Color.White, 220f, 0.5f );
			CapFx.Sound( "tech/hyperwindow.wav", at, 1f, 1f );
			CapFx.Shake( at, 4f, 1f, 2500f );
		}
		if ( Pilot is { IsProxy: false } ) CapScreenFlash.White( 0.4f );
	}

	// ---- Ring laser (ring_base StartLaser: energy_laser "ONeill") ------------------------------------------

	const float LaserSeconds = 30f, LaserRest = 60f;
	[Sync( SyncFlags.FromHost )] public float LaserLeft { get; private set; }
	[Sync( SyncFlags.FromHost )] public float LaserWait { get; private set; }
	CapEnergyBeam _laser;
	TimeSince _sinceRings;

	void StopLaser()
	{
		if ( LaserLeft <= 0f ) return;
		LaserLeft = 0f;
		LaserWait = LaserRest;
		if ( _laser.IsValid() ) _laser.GameObject.Destroy();
	}

	protected override void OnPilotControl()
	{
		if ( Cloak.Pressed() ) ToggleCloak();
		if ( DoorKey.Pressed() ) ToggleDoor( 0 );
		if ( JumpKey.Down() && LaserLeft <= 0f && !Failing( JumpFailsAt ) ) Charge = MathF.Min( MaxCharge, Charge + ChargeRate * Time.Delta );
		else if ( Charge > 0f )
		{
			if ( Charge > MaxCharge / 4f ) Hyperspace();
			Charge = 0f;
		}
		if ( Shoot.Pressed() && LandingMode && !Cloaked && !WeaponsOut && LaserLeft <= 0f && LaserWait <= 0f )
		{
			LaserLeft = LaserSeconds;
			var from = WorldTransform.PointToWorld( new Vector3( 0, 0, -20 ) );
			_laser = CapEnergyBeam.Fire( GameObject, Pilot?.GameObject, from, -WorldRotation.Up, LaserSeconds, 90f, new Color( 0.2f, 0.35f, 1f ), 30000f, 1f, true, hums: true );
		}
	}

	protected override float WantedSpeed => LandingMode ? 0f : base.WantedSpeed;

	protected override void OnFixedUpdate()
	{
		StrafeSpeed = LandingMode ? 0f : 750f; // landing: only up, down and round
		base.OnFixedUpdate();
		if ( !Networking.IsHost || !IsValid ) return;
		if ( LaserLeft > 0f )
		{
			LaserLeft = MathF.Max( 0.001f, LaserLeft - Time.Delta );
			if ( LaserLeft <= 0.001f || !LandingMode || Cloaked ) StopLaser();
		}
		else if ( LaserWait > 0f ) LaserWait = MathF.Max( 0f, LaserWait - Time.Delta );

		if ( _sinceRings < 0.2f ) return;
		_sinceRings = 0;
		var busy = InFlight && !LandingMode || LaserLeft > 0f;
		var belly = WorldTransform.PointToWorld( new Vector3( 0, 0, 7 ) );
		foreach ( var ring in GameObject.Children.Where( c => c.Name.StartsWith( "ring_" ) ).Select( c => c.Components.Get<CapRingTransporter>() ).Where( r => r.IsValid() ).ToList() )
			ring.Unusable = busy || ring.GameObject.Name == "ring_out" && Scene.Trace.Ray( belly, belly - WorldRotation.Up * 120f )
				.IgnoreGameObjectHierarchy( GameObject ).WithoutTags( "trigger", "player" ).Run().Hit;
	}

	public override void EachKey( Func<string, ClientInput, ClientInput> f )
	{
		base.EachKey( f );
		DoorKey = f( "DoorKey", DoorKey );
		JumpKey = f( "JumpKey", JumpKey );
	}

	public override void ShipKeys( List<string> lines )
	{
		lines.Add( KeyLine( JumpKey, "hold to charge a hyperspace jump, let go to jump" ) );
		lines.Add( KeyLine( Shoot, "ring laser, in landing mode" ) );
		lines.Add( KeyLine( DoorKey, "outer door" ) );
	}

	public override void ShipStatus( List<string> lines )
	{
		if ( Failing( JumpFailsAt ) ) lines.Add( "HYPERDRIVE OFFLINE" );
		else if ( Charge > 0f ) lines.Add( $"HYPERDRIVE CHARGE  {Charge / MaxCharge * 100f:0}%{(Charge > MaxCharge / 4f ? "  ·  LET GO TO JUMP" : "")}" );
		if ( LaserLeft > 0f ) lines.Add( $"RING LASER  {LaserLeft:0} s" );
		else if ( LaserWait > 0f ) lines.Add( $"BEAM COOLDOWN  {LaserWait:0} s" );
		else if ( LandingMode ) lines.Add( $"RING LASER READY  ({KeyName( Shoot )})" );
	}
}

/// <summary>reference/cap_lua/lua/entities/teltak_button.lua: Use toggles one of the Tel'tak's doors.</summary>
public sealed class CapTeltakButton : Component, Component.IPressable
{
	public CapTeltak Ship { get; set; }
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

/// <summary>reference/cap_lua/lua/entities/sg_vehicle_daedalus/. Turns slowly (half a degree a tick): towards the aim
/// while a throttle key is held, with A and D otherwise; climbs straight up. Eight railgun turrets, the Asgard beam from
/// one of its six emitters, eight pairs of missiles (keys 1 to 8), and CAP's two gunner's views, under and over the
/// ship. It could not be destroyed in CAP. Its hangar and its hyperdrive did nothing there either.</summary>
[Title( "Daedalus" ), Category( "CAP Ships" ), Icon( "flight" )]
public sealed class CapDaedalus : CapFlightVehicle
{
	const float TurnSpeed = 0.5f * LuaTickRate, BeamSeconds = 1.5f, BeamEvery = 0.2f;

	public CapDaedalus()
	{
		MaxHealth = 50000;
		JoltOver = 0;
		DiesWithPilot = false;
		EngineSound = "ships/cargo_ship_interor_idle.wav";
		ForwardSpeed = 2000; BoostSpeed = 3000; BackwardSpeed = -500;
		ClimbSpeed = 300;
		ForwardAccel = ClimbAccel = 10 * LuaTickRate;
		HoverAlways = true;
		CanRoll = false;
		CameraDistance = 4000; CameraHeight = 1200;
		ViewKey = new() { Action = "reload" }; // 1 to 8 are the missiles
		for ( var i = 1; i <= Tubes.Length; i++ ) _tubeKeys.Add( new ClientInput { Action = "Slot" + i } );
		// The hull's turret attachments: TLF, TRF, TLM, TRM, TLT, TRT, TLB, TRB
		foreach ( var at in new Vector3[] { new( 1973, 451, 40 ), new( 844, 271, 298 ), new( -282, 559, 402 ), new( -432, 1704, 62 ) } )
		{
			GunMounts.Add( at );
			GunMounts.Add( at.WithY( -at.y ) );
		}
		GunDelay = 0.1f;
		GunColor = new Color( 1f, 0.9f, 0.6f );
		// ELB, ELM1, ELM2, ELS1, ELS2 and their mirrors
		var fire = new Color( 0.93f, 0.93f, 0.73f );
		foreach ( var side in new[] { 1f, -1f } )
		{
			Jets.Add( new CapJetSpec { At = new Vector3( -2358, 525 * side, -119 ), Size = 260f, Color = fire } );
			Jets.Add( new CapJetSpec { At = new Vector3( -2336, 1750 * side, -133 ), Size = 170f, Color = fire } );
			Jets.Add( new CapJetSpec { At = new Vector3( -2336, 1465 * side, -133 ), Size = 170f, Color = fire } );
			Jets.Add( new CapJetSpec { At = new Vector3( -2268, 1960 * side, -223 ), Size = 90f, Color = fire } );
			Jets.Add( new CapJetSpec { At = new Vector3( -2268, 1268 * side, -78 ), Size = 90f, Color = fire } );
		}
	}

	protected override Color HullColor => new( 0.5f, 0.5f, 0.52f );
	protected override bool CanDial => false;
	protected override bool CanLand => false;

	[Property, ClientEditable, Group( "Input" )] public ClientInput AsgardBeam { get; set; } = new() { Action = "attack2" };
	public override void EachKey( Func<string, ClientInput, ClientInput> f )
	{
		base.EachKey( f );
		AsgardBeam = f( "AsgardBeam", AsgardBeam );
	}

	public override void ShipKeys( List<string> lines )
	{
		lines.Add( KeyLine( AsgardBeam, "Asgard beam" ) );
		lines.Add( "1 to 8   a pair of missiles each" );
		lines.Add( $"Hold a throttle key to turn towards the aim; {KeyName( Left )} and {KeyName( Right )} turn it too" );
	}

	public override void ShipStatus( List<string> lines )
	{
		if ( View == 0 ) lines.Add( BeamWait > 0f ? "ASGARD BEAM FIRING" : "ASGARD BEAM READY" );
		else lines.Add( View == 1 ? "GUNNER'S VIEW: BELOW" : "GUNNER'S VIEW: ABOVE" );
	}

	// cl_init DaedalusHUD: the two panels in the corners; from the gunners' views, what is loaded, along the top
	protected override float DrawPanel()
	{
		var w = Screen.Width;
		var h = Screen.Height;
		var s = h / 1080f;
		var left = h - 105f * s; // above Sandbox's own health readout
		var hull = Health / MaxHealth * 100f;
		var sublight = Body.IsValid() ? Body.Velocity.Dot( WorldRotation.Forward ) / BoostSpeed * 100f : 0f;
		PanelArt( "bc304_hud/mainhud_left", new Rect( 0, left - 512 * s, 256 * s, 512 * s ) );
		PanelArt( "bc304_hud/mainhud_right", new Rect( w - 256 * s, h - 512 * s, 256 * s, 512 * s ) );
		for ( var i = 1; i <= 15; i++ )
			if ( hull > i * 6.5f ) PanelArt( "bc304_hud/power_hull_shield_bar", new Rect( (141 - i * 8) * s, left - 158 * s, 5 * s, 20 * s ) );
		for ( var i = 1; i <= 18; i++ )
			PanelArt( "bc304_hud/power_hull_shield_bar", new Rect( (15 + i * 8) * s, left - 48 * s, 5 * s, 26 * s ) );
		PanelText( 120 * s, left - 92 * s, "Naquadah", 15f * s, Color.White );
		PanelArt( "bc304_hud/on_off_button", new Rect( w - 40 * s, h - 90 * s, 8 * s, 8 * s ) ); // no shields
		for ( var i = 1; i <= 10; i++ )
			if ( sublight > i * 10 - 2f ) PanelArt( "bc304_hud/sublightengine_bar", new Rect( w - 93 * s, h - (145 + i * 12) * s, 45 * s, 7 * s ) );
		if ( sublight < -1f ) PanelArt( "bc304_hud/sublightengine_bar", new Rect( w - 93 * s, h - 135 * s, 45 * s, 7 * s ) );
		if ( hull < 20f && RealTime.Now % 1f < 0.5f ) PanelArt( "bc304_hud/breachwarning", new Rect( w / 2 - 256 * s, h / 2 - 200 * s, 512 * s, 128 * s ) );
		if ( View > 0 )
		{
			PanelArt( "bc304_hud/weaponshud_middle", new Rect( w / 2 - 256 * s, 0, 512 * s, 64 * s ) );
			PanelArt( "bc304_hud/weaponshud_left", new Rect( 0, 0, 256 * s, 64 * s ) );
			PanelArt( "bc304_hud/weaponshud_right", new Rect( w - 256 * s, 0, 256 * s, 64 * s ) );
			for ( var i = 0; i < Tubes.Length; i++ )
				if ( (TubesReady & 1 << i) != 0 ) PanelArt( "bc304_hud/weapons_bar", new Rect( w / 2 + (i < 4 ? i * 14 - 66 : i * 14 - 42) * s, 46 * s, 8 * s, 8 * s ) );
			foreach ( var x in new[] { 40, 56, 122, 138, 206, 222 } )
			{
				if ( !WeaponsOut ) PanelArt( "bc304_hud/weapons_bar", new Rect( x * s, 55 * s, 8 * s, 8 * s ) );
				if ( BeamWait <= 0f ) PanelArt( "bc304_hud/weapons_bar", new Rect( w - (264 - x) * s, 55 * s, 8 * s, 8 * s ) );
			}
		}
		return h * 0.97f;
	}

	/// <summary>One bit for each pair of missile tubes that can fire.</summary>
	[Sync( SyncFlags.FromHost )] public int TubesReady { get; private set; }

	// ---- Flight -------------------------------------------------------------------------------------------

	Angles _heading;
	float _climb;

	protected override void OnFlightChanged( bool flying )
	{
		_heading = WorldRotation.Angles().WithRoll( 0 );
		_climb = 0;
	}

	protected override bool SteerItself( float dt )
	{
		Throttle = Throttle.Approach( WantedSpeed, (WantedSpeed > ForwardSpeed ? 40f : 10f) * LuaTickRate * dt );
		_climb = _climb.Approach( ClimbSpeed * ClimbKeys, ClimbAccel * dt );
		var turn = 0f;
		if ( Throttling )
		{
			turn = MathX.DeltaDegrees( _heading.yaw, AimAngles.yaw ).Clamp( -TurnSpeed * dt, TurnSpeed * dt );
			_heading.pitch = _heading.pitch.Approach( AimAngles.pitch, TurnSpeed * dt );
		}
		else turn = SideKeys * TurnSpeed * dt;
		_heading.yaw += turn;
		// Banks into the turn, more the faster it goes
		var bank = -turn / dt / LuaTickRate * (Body.Velocity.Length / 40f).Clamp( 0f, 60f );
		_heading.roll = _heading.roll.LerpTo( bank, 2f * dt );
		TurnTo( _heading.ToRotation(), 4f );
		var want = WorldRotation.Forward * Throttle + Vector3.Up * _climb;
		Body.Velocity = Body.Velocity.LerpTo( want, 1f - MathF.Exp( -4f * dt ) );
		return true;
	}

	// ---- Views: under and over the ship, aiming with the mouse (TargetMode) ------------------------------------

	public override int Views => 2;
	Vector3 Eye( int view ) => WorldTransform.PointToWorld( Vector3.Up * (view == 1 ? -500f : 1000f) );
	protected override Vector3 AimFrom => AimView == 0 ? WorldPosition : Eye( AimView );

	public override void SetView( CameraComponent camera, int view, Rotation aim )
	{
		camera.WorldPosition = Eye( view );
		camera.WorldRotation = aim;
	}

	// ---- Railguns (sg_turret_daedalus: 0.5 degrees a tick, pitch 0 to 60) ---------------------------------------

	/// <summary>What the pilot aims at: the turrets turn to it, the missiles fly to it.</summary>
	[Sync( SyncFlags.FromHost )] public Vector3 AimSpot { get; private set; }
	readonly List<GameObject> _turrets = new();
	int _gun;

	protected override void OnStart()
	{
		base.OnStart();
		AimSpot = WorldPosition + WorldRotation.Forward * 10000f;
		if ( PlaceholderHull ) return;
		foreach ( var at in GunMounts )
		{
			var pivot = new GameObject( GameObject, true, "turret" ) { NetworkMode = NetworkMode.Never, Flags = GameObjectFlags.NotSaved, LocalPosition = at };
			CapDeviceParts.CapModel( pivot, "model", "models/madman07/daedalus/turret.vmdl", Vector3.Zero, false );
			_turrets.Add( pivot );
		}
	}

	protected override void OnUpdate()
	{
		base.OnUpdate();
		foreach ( var t in _turrets )
		{
			var want = InFlight ? Rotation.LookAt( WorldTransform.PointToLocal( AimSpot ) - t.LocalPosition ) : Rotation.Identity;
			var gap = t.LocalRotation.Distance( want );
			if ( gap > 0.01f ) t.LocalRotation = Rotation.Slerp( t.LocalRotation, want, (TurnSpeed * Time.Delta / gap).Clamp( 0f, 1f ) );
		}
	}

	// Eight turrets of two barrels, 10 damage each, ten times a second: here four heavier shots a volley, for the same total.
	public override void FireGuns()
	{
		GunsFired();
		for ( var i = 0; i < 4; i++ )
		{
			var n = _gun++;
			var from = WorldTransform.PointToWorld( GunMounts[n % GunMounts.Count] ) + (AimSpot - WorldPosition).Normal * 70f + Vector3.Up * 16f;
			CapFx.Bullet( GameObject, Pilot?.GameObject, from, (AimSpot - from).Normal + Vector3.Random * 0.004f, 40f, GunColor, 8f, 40000f );
			CapFx.BroadcastGlow( from, GunColor, 40f, 0.06f );
		}
		CapFx.BroadcastSound( "weapons/railgun_shoot.wav", WorldTransform.PointToWorld( GunMounts[_gun % GunMounts.Count] ), 1f, Game.Random.Float( 0.97f, 1.03f ) );
	}

	// ---- Asgard beam and missiles -----------------------------------------------------------------------------

	[Sync( SyncFlags.FromHost )] public float BeamWait { get; private set; }
	static readonly Vector3[] Emitters = { new( -1109, 851, -288 ), new( 2450, 411, -155 ), new( -540, 506, 182 ), new( -1108, -850, -287 ), new( 2450, -407, -155 ), new( -540, -481, 182 ) };
	/// <summary>RR1..8 and RL1..8 along the back of the ship.</summary>
	static readonly float[] Tubes = { 2106, 1984, 1867, 1749, 1631, 1509, 1389, 1270 };
	readonly float[] _tubeWait = new float[8];
	readonly List<ClientInput> _tubeKeys = new();

	protected override void OnPilotControl()
	{
		if ( AsgardBeam.Down() && BeamWait <= 0f && !WeaponsOut ) FireBeam();
		for ( var i = 0; i < Tubes.Length; i++ )
			if ( _tubeWait[i] <= 0f && _tubeKeys[i].Pressed() ) FireMissiles( i );
	}

	TimeSince _sinceBeam = 10;

	// FireAsgard: another beam ten times a second (here five) while the key is held, each from a random emitter, and only
	// one whose way isn't blocked by the ship itself
	void FireBeam()
	{
		foreach ( var e in Emitters.OrderBy( _ => Game.Random.Float() ).ToList() )
		{
			var from = WorldTransform.PointToWorld( e );
			var way = (AimSpot - from).Normal;
			var self = Scene.Trace.Ray( from + way * 120f, from + way * 6000f ).WithoutTags( "trigger", "projectile" ).Run();
			if ( self.Hit && self.GameObject.IsValid() && self.GameObject.Root == GameObject.Root ) continue;
			BeamWait = BeamEvery;
			CapEnergyBeam.Fire( GameObject, Pilot?.GameObject, from, way, BeamSeconds, 20f, new Color( 0.47f, 0.69f, 1f ), 40000f, 0.75f, speed: CapEnergyBeam.CannonSpeed );
			// CAP's are silent: once for as long as the key is held
			if ( _sinceBeam > 1f ) CapFx.BroadcastSound( "weapons/asgard_beam.wav", from, 1f, 1f );
			_sinceBeam = 0;
			CapFx.BroadcastGlow( from, new Color( 0.47f, 0.69f, 1f ), 80f, 0.4f );
			return;
		}
	}

	void FireMissiles( int tube )
	{
		_tubeWait[tube] = 3f;
		foreach ( var side in new[] { -100f, 110f } )
		{
			var from = WorldTransform.PointToWorld( new Vector3( Tubes[tube], side, 340 ) );
			var d = CapDroneProjectile.Launch( this, from, WorldRotation.Up, 2f, CapDroneProjectile.MissileModel );
			d.Damage = 150f;
			d.Radius = 200f;
			d.Fuel = 40000f;
			CapFx.BroadcastSound( "f302/missile_shoot_small.wav", from, 1f, 1f );
		}
	}

	protected override void OnFixedUpdate()
	{
		base.OnFixedUpdate();
		if ( !Networking.IsHost || !IsValid ) return;
		if ( InFlight ) AimSpot = AimPoint();
		if ( BeamWait > 0f ) BeamWait = MathF.Max( 0f, BeamWait - Time.Delta );
		var ready = 0;
		for ( var i = 0; i < _tubeWait.Length; i++ )
		{
			_tubeWait[i] -= Time.Delta;
			if ( _tubeWait[i] <= 0f ) ready |= 1 << i;
		}
		TubesReady = ready;
	}
}
