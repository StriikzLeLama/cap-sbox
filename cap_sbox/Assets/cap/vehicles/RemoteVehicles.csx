// Remote-controlled vehicles. Ports of reference/cap_lua/lua/entities/ (CC BY-NC-SA 4.0 / GPL, see LICENSE.md):
//   malp.lua            Madman07 / RononDex: a six-wheeled probe driven from the MALP remote, seen through its camera
//   kino_ball.lua       a flying camera ball flown from the Kino remote
//   kino_dispenser.lua  Use releases a Kino (at most 4 per player) and gives its remote
//
// The player holding the remote takes control with primary fire; they stand still and see through the vehicle.
// MALP: forward/back drive (160 / 100 u/s), left/right turn (70 deg/s), the mouse turns its camera, View shows it from
// your own eyes, Use lets go. Over 5000 away its picture needs an open wormhole, which it keeps open.
// Kino: WASD flies along the view, jump/duck up and down, sprint, Reload zooms, Flashlight is its night vision.
// s&box has no Spacebuild: the MALP reads the map's gravity, and an Earth-like air until it is damaged.

/// <summary>A vehicle driven from a remote: the controller's machine sends its input, the host moves it.</summary>
public class CapRemoteVehicle : Component, Local.IPlayerEvents
{
	/// <summary>The connection driving it, or empty.</summary>
	[Sync( SyncFlags.FromHost )] public Guid ControllerId { get; set; }

	/// <summary>Host: the driver's last move (x forward, y left, z up), view angles and sprint key.</summary>
	protected Vector3 Move;
	protected Angles Aim;
	protected bool Sprint;

	/// <summary>The driver's machine: where the mouse looks, whether they see through the vehicle, and since when.</summary>
	protected Angles LocalAim;
	protected bool Inside = true;
	protected TimeSince Driven;

	bool _driving, _given, _thirdPerson, _keysKept;
	ClientInput _keysKey;
	TimeSince _sinceSent, _born;
	PlayerController _frozen;
	Vector3 _frozenAt;

	public bool Controlled => ControllerId != Guid.Empty;
	public bool DrivenHere => Controlled && Connection.Local is { } c && c.Id == ControllerId;

	/// <summary>Where the driver's eye sits.</summary>
	protected virtual Vector3 Eye => WorldPosition;

	/// <summary>True when the mouse aims relative to the vehicle (the MALP's camera turns with it).</summary>
	protected virtual bool AimRelative => false;

	/// <summary>What the driver sees through it.</summary>
	protected virtual Rotation View => AimRelative ? WorldRotation * LocalAim.ToRotation() : LocalAim.ToRotation();
	/// <summary>How much of the usual field of view is left (zoom).</summary>
	protected virtual float Zoom => 1f;

	/// <summary>The remote its owner gets with it.</summary>
	protected virtual string Remote => "cap/weapons/malp_remote.prefab";

	/// <summary>Host: give it to <paramref name="driver"/> (empty releases it).</summary>
	public void TakeControl( Guid driver )
	{
		ControllerId = driver;
		Move = default;
		Sprint = false;
		Aim = AimRelative ? Angles.Zero : WorldRotation.Angles().WithRoll( 0 );
	}

	/// <summary>Host: it came out of a stargate facing another way: the driver keeps looking ahead.</summary>
	[Rpc.Broadcast( NetFlags.HostOnly )]
	public void Turned( Rotation by )
	{
		if ( AimRelative ) return;
		Aim = (by * Aim.ToRotation()).Angles().WithRoll( 0 );
		LocalAim = (by * LocalAim.ToRotation()).Angles().WithRoll( 0 );
	}

	protected override void OnAwake() => _born = 0;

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
			Inside = true;
			Driven = 0;
			var mine = CapKeysTool.Mine( Scene );
			_keysKept = mine is not null && mine.KeepKeys;
			_keysKey = mine is not null ? mine.KeysKey : new() { Key = "H" };
			LocalAim = AimRelative ? Angles.Zero : WorldRotation.Angles().WithRoll( 0 );
			_frozen = Scene.GetAllComponents<PlayerController>().FirstOrDefault( p => !p.IsProxy );
			if ( _frozen.IsValid() ) { _frozenAt = _frozen.WorldPosition; _thirdPerson = _frozen.ThirdPerson; }
		}

		HoldDriver();

		if ( Inside )
		{
			var look = Input.AnalogLook * Zoom;
			LocalAim.yaw += look.yaw;
			LocalAim.pitch = (LocalAim.pitch + look.pitch).Clamp( -80f, 80f );
		}

		if ( Input.Pressed( "use" ) ) { SendRelease(); return; }
		if ( Input.Pressed( "reload" ) ) { OnLocalAction( 1 ); SendAction( 1 ); }
		if ( Input.Pressed( "flashlight" ) ) { OnLocalAction( 2 ); SendAction( 2 ); }
		if ( Input.Pressed( "view" ) ) OnLocalAction( 3 );

		if ( _sinceSent > 1f / 30f )
		{
			_sinceSent = 0;
			var m = Input.AnalogMove;
			var up = Input.Down( "jump" ) ? 1f : Input.Down( "duck" ) ? -1f : 0f;
			SendInput( new Vector3( m.x, m.y, up ), LocalAim, Input.Down( "run" ) );
		}
	}

	// The driver stays where they took control: something resets UseInputControls every frame, so the walk
	// keys still move the body; it is put back each frame and each physics step.
	void HoldDriver()
	{
		if ( !_frozen.IsValid() ) return;
		_frozen.UseInputControls = false;
		_frozen.UseLookControls = !Inside;
		_frozen.ThirdPerson = _thirdPerson; // the view key is the vehicle's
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
		if ( Networking.IsHost )
		{
			// Let go when the driver dies or leaves (kino_ball Think, PlayerDeath hook)
			if ( Controlled && !CapCombat.PlayerOf( Scene, Connection.Find( ControllerId ) ).IsValid() ) TakeControl( Guid.Empty );
			// Whoever spawns it gets its remote (malp SpawnFunction, kino_dispenser Use)
			if ( !_given && _born > 0.3f )
			{
				_given = true;
				var owner = CapCombat.PlayerOf( Scene, CapDeviceParts.OwnerOf( GameObject ) );
				if ( owner.IsValid() ) CapWeapon.Give( owner, Remote );
			}
		}
		Drive();
	}

	/// <summary>Each physics step: the host moves the vehicle from <see cref="Move"/>.</summary>
	protected virtual void Drive() { }

	public virtual void StopDriving()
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

	/// <summary>The driver's machine: the same, and 3 for the view key.</summary>
	protected virtual void OnLocalAction( int action ) { }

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
		if ( !Inside ) { camera.RenderExcludeTags.Remove( "viewmodel" ); return; }
		camera.RenderExcludeTags.Add( "viewmodel" ); // the remote in your hands isn't in the vehicle's picture
		camera.WorldPosition = Eye;
		camera.WorldRotation = View;
		if ( Zoom < 1f ) camera.FieldOfView *= Zoom;
	}

	/// <summary>A picture over the screen, <paramref name="alpha"/> 0-1.</summary>
	public void Overlay( string path, Rect at, float alpha = 1f ) =>
		CapFx.Picture( this, path, at, Color.White.WithAlpha( alpha ) );

	/// <summary>The keys, at the top of the screen: for a while, or all the time (the Stargate Keys tool).</summary>
	protected void KeyHint( string text )
	{
		if ( _keysKey.LocalPressed() )
		{
			CapKeysTool.Keep( Scene, _keysKept = !_keysKept );
			if ( !_keysKept ) Driven = CapKeysTool.Seconds; // put away at once
		}
		var left = _keysKept ? 1f : CapKeysTool.Seconds - Driven;
		if ( left <= 0f ) return;
		var u = CapKeysTool.Unit();
		var at = new Vector2( Screen.Width * 0.5f, Screen.Height * 0.12f );
		DebugOverlay.ScreenText( at, text, 19f * u, TextFlag.CenterTop | TextFlag.SingleLine, Color.White.WithAlpha( MathF.Min( 1f, left ) ) );
		DebugOverlay.ScreenText( at + new Vector2( 0, 26f * u ), $"{CapKeysTool.NameOf( _keysKey )}: {(_keysKept ? "hide the keys" : "keep the keys on screen")}", 16f * u, TextFlag.CenterTop | TextFlag.SingleLine, new Color( 0.6f, 0.85f, 1f ).WithAlpha( MathF.Min( 1f, left ) ) );
	}

	protected static string Key( string action ) => Input.GetButtonOrigin( action )?.ToUpperInvariant();
}

/// <summary>MALP: a wheeled probe with a camera mast, driven from the MALP remote.</summary>
[Title( "MALP" ), Icon( "directions_car" ), Pip( PipCategory.Device )]
public sealed class CapMalp : CapRemoteVehicle
{
	[Property] public float Speed { get; set; } = 160f;
	[Property] public float ReverseSpeed { get; set; } = 100f;
	[Property] public float TurnRate { get; set; } = 70f;

	/// <summary>The camera head (malpcam), turned by the driver's mouse.</summary>
	[Property] public GameObject CameraHead { get; set; }

	/// <summary>Blown up: it stays there, dead.</summary>
	[Sync( SyncFlags.FromHost )] public bool Destroyed { get; private set; }

	/// <summary>The driver is over 5000 away and no open wormhole joins them: no picture, no reading.</summary>
	[Sync( SyncFlags.FromHost )] public bool SignalLost { get; private set; }

	/// <summary>Host: moving by its wires.</summary>
	float _wireAhead, _wireLeft;

	[SignalInput( Id = nameof( ForwardInput ) ), Title( "Forward" )] public void ForwardInput( float v ) => _wireAhead = v.Clamp( -1f, 1f );
	[SignalInput( Id = nameof( LeftInput ) ), Title( "Left" )] public void LeftInput( float v ) => _wireLeft = v.Clamp( -1f, 1f );
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog( Default = true ), Title( "Gravity" )] public SignalOutput GravitySignal { get; set; } = new();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog, Title( "Temperature" )] public SignalOutput TemperatureSignal { get; set; } = new();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog, Title( "O2 Percent" )] public SignalOutput OxygenSignal { get; set; } = new();

	const float Range = 5000f, WheelRadius = 12.9f;

	/// <summary>What its instruments say: true values until it is damaged, then anything.</summary>
	[Sync( SyncFlags.FromHost )] public float Gravity { get; private set; } = 1f;
	[Sync( SyncFlags.FromHost )] public float Temperature { get; private set; } = 288f;
	[Sync( SyncFlags.FromHost )] public float Oxygen { get; private set; } = 20.94f;
	[Sync( SyncFlags.FromHost )] public bool Habitable { get; private set; } = true;
	[Sync( SyncFlags.FromHost )] public bool Atmosphere { get; private set; } = true;

	SoundHandle _drive;
	TimeSince _sensed, _linked, _smoked;
	Vector3 _was;
	float _wasYaw, _leftTurn, _rightTurn;

	protected override Vector3 Eye => CameraHead.IsValid() ? CameraHead.WorldPosition + WorldRotation.Up * 4 : WorldPosition + WorldRotation.Up * 40;

	// The mouse turns the camera relative to the MALP (CAP: CAMUP/CAMLEFT turn the camera prop).
	protected override bool AimRelative => true;

	protected override void OnStart()
	{
		_was = WorldPosition;
		_wasYaw = WorldRotation.Yaw();
		if ( Components.Get<CapHealth>() is { } health ) health.Broken = Break;
		// SpawnWheels: it stands on its wheels, not on its belly. A saved copy has them already
		if ( Components.Get<SphereCollider>( FindMode.EverythingInSelf ).IsValid() ) return;
		foreach ( var wheel in Wheels() )
		{
			var solid = Components.Create<SphereCollider>();
			solid.Center = wheel.LocalPosition;
			solid.Radius = WheelRadius;
		}
	}

	/// <summary>Host: Destroy: it blows up, loses its wheels and never moves again.</summary>
	void Break()
	{
		Destroyed = SignalLost = true;
		CapDeviceParts.Explode( GameObject, WorldPosition + Vector3.Up * 30f, 200f, 60f );
		var wheels = string.Join( "|", Wheels().Select( w => w.Model.ResourcePath ) );
		if ( wheels != "" ) CapShipDebris.Throw( wheels, WorldPosition + Vector3.Up * 20f, WorldRotation, Vector3.Zero );
	}

	List<ModelRenderer> Wheels() => Components.GetAll<ModelRenderer>( FindMode.EverythingInDescendants ).Where( r => r.GameObject.Name == "malpwheel" ).ToList();

	protected override void OnUpdate()
	{
		base.OnUpdate();
		if ( CameraHead.IsValid() && Controlled )
			CameraHead.LocalRotation = Rotation.FromYaw( DrivenHere ? LocalAim.yaw : Aim.yaw );

		// malp.lua: the drive loop plays while it moves.
		var by = WorldPosition - _was;
		var ahead = Vector3.Dot( by, WorldRotation.Forward );
		var turn = MathX.DeltaDegrees( _wasYaw, WorldRotation.Yaw() );
		_was = WorldPosition;
		_wasYaw = WorldRotation.Yaw();
		var moving = !Destroyed && by.Length < 50f && (MathF.Abs( ahead ) > 10f * Time.Delta || MathF.Abs( turn ) > 5f * Time.Delta);
		if ( moving && (!_drive.IsValid() || !_drive.IsPlaying) ) _drive = CapFx.Play( "vehicles/malp_drive", WorldPosition, 0.6f, 1f );
		else if ( !moving && _drive.IsValid() && _drive.IsPlaying ) _drive.Stop( 0.5f );
		if ( _drive.IsValid() ) _drive.Position = WorldPosition;

		// The wheels roll, each side at its own speed (the model's forward is its y)
		if ( moving )
		{
			var side = turn * MathF.PI / 180f * 25f;
			_leftTurn += (ahead - side) / WheelRadius * 180f / MathF.PI;
			_rightTurn += (ahead + side) / WheelRadius * 180f / MathF.PI;
		}
		foreach ( var solid in Components.GetAll<SphereCollider>( FindMode.EverythingInSelf ) ) solid.Enabled = !Destroyed;
		foreach ( var wheel in Wheels() )
		{
			wheel.Enabled = !Destroyed;
			if ( moving ) wheel.LocalRotation = Rotation.FromAxis( Vector3.Backward, wheel.LocalPosition.x < 0f ? _leftTurn : _rightTurn );
		}
		if ( Destroyed && _smoked > 0.15f )
		{
			_smoked = 0;
			CapFx.Puff( WorldPosition + WorldRotation.Up * 45f, Vector3.Up * 45f + Vector3.Random * 12f, new Color( 0.08f, 0.08f, 0.08f, 0.5f ), 20f, 70f, 1.6f );
		}

		if ( DrivenHere ) DrawScreen();
	}

	protected override void OnLocalAction( int action )
	{
		if ( action == 1 ) LocalAim = Angles.Zero; // RESETCAM
		else if ( action == 3 ) Inside = !Inside; // VIEW: from the camera, or from your own eyes
	}

	/// <summary>RenderMALPHud: the frame, the blinking input line, the signal and the readings.</summary>
	void DrawScreen()
	{
		KeyHint( $"MALP    {Key( "forward" )}{Key( "left" )}{Key( "backward" )}{Key( "right" )} drive  ·  mouse camera  ·  {Key( "reload" )} camera ahead  ·  {Key( "view" )} your own view  ·  {Key( "use" )} let go" );
		if ( !Inside ) return;
		var w = Screen.Width;
		var h = Screen.Height;
		var sx = w / 1280f;
		var sy = h / 1024f;
		if ( SignalLost )
		{
			// CAP blurs the picture and darkens it to nothing: snow on black
			DebugOverlay.Texture( Texture.White, new Rect( 0, 0, w, h ), Color.Black );
			for ( var i = 0; i < 40; i++ )
				DebugOverlay.Texture( Texture.White, new Rect( 0, Game.Random.Float( 0f, h ), w, Game.Random.Float( 1f, 5f ) ), Color.White.WithAlpha( Game.Random.Float( 0.03f, 0.16f ) ) );
		}
		Overlay( "materials/vgui/malp/malpoverlay.png", new Rect( 0, 0, w, h ) );
		var corner = new Rect( 0, h - 256f * sy, 512f * sx, 256f * sy );
		Overlay( "materials/vgui/malp/malpoverlayinput.png", corner, MathF.Abs( MathF.Sin( 3f * Time.Now ) ) );
		Overlay( "materials/vgui/malp/malpoverlaysquare.png", corner, (4f * MathF.Sin( 2f * Time.Now )).Clamp( 0f, 1f ) );
		Overlay( "materials/vgui/malp/malpoverlaydots.png", corner );
		Overlay( SignalLost ? "materials/vgui/malp/malpoverlaysignal0.png" : "materials/vgui/malp/malpoverlaysignal1.png",
			new Rect( w / 2f - 256f * sx, h - 128f * sy, 512f * sx, 128f * sy ), SignalLost ? MathF.Abs( MathF.Sin( 2f * Time.Now ) ) : 1f );

		Reading( 862f, "Habitable", SignalLost ? "-" : Habitable ? "Yes" : "No" );
		Reading( 891f, "Gravity", SignalLost ? "-" : $"{Gravity:0.##} G" );
		Reading( 920f, "Atmosphere", SignalLost ? "-" : $"{(Atmosphere ? "Yes" : "No")} ({Oxygen:0.##}% O2)" );
		Reading( 949f, "Temperature", SignalLost ? "-" : $"{Temperature:0} K" );
	}

	void Reading( float y, string name, string value ) =>
		DebugOverlay.ScreenText( new Vector2( 955f * Screen.Width / 1280f, y * Screen.Height / 1024f ), $"{name}: {value}", 0.02f * Screen.Height, TextFlag.LeftTop | TextFlag.SingleLine, Color.White );

	protected override void Drive()
	{
		if ( !Networking.IsHost ) return;
		if ( Destroyed ) return;
		Sense();
		var ahead = Controlled ? Move.x : 0f;
		var left = Controlled ? Move.y : 0f;
		if ( ahead == 0f ) ahead = _wireAhead;
		if ( left == 0f ) left = _wireLeft;
		var rb = Components.Get<Rigidbody>();
		if ( !rb.IsValid() || ahead == 0f && left == 0f && !Controlled ) return;

		// PhysicOverdrive: wheel velocity forward/back, the sides at different speeds to turn. Off its wheels it can't.
		if ( WorldRotation.Up.z < 0.3f ) return;
		var speed = ahead > 0 ? Speed * ahead : ReverseSpeed * ahead;
		var way = (WorldRotation.Forward * speed).WithZ( 0 );
		rb.Velocity = way.WithZ( rb.Velocity.z );
		rb.AngularVelocity = rb.AngularVelocity.WithZ( MathX.DegreeToRadian( TurnRate ) * left );
	}

	/// <summary>Host: the readings, the radio link, and the wormhole that stays open for it.</summary>
	void Sense()
	{
		var health = Components.Get<CapHealth>();
		var damaged = health.IsValid() && health.Health < health.MaxHealth * 0.3f;
		if ( _sensed > (damaged ? 0.05f : 0.25f) )
		{
			_sensed = 0;
			if ( damaged ) Garble();
			else
			{
				Gravity = Components.Get<Rigidbody>() is { Gravity: true } body ? MathF.Round( -Scene.PhysicsWorld.Gravity.z / 850f * body.GravityScale, 2 ) : 0f;
				Temperature = 288f;
				Oxygen = 20.94f;
				Habitable = Atmosphere = true;
			}
			GravitySignal.Emit( this, Gravity );
			TemperatureSignal.Emit( this, Temperature );
			OxygenSignal.Emit( this, Oxygen );
		}

		if ( _linked < 0.25f ) return;
		_linked = 0;
		var driver = Controlled ? CapCombat.PlayerOf( Scene, Connection.Find( ControllerId ) ) : null;
		if ( !driver.IsValid() || driver.WorldPosition.Distance( WorldPosition ) <= Range ) { SignalLost = false; return; }
		// FindPlayerGate / FindGate: an open wormhole between a gate near the driver and a gate near the MALP carries the
		// signal, and doesn't close behind it
		var link = CapStargate.FindAll( Scene ).FirstOrDefault( g => g.State == CapGateState.Open && g.Target.IsValid()
			&& g.WorldCenter.Distance( driver.WorldPosition ) <= Range && g.Target.WorldCenter.Distance( WorldPosition ) <= Range );
		SignalLost = link is null;
		if ( link is null ) return;
		link.StayOpen();
		link.Target.StayOpen();
	}

	void Garble()
	{
		var what = Game.Random.Int( 1, 14 );
		if ( what <= 2 ) Habitable = Game.Random.Int( 0, 1 ) == 1;
		else if ( what == 3 ) Atmosphere = Game.Random.Int( 0, 1 ) == 1;
		else if ( what == 4 ) Temperature = Game.Random.Int( 0, 1200 );
		else if ( what == 5 ) Gravity = Game.Random.Float( 0f, 10f );
		else if ( what == 6 ) Oxygen = Game.Random.Float( 0f, 100f );
	}

	protected override void OnDestroy()
	{
		base.OnDestroy();
		if ( _drive.IsValid() ) _drive.Stop( 0f );
	}
}

/// <summary>Kino: a small flying camera ball, flown from the Kino remote.</summary>
[Title( "Kino" ), Icon( "camera" ), Pip( PipCategory.Device )]
public sealed class CapKino : CapRemoteVehicle
{
	/// <summary>kino_ball MoveKino/PhysicsUpdate at its steady state: ahead, ahead with sprint, any other way.</summary>
	[Property] public float Speed { get; set; } = 208f;
	[Property] public float SprintSpeed { get; set; } = 693f;
	[Property] public float SideSpeed { get; set; } = 139f;

	/// <summary>ply:SetFOV( 30 ) of the usual 75.</summary>
	const float Zoomed = 0.4f;

	SoundHandle _fly;
	bool _zoomed;
	float _zoom = 1f;
	TimeSince _zoomedAt;
	GameObject _night;

	/// <summary>Host: shot down, it falls and goes.</summary>
	TimeSince _dead;
	bool _dying;

	protected override string Remote => "cap/weapons/kino_remote.prefab";
	protected override Rotation View => WorldRotation;
	protected override float Zoom => _zoom;

	protected override void OnStart()
	{
		if ( Components.Get<Rigidbody>() is { } rb ) rb.Gravity = false;
		if ( Components.Get<CapHealth>() is { } health ) health.Broken = Die;
		CapFx.Sound( "kino/kino_turn_on.wav", WorldPosition );
	}

	TimeUntil _solid;
	bool _loose;

	/// <summary>Host: out of its dispenser, through its hatch: solid once it is clear of it.</summary>
	public void Launch( Vector3 velocity )
	{
		_loose = true;
		_solid = 0.5f;
		foreach ( var c in Components.GetAll<Collider>( FindMode.EverythingInSelfAndDescendants ).ToList() ) c.IsTrigger = true;
		if ( Components.Get<Rigidbody>() is { } body ) body.Velocity = velocity;
	}

	/// <summary>Host: PrepareRemove: it drops, and is gone two seconds later.</summary>
	void Die()
	{
		_dying = true;
		_dead = 0;
		if ( Components.Get<Rigidbody>() is { } rb ) rb.Gravity = true;
	}

	protected override void OnUpdate()
	{
		var here = DrivenHere;
		base.OnUpdate();

		// kino_ball: the hum, higher when it goes fast
		if ( !_fly.IsValid() || !_fly.IsPlaying ) _fly = CapFx.Play( "kino/kino_fly", WorldPosition, 0.35f, 0.75f );
		if ( _fly.IsValid() )
		{
			_fly.Position = WorldPosition;
			var speed = Components.Get<Rigidbody>() is { } rb ? rb.Velocity.Length : 0f;
			_fly.Pitch = MathX.Approach( _fly.Pitch, 0.75f + 0.25f * (speed / SprintSpeed).Clamp( 0f, 1f ), Time.Delta * 0.5f );
		}

		if ( !here ) return;
		// Its camera doesn't see its own shell
		foreach ( var r in Components.GetAll<ModelRenderer>( FindMode.EverythingInSelfAndDescendants ) ) r.RenderType = ModelRenderer.ShadowRenderType.ShadowsOnly;
		_zoom = MathX.Approach( _zoom, _zoomed ? Zoomed : 1f, (1f - Zoomed) / (_zoomed ? 0.3f : 0.5f) * Time.Delta );
		if ( _night.IsValid() ) _night.WorldPosition = WorldPosition;

		// kinoremote.lua DrawHUD: the camera frame (VGUI/HUD/kino/kino_back) over the whole screen while flying it
		Overlay( "materials/vgui/hud/kino/kino_back.png", new Rect( 0, 0, Screen.Width, Screen.Height ) );
		KeyHint( $"KINO    {Key( "jump" )} / {Key( "duck" )} up / down  ·  {Key( "run" )} faster  ·  {Key( "reload" )} zoom  ·  {Key( "flashlight" )} night vision  ·  right click next Kino  ·  {Key( "use" )} let go" );
	}

	protected override void OnLocalAction( int action )
	{
		if ( action == 1 && _zoomedAt > 1f )
		{
			_zoomedAt = 0;
			_zoomed = !_zoomed;
			CapFx.Sound( "kino/kinozoom.wav", WorldPosition );
		}
		else if ( action == 2 ) NightVision( !_night.IsValid() );
	}

	/// <summary>The driver's machine: the green picture, and the light that only its camera sees.</summary>
	void NightVision( bool on )
	{
		if ( _night.IsValid() ) _night.Destroy();
		_night = null;
		if ( !on ) return;
		_night = new GameObject( true, "kino_night" ) { NetworkMode = NetworkMode.Never, Flags = GameObjectFlags.NotSaved };
		_night.WorldPosition = WorldPosition;
		var volume = _night.Components.Create<PostProcessVolume>();
		var everywhere = volume.SceneVolume;
		everywhere.Type = Sandbox.Volumes.SceneVolume.VolumeTypes.Infinite;
		volume.SceneVolume = everywhere;
		volume.Priority = 1000;
		var tint = _night.Components.Create<ColorGrading>();
		tint.BlendFactor = 1f;
		tint.ColorSpace = ColorGrading.ColorSpaceEnum.RGB;
		tint.RedCurve = tint.BlueCurve = new Curve( new Curve.Frame( 0f, 0f ), new Curve.Frame( 1f, 0.12f ) );
		tint.GreenCurve = new Curve( new Curve.Frame( 0f, 0f ), new Curve.Frame( 0.15f, 0.3f ), new Curve.Frame( 1f, 1f ) );
		var picture = _night.Components.Create<ColorAdjustments>();
		picture.Saturation = 0f;
		picture.Brightness = 1.25f;
		_night.Components.Create<FilmGrain>().Intensity = 0.2f;
		var light = _night.Components.Create<PointLight>();
		light.LightColor = Color.White * 3f;
		light.Radius = 700f;
		light.Shadows = false;
	}

	public override void StopDriving()
	{
		base.StopDriving();
		foreach ( var r in Components.GetAll<ModelRenderer>( FindMode.EverythingInSelfAndDescendants ) ) r.RenderType = ModelRenderer.ShadowRenderType.On;
		NightVision( false );
		_zoomed = false;
		_zoom = 1f;
	}

	protected override void Drive()
	{
		if ( !Networking.IsHost ) return;
		if ( _dying )
		{
			if ( _dead < 2f ) return;
			CapFx.BroadcastGlow( WorldPosition, new Color( 1f, 0.8f, 0.5f ), 60f, 0.4f );
			GameObject.Destroy();
			return;
		}
		if ( _loose && _solid )
		{
			_loose = false;
			foreach ( var c in Components.GetAll<Collider>( FindMode.EverythingInSelfAndDescendants ).ToList() ) c.IsTrigger = false;
		}
		var rb = Components.Get<Rigidbody>();
		if ( !rb.IsValid() ) return;

		// The speed settles over a second, the view follows the mouse more softly still, and it leans into its turns
		var dir = Controlled ? Move : Vector3.Zero;
		var want = WorldRotation.Forward * dir.x * (dir.x > 0f ? Sprint ? SprintSpeed : Speed : SideSpeed)
			+ WorldRotation.Left * dir.y * SideSpeed + WorldRotation.Up * dir.z * SideSpeed;
		rb.Velocity += (want - rb.Velocity) * (1f - MathF.Exp( -1.3f * Time.Delta ));
		rb.AngularVelocity = Vector3.Zero;
		var now = WorldRotation.Angles();
		var follow = Aim;
		follow.roll = (MathX.DeltaDegrees( now.yaw, Aim.yaw ) * -0.35f).Clamp( -40f, 40f );
		if ( !Controlled ) follow = now.WithRoll( 0f ).WithPitch( 0f );
		WorldRotation = Rotation.Slerp( WorldRotation, follow.ToRotation(), 1f - MathF.Exp( -2.5f * Time.Delta ) );
	}

	protected override void OnDestroy()
	{
		base.OnDestroy();
		NightVision( false );
		if ( _fly.IsValid() ) _fly.Stop( 0f );
	}
}

/// <summary>Kino dispenser: Use releases a Kino above it and hands over its remote.</summary>
[Title( "Kino Dispenser" ), Icon( "inventory_2" ), Pip( PipCategory.Device )]
public sealed class CapKinoDispenser : Component, Component.IPressable
{
	/// <summary>kino_dispenser max_kino: Kinos one player may have.</summary>
	[Property] public int MaxKinos { get; set; } = 4;

	[Property] public GameObject KinoPrefab { get; set; }

	/// <summary>Seconds until the next one is ready.</summary>
	const float Rest = 5f;
	[Sync( SyncFlags.FromHost )] public bool Ready { get; private set; } = true;
	TimeSince _lastUse;

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e )
	{
		if ( !Ready ) return new IPressable.Tooltip( "The next Kino is coming", "hourglass_empty", null );
		return Mine( Connection.Local ) >= MaxKinos ? new IPressable.Tooltip( $"You have your {MaxKinos} Kinos", "block", null )
			: new IPressable.Tooltip( "Release a Kino", "camera", null );
	}

	int Mine( Connection who ) => who is null ? 0 : Scene.GetAllComponents<CapKino>().Count( k => CapDeviceParts.OwnerOf( k.GameObject ) == who );

	bool IPressable.Press( IPressable.Event e )
	{
		Dispense();
		return true;
	}

	protected override void OnFixedUpdate()
	{
		if ( Networking.IsHost && !Ready && _lastUse > Rest ) Ready = true;
	}

	[Rpc.Host]
	void Dispense()
	{
		var who = Rpc.Caller;
		var player = CapCombat.PlayerOf( Scene, who );
		if ( !Ready || !KinoPrefab.IsValid() || !player.IsValid() || Mine( who ) >= MaxKinos ) return;
		Ready = false;
		_lastUse = 0;

		var go = KinoPrefab.Clone( new Transform( WorldPosition + WorldRotation.Up * 52f, WorldRotation ) );
		CapDeviceParts.SpawnFor( go, who );
		// Acc = forward 5 + up 2 + VectorRand, that is 23 times as much in speed
		go.Components.Get<CapKino>()?.Launch( WorldRotation.Forward * 115f + WorldRotation.Up * 46f + Vector3.Random * 20f );
		CapFx.BroadcastSound( "kino/kino_mode1.wav", WorldPosition, 1f, 1f );
	}
}

/// <summary>
/// Asuran satellite (stargate_asuran.lua, Llapp/Madman07): a floating Atlantis gate that fires its wormhole as a weapon.
/// It goes up by itself. Flown from the MALP remote: move to fly (jump/duck up and down), the gate turns to where you
/// look, R jumps through hyperspace near the point you look at, F raises or drops its shield.
/// Wired: Active holds it on the point X, Y, Z; Hyperdrive jumps there, Shield raises its shield.
/// </summary>
[Title( "Asuran Satellite" ), Icon( "satellite_alt" ), Pip( PipCategory.Device )]
public sealed class CapAsuranSatellite : CapRemoteVehicle
{
	[Property] public GameObject GatePrefab { get; set; }
	[Property] public float Speed { get; set; } = 400f;

	CapShield Shield => Components.Get<CapShield>( FindMode.EverythingInSelfAndDescendants );

	/// <summary>How high above the ground it goes when it is spawned (SpawnFunction).</summary>
	const float Altitude = 1000f;
	static readonly string[] Gibs = { "gib1", "gib2", "gib3", "gib4", "gib5", "gib6" };

	bool _wired;
	Vector3 _target;
	float _climbTo;
	TimeSince _jumped;

	[SignalInput( Id = nameof( ActiveInput ), Default = true ), Title( "Active" )] public void ActiveInput( bool on ) => _wired = on;
	[SignalInput( Id = nameof( ShieldInput ) ), Title( "Shield" )] public void ShieldInput( bool on ) { if ( Networking.IsHost ) SetShield( on ); }
	[SignalInput( Id = nameof( HyperdriveInput ) ), Title( "Hyperdrive" )] public void HyperdriveInput() { if ( Networking.IsHost && _target != Vector3.Zero ) JumpNear( _target, 3000f ); }
	[SignalInput( Id = nameof( XInput ) ), Title( "X" )] public void XInput( float v ) => _target.x = v;
	[SignalInput( Id = nameof( YInput ) ), Title( "Y" )] public void YInput( float v ) => _target.y = v;
	[SignalInput( Id = nameof( ZInput ) ), Title( "Z" )] public void ZInput( float v ) => _target.z = v;

	protected override Vector3 Eye => WorldPosition - LocalAim.Forward * 650f + Vector3.Up * 200f;

	protected override void OnStart()
	{
		if ( Components.Get<Rigidbody>() is { } rb ) rb.Gravity = false;
		if ( Components.Get<CapHealth>() is { } health ) health.Broken = Break;
		if ( !Networking.IsHost ) return;

		// It climbs to its place in the sky, under whatever roof there is
		var ground = Scene.Trace.Ray( WorldPosition, WorldPosition + Vector3.Down * 400f ).IgnoreDynamic().IgnoreKeyframed().IgnoreGameObjectHierarchy( GameObject ).Run();
		if ( ground.Hit )
		{
			var roof = Scene.Trace.Ray( WorldPosition, ground.EndPosition + Vector3.Up * (Altitude + 300f) ).IgnoreDynamic().IgnoreKeyframed().IgnoreGameObjectHierarchy( GameObject ).Run();
			_climbTo = roof.Hit ? roof.EndPosition.z - 300f : ground.EndPosition.z + Altitude;
		}

		if ( Shield is null ) AddShield();
		// A copy or a saved one has its gate already
		var gate = Components.Get<CapStargate>( FindMode.EverythingInDescendants );
		if ( gate.IsValid() ) gate.LocalPosition = GateSpot( gate );
		else if ( GatePrefab.IsValid() ) AddGate();
	}

	/// <summary>51.5 in front of its middle. CAP's gates have their origin in their own middle, ours at the foot.</summary>
	static Vector3 GateSpot( CapStargate gate ) => Vector3.Forward * 51.5f - gate.LocalCenter;

	/// <summary>Host: SpawnShield: a bubble of 310 around it, off until F. Its green never reached CAP's shield, which is white.</summary>
	void AddShield()
	{
		var go = new GameObject( GameObject, true, "shield" );
		var shield = go.Components.Create<CapShield>();
		shield.Size = new Vector3( 310, 310, 310 );
		shield.DrawGenerator = false;
		go.NetworkSpawn();
	}

	/// <summary>Host: AddGate: an Atlantis gate, carried by the satellite.</summary>
	void AddGate()
	{
		var go = GatePrefab.Clone( new Transform( WorldPosition, WorldRotation ) );
		foreach ( var c in go.Components.GetAll<Collider>( FindMode.EverythingInSelfAndDescendants ) ) c.Static = false;
		go.Components.Get<Rigidbody>()?.Destroy();
		go.SetParent( GameObject, true );
		if ( go.Components.Get<CapStargate>() is { } gate )
		{
			go.LocalPosition = GateSpot( gate );
			if ( string.IsNullOrEmpty( gate.GateName ) ) gate.GateName = "ASURAN";
		}
		go.NetworkSpawn();
	}

	/// <summary>Host: DoKill: the blast and the pieces.</summary>
	void Break()
	{
		CapDeviceParts.Explode( GameObject, WorldPosition, 600f, 100f );
		CapFx.BroadcastGlow( WorldPosition, new Color( 0.6f, 0.8f, 1f ), 900f, 0.8f );
		CapFx.BroadcastDirtyBlast( WorldPosition );
		CapShipDebris.Throw( string.Join( "|", Gibs.Select( g => $"models/iziraider/asuransat/gibs/{g}.vmdl" ) ), WorldPosition, WorldRotation, Components.Get<Rigidbody>()?.Velocity ?? Vector3.Zero );
		GameObject.Destroy();
	}

	protected override void OnUpdate()
	{
		base.OnUpdate();
		if ( DrivenHere ) KeyHint( $"ASURAN SATELLITE    {Key( "jump" )} / {Key( "duck" )} up / down  ·  {Key( "reload" )} hyperspace jump  ·  {Key( "flashlight" )} shield  ·  {Key( "use" )} let go" );
	}

	protected override void Drive()
	{
		if ( !Networking.IsHost ) return;
		var rb = Components.Get<Rigidbody>();
		if ( !rb.IsValid() ) return;
		if ( !Controlled )
		{
			var climb = _climbTo != 0f ? _climbTo - WorldPosition.z : 0f;
			if ( climb > 5f ) rb.Velocity = rb.Velocity.LerpTo( Vector3.Up * MathF.Min( 350f, climb * 1.5f + 10f ), 3f * Time.Delta );
			else { _climbTo = 0f; rb.Velocity *= 0.95f; }
			rb.AngularVelocity = Vector3.Zero;
			if ( _wired && _target != Vector3.Zero ) WorldRotation = Rotation.Slerp( WorldRotation, Rotation.LookAt( _target - WorldPosition ), 1f * Time.Delta );
			return;
		}
		_climbTo = 0f;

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
			if ( Shield is { } s ) SetShield( !s.Active );
			return;
		}

		// HyperspaceOut: to 800 short of the aimed point, at the same height, when it's far enough away
		var eye = WorldPosition - Aim.Forward * 650f + Vector3.Up * 200f;
		var tr = Scene.Trace.Ray( eye, eye + Aim.Forward * 60000f ).IgnoreGameObjectHierarchy( GameObject ).Run();
		if ( tr.Hit ) JumpNear( tr.EndPosition, 2000f );
	}

	void SetShield( bool on )
	{
		if ( Shield is not { } s || s.Active == on ) return;
		s.SetActive( on );
		CapFx.BroadcastSound( on ? "shields/shield_engage.mp3" : "shields/shield_disengage.mp3", WorldPosition, 1f, Game.Random.Float( 0.9f, 1.1f ) );
	}

	/// <summary>Host: to 800 short of <paramref name="point"/> at its own height, when that is at least <paramref name="least"/> away.</summary>
	void JumpNear( Vector3 point, float least )
	{
		var by = (point - WorldPosition).WithZ( 0 );
		if ( by.Length - 800f < least || _jumped < 2f ) return;
		_jumped = 0;
		var from = WorldPosition;
		WorldPosition = from + by.Normal * (by.Length - 800f);
		Transform.ClearInterpolation();
		foreach ( var at in new[] { from, WorldPosition } )
		{
			CapFx.BroadcastSound( "stargate/asuran/hyperwindow.wav", at, 1f, Game.Random.Float( 0.97f, 1.03f ) );
			CapFx.BroadcastGlow( at, new Color( 0.45f, 0.65f, 1f ), 700f, 0.9f );
			CapFx.BroadcastGlow( at, Color.White, 300f, 0.5f );
		}
	}
}
