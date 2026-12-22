// Remote-controlled vehicles. Ports of reference/cap_lua/lua/entities/ (CC BY-NC-SA 4.0 / GPL, see LICENSE.md):
//   malp.lua            Madman07 / RononDex: a six-wheeled probe driven from the MALP remote, seen through its camera
//   kino_ball.lua       a flying camera ball flown from the Kino remote
//   kino_dispenser.lua  Use spawns a Kino (at most 6 per player, CAP's sbox_maxkino default)
//
// The player holding the remote takes control with primary fire; they stand still and see through the vehicle.
// MALP: forward/back drive (160 / 100 u/s), left/right turn (70 deg/s), the mouse turns its camera, Use lets go.
// Kino: WASD flies along the view, jump/duck up and down, sprint is five times faster, Use lets go.
// Not ported: the MALP's environment sensors (Spacebuild/Life Support) and wire outputs, the Kino's night vision,
// the render-target screens.

/// <summary>A vehicle driven from a remote: the controller's machine sends its input, the host moves it.</summary>
public class RemoteVehicle : Component, Local.IPlayerEvents
{
	/// <summary>The connection driving it, or empty.</summary>
	[Sync( SyncFlags.FromHost )] public Guid ControllerId { get; set; }

	/// <summary>The connection that released it from a dispenser; empty means anyone's (spawned from the menu).</summary>
	[Sync( SyncFlags.FromHost )] public Guid OwnerId { get; set; }

	/// <summary>Is it <paramref name="who"/>'s to drive?</summary>
	public bool BelongsTo( Guid who ) => OwnerId == Guid.Empty || OwnerId == who;

	/// <summary>Host: the driver's last move (x forward, y left, z up), view angles and sprint key.</summary>
	protected Vector3 Move;
	protected Angles Aim;
	protected bool Sprint;

	Angles _localAim;
	bool _driving;
	TimeSince _sinceSent;
	PlayerController _frozen;
	Vector3 _frozenAt;

	public bool Controlled => ControllerId != Guid.Empty;
	bool DrivenHere => Controlled && Connection.Local is { } c && c.Id == ControllerId;

	/// <summary>Where the driver's eye sits.</summary>
	protected virtual Vector3 Eye => WorldPosition;

	/// <summary>True when the mouse aims relative to the vehicle (the MALP's camera turns with it).</summary>
	protected virtual bool AimRelative => false;

	public Rotation ViewOf( Angles aim ) => AimRelative ? WorldRotation * aim.ToRotation() : aim.ToRotation();

	/// <summary>Host: give it to <paramref name="driver"/> (empty releases it).</summary>
	public void TakeControl( Guid driver )
	{
		ControllerId = driver;
		Move = default;
		Sprint = false;
		Aim = AimRelative ? Angles.Zero : WorldRotation.Angles().WithRoll( 0 );
	}

	protected override void OnUpdate()
	{
		if ( !DrivenHere )
		{
			if ( _driving ) StopDriving();
			return;
		}

		if ( !_driving )
		{
			_driving = true;
			_localAim = AimRelative ? Angles.Zero : WorldRotation.Angles().WithRoll( 0 );
			_frozen = Scene.GetAllComponents<PlayerController>().FirstOrDefault( p => !p.IsProxy );
			if ( _frozen.IsValid() ) { _frozen.UseInputControls = false; _frozen.UseLookControls = false; _frozenAt = _frozen.WorldPosition; }
		}

		HoldDriver();

		var look = Input.AnalogLook;
		_localAim.yaw += look.yaw;
		_localAim.pitch = (_localAim.pitch + look.pitch).Clamp( -80f, 80f );

		if ( Input.Pressed( "use" ) ) { SendRelease(); return; }
		if ( Input.Pressed( "reload" ) ) SendAction( 1 );
		if ( Input.Pressed( "flashlight" ) ) SendAction( 2 );

		if ( _sinceSent > 1f / 30f )
		{
			_sinceSent = 0;
			var m = Input.AnalogMove;
			var up = Input.Down( "jump" ) ? 1f : Input.Down( "duck" ) ? -1f : 0f;
			SendInput( new Vector3( m.x, m.y, up ), _localAim, Input.Down( "run" ) );
		}
	}

	// The driver stays where they took control: something resets UseInputControls every frame, so the walk
	// keys still move the body; it is put back each frame and each physics step.
	void HoldDriver()
	{
		if ( !_frozen.IsValid() ) return;
		_frozen.WorldPosition = _frozenAt;
		if ( _frozen.Body is { } body ) body.Velocity = Vector3.Zero;
	}

	protected override void OnPreRender()
	{
		if ( _driving ) HoldDriver();
	}

	protected override void OnFixedUpdate()
	{
		if ( _driving ) HoldDriver();
		Drive();
	}

	/// <summary>Each physics step: the host moves the vehicle from <see cref="Move"/>.</summary>
	protected virtual void Drive() { }

	public void StopDriving()
	{
		_driving = false;
		if ( _frozen.IsValid() ) { _frozen.UseInputControls = true; _frozen.UseLookControls = true; }
		_frozen = null;
		Scene.Camera?.RenderExcludeTags.Remove( "viewmodel" );
	}

	protected override void OnDestroy()
	{
		if ( _driving ) StopDriving();
	}

	[Rpc.Host]
	public void SendInput( Vector3 move, Angles aim, bool sprint )
	{
		if ( Rpc.Caller is null || Rpc.Caller.Id != ControllerId ) return;
		Move = move.Clamp( -1, 1 );
		Aim = aim;
		Sprint = sprint;
	}

	/// <summary>Host: a key the driver pressed (1 reload, 2 flashlight).</summary>
	protected virtual void OnAction( int action ) { }

	[Rpc.Host]
	public void SendAction( int action )
	{
		if ( Rpc.Caller is not null && Rpc.Caller.Id == ControllerId ) OnAction( action );
	}

	[Rpc.Host]
	public void SendRelease()
	{
		if ( Rpc.Caller is not null && Rpc.Caller.Id == ControllerId ) TakeControl( Guid.Empty );
	}

	void Local.IPlayerEvents.OnCameraPostSetup( CameraComponent camera )
	{
		if ( Scene.Camera != camera || !_driving ) return;
		camera.RenderExcludeTags.Add( "viewmodel" ); // the remote in your hands isn't in the vehicle's picture
		camera.WorldPosition = Eye;
		camera.WorldRotation = ViewOf( _localAim );
	}
}

/// <summary>MALP: a wheeled probe with a camera mast, driven from the MALP remote.</summary>
[Title( "MALP" ), Icon( "directions_car" ), Pip( PipCategory.Device )]
public sealed class Malp : RemoteVehicle
{
	[Property] public float Speed { get; set; } = 160f;
	[Property] public float ReverseSpeed { get; set; } = 100f;
	[Property] public float TurnRate { get; set; } = 70f;

	/// <summary>The camera head (malpcam), turned by the driver's mouse.</summary>
	[Property] public GameObject CameraHead { get; set; }

	SoundHandle _drive;

	protected override Vector3 Eye => CameraHead.IsValid() ? CameraHead.WorldPosition + WorldRotation.Up * 4 : WorldPosition + WorldRotation.Up * 40;

	// The mouse turns the camera relative to the MALP (CAP: CAMUP/CAMLEFT turn the camera prop).
	protected override bool AimRelative => true;

	protected override void OnUpdate()
	{
		base.OnUpdate();
		if ( CameraHead.IsValid() && Controlled )
		{
			CameraHead.LocalRotation = Rotation.FromYaw( Aim.yaw );
		}

		// malp.lua: the drive loop plays while it moves.
		var moving = Controlled && (Move.x != 0 || Move.y != 0);
		if ( moving && (!_drive.IsValid() || !_drive.IsPlaying) ) _drive = Sound.PlayFile( SoundFile.Load( "sounds/vehicles/malp_drive.vsnd" ), 0.6f, 1f );
		else if ( !moving && _drive.IsValid() && _drive.IsPlaying ) _drive.Stop( 0.5f );
		if ( _drive.IsValid() ) _drive.Position = WorldPosition;
	}

	protected override void Drive()
	{
		if ( IsProxy || !Controlled ) return;
		var rb = Components.Get<Rigidbody>();
		if ( !rb.IsValid() ) return;

		// PhysicOverdrive: wheel velocity forward/back, the sides at different speeds to turn.
		var speed = Move.x > 0 ? Speed * Move.x : ReverseSpeed * Move.x;
		var flat = WorldRotation.Forward.WithZ( 0 ).Normal * speed;
		rb.Velocity = flat.WithZ( rb.Velocity.z );
		rb.AngularVelocity = Vector3.Up * MathX.DegreeToRadian( TurnRate ) * Move.y;
	}

	protected override void OnDestroy()
	{
		base.OnDestroy();
		if ( _drive.IsValid() ) _drive.Stop( 0f );
	}
}

/// <summary>Kino: a small flying camera ball, flown from the Kino remote.</summary>
[Title( "Kino" ), Icon( "camera" ), Pip( PipCategory.Device )]
public sealed class Kino : RemoteVehicle
{
	[Property] public float Speed { get; set; } = 66f;

	SoundHandle _fly;

	protected override void OnStart()
	{
		if ( Components.Get<Rigidbody>() is { } rb ) rb.Gravity = false;
		CapFx.Sound( "kino/kino_turn_on.wav", WorldPosition );
	}

	protected override void OnUpdate()
	{
		base.OnUpdate();
		// kino_ball: the fly hum while it moves
		var moving = Controlled && Move.Length > 0.01f;
		if ( moving && (!_fly.IsValid() || !_fly.IsPlaying) ) _fly = Sound.PlayFile( SoundFile.Load( "sounds/kino/kino_fly.vsnd" ), 0.4f, 1f );
		else if ( !moving && _fly.IsValid() && _fly.IsPlaying ) _fly.Stop( 0.3f );
		if ( _fly.IsValid() ) _fly.Position = WorldPosition;

		// kinoremote.lua DrawHUD: the camera frame (VGUI/HUD/kino/kino_back) over the whole screen while flying it
		if ( Controlled && Connection.Local is { } me && me.Id == ControllerId )
			DebugOverlay.Texture( Texture.Load( "materials/vgui/hud/kino/kino_back.png" ), new Rect( 0, 0, Screen.Width, Screen.Height ) );
	}

	protected override void Drive()
	{
		if ( IsProxy ) return;
		var rb = Components.Get<Rigidbody>();
		if ( !rb.IsValid() ) return;
		if ( !Controlled ) { rb.Velocity *= 0.9f; return; }

		// MoveKino: along the view, five times faster with sprint
		var rot = Aim.ToRotation();
		var dir = rot.Forward * Move.x + rot.Left * Move.y + Vector3.Up * Move.z;
		rb.Velocity = dir * Speed * (Sprint ? 5f : 1f);
		rb.AngularVelocity = Vector3.Zero;
		WorldRotation = Rotation.Slerp( WorldRotation, rot, 10f * Time.Delta );
	}

	protected override void OnDestroy()
	{
		base.OnDestroy();
		if ( _fly.IsValid() ) _fly.Stop( 0f );
	}
}

/// <summary>Kino dispenser: Use releases a Kino above it.</summary>
[Title( "Kino Dispenser" ), Icon( "inventory_2" ), Pip( PipCategory.Device )]
public sealed class KinoDispenser : Component, Component.IPressable
{
	/// <summary>sbox_maxkino: Kinos one player may have.</summary>
	[Property] public int MaxKinos { get; set; } = 6;

	[Property] public GameObject KinoPrefab { get; set; }

	TimeSince _lastUse;

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) => new IPressable.Tooltip( "Release a Kino", "camera", null );

	bool IPressable.Press( IPressable.Event e )
	{
		Dispense();
		return true;
	}

	[Rpc.Host]
	void Dispense()
	{
		if ( _lastUse < 1f ) return;
		_lastUse = 0;
		var who = Rpc.Caller?.Id ?? Guid.Empty;
		if ( Scene.GetAllComponents<Kino>().Count( k => k.OwnerId == who ) >= MaxKinos ) return;

		if ( !KinoPrefab.IsValid() ) return;
		var go = KinoPrefab.Clone( new Transform( WorldPosition + WorldRotation.Up * 40, WorldRotation ) );
		go.NetworkSpawn();
		if ( go.Components.Get<Kino>() is { } kino ) kino.OwnerId = who;
		CapFx.BroadcastSound( "kino/kino_mode1.wav", WorldPosition, 1f, 1f );
	}
}

/// <summary>
/// Asuran satellite (stargate_asuran.lua, Llapp/Madman07): a floating Atlantis gate that fires its wormhole as a weapon.
/// Flown from the MALP remote: move to fly (jump/duck up and down), the gate turns to where you look,
/// R jumps through hyperspace near the point you look at, F raises or drops its shield.
/// Not ported: its 1000 health and gibs, wire inputs.
/// </summary>
[Title( "Asuran Satellite" ), Icon( "satellite_alt" ), Pip( PipCategory.Device )]
public sealed class AsuranSatellite : RemoteVehicle
{
	[Property] public GameObject GatePrefab { get; set; }
	[Property] public float Speed { get; set; } = 400f;

	CapShield Shield => Components.Get<CapShield>( FindMode.EverythingInSelfAndDescendants );

	protected override Vector3 Eye => WorldPosition - WorldRotation.Forward * 250f + Vector3.Up * 80f;

	protected override void OnStart()
	{
		if ( Components.Get<Rigidbody>() is { } rb ) rb.Gravity = false;
		if ( IsProxy ) return;

		// SpawnShield: a green bubble of 310 around it, off until F
		var sgo = new GameObject( GameObject, true, "shield" );
		var shield = sgo.Components.Create<CapShield>();
		shield.Size = new Vector3( 310, 310, 310 );
		shield.ShieldColor = new Color( 0f, 1f, 0f );
		shield.DrawGenerator = false;
		sgo.NetworkSpawn();

		if ( !GatePrefab.IsValid() ) return;
		// AddGate: an Atlantis gate 51.5 in front, carried by the satellite
		var gate = GatePrefab.Clone( new Transform( WorldPosition + WorldRotation.Forward * 51.5f, WorldRotation ) );
		foreach ( var c in gate.Components.GetAll<Collider>( FindMode.EverythingInSelfAndDescendants ) ) c.Static = false;
		gate.Components.Get<Rigidbody>()?.Destroy();
		gate.SetParent( GameObject, true );
		gate.NetworkSpawn();
	}

	protected override void Drive()
	{
		if ( IsProxy ) return;
		var rb = Components.Get<Rigidbody>();
		if ( !rb.IsValid() ) return;
		if ( !Controlled ) { rb.Velocity *= 0.95f; rb.AngularVelocity = Vector3.Zero; return; }

		// PhysicsUpdate: ±400 forward / strafe / up, the gate aimed along the view
		var aim = Aim.ToRotation();
		var flat = Rotation.FromYaw( Aim.yaw );
		var want = (flat.Forward * Move.x + flat.Left * Move.y + Vector3.Up * Move.z) * Speed;
		rb.Velocity = rb.Velocity.LerpTo( want, 2f * Time.Delta );
		rb.AngularVelocity = Vector3.Zero;
		WorldRotation = Rotation.Slerp( WorldRotation, aim, 3f * Time.Delta );
	}

	protected override void OnAction( int action )
	{
		if ( action == 2 )
		{
			var s = Shield;
			if ( s is null ) return;
			s.SetActive( !s.Active );
			CapFx.BroadcastSound( s.Active ? "shields/shield_engage.mp3" : "shields/shield_disengage.mp3", WorldPosition, 1f, Game.Random.Float( 0.9f, 1.1f ) );
			return;
		}

		// HyperspaceOut: to 800 short of the aimed point, at the same height, when it's far enough away
		var tr = Scene.Trace.Ray( Eye, Eye + Aim.Forward * 60000f ).IgnoreGameObjectHierarchy( GameObject ).Run();
		if ( !tr.Hit ) return;
		var target = tr.EndPosition - Aim.Forward.WithZ( 0 ).Normal * 800f;
		target = target.WithZ( WorldPosition.z );
		if ( target.Distance( WorldPosition ) < 2000f ) return;
		CapFx.BroadcastSound( "stargate/asuran/hyperwindow.wav", WorldPosition, 1f, Game.Random.Float( 0.97f, 1.03f ) );
		CapFx.BroadcastGlow( WorldPosition, new Color( 0.5f, 0.7f, 1f ), 6f, 0.6f );
		WorldPosition = target;
		Transform.ClearInterpolation();
		CapFx.BroadcastSound( "stargate/asuran/hyperwindow.wav", target, 1f, Game.Random.Float( 0.97f, 1.03f ) );
		CapFx.BroadcastGlow( target, new Color( 0.5f, 0.7f, 1f ), 6f, 0.6f );
	}
}
