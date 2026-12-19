// Port of CAP's Ancient drones: drone.lua (aVoN/Zup), launcher_drones.lua + drone_launcher.lua (drone launcher),
// mini_drone.lua + minidrone_platform.lua + minidrone_key_ent.lua (mini drones), control_chair.lua (RononDex)
// and chair_drone.lua (the chair's flyable drone).
//
// Drone ported: speed ramp to 6000 u/s, a random weave while homing, 20000 units of fuel then it drops dead,
// blast of radius 200 / damage 150 on impact or within 100 units of the target, stopped by shields.
// Launcher ported: Launch / Lock / X Y Z / Kill signals, Active, Drones In Air, Drones Remaining outputs,
// at most 8 drones in the air; Use fires a salvo at what the presser looks at.
// Chair ported: sit in it (engine BaseChair), primary fire launches drones at what you look at, secondary fire
// detonates them; X/Y/Z outputs give the aimed point.
// Not ported: energy, the launcher open/close animation, the chair's ragdoll pose and light, the chair's
// first-person flyable drone (chair_drone: secondary fire detonates instead), the ancient gene check.

/// <summary>
/// One Ancient drone. Created and flown by the host; its transform is networked.
/// </summary>
[Hide]
public sealed class DroneProjectile : Component
{
	/// <summary>The launcher, chair, turret or jumper that fired it; drones fly to its Target.</summary>
	public Component Source { get; set; }
	public float Damage { get; set; } = 150f;
	public float Radius { get; set; } = 200f;
	public float MaxVelocity { get; set; } = 6000f;

	float _fuel = 20000f;
	float _velocity = 500f;
	float _weave;
	float _trackStart;
	TimeSince _created;
	Vector3 _dir;
	bool _dead;

	public const string DroneModel = "models/zup/drone/drone.vmdl";
	public const string MissileModel = "models/madman07/f302/missile.vmdl";

	public static DroneProjectile Launch( Component source, Vector3 pos, Vector3 dir, float scale ) => Launch( source, pos, dir, scale, DroneModel );

	public static DroneProjectile Launch( Component source, Vector3 pos, Vector3 dir, float scale, string model )
	{
		var go = new GameObject( true, "drone" );
		go.Tags.Add( "projectile" );
		go.WorldPosition = pos;
		go.WorldRotation = Rotation.LookAt( dir );
		var body = new GameObject( go, true, "body" ) { LocalRotation = DeviceParts.ModelToSource, LocalScale = scale };
		body.Components.Create<ModelRenderer>().Model = Model.Load( model );
		var d = go.Components.Create<DroneProjectile>();
		d.Source = source;
		d._dir = dir.Normal;
		d._weave = Game.Random.Float( 0.3f, 0.9f );
		d._trackStart = Game.Random.Float( 0.5f, 1.5f );
		d._created = 0;
		go.NetworkSpawn();
		return d;
	}

	protected override void OnFixedUpdate()
	{
		if ( IsProxy ) return;
		var dt = Time.Delta;
		var pos = WorldPosition;

		if ( _dead )
		{
			// Out of fuel: fall and vanish (CAP: gravity on, removed after 30 s)
			_dir += Vector3.Down * 0.02f;
			WorldPosition = pos + _dir * 400 * dt;
			if ( _created > 30 ) GameObject.Destroy();
			return;
		}

		_velocity = MathF.Max( _velocity, MathF.Min( MaxVelocity, MaxVelocity * _created / _trackStart ) );
		var src = Source;
		if ( Guide( src, out var target ) && _created > _trackStart * 0.7f )
		{
			var to = target - pos;
			if ( to.Length < 100 ) { Blast( pos ); return; }
			var want = to.Normal;
			_dir = to.Length > 250 ? (want * _weave + _dir * (1 - _weave)).Normal : want;
		}

		var next = pos + _dir * _velocity * dt;
		_fuel -= _velocity * dt;
		if ( _fuel <= 0 || !src.IsValid() ) { _dead = true; _created = 0; return; }

		var shield = CapShield.Blocking( Scene, next, pos );
		if ( shield is not null ) { shield.Hit( 10 ); Blast( pos ); return; }

		var tr = Scene.Trace.Ray( pos, next ).IgnoreGameObjectHierarchy( GameObject ).WithoutTags( "trigger", "projectile" ).Run();
		if ( tr.Hit && (!src.IsValid() || !tr.GameObject.IsValid() || tr.GameObject.Root != src.GameObject.Root) ) { Blast( tr.HitPosition ); return; }

		WorldPosition = next;
		WorldRotation = Rotation.LookAt( _dir );
	}

	void Blast( Vector3 at )
	{
		DeviceParts.Explode( GameObject, at, Radius, Damage );
		GameObject.Destroy();
	}

	/// <summary>Where <paramref name="src"/> sends its drones; false when it isn't steering them.</summary>
	static bool Guide( Component src, out Vector3 target )
	{
		target = default;
		if ( src is DroneLauncher l ) { target = l.Target; return l.Track; }
		if ( src is ControlChair c ) { target = c.Target; return true; }
		if ( src is CapTurret t ) { target = t.Target; return t.Track; }
		if ( src is PuddleJumper j ) { target = j.Target; return true; }
		if ( src is F302 f ) { target = f.MissileTarget; return f.Pilot.IsValid(); }
		return false;
	}
}

/// <summary>
/// Ancient drone launcher (also the mini drone platform, with smaller drones). Host-authoritative.
/// </summary>
[Title( "Drone Launcher" ), Icon( "rocket" ), Pip( PipCategory.Device )]
public class DroneLauncher : Component, Component.IPressable
{
	[Property] public int MaxDrones { get; set; } = 8;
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
	public void XInput( float v ) { if ( Networking.IsHost ) Target = Target.WithX( v ); }
	[SignalInput( Id = nameof( YInput ) ), Title( "Y" )]
	public void YInput( float v ) { if ( Networking.IsHost ) Target = Target.WithY( v ); }
	[SignalInput( Id = nameof( ZInput ) ), Title( "Z" )]
	public void ZInput( float v ) { if ( Networking.IsHost ) Target = Target.WithZ( v ); }
	[SignalInput( Id = nameof( KillInput ) ), Title( "Kill" )]
	public void KillInput() => KillDrones();

	readonly List<DroneProjectile> _drones = new();
	TimeSince _lastLaunch;
	int _salvoLeft;

	protected override void OnStart()
	{
		if ( DeviceParts.HasModel( this ) ) return;
		var s = MathF.Max( DroneScale, 0.5f );
		DeviceParts.Part( GameObject, "base", DeviceParts.Box, new Vector3( 0, 0, 10 * s ), new Vector3( 40, 40, 20 ) * s, new Color( 0.55f, 0.5f, 0.4f ) );
		DeviceParts.Part( GameObject, "hatch", DeviceParts.Box, new Vector3( 0, 0, 21 * s ), new Vector3( 30, 30, 2 ) * s, new Color( 0.4f, 0.7f, 0.9f ), false );
	}

	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost ) return;
		_drones.RemoveAll( d => !d.IsValid() );
		DronesInAir = _drones.Count;

		if ( (Launching || _salvoLeft > 0) && _lastLaunch > LaunchInterval && _drones.Count < MaxDrones )
		{
			_lastLaunch = 0;
			_salvoLeft = Math.Max( 0, _salvoLeft - 1 );
			Fire();
		}

		ActiveSignal.Emit( this, Launching || _drones.Count > 0 );
		InAirSignal.Emit( this, (float)_drones.Count );
		RemainingSignal.Emit( this, (float)(MaxDrones - _drones.Count) );
	}

	/// <summary>Launches one drone straight up out of the launcher. Host only.</summary>
	public void Fire()
	{
		var up = WorldRotation.Up;
		var spread = new Vector3( Game.Random.Float( -0.15f, 0.15f ), Game.Random.Float( -0.15f, 0.15f ), 0 );
		var d = DroneProjectile.Launch( this, WorldPosition + up * 30 * MathF.Max( DroneScale, 0.5f ), (up + WorldRotation * spread).Normal, DroneScale );
		d.Damage = DroneDamage;
		d.Radius = DroneRadius;
		d.MaxVelocity = DroneSpeed;
		_drones.Add( d );
	}

	public void KillDrones()
	{
		if ( !Networking.IsHost ) return;
		foreach ( var d in _drones.ToList() ) if ( d.IsValid() ) d.GameObject.Destroy();
		_drones.Clear();
		Launching = false;
	}


	/// <summary>Fires a salvo at <paramref name="target"/>. Host only.</summary>
	public void FireSalvoAt( Vector3 target )
	{
		Target = target;
		Track = true;
		_salvoLeft = Salvo;
	}

	[Rpc.Host]
	void RequestSalvo( Vector3 target ) => FireSalvoAt( target );

	/// <summary>Minidrone key (weapons/).</summary>

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) => new IPressable.Tooltip( "Launch drones at where you look", "rocket", null );
	bool IPressable.CanPress( IPressable.Event e ) => true;

	bool IPressable.Press( IPressable.Event e )
	{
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
public class ControlChair : Component, IPlayerControllable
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

	readonly List<DroneProjectile> _drones = new();
	TimeSince _lastLaunch;

	BaseChair Seat => Components.Get<BaseChair>( FindMode.EverythingInSelfAndDescendants );

	// With CAP's model: the chair tilts back ("close") and lights up (skin 1) while someone sits in it.
	SkinnedModelRenderer _chair;
	bool _seated;

	protected override void OnStart()
	{
		if ( DeviceParts.HasModel( this ) ) { _chair = Components.Get<SkinnedModelRenderer>( FindMode.EverythingInDescendants ); return; }
		var stone = new Color( 0.6f, 0.6f, 0.62f );
		DeviceParts.Part( GameObject, "plinth", DeviceParts.Box, new Vector3( 0, 0, 6 ), new Vector3( 60, 60, 12 ), stone );
		DeviceParts.Part( GameObject, "seat", DeviceParts.Box, new Vector3( 0, 0, 24 ), new Vector3( 28, 28, 8 ), stone );
		DeviceParts.Part( GameObject, "back", DeviceParts.Box, new Vector3( -14, 0, 50 ), new Vector3( 6, 28, 50 ), stone );
		DeviceParts.Part( GameObject, "arm_l", DeviceParts.Box, new Vector3( 0, 16, 34 ), new Vector3( 26, 4, 4 ), new Color( 0.4f, 0.7f, 1f ) );
		DeviceParts.Part( GameObject, "arm_r", DeviceParts.Box, new Vector3( 0, -16, 34 ), new Vector3( 26, 4, 4 ), new Color( 0.4f, 0.7f, 1f ) );
	}

	protected override void OnUpdate()
	{
		if ( !_chair.IsValid() ) return;
		var seated = Seat?.GetOccupant() is not null;
		if ( seated == _seated ) return;
		_seated = seated;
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
			var dir = (WorldRotation.Up + WorldRotation.Forward * 0.3f).Normal;
			var d = DroneProjectile.Launch( this, WorldPosition + Vector3.Up * 90, dir, 1f );
			d.MaxVelocity = DroneSpeed;
			_drones.Add( d );
		}
		if ( DetonateInput.Pressed() )
			foreach ( var d in _drones.ToList() ) if ( d.IsValid() ) { DeviceParts.Explode( d.GameObject, d.WorldPosition, d.Radius, d.Damage ); d.GameObject.Destroy(); }
	}

	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost ) return;
		XSignal.Emit( this, Target.x );
		YSignal.Emit( this, Target.y );
		ZSignal.Emit( this, Target.z );
	}

}
