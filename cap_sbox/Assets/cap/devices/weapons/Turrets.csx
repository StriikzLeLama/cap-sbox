// Port of CAP's mounted guns: staff_stationary.lua (+ _part), stationary_railgun.lua, 302turret.lua,
// 302missile.lua, sg_turret_base.lua (+ sg_turret_part), sg_turret_destmain / destmed / destsmall,
// sg_turret_shiprail, sg_turret_tollan, sg_turret_daedalus.
//
// One component covers them all, set per prefab: hitscan guns (railguns), energy bolts (staff cannon, Destiny
// and Tollan turrets) and homing missiles (302 missiles, flown by the drone code).
// Ported: Fire / Lock / X Y Z signals (CAP: "Fire", "Active", "Vector"), aiming at a locked point, at what the
// driver of a nearby occupied seat looks at, or straight ahead; fire rate, damage and blast radius per gun;
// shields stop shots; Use fires one shot where the presser looks.
// With CAP's models (StandModel set): the stand stays, the turn part yaws at TurnPos and the barrels pitch at
// BarrelPositions (sg_turret_base.lua SpawnRest), shots alternate between barrels.
// Not ported: ammo and reloading (railgun "Ammo" output), turn-speed limits and pitch clamps, firing animations,
// the E2 "Entity" target input, muzzle effects and sounds.

public enum TurretMode
{
	Hitscan,
	Bolt,
	Missile,
}

/// <summary>A mounted CAP gun.</summary>
[Title( "CAP Turret" ), Icon( "gps_fixed" ), Pip( PipCategory.Device )]
public class CapTurret : Component, Component.IPressable, IPlayerControllable
{
	[Property, Group( "Gun" )] public TurretMode Mode { get; set; } = TurretMode.Bolt;
	[Property, Group( "Gun" )] public float Damage { get; set; } = 50f;
	/// <summary>Blast radius of a bolt or missile (0 for hitscan).</summary>
	[Property, Group( "Gun" )] public float BlastRadius { get; set; } = 60f;
	[Property, Group( "Gun" )] public float FireInterval { get; set; } = 0.3f;
	[Property, Group( "Gun" )] public float BoltSpeed { get; set; } = 4000f;
	[Property, Group( "Gun" )] public float Range { get; set; } = 30000f;
	[Property, Group( "Gun" )] public Color BoltColor { get; set; } = new( 1f, 0.6f, 0.2f );
	/// <summary>Placeholder size multiplier (Destiny's main gun is huge, the 302 turret tiny).</summary>
	[Property, Group( "Gun" )] public float Scale { get; set; } = 1f;
	/// <summary>How far from an occupied seat the turret still takes its driver's aim.</summary>
	[Property, Group( "Gun" )] public float SeatRange { get; set; } = 1500f;

	[Property, Group( "Model" )] public string StandModel { get; set; }
	[Property, Group( "Model" )] public string TurnModel { get; set; }
	[Property, Group( "Model" )] public string BarrelModel { get; set; }
	/// <summary>Where the turn part sits on the stand (CAP TurnPos).</summary>
	[Property, Group( "Model" )] public Vector3 TurnPos { get; set; }
	/// <summary>Where each barrel sits on the turn part (CAP BarrelPos).</summary>
	[Property, Group( "Model" )] public List<Vector3> BarrelPositions { get; set; } = new();
	/// <summary>Offset of the barrel model from its pivot, for guns that pitch around a joint off the model origin.</summary>
	[Property, Group( "Model" )] public Vector3 BarrelModelOffset { get; set; }
	/// <summary>Yaw CAP adds to the turn part and to the barrels on the turn (180 where the model faces back).</summary>
	[Property, Group( "Model" )] public float TurnYaw { get; set; }
	[Property, Group( "Model" )] public float BarrelYaw { get; set; }
	/// <summary>Where the gunner sits and looks from on the turn part (turn frame), for guns with a seat (BaseChair):
	/// the prefab's "sit" and "eye" follow the turn.</summary>
	[Property, Group( "Model" )] public Vector3 SeatOffset { get; set; }
	[Property, Group( "Model" )] public Vector3 SeatEyeOffset { get; set; }
	/// <summary>CAP's shot sound (sounds/...), played at the muzzle.</summary>
	[Property, Group( "Gun" )] public string ShootSound { get; set; }
	/// <summary>CAP's util.ScreenShake on each shot (amplitude, duration, radius); no shake when 0.</summary>
	[Property, Group( "Gun" )] public Vector3 ShotShake { get; set; }
	/// <summary>The staff cannon's head (staff_stationary.lua): closed at first, attack2 opens it ("open"/"close"
	/// sequences), and the operator only fires it open. A wire Fire opens it by itself.</summary>
	[Property, Group( "Gun" )] public bool HasHead { get; set; }
	[Sync( SyncFlags.FromHost )] public bool HeadOpen { get; private set; }
	bool _shownHead;
	TimeSince _sinceHead = 10;
	/// <summary>Lifts the whole gun so a model with its origin mid-body stands on the ground.</summary>
	[Property, Group( "Model" )] public float Lift { get; set; }

	[Property, ClientEditable, Group( "Input" )] public ClientInput FireInput { get; set; } = new() { Action = "attack1" };

	[Sync( SyncFlags.FromHost )] public Vector3 Target { get; set; }
	[Sync( SyncFlags.FromHost )] public bool Track { get; set; }
	[Sync( SyncFlags.FromHost )] public bool Firing { get; set; }
	[Sync( SyncFlags.FromHost )] public Vector3 AimDirection { get; private set; } = Vector3.Forward;


	[SignalInput( Id = nameof( FireSignal ), Default = true ), Title( "Fire" )]
	public void FireSignal( bool on ) { if ( Networking.IsHost ) Firing = on; }
	[SignalInput( Id = nameof( LockInput ) ), Title( "Lock" )]
	public void LockInput( bool on ) { if ( Networking.IsHost ) Track = on; }
	[SignalInput( Id = nameof( XInput ) ), Title( "X" )]
	public void XInput( float v ) { if ( Networking.IsHost ) Target = Target.WithX( v ); }
	[SignalInput( Id = nameof( YInput ) ), Title( "Y" )]
	public void YInput( float v ) { if ( Networking.IsHost ) Target = Target.WithY( v ); }
	[SignalInput( Id = nameof( ZInput ) ), Title( "Z" )]
	public void ZInput( float v ) { if ( Networking.IsHost ) Target = Target.WithZ( v ); }

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool( Default = true ), Title( "Firing" )]
	public SignalOutput FiringSignal { get; set; } = new();

	/// <summary>The player standing at the gun (CAP staff_stationary.lua Use / Exit): the gun follows their view.</summary>
	[Sync( SyncFlags.FromHost )] public PlayerController Operator { get; private set; }
	bool _operatorFiring;
	TimeSince _sinceMount;
	BaseCombatWeapon _holstered;
	bool _localMounted;

	GameObject _barrel;
	readonly BeamVisual _tracer = new();
	TimeSince _tracerTime = 10;
	TimeSince _lastShot;
	bool _driverFiring;
	Vector3? _driverAim;

	GameObject _turn;
	readonly List<GameObject> _barrels = new();
	int _shots;

	public Vector3 Muzzle => _barrels.Count > 0
		? _barrels[_shots % _barrels.Count].WorldPosition + AimDirection * 40
		: WorldPosition + Vector3.Up * 24 * Scale + AimDirection * 30 * Scale;

	protected override void OnStart()
	{
		if ( !string.IsNullOrEmpty( StandModel ) ) { BuildModel(); return; }
		if ( DeviceParts.HasModel( this ) ) return;
		var s = Scale;
		DeviceParts.Part( GameObject, "base", DeviceParts.Box, new Vector3( 0, 0, 8 ) * s, new Vector3( 30, 30, 16 ) * s, new Color( 0.35f, 0.35f, 0.38f ) );
		_barrel = new GameObject( GameObject, true, "pivot" ) { NetworkMode = NetworkMode.Never, LocalPosition = new Vector3( 0, 0, 24 ) * s };
		DeviceParts.Part( _barrel, "barrel", DeviceParts.Box, new Vector3( 18, 0, 0 ) * s, new Vector3( 40, 8, 8 ) * s, BoltColor.WithAlpha( 1 ) * 0.6f + Color.Gray * 0.4f, false );
	}

	void BuildModel()
	{
		DeviceParts.CapModel( GameObject, "stand", StandModel, Vector3.Up * Lift );
		if ( string.IsNullOrEmpty( TurnModel ) ) return;
		_turn = new GameObject( GameObject, true, "turn" ) { NetworkMode = NetworkMode.Never, LocalPosition = TurnPos + Vector3.Up * Lift };
		DeviceParts.CapModel( _turn, "model", TurnModel, Vector3.Zero ); // solid: the turret head blocks too
		if ( string.IsNullOrEmpty( BarrelModel ) ) return;
		foreach ( var pos in BarrelPositions.Count > 0 ? BarrelPositions : new List<Vector3> { Vector3.Zero } )
		{
			var barrel = new GameObject( _turn, true, "barrel" ) { NetworkMode = NetworkMode.Never, LocalPosition = pos };
			// Skinned, so a barrel with sequences (the staff head) can play them.
			var bm = new GameObject( barrel, true, "model" ) { NetworkMode = NetworkMode.Never, LocalPosition = BarrelModelOffset, LocalRotation = DeviceParts.ModelToSource };
			var bmr = bm.Components.Create<SkinnedModelRenderer>();
			bmr.Model = Model.Load( BarrelModel );
			if ( bmr.Model.Physics is not null ) bm.Components.Create<ModelCollider>().Model = bmr.Model;
			_barrels.Add( barrel );
		}
	}

	protected override void OnUpdate()
	{
		LocalOperator();
		ShowHead();
		if ( _barrel.IsValid() ) _barrel.WorldRotation = Rotation.LookAt( AimDirection, WorldRotation.Up );
		if ( _turn.IsValid() )
		{
			var aim = Rotation.LookAt( WorldRotation.Inverse * AimDirection ).Angles();
			_turn.LocalRotation = Rotation.FromYaw( aim.yaw + TurnYaw );
			// A barrel model that faces back (180 in all) pitches the other way, as CAP's Angle(-pitch, yaw + 180).
			var pitch = MathF.Abs( (TurnYaw + BarrelYaw) % 360 ) == 180 ? -aim.pitch : aim.pitch;
			foreach ( var b in _barrels ) b.LocalRotation = Rotation.FromYaw( BarrelYaw ) * Rotation.FromPitch( pitch );
			FollowSeat();
		}
		if ( _tracerTime > 0.06f ) _tracer.Destroy();
	}

	protected override void OnDestroy() => _tracer.Destroy();

	GameObject _sit, _eye;

	void FollowSeat()
	{
		if ( SeatOffset == Vector3.Zero ) return;
		_sit ??= GameObject.Children.FirstOrDefault( c => c.Name == "sit" );
		_eye ??= GameObject.Children.FirstOrDefault( c => c.Name == "eye" );
		// The gunner faces the barrels, against the turn model's own forward when it is yawed 180.
		var facing = _turn.LocalRotation * Rotation.FromYaw( TurnYaw );
		if ( _sit.IsValid() ) { _sit.LocalPosition = _turn.LocalPosition + _turn.LocalRotation * SeatOffset; _sit.LocalRotation = facing; }
		if ( _eye.IsValid() ) { _eye.LocalPosition = _turn.LocalPosition + _turn.LocalRotation * SeatEyeOffset; _eye.LocalRotation = facing; }
	}

	void IPlayerControllable.OnControl()
	{
		_driverFiring = FireInput.Down();
		if ( Input.Pressed( "attack2" ) ) ToggleHead();
	}

	[Rpc.Host]
	public void ToggleHead()
	{
		if ( !HasHead || _sinceHead < 0.5f ) return;
		SetHead( !HeadOpen );
	}

	void SetHead( bool open )
	{
		_sinceHead = 0;
		HeadOpen = open;
		CapFx.BroadcastSound( open ? "pulse_weapon/staff_cannon_open.wav" : "pulse_weapon/staff_cannon_close.wav", WorldPosition, 0.9f, Game.Random.Float( 0.9f, 1.1f ) );
		if ( open ) CapFx.BroadcastGlow( Muzzle, BoltColor, 16f, 0.3f ); // avon_energy_muzzle
	}

	void ShowHead()
	{
		if ( !HasHead || HeadOpen == _shownHead ) return;
		_shownHead = HeadOpen;
		foreach ( var b in _barrels )
		{
			var r = b.Components.Get<SkinnedModelRenderer>( FindMode.EverythingInDescendants );
			if ( r is null ) continue;
			r.Sequence.Looping = false;
			r.Sequence.Name = HeadOpen ? "open" : "close";
			r.Sequence.Time = 0;
		}
	}

	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost ) return;

		// The driver of the nearest occupied seat aims the gun (CAP: the gun follows its controller's view)
		_driverAim = DeviceParts.SeatAim( this, SeatRange, Range );
		if ( _driverAim is null ) _driverFiring = false;
		if ( Operator.IsValid() )
		{
			// CAP drops the driver once they wander 100 units from the stand; big guns get their own size.
			var reach = MathF.Max( 100f, GameObject.GetBounds().Size.WithZ( 0 ).Length * 0.5f + 60f );
			if ( Operator.WorldPosition.WithZ( 0 ).Distance( WorldPosition.WithZ( 0 ) ) > reach ) Operator = null;
			else
			{
				var eye = Operator.EyeTransform;
				_driverAim = Scene.Trace.Ray( eye.Position, eye.Position + eye.Rotation.Forward * Range )
					.IgnoreGameObjectHierarchy( Operator.GameObject.Root ).IgnoreGameObjectHierarchy( GameObject.Root ).Run().EndPosition;
				_driverFiring = _operatorFiring;
			}
		}
		if ( !Operator.IsValid() ) _operatorFiring = false;

		var origin = WorldPosition + Vector3.Up * 24 * Scale;
		AimDirection = Track ? (Target - origin).Normal : _driverAim is { } a ? (a - origin).Normal : WorldRotation.Forward;

		if ( HasHead && Firing && !HeadOpen && _sinceHead > 0.5f ) SetHead( true );
		var firing = Firing || _driverFiring && (!HasHead || HeadOpen);
		FiringSignal.Emit( this, firing );
		if ( firing && _lastShot > FireInterval ) Shoot();
	}

	/// <summary>Fires one shot along <see cref="AimDirection"/>. Host only.</summary>
	public void Shoot()
	{
		if ( !Networking.IsHost ) return;
		_lastShot = 0;
		var from = Muzzle;
		_shots++;
		var dir = AimDirection;
		// Muzzle flash and CAP's shot sound (MuzzleEffect / avon_energy_muzzle).
		CapFx.BroadcastGlow( from, BoltColor, (Mode == TurretMode.Hitscan ? 10f : 14f) * Scale, 0.08f );
		if ( !string.IsNullOrEmpty( ShootSound ) ) CapFx.BroadcastSound( ShootSound, from, 1f, Game.Random.Float( 0.98f, 1.02f ) );
		if ( ShotShake.x > 0 ) CapFx.BroadcastShake( from, ShotShake.x, ShotShake.y, ShotShake.z );
		switch ( Mode )
		{
			case TurretMode.Hitscan:
			{
				var tr = Scene.Trace.Ray( from, from + dir * Range ).IgnoreGameObjectHierarchy( GameObject.Root ).WithoutTags( "trigger" ).UseHitboxes().Run();
				var end = tr.EndPosition;
				var shield = CapShield.Blocking( Scene, end, from );
				if ( shield is not null ) { shield.Hit( Damage / 5f ); }
				else if ( tr.Hit && tr.GameObject.IsValid() )
				{
					var dmg = new DamageInfo( Damage, GameObject, null ) { Origin = from, Position = end, Normal = tr.Normal };
					foreach ( var d in tr.GameObject.Root.Components.GetAll<Component.IDamageable>( FindMode.EnabledInSelfAndDescendants ) ) d.OnDamage( dmg );
					CapCombat.HurtShip( tr.GameObject, Damage, GameObject );
					tr.Body?.ApplyImpulseAt( end, dir * Damage * 200 );
				}
				Tracer( from, end );
				if ( tr.Hit ) CapFx.BroadcastEnergyImpact( end + tr.Normal * 2, tr.Normal, BoltColor, 0.6f * Scale ); // impact
				break;
			}
			case TurretMode.Bolt:
				CapBolt.Launch( GameObject, from, dir, BoltSpeed, Damage, BlastRadius, BoltColor, Scale );
				break;
			case TurretMode.Missile:
			{
				var d = DroneProjectile.Launch( this, from, dir, Scale );
				d.Damage = Damage;
				d.Radius = BlastRadius;
				d.MaxVelocity = BoltSpeed;
				break;
			}
		}
	}

	[Rpc.Broadcast( NetFlags.HostOnly )]
	void Tracer( Vector3 from, Vector3 to )
	{
		_tracer.Set( from, to, 3 * Scale, BoltColor );
		_tracerTime = 0;
	}

	[Rpc.Host]
	void RequestShot( Vector3 at )
	{
		var origin = WorldPosition + Vector3.Up * 24 * Scale;
		AimDirection = (at - origin).Normal;
		Shoot();
	}


	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) =>
		new IPressable.Tooltip( Operator.IsValid() ? "In use" : "Take the gun", "gps_fixed", null );
	// A gun with a seat is manned from the seat (the BaseChair on the same object takes the press).
	bool IPressable.CanPress( IPressable.Event e ) => !Operator.IsValid() && !_localMounted && Components.Get<BaseChair>() is null;

	bool IPressable.Press( IPressable.Event e )
	{
		var player = e.Source?.GameObject?.Root.Components.Get<PlayerController>( FindMode.EverythingInSelfAndDescendants );
		if ( player is null ) return false;
		_sinceMount = 0;
		Mount( player );
		return true;
	}

	[Rpc.Host]
	void Mount( PlayerController player )
	{
		if ( Operator.IsValid() || !player.IsValid() || player.Network.Owner != Rpc.Caller ) return;
		if ( Scene.GetAllComponents<CapTurret>().Any( t => t.Operator == player ) ) return;
		Operator = player;
	}

	[Rpc.Host]
	void Dismount()
	{
		if ( Operator.IsValid() && Operator.Network.Owner == Rpc.Caller ) Operator = null;
	}

	[Rpc.Host]
	void SetOperatorFiring( bool on )
	{
		if ( Operator.IsValid() && Operator.Network.Owner == Rpc.Caller ) _operatorFiring = on;
	}

	/// <summary>The operator's machine: fire, E to step off, and the hands put away while on the gun.</summary>
	void LocalOperator()
	{
		var mine = Operator.IsValid() && !Operator.IsProxy;
		if ( mine != _localMounted )
		{
			_localMounted = mine;
			var inv = (mine ? Operator : Scene.GetAllComponents<PlayerController>().FirstOrDefault( p => !p.IsProxy ))?
				.GameObject.Components.Get<PlayerInventory>( FindMode.EverythingInSelfAndDescendants );
			if ( inv is not null )
			{
				if ( mine ) { _holstered = inv.ActiveWeapon; if ( _holstered.IsValid() ) inv.SwitchWeapon( _holstered, true ); }
				else if ( _holstered.IsValid() ) { inv.SwitchWeapon( _holstered ); _holstered = null; }
			}
		}
		if ( !mine ) return;
		var fire = Input.Down( "attack1" );
		if ( fire != _operatorFiring ) { _operatorFiring = fire; SetOperatorFiring( fire ); }
		if ( Input.Pressed( "use" ) && _sinceMount > 0.3f ) Dismount();
		if ( Input.Pressed( "attack2" ) ) ToggleHead();
	}
}

/// <summary>An energy bolt (staff blast, Destiny/Tollan turret shot). Flown by the host, transform networked.</summary>
[Hide]
public sealed class CapBolt : Component
{
	public GameObject Shooter { get; set; }
	public float Speed { get; set; }
	public float Damage { get; set; }
	public float Radius { get; set; }
	Vector3 _dir;
	TimeSince _alive;

	public static CapBolt Launch( GameObject shooter, Vector3 from, Vector3 dir, float speed, float damage, float radius, Color color, float scale )
	{
		var go = new GameObject( true, "cap_bolt" );
		go.Tags.Add( "projectile" );
		go.WorldPosition = from;
		go.WorldRotation = Rotation.LookAt( dir );
		// A glowing head and a streak behind it, like CAP's staff/drone bolts.
		var tail = new GameObject( go, true, "tail" ) { LocalPosition = Vector3.Backward * 60f * scale };
		var line = go.Components.Create<LineRenderer>();
		line.Points = new List<GameObject> { go, tail };
		line.Color = color * 1.5f;
		line.Width = 5f * scale;
		line.Additive = true;
		line.Lighting = false;
		line.CastShadows = false;
		line.Face = SceneLineObject.FaceMode.Camera;
		var sprite = go.Components.Create<SpriteRenderer>();
		sprite.Sprite = CapFx.GlowSprite();
		sprite.Size = new Vector2( 24f, 24f ) * scale;
		sprite.Color = color * 2f;
		sprite.Additive = true;
		sprite.Lighting = false;
		sprite.Shadows = false;
		sprite.Billboard = SpriteRenderer.BillboardMode.Always;
		var light = go.Components.Create<PointLight>();
		light.LightColor = color * 2f;
		light.Radius = 250f * scale;
		var b = go.Components.Create<CapBolt>();
		b.Shooter = shooter;
		b.Speed = speed;
		b.Damage = damage;
		b.Radius = radius;
		b._dir = dir.Normal;
		b._alive = 0; // a TimeSince starts at game start, not at creation
		go.NetworkSpawn();
		return b;
	}

	protected override void OnFixedUpdate()
	{
		if ( IsProxy ) return;
		if ( _alive > 8 ) { GameObject.Destroy(); return; }

		var pos = WorldPosition;
		var next = pos + _dir * Speed * Time.Delta;

		var shield = CapShield.Blocking( Scene, next, pos );
		if ( shield is not null ) { shield.Hit( Damage / 5f ); GameObject.Destroy(); return; }

		var tr = Scene.Trace.Ray( pos, next ).IgnoreGameObjectHierarchy( GameObject ).WithoutTags( "trigger", "projectile" ).Run();
		if ( tr.Hit && !(Shooter.IsValid() && tr.GameObject.IsValid() && tr.GameObject.Root == Shooter.Root) )
		{
			var hitColor = Components.Get<SpriteRenderer>()?.Color ?? Color.White;
			CapFx.BroadcastGlow( tr.HitPosition + tr.Normal * 4f, hitColor, 30f, 0.4f );
			CapFx.BroadcastEnergyImpact( tr.HitPosition + tr.Normal * 4f, tr.Normal, hitColor, 1.5f );
			if ( Radius > 0 ) DeviceParts.Explode( Shooter.IsValid() ? Shooter : GameObject, tr.HitPosition, Radius, Damage );
			else if ( tr.GameObject.IsValid() )
			{
				var dmg = new DamageInfo( Damage, Shooter, null ) { Origin = pos, Position = tr.HitPosition };
				foreach ( var d in tr.GameObject.Root.Components.GetAll<Component.IDamageable>( FindMode.EnabledInSelfAndDescendants ) ) d.OnDamage( dmg );
				CapCombat.HurtShip( tr.GameObject, Damage, Shooter );
			}
			GameObject.Destroy();
			return;
		}
		WorldPosition = next;
	}
}
