// Port of CAP's puddle jumper, reference/cap_lua/lua/entities/puddle_jumper/ (init.lua,
// server/sv_physics.lua, server/sv_toggles.lua, cl_init.lua key defaults). RononDex, aVoN.
//
// Ported: flight numbers (750 u/s, 1750 with the drive pods out, -600 back, 700 strafe and climb),
// drive pods ("SPD"), weapon pods ("WEPPODS"), cloak ("CLOAK", 2 s lockout; firing while cloaked
// uncloaks), the rear hatch ("DOOR", not with the drive pods out), engine standby ("HOVER" =
// HoverAlways). The placeholder hull is hollow (floor, roof, sides, nose and the hatch) so players
// can walk in, and small enough to fit through the Phase 1 gate.
// Also: drones (FireDrone), the bulkhead door, 500 health (a tenth of the damage). The ship shield (Slot5, CAP: G). Not ported: autopilot,
// DHD from the cockpit, lights, passenger seats, life support, gibs.

[Title( "Puddle Jumper" ), Category( "CAP Ships" ), Icon( "flight" )]
public sealed class PuddleJumper : FlightVehicle
{
	const float PodsClosedSpeed = 750, PodsOpenSpeed = 1750;

	[Property, ClientEditable, Group( "Input" )] public ClientInput Hatch { get; set; } = new() { Action = "Slot2" };
	[Property, ClientEditable, Group( "Input" )] public ClientInput WeaponPods { get; set; } = new() { Action = "Slot4" };
	[Property, ClientEditable, Group( "Input" )] public ClientInput Fire { get; set; } = new() { Action = "attack1" };
	[Property, ClientEditable, Group( "Input" )] public ClientInput Standby { get; set; } = new() { Action = "Symmetry" };

	[Sync( SyncFlags.FromHost )] public bool HatchOpen { get; private set; }
	/// <summary>The bulkhead between cockpit and rear compartment (sv_toggles.lua ToggleBulkHead); closed at spawn.</summary>
	[Sync( SyncFlags.FromHost )] public bool BulkheadOpen { get; private set; }
	TimeSince _sinceBulkhead = 10;
	[Sync( SyncFlags.FromHost )] public bool DrivePodsOpen { get; private set; }
	[Sync( SyncFlags.FromHost )] public bool WeaponPodsOpen { get; private set; }

	GameObject _hatch;
	float _hatchAngle;

	public PuddleJumper()
	{
		MaxHealth = 500;
		DamageScale = 0.1f; // sv_damage.lua
		EngineSound = "jumper/jumperengineloop.wav";
		ForwardSpeed = BoostSpeed = PodsClosedSpeed; // shift opens the drive pods instead of boosting
		BackwardSpeed = -600;
		StrafeSpeed = ClimbSpeed = 700;
		ForwardAccel = 6.75f * LuaTickRate;
		StrafeAccel = ClimbAccel = 8 * LuaTickRate;
		Hover = true;
		MaxBank = 45;
		BankSpeed = 1000;
		CameraDistance = 500;
		CameraHeight = 150;
	}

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
		var bulk = new GameObject( GameObject, true, "bulkhead_collision" ) { NetworkMode = NetworkMode.Never, LocalPosition = new Vector3( -35.3f, 0, -2.2f ) };
		_bulkCollider = bulk.Components.Create<BoxCollider>();
		_bulkCollider.Scale = new Vector3( 4, 50, 108 );
		// CAP closes the back with an invisible "backdoor" gib (sv_spawn.lua SpawnBackDoor); the model's own hulls leave it open.
		var door = new GameObject( GameObject, true, "door_collision" ) { NetworkMode = NetworkMode.Never, LocalPosition = new Vector3( -255, 0, -7 ) };
		_doorCollider = door.Components.Create<BoxCollider>();
		_doorCollider.Scale = new Vector3( 8, 66, 94 );
	}

	void AddButton( Vector3 at, bool bulkhead )
	{
		var go = new GameObject( GameObject, true, "door_button" ) { NetworkMode = NetworkMode.Never, LocalPosition = at };
		go.Components.Create<BoxCollider>().Scale = new Vector3( 8, 8, 8 );
		var b = go.Components.Create<JumperButton>();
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
		var name = HatchOpen != _shownHatch ? (_shownBulk ? "bo" : "bc") + (HatchOpen ? "dooro" : "doorc")
			: BulkheadOpen != _shownBulk ? (_shownHatch ? "do" : "dc") + (BulkheadOpen ? "bulko" : "bulkc")
			: DrivePodsOpen != _shownDrive ? (DrivePodsOpen ? "epodo" : "epodc")
			: WeaponPodsOpen != _shownWeapons ? (WeaponPodsOpen ? "wepo" : "wepc")
			: null;
		if ( name is null || !string.IsNullOrEmpty( _anim.Sequence.Name ) && !_anim.Sequence.IsFinished ) return;
		if ( HatchOpen != _shownHatch ) _shownHatch = HatchOpen;
		else if ( BulkheadOpen != _shownBulk ) _shownBulk = BulkheadOpen;
		else { _shownDrive = DrivePodsOpen; _shownWeapons = WeaponPodsOpen; }
		// ponytail: one sequence at a time (no layering), so a pod toggle waits for the door to finish.
		_anim.Sequence.Looping = false;
		_anim.Sequence.Name = name;
	}

	// ---- Keys (host) ------------------------------------------------------------------------------

	protected override void OnPilotControl()
	{
		if ( Boost.Pressed() ) ToggleDrivePods();
		if ( WeaponPods.Pressed() && DrivePodsOpen ) WeaponPodsOpen = !WeaponPodsOpen;
		if ( Hatch.Pressed() && !DrivePodsOpen ) HatchOpen = !HatchOpen;
		if ( Cloak.Pressed() ) ToggleCloak();
		if ( Standby.Pressed() ) HoverAlways = !HoverAlways;
		// FIRE: held, a drone every 0.5 s (NextUse.DroneFire); cloaked, it uncloaks. With the pods shut it opens the
		// drive and weapon pods first (CAP needs both opened by hand: Shift, then Q).
		if ( Fire.Down() && _sinceDrone > 0.5f )
		{
			_sinceDrone = 0;
			if ( Cloaked ) ToggleCloak();
			else if ( !WeaponPodsOpen )
			{
				if ( !DrivePodsOpen ) ToggleDrivePods();
				WeaponPodsOpen = true;
				_sinceDrone = -1f; // the pods' animation
			}
			else FireDrone();
		}
	}

	TimeSince _sinceDrone = 10;
	protected override bool HasCloak => true;

	protected override void ShipKeys( List<string> lines )
	{
		lines.Add( KeyLine( Fire, "drones (opens the pods)" ) );
		lines.Add( KeyLine( Boost, "drive pods" ) );
		lines.Add( KeyLine( WeaponPods, "weapon pods" ) );
		lines.Add( KeyLine( Hatch, "rear hatch" ) );
		lines.Add( KeyLine( Standby, "hover" ) );
	}

	void ToggleDrivePods()
	{
		// Opening the pods closes the hatch; closing them stows the weapon pods.
		DrivePodsOpen = !DrivePodsOpen;
		if ( DrivePodsOpen ) HatchOpen = false;
		else WeaponPodsOpen = false;
		ForwardSpeed = BoostSpeed = DrivePodsOpen ? PodsOpenSpeed : PodsClosedSpeed;
	}

	// ---- Drones (sv_drones.lua: drones fly from the weapon pods to where the pilot aims) -----------

	Vector3 _droneTarget;
	public Vector3 Target => _droneTarget;
	public bool Track => true;

	void FireDrone()
	{
		if ( !WeaponPodsOpen || !Pilot.IsValid() ) return;
		var eye = Pilot.EyeTransform;
		_droneTarget = Scene.Trace.Ray( eye.Position, eye.Position + eye.Rotation.Forward * 50000 )
			.IgnoreGameObjectHierarchy( GameObject ).Run().EndPosition;
		var side = WorldRotation.Right * (Game.Random.Int( 1 ) == 0 ? -HalfWidth - 20 : HalfWidth + 20);
		DroneProjectile.Launch( this, WorldPosition + side, WorldRotation.Forward, 1f );
	}

	// ---- Jumper remote (weapons/) -----------------------------------------------------------------

	public void ToggleDoor() { if ( !DrivePodsOpen ) HatchOpen = !HatchOpen; }
	[Rpc.Host] public void PressDoor() => ToggleDoor();

	[Rpc.Host]
	public void PressBulkhead()
	{
		if ( _sinceBulkhead < 1f ) return;
		_sinceBulkhead = 0;
		BulkheadOpen = !BulkheadOpen;
		CapFx.BroadcastSound( "jumper/jumpcentdoor.wav", WorldPosition, 1f, 1f );
	}
	// ponytail: no damage/gib model yet, so self destruct is a big explosion plus removal.
	public void SelfDestruct()
	{
		DeviceParts.Explode( GameObject, WorldPosition, 600, 500 );
		GameObject.Destroy();
	}

	// ---- Visuals (every machine) ------------------------------------------------------------------

	// Placeholder hatch (no CAP model on the prefab): a ramp hinged at the floor's back edge.
	void BuildHatch()
	{
		var box = Model.Load( "models/dev/box.vmdl" );
		_hatch = new GameObject( GameObject, true, "hatch_hinge" );
		_hatch.NetworkMode = NetworkMode.Never;
		_hatch.LocalPosition = new Vector3( -HalfLength, 0, -HalfHeight );

		var panel = new GameObject( _hatch, true, "hatch" );
		panel.NetworkMode = NetworkMode.Never;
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

		ShowCloak();
	}
}

/// <summary>reference/cap_lua/lua/entities/jumper_button.lua: Use toggles the jumper's rear door.</summary>
public sealed class JumperButton : Component, Component.IPressable
{
	public PuddleJumper Jumper { get; set; }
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
