// Port of CAP's puddle jumper, reference/cap_lua/lua/entities/puddle_jumper/ (init.lua,
// server/sv_physics.lua, server/sv_toggles.lua, cl_init.lua key defaults). RononDex, aVoN.
//
// Ported: flight numbers (750 u/s, 1750 with the drive pods out, -600 back, 700 strafe and climb),
// drive pods ("SPD"), weapon pods ("WEPPODS"), cloak ("CLOAK", 2 s lockout; firing while cloaked
// uncloaks), the rear hatch ("DOOR", not with the drive pods out), engine standby ("HOVER" =
// HoverAlways). The placeholder hull is hollow (floor, roof, sides, nose and the hatch) so players
// can walk in, and small enough to fit through the Phase 1 gate.
// Also: drones (sv_drones.lua: six in the weapon pods, in CAP's order), the bulkhead door, 500 health (a tenth of the
// damage) with the systems failing one after the other, the ship shield (Slot5, CAP: G), the autopilot (3: lines up with
// the gate in front and flies through it), the headlights, the DHD window from the cockpit (R), the rear door that shuts
// itself in flight, CAP's sounds and wreckage, its panel and its life signs display (from the cockpit); water wears it
// down unless the shield holds it off. Not ported: life support.

[Title( "Puddle Jumper" ), Category( "CAP Ships" ), Icon( "flight" )]
public sealed class CapPuddleJumper : CapFlightVehicle
{
	const float PodsClosedSpeed = 750, PodsOpenSpeed = 1750;

	[Property, ClientEditable, Group( "Input" )] public ClientInput Hatch { get; set; } = new() { Action = "Slot2" };
	[Property, ClientEditable, Group( "Input" )] public ClientInput WeaponPods { get; set; } = new() { Action = "Slot4" };
	[Property, ClientEditable, Group( "Input" )] public ClientInput Fire { get; set; } = new() { Action = "attack1" };
	[Property, ClientEditable, Group( "Input" )] public ClientInput Standby { get; set; } = new() { Action = "Symmetry" };
	[Property, ClientEditable, Group( "Input" )] public ClientInput LightKey { get; set; } = new() { Action = "Flashlight" };
	[Property, ClientEditable, Group( "Input" )] public ClientInput AutoPilotKey { get; set; } = new() { Action = "Slot3" };

	[Sync( SyncFlags.FromHost )] public bool HatchOpen { get; private set; }
	/// <summary>The bulkhead between cockpit and rear compartment (sv_toggles.lua ToggleBulkHead); closed at spawn.</summary>
	[Sync( SyncFlags.FromHost )] public bool BulkheadOpen { get; private set; }
	TimeSince _sinceBulkhead = 10;
	[Sync( SyncFlags.FromHost )] public bool DrivePodsOpen { get; private set; }
	[Sync( SyncFlags.FromHost )] public bool WeaponPodsOpen { get; private set; }
	[Sync( SyncFlags.FromHost )] public bool Lights { get; private set; }
	[Sync( SyncFlags.FromHost )] public bool Autopilot { get; private set; }
	/// <summary>Drones gone from the pods, 0 to 6; full again once they have all gone out.</summary>
	[Sync( SyncFlags.FromHost )] public int DronesFired { get; private set; }

	GameObject _hatch;
	float _hatchAngle;

	public CapPuddleJumper()
	{
		MaxHealth = 500;
		DamageScale = 0.1f; // sv_damage.lua
		CloakFailsAt = 300;
		Cabin = new BBox( new Vector3( -251, -52, -56 ), new Vector3( 95, 52, 52 ) );
		ShieldFailsAt = 250;
		WeaponsFailAt = 200;
		EngineFailsAt = 100;
		LimpSpeed = PodsClosedSpeed;
		DiesWithPilot = false;
		KillRadius = 500;
		foreach ( var part in new[] { "backdoor", "front", "internal", "wepleft", "wepright", "wingleft", "wingright" } )
			Wreckage.Add( $"models/iziraider/jumper/gibs/{part}.vmdl" );
		// cl_init.lua: the blue core and the heat haze behind each drive pod
		Jets.Add( new CapJetSpec { At = new Vector3( -205, 70, -10 ), Size = 26f, Color = new Color( 0.55f, 0.75f, 1f ), Attachment = "epodleft" } );
		Jets.Add( new CapJetSpec { At = new Vector3( -205, -70, -11 ), Size = 26f, Color = new Color( 0.55f, 0.75f, 1f ), Attachment = "epodright" } );
		CockpitEye = new Vector3( 75, 0, 25 );
		CabinLight = new Vector3( -30, 0, 32 );
		BlowsDust = true;
		OwnerGift = "cap/weapons/jumper_remote.prefab";
		EngineSound = "jumper/jumperengineloop.wav";
		ForwardSpeed = BoostSpeed = PodsClosedSpeed; // shift opens the drive pods instead of boosting
		BackwardSpeed = -600;
		StrafeSpeed = ClimbSpeed = 700;
		ForwardAccel = 6.75f * LuaTickRate;
		StrafeAccel = ClimbAccel = 8 * LuaTickRate;
		Hover = true;
		MaxBank = 45;
		BankSpeed = 1000;
		CameraDistance = 700; // View.Distance
		CameraHeight = 150;
	}

	public override bool JetsLit => DrivePodsOpen;
	protected override bool CanLand => false; // 3 is the autopilot
	protected override bool AimMarker => WeaponPodsOpen;

	protected override Color HullColor => new( 0.45f, 0.47f, 0.42f );

	protected override void OnStart()
	{
		base.OnStart();
		if ( PlaceholderHull ) BuildHatch();
		else _anim = GameObject.Children.FirstOrDefault( c => c.Name == "model" )?.Components.Get<SkinnedModelRenderer>();
		// sv_spawn.lua SpawnToggleButton: the two rear door panels (inside, by the hatch).
		AddButton( new Vector3( -226.5f, -32.6f, 17.3f ), false ); // CAP (-238,-38,12), moved onto the panel surface
		AddButton( new Vector3( -221.2f, 37.8f, 9.7f ), false );
		AddButton( new Vector3( -40f, -29f, 12f ), true ); // the bulkhead's two panels, one each side
		AddButton( new Vector3( -32f, 29f, 12f ), true );
		// CAP's bulkhead is the invisible "internal" gib (sv_spawn.lua SpawnBulkHeadDoor); box from its .phy hull.
		var bulk = new GameObject( GameObject, true, "bulkhead_collision" ) { NetworkMode = NetworkMode.Never, Flags = GameObjectFlags.NotSaved, LocalPosition = new Vector3( -35.3f, 0, -2.2f ) };
		_bulkCollider = bulk.Components.Create<BoxCollider>();
		_bulkCollider.Scale = new Vector3( 4, 50, 108 );
		// CAP closes the back with an invisible "backdoor" gib (sv_spawn.lua SpawnBackDoor); the model's own hulls leave it open.
		var door = new GameObject( GameObject, true, "door_collision" ) { NetworkMode = NetworkMode.Never, Flags = GameObjectFlags.NotSaved, LocalPosition = new Vector3( -255, 0, -7 ) };
		_doorCollider = door.Components.Create<BoxCollider>();
		_doorCollider.Scale = new Vector3( 8, 66, 94 );
		for ( var i = 0; i < Tubes.Length; i++ )
		{
			var go = new GameObject( GameObject, false, "drone" ) { NetworkMode = NetworkMode.Never, Flags = GameObjectFlags.NotSaved, LocalPosition = Tubes[i], LocalRotation = CapDeviceParts.ModelToSource };
			go.Components.Create<ModelRenderer>().Model = Model.Load( CapDroneProjectile.DroneModel );
			_shownDrones.Add( go );
		}
		// ToggleLight: a spotlight on each side of the nose
		for ( var side = -1; side <= 1; side += 2 )
		{
			var go = new GameObject( GameObject, false, "headlight" ) { NetworkMode = NetworkMode.Never, Flags = GameObjectFlags.NotSaved, LocalPosition = new Vector3( 150, 65 * side, -25 ) };
			var spot = go.Components.Create<SpotLight>();
			spot.LightColor = new Color( 1f, 0.97f, 0.9f ) * 6f;
			spot.Radius = 2048f;
			spot.ConeInner = 18f;
			spot.ConeOuter = 35f;
			_headlights.Add( go );
		}
	}

	readonly List<GameObject> _shownDrones = new();
	readonly List<GameObject> _headlights = new();

	void AddButton( Vector3 at, bool bulkhead )
	{
		var go = new GameObject( GameObject, true, "door_button" ) { NetworkMode = NetworkMode.Never, Flags = GameObjectFlags.NotSaved, LocalPosition = at };
		go.Components.Create<BoxCollider>().Scale = new Vector3( 8, 8, 8 );
		var b = go.Components.Create<CapJumperButton>();
		b.Jumper = this;
		b.Bulkhead = bulkhead;
	}

	// CAP's model plays its own sequences: rear door, drive pods, weapon pods (sv_toggles.lua).
	SkinnedModelRenderer _anim;
	BoxCollider _doorCollider, _bulkCollider;
	bool _shownHatch, _shownDrive, _shownWeapons, _shownBulk;

	void PlaySequences()
	{
		if ( _anim is null ) return;
		// The door and bulkhead sequences each come in two, holding the other one's pose (bo/bc, do/dc).
		// Pods that fold in go before a door that waits for them (ToggleDoor closes the pods first).
		var folding = !DrivePodsOpen && _shownDrive;
		var name = folding ? "epodc"
			: HatchOpen != _shownHatch ? (_shownBulk ? "bo" : "bc") + (HatchOpen ? "dooro" : "doorc")
			: BulkheadOpen != _shownBulk ? (_shownHatch ? "do" : "dc") + (BulkheadOpen ? "bulko" : "bulkc")
			: DrivePodsOpen != _shownDrive ? (DrivePodsOpen ? "epodo" : "epodc")
			: WeaponPodsOpen != _shownWeapons ? (WeaponPodsOpen ? "wepo" : "wepc")
			: null;
		if ( name is null || !string.IsNullOrEmpty( _anim.Sequence.Name ) && !_anim.Sequence.IsFinished ) return;
		if ( folding ) { _shownDrive = false; _shownWeapons = WeaponPodsOpen; }
		else if ( HatchOpen != _shownHatch ) _shownHatch = HatchOpen;
		else if ( BulkheadOpen != _shownBulk ) _shownBulk = BulkheadOpen;
		else if ( DrivePodsOpen != _shownDrive ) _shownDrive = DrivePodsOpen;
		else _shownWeapons = WeaponPodsOpen;
		// ponytail: one sequence at a time (no layering), so a pod toggle waits for the door to finish.
		_anim.Sequence.Looping = false;
		_anim.Sequence.Name = name;
	}

	// ---- Keys (host) ------------------------------------------------------------------------------

	protected override void OnPilotControl()
	{
		if ( AutoPilotKey.Pressed() ) ToggleAutopilot();
		if ( LightKey.Pressed() ) ToggleLights();
		if ( Standby.Pressed() ) HoverAlways = !HoverAlways;
		if ( Autopilot ) return; // it keeps the pods, the cloak, the shield and the door as they are
		if ( Boost.Pressed() ) ToggleDrivePods();
		if ( WeaponPods.Pressed() ) ToggleWeaponPods();
		if ( Hatch.Pressed() ) ToggleDoor();
		if ( Cloak.Pressed() ) ToggleCloak();
		// FIRE: held, a drone every 0.5 s (NextUse.DroneFire); cloaked, it uncloaks. With the pods shut it opens the
		// drive and weapon pods first (CAP needs both opened by hand: Shift, then Q).
		if ( Fire.Down() && _sinceDrone > 0.5f && !WeaponsOut )
		{
			_sinceDrone = 0;
			if ( Cloaked ) ToggleCloak();
			else if ( !WeaponPodsOpen )
			{
				ToggleWeaponPods();
				_sinceDrone = -1f; // the pods' animation
			}
			else FireDrone();
		}
	}

	TimeSince _sinceDrone = 10;
	protected override bool HasCloak => true;

	public override void EachKey( Func<string, ClientInput, ClientInput> f )
	{
		base.EachKey( f );
		Fire = f( "Fire", Fire );
		WeaponPods = f( "WeaponPods", WeaponPods );
		Hatch = f( "Hatch", Hatch );
		Standby = f( "Standby", Standby );
		LightKey = f( "LightKey", LightKey );
		AutoPilotKey = f( "AutoPilotKey", AutoPilotKey );
		SensorKey = f( "SensorKey", SensorKey );
	}

	public override void ShipKeys( List<string> lines )
	{
		lines.Add( KeyLine( Fire, "drones (opens the pods)" ) );
		lines.Add( KeyLine( Boost, "drive pods" ) );
		lines.Add( KeyLine( WeaponPods, "weapon pods" ) );
		lines.Add( KeyLine( Hatch, "rear hatch" ) );
		lines.Add( KeyLine( Standby, "hover" ) );
		lines.Add( KeyLine( LightKey, "headlights" ) );
		lines.Add( KeyLine( AutoPilotKey, "autopilot through the gate in front" ) );
		lines.Add( KeyLine( SensorKey, "life signs display, in the cockpit view" ) );
	}

	public override void ShipStatus( List<string> lines )
	{
		if ( Autopilot ) lines.Add( $"AUTOPILOT  ({KeyName( AutoPilotKey )} or a flying key to let go)" );
		if ( UnderWater ) lines.Add( ShipShield is { Up: true } ? "UNDER WATER  ·  THE SHIELD HOLDS" : "UNDER WATER  ·  HULL PRESSURE" );
	}

	/// <summary>In water: slower, and it wears the hull or the shield down (init.lua "water pressure damage").</summary>
	[Sync( SyncFlags.FromHost )] public bool UnderWater { get; private set; }

	/// <summary>vgui/jumper.lua: the panel at the bottom (higher in the cockpit), green for what works, red for what doesn't.</summary>
	protected override float DrawPanel()
	{
		_panelUp = _panelUp.Approach( View == 1 ? 1f : 0f, Time.Delta * 2f );
		if ( SensorKey.LocalPressed() ) _sensors = !_sensors;
		if ( View == 1 && _sensors ) DrawSensors();
		// narrower from outside, clear of Sandbox's own health readout
		var w = Screen.Width * (0.79f + 0.2f * _panelUp);
		var x = (Screen.Width - w) / 2f;
		var h = w * 0.09375f;
		var y = Screen.Height * (0.99f - 0.1625f * _panelUp) - h;
		PanelArt( "puddle_jumper/j_hud", new Rect( x, y, w, h ) );
		var small = h * 0.17f;
		PanelText( x + w * 0.5f, y + h * 0.27f, "Shield", small, Failing( ShieldFailsAt ) && !Cloaked ? PanelBad : PanelGood );
		PanelText( x + w * 0.5f, y + h * 0.52f, "Engine", small, EngineOut ? PanelBad : PanelGood );
		PanelText( x + w * 0.42f, y + h * 0.27f, "Cloak", small, Failing( CloakFailsAt ) ? PanelBad : PanelGood );
		PanelText( x + w * 0.59f, y + h * 0.27f, "Weapons", small, WeaponsOut ? PanelBad : PanelGood );
		PanelText( x + w * 0.2f, y + h * 0.3f, $"Hull: {Health / MaxHealth * 100f:0}%", h * 0.24f, Color.White );
		PanelText( x + w * 0.77f, y + h * 0.3f, $"{Tubes.Length - DronesFired} / {Tubes.Length}", h * 0.24f, Color.White );
		return y;
	}
	float _panelUp;
	bool _sensors = true;

	/// <summary>Shows or hides the life signs display of the cockpit view (CAP: L).</summary>
	[Property, ClientEditable, Group( "Input" )] public ClientInput SensorKey { get; set; } = new() { Action = "Slot6" };

	// JumperLSD: whoever is ahead within 10000, with their health, and the gates with their address
	void DrawSensors()
	{
		var camera = Scene.Camera;
		var red = new Color( 1f, 0.25f, 0.2f );
		foreach ( var life in Scene.GetAllComponents<Component.IDamageable>().OfType<Component>() )
		{
			if ( !CapCombat.IsLiving( life ) || life.GameObject.Root == GameObject.Root || life is Player { IsProxy: false } ) continue;
			var spot = life.WorldPosition + Vector3.Up * 40f;
			if ( spot.Distance( WorldPosition ) > 10000f || life is Player p && p.Controller.IsValid() && p.Controller.GetComponentInParent<CapFlightVehicle>() == this ) continue;
			var at = camera.PointToScreenPixels( spot, out var behind );
			if ( behind ) continue;
			CapFx.Picture( this, "materials/markjaw/lsd/dot.png", new Rect( at.x - 16, at.y - 16, 32, 32 ), Color.White );
			var health = life is Player player ? player.Health : life is Sandbox.Npcs.BaseNpc npc ? npc.Health : 0f;
			DebugOverlay.ScreenText( at + new Vector2( 20, -20 ), life is Player named ? named.Network.Owner?.DisplayName ?? "PLAYER" : life.GameObject.Name.ToUpperInvariant(), 14f, TextFlag.LeftTop | TextFlag.SingleLine, red );
			DebugOverlay.ScreenText( at + new Vector2( 20, -2 ), $"{health:0}%", 14f, TextFlag.LeftTop | TextFlag.SingleLine, red );
		}
		foreach ( var gate in CapStargate.FindAll( Scene ) )
		{
			var away = gate.WorldCenter.Distance( WorldPosition );
			if ( away > 10000f ) continue;
			var at = camera.PointToScreenPixels( gate.WorldCenter, out var behind );
			if ( behind ) continue;
			var text = new List<string> { gate.Type == CapGateType.Supergate ? "Supergate" : $"Stargate ({gate.Type})" };
			if ( away < 2500f )
			{
				if ( gate.GateName != "" ) text.Add( $"Name: {gate.GateName}" );
				if ( !gate.Private ) text.Add( $"Address: {gate.Address}" );
				if ( gate.DialledAddress != "" ) text.Add( $"Dialled: {gate.DialledAddress}" );
			}
			else text.Add( $"{away * 0.01905f:0} m" );
			for ( var i = 0; i < text.Count; i++ )
				DebugOverlay.ScreenText( at + new Vector2( 60, -60 + i * 16 ), text[i], 14f, TextFlag.LeftTop | TextFlag.SingleLine, red );
		}
	}

	// init.lua: 1 of damage a tick without the shield (a tenth reaches the hull), else the shield pays, here 5% a second
	void Pressure()
	{
		UnderWater = InWater;
		if ( !InWater ) return;
		if ( ShipShield is { Up: true } shield ) shield.Spend( 5f * Time.Delta );
		else TakeHit( LuaTickRate * Time.Delta, null );
	}

	/// <summary>Slower through the water without a shield (sv_physics.lua: 1125 with the drive pods out).</summary>
	protected override float WantedSpeed => InWater && ShipShield is not { Up: true } ? MathF.Min( base.WantedSpeed, 1125f ) : base.WantedSpeed;

	void ToggleDrivePods()
	{
		// TogglePods: the doors shut first; folding the drive pods stows the weapon pods too.
		if ( _sincePods < 1f ) return;
		_sincePods = 0;
		DrivePodsOpen = !DrivePodsOpen;
		if ( DrivePodsOpen ) { SetHatch( false ); SetBulkhead( false ); }
		else WeaponPodsOpen = false;
		ForwardSpeed = BoostSpeed = DrivePodsOpen ? PodsOpenSpeed : PodsClosedSpeed;
		CapFx.BroadcastSound( DrivePodsOpen ? "jumper/drivepods1.mp3" : "jumper/drivepods2.mp3", WorldPosition, 1f, 1f );
	}
	TimeSince _sincePods = 10;

	void ToggleWeaponPods()
	{
		if ( !WeaponPodsOpen && !DrivePodsOpen ) ToggleDrivePods();
		if ( DrivePodsOpen ) WeaponPodsOpen = !WeaponPodsOpen;
	}

	void ToggleLights()
	{
		if ( _sinceLight < 1f ) return;
		_sinceLight = 0;
		Lights = !Lights;
	}
	TimeSince _sinceLight = 10;

	[SignalInput( Id = nameof( LightInput ) ), Title( "Toggle Light" )]
	public void LightInput() { if ( Networking.IsHost ) ToggleLights(); }

	// ---- Getting in and out (sv_enter.lua) ---------------------------------------------------------

	Vector3 _tookOffAt;
	bool _shutsItself;

	protected override void OnFlightChanged( bool flying )
	{
		if ( flying )
		{
			SetBulkhead( false );
			CapFx.BroadcastSound( "jumper/puddlestartup2.wav", WorldPosition, 1f, 1f );
			_tookOffAt = WorldPosition;
			_shutsItself = true;
			return;
		}
		Autopilot = false;
		CapFx.BroadcastSound( "jumper/jumperpowerdown.wav", WorldPosition, 1f, 1f );
		_sincePods = 10;
		if ( DrivePodsOpen ) ToggleDrivePods();
	}

	protected override void OnFixedUpdate()
	{
		base.OnFixedUpdate();
		if ( !Networking.IsHost || !IsValid ) return;
		Pressure();
		if ( !IsValid ) return;
		if ( Pilot.IsValid() ) _droneTarget = AimPoint(); // the drones follow the pilot's eyes all the way
		// Flown off with the rear door open: it shuts by itself 100 units out
		if ( InFlight && _shutsItself && WorldPosition.Distance( _tookOffAt ) > 100f ) { _shutsItself = false; SetHatch( false ); }
		if ( DronesFired >= Tubes.Length ) { _flying.RemoveAll( d => !d.IsValid() ); if ( _flying.Count == 0 ) DronesFired = 0; }
		Hover = !Failing( 50f );
	}

	// ---- Drones (sv_drones.lua: drones fly from the weapon pods to where the pilot aims) -----------

	// D1 to D6 in the pods, in the order they go (4, 3, 1, 2, 6, 5); Source right = -y.
	static readonly Vector3[] Tubes =
	{
		new( 0, 105f, -19.75f ), new( 0, -105f, -19.75f ), new( 0, 97.5f, -33.75f ), new( 0, -97.5f, -33.75f ), new( 0, 95.5f, -45.75f ), new( 0, -95.5f, -45.75f ),
	};
	readonly List<GameObject> _flying = new();

	Vector3 _droneTarget;
	public Vector3 Target => _wired == Vector3.Zero ? _droneTarget : _wired;

	/// <summary>A wired place the drones fly to instead of the pilot's aim; all zero: the aim (CAP: X, Y, Z).</summary>
	Vector3 _wired;
	[SignalInput( Id = nameof( TargetXInput ) ), Title( "Target X" )]
	public void TargetXInput( float v ) { if ( Networking.IsHost ) _wired.x = v; }
	[SignalInput( Id = nameof( TargetYInput ) ), Title( "Target Y" )]
	public void TargetYInput( float v ) { if ( Networking.IsHost ) _wired.y = v; }
	[SignalInput( Id = nameof( TargetZInput ) ), Title( "Target Z" )]
	public void TargetZInput( float v ) { if ( Networking.IsHost ) _wired.z = v; }
	public bool Track => true;

	void FireDrone()
	{
		if ( !WeaponPodsOpen || !Pilot.IsValid() || DronesFired >= Tubes.Length ) return;
		var d = CapDroneProjectile.Launch( this, WorldTransform.PointToWorld( Tubes[DronesFired++] ), WorldRotation.Forward + Vector3.Random * 0.035f, 1f );
		_flying.Add( d.GameObject );
	}

	// ---- Autopilot (sv_control.lua, sv_physics.lua): lines up in front of a gate, then flies into it --------------

	CapStargate _autoGate;
	Vector3 _autoAt;
	bool _aligned;
	float _autoSpeed;
	int _autoJumps;

	void ToggleAutopilot()
	{
		if ( Autopilot ) { StopAutopilot(); return; }
		var gate = CapStargate.FindAll( Scene ).Where( g => g.Type != CapGateType.Supergate && g.WorldCenter.Distance( WorldPosition ) < 5000f
				&& g.WorldRotation.Forward.Dot( WorldPosition - g.WorldCenter ) > 0f )
			.OrderBy( g => g.WorldCenter.DistanceSquared( WorldPosition ) ).FirstOrDefault();
		if ( !gate.IsValid() ) { CapFx.BroadcastSound( "jumper/failbeep.mp3", WorldPosition, 1f, 1f ); return; }
		_autoGate = gate;
		_autoAt = gate.WorldCenter + gate.WorldRotation.Forward * MathF.Max( 600f, gate.WorldCenter.Distance( WorldPosition ) );
		_aligned = false;
		_autoSpeed = 0;
		_autoJumps = Jumps;
		if ( DrivePodsOpen ) { _sincePods = 10; ToggleDrivePods(); } // the pods don't fit through
		Autopilot = true;
	}

	void StopAutopilot()
	{
		Autopilot = false;
		_autoGate = null;
		AlignAim();
	}

	protected override bool SteerItself( float dt )
	{
		if ( !Autopilot ) return false;
		if ( !_autoGate.IsValid() || Jumps != _autoJumps || Steering ) { StopAutopilot(); return false; }
		var way = -_autoGate.WorldRotation.Forward;
		var face = Rotation.LookAt( way, Vector3.Up );
		TurnTo( face, TurnRate );
		if ( !_aligned )
		{
			var gap = _autoAt - WorldPosition;
			Body.Velocity = Body.Velocity.LerpTo( (gap * 1.5f).ClampLength( PodsClosedSpeed ), 5f * dt );
			_aligned = gap.Length < 20f && WorldRotation.Forward.Dot( way ) > 0.9998f;
			return true;
		}
		var go = _autoGate.State == CapGateState.Open && _autoGate.Outbound && !_autoGate.IrisClosed;
		_autoSpeed = _autoSpeed.Approach( go ? 500f : 0f, 6.75f * LuaTickRate * dt );
		var off = WorldPosition - _autoGate.WorldCenter;
		Body.Velocity = way * _autoSpeed - (off - way * off.Dot( way )) * 2f;
		return true;
	}

	// ---- Doors, and the Jumper remote (weapons/) --------------------------------------------------

	void SetHatch( bool open )
	{
		if ( HatchOpen == open ) return;
		HatchOpen = open;
		CapFx.BroadcastSound( "jumper/jumperreardoor.wav", WorldPosition, 1f, 1f );
	}

	void SetBulkhead( bool open )
	{
		if ( BulkheadOpen == open ) return;
		BulkheadOpen = open;
		CapFx.BroadcastSound( "jumper/jumpcentdoor.wav", WorldPosition, 1f, 1f );
	}

	/// <summary>Host. Folds the drive pods in first when they are out (sv_toggles.lua ToggleDoor).</summary>
	public void ToggleDoor()
	{
		if ( _sinceDoor < 1f ) return;
		_sinceDoor = 0;
		if ( DrivePodsOpen ) { _sincePods = 10; ToggleDrivePods(); }
		SetHatch( !HatchOpen );
	}
	TimeSince _sinceDoor = 10;

	[Rpc.Host] public void PressDoor() => ToggleDoor();

	[Rpc.Host]
	public void PressBulkhead()
	{
		if ( _sinceBulkhead < 1f ) return;
		_sinceBulkhead = 0;
		if ( DrivePodsOpen ) { _sincePods = 10; ToggleDrivePods(); }
		SetBulkhead( !BulkheadOpen );
	}

	/// <summary>The remote's self-destruct. Host.</summary>
	public void BlowUp() => Bang( null );

	// ---- Visuals (every machine) ------------------------------------------------------------------

	// Placeholder hatch (no CAP model on the prefab): a ramp hinged at the floor's back edge.
	void BuildHatch()
	{
		var box = Model.Load( "models/dev/box.vmdl" );
		_hatch = new GameObject( GameObject, true, "hatch_hinge" );
		_hatch.NetworkMode = NetworkMode.Never;
		_hatch.Flags |= GameObjectFlags.NotSaved;
		_hatch.LocalPosition = new Vector3( -HalfLength, 0, -HalfHeight );

		var panel = new GameObject( _hatch, true, "hatch" );
		panel.NetworkMode = NetworkMode.Never;
		panel.Flags |= GameObjectFlags.NotSaved;
		var size = new Vector3( 4, HalfWidth * 2, HalfHeight * 2 );
		panel.LocalPosition = new Vector3( -2, 0, HalfHeight );
		panel.LocalScale = size / box.Bounds.Size;
		var mr = panel.Components.Create<ModelRenderer>();
		mr.Model = box;
		mr.Tint = HullColor;
		HullRenderers.Add( mr );
		panel.Components.Create<BoxCollider>().Scale = box.Bounds.Size;
	}

	// Size of the placeholder hull (without CAP's model): the hatch and where the jumper drops its pilot.
	const float HalfLength = 120, HalfWidth = 46, HalfHeight = 42;

	protected override void OnUpdate()
	{
		base.OnUpdate();
		// Lowers to a ramp (CAP's "bodooro"/"bodoorc" sequences).
		_hatchAngle = _hatchAngle.Approach( HatchOpen ? 75 : 0, 60 * Time.Delta );
		if ( _hatch.IsValid() ) _hatch.LocalRotation = Rotation.FromPitch( -_hatchAngle );
		if ( _doorCollider.IsValid() ) _doorCollider.Enabled = !HatchOpen;
		if ( _bulkCollider.IsValid() ) _bulkCollider.Enabled = !BulkheadOpen;
		PlaySequences();
		HoverSound();
		foreach ( var l in _headlights ) l.Enabled = Lights && !Cloaked;
		// The drones wait in the pods while these are out; they slide in and out with them
		_podsOut = _podsOut.Approach( WeaponPodsOpen && _shownWeapons ? 1f : 0f, Time.Delta * 2f );
		for ( var i = 0; i < _shownDrones.Count; i++ ) _shownDrones[i].Enabled = _podsOut >= 1f && i >= DronesFired && !Cloaked;
	}

	float _podsOut;
	SoundHandle _hum;

	// cl_init.lua: JumperHoverLoop, quiet, 80 + speed/20 of 100 between 100 and 120
	void HoverSound()
	{
		var on = InFlight && !Cloaked;
		if ( on && (!_hum.IsValid() || !_hum.IsPlaying) ) _hum = CapFx.Play( "jumper/jumperhoverloop", WorldPosition, 0.25f, 1f );
		else if ( !on && _hum.IsValid() && _hum.IsPlaying ) _hum.Stop( 1f );
		if ( !_hum.IsValid() ) return;
		_hum.Position = WorldPosition;
		_hum.Pitch = Math.Clamp( 80f + (Body.IsValid() ? Body.Velocity.Length : 0f) / 20f, 100f, 120f ) / 100f;
	}

	protected override void OnDestroy()
	{
		base.OnDestroy();
		if ( _hum.IsValid() ) _hum.Stop( 0f );
	}
}

/// <summary>reference/cap_lua/lua/entities/jumper_button.lua: Use toggles the jumper's rear door.</summary>
public sealed class CapJumperButton : Component, Component.IPressable
{
	public CapPuddleJumper Jumper { get; set; }
	public bool Bulkhead { get; set; }

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) => new IPressable.Tooltip( Bulkhead ? "Bulkhead" : "Rear door", "door_back", null );
	bool IPressable.CanPress( IPressable.Event e ) => Jumper.IsValid();
	bool IPressable.Press( IPressable.Event e )
	{
		if ( Bulkhead ) Jumper.PressBulkhead();
		else Jumper.PressDoor();
		return true;
	}
}
