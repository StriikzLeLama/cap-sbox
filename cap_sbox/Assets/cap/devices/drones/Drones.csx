// Port of CAP's Ancient drones: drone.lua (aVoN/Zup), launcher_drones.lua + drone_launcher.lua (drone launcher),
// mini_drone.lua + minidrone_platform.lua + minidrone_key_ent.lua (mini drones), control_chair.lua (RononDex)
// and chair_drone.lua (the chair's flyable drone).
//
// Drone ported: speed ramp to 6000 u/s, a random weave while homing, 20000 units of fuel then it drops dead,
// blast of radius 200 / damage 150 on impact or within 100 units of the target, stopped by shields.
// A drone glows, leaves a yellow trail and whistles past; without fuel it goes dark and falls.
// Launcher ported: Launch / Lock / X Y Z / Kill signals, Active, Drones In Air, Drones Remaining outputs, at most 8
// drones in the air; Use fires a salvo at what the presser looks at; it opens to fire. A seat on the same contraption
// aims and fires it, and a control chair that touches it sends its drones out of it (CAP: StartTouch).
// Mini drone platform: Use gives its owner the key (weapons/), it lights up near the key, and its drones follow the
// holder's eyes.
// Chair ported: sit in it (engine BaseChair), primary fire launches drones at what you look at, secondary fire
// detonates them; X/Y/Z outputs give the aimed point.
// Not ported: energy, the chair's ragdoll pose and light, the chair's
// first-person flyable drone (chair_drone: secondary fire detonates instead), the ancient gene check.

/// <summary>
/// One Ancient drone. Created and flown by the host; its transform is networked.
/// </summary>
[Hide]
public sealed class CapDroneProjectile : Component
{
	/// <summary>The launcher, chair, turret or jumper that fired it; drones fly to its Target.</summary>
	public Component Source { get; set; }
	public float Damage { get; set; } = 150f;
	public float Radius { get; set; } = 200f;
	public float MaxVelocity { get; set; } = 6000f;

	/// <summary>Units it can fly (drone 20000, mini drone 10000).</summary>
	public float Fuel { get; set; } = 20000f;
	/// <summary>It stops following its target after this long (the launcher's "Lock Time").</summary>
	public float TrackTime { get; set; } = 1_000_000f;
	/// <summary>Size of the glow and the trail (1: a drone, 0.4: a mini drone).</summary>
	[Sync( SyncFlags.FromHost )] public float Glow { get; set; } = 1f;
	/// <summary>302missile.lua: an F-302 missile, a small pale flame at its tail and none of a drone's light.</summary>
	[Sync( SyncFlags.FromHost )] public bool Rocket { get; set; }
	/// <summary>Out of fuel: dark, falling.</summary>
	[Sync( SyncFlags.FromHost )] public bool Dead { get; private set; }

	float _velocity = 500f;
	float _weave;
	float _trackStart;
	TimeSince _created;
	Vector3 _dir;
	float _fall;
	CapGateShot _through; // the last wormhole it flew into

	public const string MiniModel = "models/miriam/minidrone/minidrone.vmdl";
	public const string DroneModel = "models/zup/drone/drone.vmdl";
	public const string MissileModel = "models/madman07/f302/missile.vmdl";

	public static CapDroneProjectile Launch( Component source, Vector3 pos, Vector3 dir, float scale ) => Launch( source, pos, dir, scale, DroneModel );

	public static CapDroneProjectile Launch( Component source, Vector3 pos, Vector3 dir, float scale, string model )
	{
		var go = new GameObject( true, "drone" );
		go.Tags.Add( "projectile" );
		go.WorldPosition = pos;
		go.WorldRotation = Rotation.LookAt( dir );
		var body = new GameObject( go, true, "body" ) { LocalRotation = CapDeviceParts.ModelToSource, LocalScale = scale };
		body.Components.Create<ModelRenderer>().Model = Model.Load( model );
		var d = go.Components.Create<CapDroneProjectile>();
		d.Source = source;
		d.Rocket = model == MissileModel;
		d._dir = dir.Normal;
		d._weave = Game.Random.Float( 0.3f, 0.9f );
		d._trackStart = Game.Random.Float( 0.5f, 1.5f );
		d._created = 0;
		go.NetworkSpawn();
		// The ships sound their own missiles
		if ( source is not CapF302 && source is not CapDaedalus ) CapFx.BroadcastSound( d.Rocket ? "f302/missile_shoot_small.wav" : "weapons/drone_shot.mp3", pos, 1f, Game.Random.Float( 0.9f, 1.1f ) );
		return d;
	}

	// ---- What every machine sees: drone.lua's glow (60 across, 255 210 100), smoke trail (20 → 3) and flyby -------

	SpriteRenderer _glow;
	PointLight _light;
	TrailRenderer _trail;
	Vector3 _last;
	TimeSince _seen, _whistled;

	protected override void OnStart()
	{
		_seen = 0;
		_whistled = 1f;
		_last = WorldPosition;
		var fx = new GameObject( GameObject, true, "glow" ) { NetworkMode = NetworkMode.Never, Flags = GameObjectFlags.NotSaved };
		_glow = fx.Components.Create<SpriteRenderer>();
		_glow.Sprite = CapFx.GlowSprite();
		_glow.Size = new Vector2( 90f, 90f ) * Glow;
		_glow.Color = new Color( 1f, 210 / 255f, 100 / 255f ) * 1.6f;
		_glow.Additive = true;
		_glow.Lighting = false;
		_glow.Shadows = false;
		_glow.Billboard = SpriteRenderer.BillboardMode.Always;
		if ( Rocket )
		{
			_glow.Color = new Color( 0.93f, 0.93f, 0.76f ) * 1.6f;
			if ( Components.Get<ModelRenderer>( FindMode.InDescendants ) is { } hull ) fx.LocalPosition = Vector3.Forward * GameObject.WorldTransform.ToLocal( new Transform( hull.WorldPosition ) ).Position.x + Vector3.Forward * TailOf( hull );
			return;
		}
		_light = fx.Components.Create<PointLight>();
		_light.LightColor = new Color( 1f, 210 / 255f, 100 / 255f ) * 2f;
		_light.Radius = 250f * Glow;
		_light.Shadows = false;
		Trail();
		Light( true );
	}

	/// <summary>How far behind its middle a missile ends.</summary>
	static float TailOf( ModelRenderer hull )
	{
		var box = hull.LocalBounds;
		return MathF.Max( box.Size.x, box.Size.y ) * -0.5f * hull.WorldScale.x;
	}

	void Trail()
	{
		_trail = _glow.GameObject.Components.Create<TrailRenderer>();
		_trail.LifeTime = 0.35f;
		_trail.MaxPoints = 48;
		_trail.PointDistance = 12f;
		_trail.Face = SceneLineObject.FaceMode.Camera;
		_trail.Opaque = false;
		_trail.BlendMode = BlendMode.Lighten;
		_trail.CastShadows = false;
		_trail.Color = new Gradient( new Gradient.ColorFrame( 0f, new Color( 1f, 230 / 255f, 100 / 255f ) ), new Gradient.ColorFrame( 1f, new Color( 0.4f, 0.2f, 0f, 0f ) ) );
		_trail.Width = new Curve( new Curve.Frame( 0f, 20f * Glow ), new Curve.Frame( 1f, 3f * Glow ) );
	}

	void Light( bool on )
	{
		foreach ( var mr in Components.GetAll<ModelRenderer>( FindMode.EverythingInDescendants ) ) mr.MaterialGroup = on ? "skin1" : "default";
	}

	protected override void OnUpdate()
	{
		if ( Rocket )
		{
			if ( Dead ) _glow.Enabled = false;
			else _glow.Size = new Vector2( 1f, 1f ) * Game.Random.Float( 26f, 40f );
			return;
		}
		if ( Dead && _light.IsValid() )
		{
			_trail.Emitting = false;
			_light.Destroy();
			_glow.Destroy();
			Light( false );
		}
		if ( !Dead && WorldPosition.Distance( _last ) > 800f )
		{
			_trail.Destroy(); // through a gate: no streak from one to the other
			Trail();
		}
		var way = (WorldPosition - _last).Normal;
		_last = WorldPosition;
		if ( Dead || _seen < 0.05f || _whistled < 0.6f || way.IsNearZeroLength || !Scene.Camera.IsValid() ) return;
		var gap = Scene.Camera.WorldPosition - WorldPosition;
		if ( gap.Length > 700f ) return;
		_whistled = 0;
		var along = Vector3.Dot( gap.Normal, way );
		CapFx.Sound( "weapons/drone_flyby.mp3", WorldPosition, 1f - MathF.Sqrt( MathF.Max( 0f, 1f - along * along ) ) * gap.Length / 1000f, Game.Random.Float( 0.8f, 1.2f ) );
	}

	protected override void OnFixedUpdate()
	{
		if ( IsProxy ) return;
		var dt = Time.Delta;
		var pos = WorldPosition;

		if ( Dead )
		{
			// Out of fuel: gravity, then it lies there and goes after 30 s
			if ( _created > 30 ) { GameObject.Destroy(); return; }
			_fall += 800f * dt;
			var to = pos + _dir * MathF.Min( _velocity, 600f ) * dt + Vector3.Down * _fall * dt;
			var ground = Scene.Trace.Ray( pos, to ).IgnoreGameObjectHierarchy( GameObject ).WithoutTags( "trigger", "projectile", "player" ).Run();
			WorldPosition = ground.Hit ? ground.HitPosition + ground.Normal * 2f : to;
			if ( ground.Hit ) _velocity = _fall = 0f;
			return;
		}

		_velocity = MathF.Max( _velocity, MathF.Min( MaxVelocity, MaxVelocity * _created / _trackStart ) );
		var src = Source;
		if ( Guide( src, out var target ) && _created > _trackStart * 0.7f && _created < TrackTime )
		{
			if ( _through is not null ) target = _through.Beyond( target, pos );
			var to = target - pos;
			if ( to.Length < 100 ) { Blast( pos ); return; }
			var want = to.Normal;
			_dir = to.Length > 250 ? (want * _weave + _dir * (1 - _weave)).Normal : want;
		}

		var next = pos + _dir * _velocity * dt;
		Fuel -= _velocity * dt;
		if ( Fuel <= 0 || !src.IsValid() ) { Dead = true; _created = 0; return; }

		var gate = CapGateShot.Find( Scene, pos, next );
		if ( gate is not null ) next = gate.At;
		if ( CapShield.Stop( Scene, pos, ref next, 10, src.GameObject ) is not null ) { Blast( pos ); return; }

		var tr = Scene.Trace.Ray( pos, next ).IgnoreGameObjectHierarchy( GameObject ).WithoutTags( "trigger", "projectile" ).Run();
		if ( tr.Hit && (!src.IsValid() || !tr.GameObject.IsValid() || tr.GameObject.Root != src.GameObject.Root) ) { Blast( tr.HitPosition ); return; }
		if ( gate is not null )
		{
			gate.Ripple();
			if ( gate.Lost ) { GameObject.Destroy(); return; }
			_through = gate;
			_dir = gate.Turn * _dir;
			WorldPosition = gate.Exit;
			WorldRotation = Rotation.LookAt( _dir );
			Transform.ClearInterpolation();
			return;
		}

		WorldPosition = next;
		WorldRotation = Rotation.LookAt( _dir );
	}

	void Blast( Vector3 at )
	{
		CapDeviceParts.Explode( GameObject, at, Radius, Damage );
		GameObject.Destroy();
	}

	/// <summary>Where <paramref name="src"/> sends its drones; false when it isn't steering them.</summary>
	static bool Guide( Component src, out Vector3 target )
	{
		target = default;
		if ( src is CapDroneLauncher l ) { target = l.Target; return l.Steers; }
		if ( src is CapControlChair c ) { target = c.Target; return true; }
		if ( src is CapTurret t ) { target = t.Target; return t.Track; }
		if ( src is CapPuddleJumper j ) { target = j.Target; return true; }
		if ( src is CapF302 f ) { target = f.MissileTarget; return f.Pilot.IsValid(); }
		if ( src is CapDaedalus d ) { target = d.AimSpot; return d.Pilot.IsValid(); }
		return false;
	}
}

/// <summary>
/// Ancient drone launcher (also the mini drone platform, with smaller drones). Host-authoritative.
/// </summary>
[Title( "Drone Launcher" ), Icon( "rocket" ), Pip( PipCategory.Device )]
public class CapDroneLauncher : CapDevice, Component.IPressable, IPlayerControllable
{
	/// <summary>The mini drone platform: small drones, fired with the key.</summary>
	[Property] public bool Mini { get; set; }
	[Property] public float DroneRange { get; set; } = 20000f;
	/// <summary>Fires while a player in a seat of the same contraption holds it (launcher only).</summary>
	[Property, ClientEditable, Group( "Input" )] public ClientInput FireInput { get; set; } = new() { Action = "attack1" };
	/// <summary>The keys of CAP's drone tool, for whoever placed it, wherever they are.</summary>
	[Property, ClientEditable, Group( "Input" ), Title( "Shoot" )] public ClientInput ShootKey { get; set; }
	[Property, ClientEditable, Group( "Input" ), Title( "Follow the nearest player" )] public ClientInput TrackKey { get; set; }
	[Property, ClientEditable, Group( "Input" ), Title( "Follow my eyes" )] public ClientInput EyesKey { get; set; }
	[Property, ClientEditable, Group( "Input" ), Title( "Drop the drones" )] public ClientInput DropKey { get; set; }
	public bool HasCreatorInput => ShootKey.UsesCreator || TrackKey.UsesCreator || EyesKey.UsesCreator || DropKey.UsesCreator;

	/// <summary>The drones go after the nearest player (never its owner) or NPC when nobody aims.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable] public bool TrackPlayers { get; set; }
	/// <summary>The drones go where its owner looks, wherever they stand.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable] public bool FollowEyes { get; set; }
	/// <summary>CAP's "Disable Use" input.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, SignalInput, Title( "Disable Use" )] public bool DisableUse { get; set; }

	public override void Settings( CapSettings s )
	{
		s.Number( "Drones in the air", MaxDrones, 1f, 16f, v => { MaxDrones = (int)v; } );
		s.Flag( "Drones follow my eyes", FollowEyes, v => { FollowEyes = v; } );
		s.Flag( "Drones follow the nearest player or NPC", TrackPlayers, v => { TrackPlayers = v; } );
		s.Flag( "Only keys and signals fire it", DisableUse, v => { DisableUse = v; } );
	}

	/// <summary>The launcher's lids are open; the platform is lit.</summary>
	[Sync( SyncFlags.FromHost )] public bool Open { get; private set; }

	[Property, Sync( SyncFlags.FromHost )] public int MaxDrones { get; set; } = 8;
	[Property] public float DroneDamage { get; set; } = 150f;
	[Property] public float DroneRadius { get; set; } = 200f;
	[Property] public float DroneScale { get; set; } = 1f;
	[Property] public float DroneSpeed { get; set; } = 6000f;
	/// <summary>Seconds between two drones while launching.</summary>
	[Property] public float LaunchInterval { get; set; } = 0.25f;
	/// <summary>Drones fired per Use press.</summary>
	[Property] public int Salvo { get; set; } = 4;

	[Sync( SyncFlags.FromHost )] public int DronesInAir { get; private set; }
	[Sync( SyncFlags.FromHost )] public Vector3 Target { get; set; }
	[Sync( SyncFlags.FromHost )] public bool Track { get; set; }
	[Sync( SyncFlags.FromHost )] public bool Launching { get; set; }


	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool( Default = true ), Title( "Active" )]
	public SignalOutput ActiveSignal { get; set; } = new();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog, Title( "Drones In Air" )]
	public SignalOutput InAirSignal { get; set; } = new();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog, Title( "Drones Remaining" )]
	public SignalOutput RemainingSignal { get; set; } = new();

	[SignalInput( Id = nameof( LaunchInput ), Default = true ), Title( "Launch" )]
	public void LaunchInput( bool on ) { if ( Networking.IsHost ) Launching = on; }
	[SignalInput( Id = nameof( LockInput ) ), Title( "Lock" )]
	public void LockInput( bool on ) { if ( Networking.IsHost ) Track = on; }
	[SignalInput( Id = nameof( XInput ) ), Title( "X" )]
	public void XInput( float v ) { if ( Networking.IsHost ) Point( Target.WithX( v ) ); }
	[SignalInput( Id = nameof( YInput ) ), Title( "Y" )]
	public void YInput( float v ) { if ( Networking.IsHost ) Point( Target.WithY( v ) ); }
	[SignalInput( Id = nameof( ZInput ) ), Title( "Z" )]
	public void ZInput( float v ) { if ( Networking.IsHost ) Point( Target.WithZ( v ) ); }
	void Point( Vector3 at ) { Target = at; _aimed = true; }
	/// <summary>Seconds a drone follows its target; 0: all its life.</summary>
	[SignalInput( Id = nameof( LockTimeInput ) ), Title( "Lock Time" )]
	public void LockTimeInput( float v ) { if ( Networking.IsHost ) _lockTime = v > 0f ? v : 1_000_000f; }
	[SignalInput( Id = nameof( KillInput ) ), Title( "Kill" )]
	public void KillInput() => KillDrones();

	float _lockTime = 1_000_000f;
	bool _shootKey, _trackKey, _eyesKey;
	TimeSince _sought = 1f;
	bool Eyes => FollowEyes || _eyesKey;
	/// <summary>Somebody gave a place: X, Y or Z, Use, a chair.</summary>
	bool _aimed;
	bool _prey;
	bool Seeks => TrackPlayers || _trackKey || Track && !_aimed;
	/// <summary>Host: its drones have somewhere to go.</summary>
	public bool Steers => Eyes || Seeks && _prey || Track && _aimed;

	readonly List<CapDroneProjectile> _drones = new();
	TimeSince _lastLaunch;
	int _salvoLeft;
	TimeSince _driven = 100f;
	bool _driverFires;
	TimeUntil _shut;
	ModelRenderer _model;
	bool _wasOpen;

	readonly CapGunnerLink _link = new();

	bool IPlayerControllable.CanControl( Player player )
	{
		// A control chair fires the launcher it touches by itself
		if ( Mini || player?.Controller?.GetComponentInParent<CapControlChair>( true ) is not null ) return false;
		_link.Drives( player );
		return true;
	}

	void IPlayerControllable.OnControl()
	{
		_shootKey = ShootKey.Down();
		_trackKey = TrackKey.Down();
		_eyesKey = EyesKey.Down();
		if ( DropKey.Pressed() ) KillDrones();
		if ( _link.Aim( this, 50000f ) is not { } aim ) { _driverFires = false; return; }
		_driven = 0;
		_driverFires = FireInput.Down();
		Point( aim );
		Track = true;
	}

	/// <summary>Where the drones in the air go, and the next ones. Host only.</summary>
	public void Aim( Vector3 target )
	{
		Point( target );
		Track = true;
	}

	/// <summary>Host: the platform's key is near (minidrone_platform.lua Think); it stays lit for half a second more.</summary>
	public void KeyNear() => _shut = 0.5f;

	/// <summary>Host: a control chair that touches the launcher is manned.</summary>
	public void ChairManned() => _shut = 1f;

	protected override void OnUpdate()
	{
		if ( !_model.IsValid() ) _model = Components.Get<ModelRenderer>( FindMode.EverythingInDescendants );
		if ( !_model.IsValid() || Open == _wasOpen ) return;
		_wasOpen = Open;
		if ( Mini ) _model.MaterialGroup = Open ? "skin1" : "default";
		else if ( _model is SkinnedModelRenderer lids )
		{
			lids.Sequence.Looping = false;
			lids.Sequence.Name = Open ? "Close" : "Open"; // CAP's names are the wrong way round
			lids.Sequence.Time = 0;
		}
	}

	protected override void OnStart()
	{
		if ( CapDeviceParts.HasModel( this ) ) return;
		var s = MathF.Max( DroneScale, 0.5f );
		CapDeviceParts.Part( GameObject, "base", CapDeviceParts.Box, new Vector3( 0, 0, 10 * s ), new Vector3( 40, 40, 20 ) * s, new Color( 0.55f, 0.5f, 0.4f ) );
		CapDeviceParts.Part( GameObject, "hatch", CapDeviceParts.Box, new Vector3( 0, 0, 21 * s ), new Vector3( 30, 30, 2 ) * s, new Color( 0.4f, 0.7f, 0.9f ), false );
	}

	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost ) return;
		_drones.RemoveAll( d => !d.IsValid() );
		DronesInAir = _drones.Count;
		if ( !Mini ) _link.Touch( this );

		var driven = _driven < 0.3f;
		var firing = Launching || _shootKey || _salvoLeft > 0 || driven && _driverFires;
		if ( !driven && (firing || _drones.Count > 0) ) Seek();
		if ( firing || driven || _drones.Count > 0 && !Mini ) _shut = MathF.Max( _shut, 1f );
		if ( Open == _shut )
		{
			Open = !_shut;
			_opened = 0;
			if ( Open && Mini ) CapFx.BroadcastSound( "weapons/minidrone_turnon.wav", WorldPosition, 1f, Game.Random.Float( 0.98f, 1.02f ) );
		}
		if ( firing && Open && (Mini || _opened > 0.7f) && _lastLaunch > LaunchInterval )
		{
			_lastLaunch = 0;
			_salvoLeft = Math.Max( 0, _salvoLeft - 1 );
			Fire();
		}

		ActiveSignal.Emit( this, Launching || _drones.Count > 0 );
		InAirSignal.Emit( this, (float)_drones.Count );
		RemainingSignal.Emit( this, (float)(MaxDrones - _drones.Count) );
	}

	TimeSince _opened;

	/// <summary>drone_launcher.lua Think: follows its owner's eyes, or the nearest living target that isn't its owner.</summary>
	void Seek()
	{
		if ( _sought < 0.15f || !Eyes && !Seeks ) return;
		_sought = 0;
		var owner = CapDeviceParts.OwnerOf( GameObject );
		if ( Eyes )
		{
			var me = Scene.GetAllComponents<Player>().FirstOrDefault( p => p.Network.Owner == owner );
			if ( me?.Controller is { } eyes ) Target = CapGunnerLink.LooksAt( eyes, this, 50000f );
			return;
		}
		var prey = Scene.GetAllComponents<Player>().Where( p => p.Network.Owner != owner && !CapCombat.IsUntouchable( p ) ).Select( p => p.WorldPosition + Vector3.Up * 40f )
			.Concat( Scene.GetAllComponents<Sandbox.Npcs.BaseNpc>().Select( n => n.WorldPosition + Vector3.Up * 40f ) )
			.OrderBy( at => at.DistanceSquared( WorldPosition ) ).ToList();
		_prey = prey.Count > 0;
		if ( _prey ) Target = prey[0];
	}

	/// <summary>Launches one drone straight up out of the launcher, unless it has too many in the air. Host only.</summary>
	public void Fire()
	{
		if ( !Networking.IsHost || _drones.Count >= MaxDrones ) return;
		var up = WorldRotation.Up;
		var spread = new Vector3( Game.Random.Float( -0.04f, 0.04f ), Game.Random.Float( -0.04f, 0.04f ), 0 );
		var from = WorldPosition + up * (Mini ? 40f : 30f) + (Mini ? Vector3.Zero : WorldRotation * (Vector3.Random.WithZ( 0 ) * 30f));
		var d = CapDroneProjectile.Launch( this, from, (up + WorldRotation * spread).Normal, DroneScale, Mini ? CapDroneProjectile.MiniModel : CapDroneProjectile.DroneModel );
		d.Damage = DroneDamage;
		d.Radius = DroneRadius;
		d.MaxVelocity = DroneSpeed;
		d.Fuel = DroneRange;
		d.TrackTime = _lockTime;
		d.Glow = Mini ? 0.4f : 1f;
		_drones.Add( d );
	}

	/// <summary>Host: out of fuel, they all fall down.</summary>
	public void KillDrones()
	{
		if ( !Networking.IsHost ) return;
		foreach ( var d in _drones.ToList() ) if ( d.IsValid() ) d.Fuel = 0f;
		_drones.Clear();
		Launching = false;
	}


	/// <summary>Fires a salvo at <paramref name="target"/>. Host only.</summary>
	public void FireSalvoAt( Vector3 target )
	{
		Point( target );
		Track = true;
		_salvoLeft = Salvo;
	}

	[Rpc.Host]
	void RequestSalvo( Vector3 target ) => FireSalvoAt( target );

	/// <summary>minidrone_platform.lua Use: its owner gets the key.</summary>
	[Rpc.Host]
	void RequestKey()
	{
		var player = CapCombat.PlayerOfCaller( Scene );
		if ( player.IsValid() && CapFind.OwnedBy( GameObject, player.Network.Owner ) ) CapWeapon.Give( player, "cap/weapons/minidrone_key.prefab" );
	}

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) => Mini
		? new IPressable.Tooltip( "Take the key", "key", "Hold it within 500 units: its primary fires drones that follow your eyes" )
		: new IPressable.Tooltip( DisableUse ? "Drone Launcher" : "Launch drones at where you look", "rocket", Hint );
	bool IPressable.CanPress( IPressable.Event e ) => !DisableUse || Hint is not null;

	bool IPressable.Press( IPressable.Event e )
	{
		if ( Asked( Mini ? "Drone Platform" : "Drone Launcher" ) || DisableUse ) return true;
		if ( Mini ) { RequestKey(); return true; }
		var player = e.Source?.GameObject?.Root.Components.Get<PlayerController>( FindMode.EverythingInSelfAndDescendants );
		if ( player is null ) return false;
		var eye = player.EyeTransform;
		var tr = Scene.Trace.Ray( eye.Position, eye.Position + eye.Rotation.Forward * 50000 ).IgnoreGameObjectHierarchy( player.GameObject.Root ).Run();
		RequestSalvo( tr.EndPosition );
		return true;
	}
}

/// <summary>
/// The Ancient control chair. Sit in it, look at a target and fire to send drones there.
/// </summary>
[Title( "Control Chair" ), Icon( "chair" ), Pip( PipCategory.Control )]
public class CapControlChair : Component, IPlayerControllable
{
	[Property, ClientEditable, Group( "Input" )] public ClientInput FireInput { get; set; } = new() { Action = "attack1" };
	[Property, ClientEditable, Group( "Input" )] public ClientInput DetonateInput { get; set; } = new() { Action = "attack2" };

	/// <summary>CAP: the chair keeps at most 10 drones in the air.</summary>
	[Property] public int MaxDrones { get; set; } = 10;
	[Property] public float DroneSpeed { get; set; } = 8000f;

	[Sync( SyncFlags.FromHost )] public Vector3 Target { get; private set; }
	public bool Track => true;

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog, Title( "X" )] public SignalOutput XSignal { get; set; } = new();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog, Title( "Y" )] public SignalOutput YSignal { get; set; } = new();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog, Title( "Z" )] public SignalOutput ZSignal { get; set; } = new();

	readonly List<CapDroneProjectile> _drones = new();
	TimeSince _lastLaunch;
	// Host: the launcher that touched the chair last (it stays linked when moved away, as in CAP)
	CapDroneLauncher _launcher;
	TimeSince _looked;

	BaseChair Seat => Components.Get<BaseChair>( FindMode.EverythingInSelfAndDescendants );

	// With CAP's model: the chair tilts back ("close") and lights up (skin 1) while someone sits in it.
	SkinnedModelRenderer _chair;
	bool _seated;

	protected override void OnStart()
	{
		if ( CapDeviceParts.HasModel( this ) ) { _chair = Components.Get<SkinnedModelRenderer>( FindMode.EverythingInDescendants ); return; }
		var stone = new Color( 0.6f, 0.6f, 0.62f );
		CapDeviceParts.Part( GameObject, "plinth", CapDeviceParts.Box, new Vector3( 0, 0, 6 ), new Vector3( 60, 60, 12 ), stone );
		CapDeviceParts.Part( GameObject, "seat", CapDeviceParts.Box, new Vector3( 0, 0, 24 ), new Vector3( 28, 28, 8 ), stone );
		CapDeviceParts.Part( GameObject, "back", CapDeviceParts.Box, new Vector3( -14, 0, 50 ), new Vector3( 6, 28, 50 ), stone );
		CapDeviceParts.Part( GameObject, "arm_l", CapDeviceParts.Box, new Vector3( 0, 16, 34 ), new Vector3( 26, 4, 4 ), new Color( 0.4f, 0.7f, 1f ) );
		CapDeviceParts.Part( GameObject, "arm_r", CapDeviceParts.Box, new Vector3( 0, -16, 34 ), new Vector3( 26, 4, 4 ), new Color( 0.4f, 0.7f, 1f ) );
	}

	protected override void OnUpdate()
	{
		if ( !_chair.IsValid() ) return;
		var seated = Seat?.GetOccupant() is not null;
		if ( seated == _seated ) return;
		_seated = seated;
		if ( seated ) CapFx.Sound( "tech/chair2.wav", WorldPosition, 1f, Game.Random.Float( 0.9f, 1.1f ) );
		_chair.Sequence.Looping = false;
		_chair.Sequence.Name = seated ? "close" : "open";
		_chair.MaterialGroup = seated ? "skin1" : "default";
		foreach ( var mr in _chair.GameObject.Parent.Components.GetAll<ModelRenderer>() ) mr.MaterialGroup = _chair.MaterialGroup;
	}

	void IPlayerControllable.OnControl()
	{
		var occupant = Seat?.GetOccupant();
		if ( occupant is null ) return;

		var eye = occupant.EyeTransform;
		var tr = Scene.Trace.Ray( eye.Position, eye.Position + eye.Rotation.Forward * 50000 ).IgnoreGameObjectHierarchy( GameObject.Root ).IgnoreGameObjectHierarchy( occupant.GameObject.Root ).Run();
		Target = tr.EndPosition;

		_drones.RemoveAll( d => !d.IsValid() );
		if ( FireInput.Down() && _lastLaunch > 0.15f && _drones.Count < MaxDrones )
		{
			_lastLaunch = 0;
			// Out of the launcher it touches (launcher_drones.lua sets the chair's StartPos), else over the chair
			var from = _launcher.IsValid() ? _launcher.WorldPosition + _launcher.WorldRotation.Up * 30f + _launcher.WorldRotation * (Vector3.Random.WithZ( 0 ) * 30f) : WorldPosition + Vector3.Up * 90;
			var dir = _launcher.IsValid() ? _launcher.WorldRotation.Up : (WorldRotation.Up + WorldRotation.Forward * 0.3f).Normal;
			var d = CapDroneProjectile.Launch( this, from, dir, 1f );
			d.MaxVelocity = DroneSpeed;
			_drones.Add( d );
		}
		if ( DetonateInput.Pressed() )
			foreach ( var d in _drones.ToList() ) if ( d.IsValid() ) { CapDeviceParts.Explode( d.GameObject, d.WorldPosition, d.Radius, d.Damage ); d.GameObject.Destroy(); }
	}

	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost ) return;
		if ( _looked > 1f )
		{
			_looked = 0;
			var reach = GameObject.GetBounds().Grow( 8f );
			if ( Scene.GetAllComponents<CapDroneLauncher>().FirstOrDefault( l => !l.Mini && reach.Overlaps( l.GameObject.GetBounds() ) ) is { } touched ) _launcher = touched;
		}
		if ( _launcher.IsValid() && Seat?.GetOccupant() is not null ) _launcher.ChairManned();
		XSignal.Emit( this, Target.x );
		YSignal.Emit( this, Target.y );
		ZSignal.Emit( this, Target.z );
	}

}
