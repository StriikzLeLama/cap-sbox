// Port of CAP's mounted guns: staff_stationary.lua (+ _part), stationary_railgun.lua, 302turret.lua,
// 302missile.lua, sg_turret_base.lua (+ sg_turret_part), sg_turret_destmain / destmed / destsmall,
// sg_turret_shiprail, sg_turret_tollan, sg_turret_daedalus.
//
// One component covers them all, set per prefab: bullets (railguns), energy pulses (staff cannon, Destiny and Tollan
// turrets: EnergyPulse, its damage and blast from its size) and homing missiles (flown by the drone code).
// With CAP's models: the stand stays, the turn part yaws at TurnPos and the barrels pitch at BarrelPositions
// (sg_turret_base.lua SpawnRest), at the gun's own speed and between its own stops. Shots leave the muzzles in turn,
// playing the barrel's sequence.
// Aimed and fired by, in this order: the player standing at it (staff_stationary Use), the driver of the contraption it
// is part of (a chair that touches a gun gets linked to it, CAP: StartTouch), or the wire: Fire, Lock and X Y Z.
// Not ported: the E2 "Entity" target input (Sandbox signals carry no entities).

public enum TurretMode
{
	Hitscan,
	Bolt,
	Missile,
}

/// <summary>A mounted CAP gun.</summary>
[Title( "CAP Turret" ), Icon( "gps_fixed" ), Pip( PipCategory.Device )]
public class CapTurret : CapDevice, Component.IPressable, IPlayerControllable
{
	[Property, Group( "Gun" )] public TurretMode Mode { get; set; } = TurretMode.Bolt;
	/// <summary>Of a bullet or a missile; a pulse has its own from its size (30 + 40 a size).</summary>
	[Property, Group( "Gun" )] public float Damage { get; set; } = 50f;
	/// <summary>Of a missile; a pulse has its own from its size (20 + 30 a size).</summary>
	[Property, Group( "Gun" )] public float BlastRadius { get; set; } = 60f;
	/// <summary>energy_pulse size: 1 staff cannon, 10 to 20 Destiny, 30 Tollan.</summary>
	[Property, Group( "Gun" )] public float PulseSize { get; set; } = 1f;
	/// <summary>Seconds between two shots, picked at random up to <see cref="FireIntervalMax"/>.</summary>
	[Property, Group( "Gun" )] public float FireInterval { get; set; } = 0.3f;
	[Property, Group( "Gun" )] public float FireIntervalMax { get; set; }
	/// <summary>Seconds the barrel lights up before the shot leaves.</summary>
	[Property, Group( "Gun" )] public float ChargeDelay { get; set; }
	/// <summary>How many muzzles fire at once.</summary>
	[Property, Group( "Gun" )] public int Volley { get; set; } = 1;
	[Property, Group( "Gun" )] public float Spread { get; set; }
	[Property, Group( "Gun" )] public float BoltSpeed { get; set; } = 12000f;
	[Property, Group( "Gun" )] public float Range { get; set; } = 30000f;
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Group( "Gun" )] public Color BoltColor { get; set; } = new( 1f, 0.6f, 0.2f );
	/// <summary>Size of the flashes, and of the placeholder.</summary>
	[Property, Group( "Gun" )] public float Scale { get; set; } = 1f;
	/// <summary>Bullets in the gun (stationary_railgun.lua: 1000, reloaded with R once empty). 0: endless.</summary>
	[Property, Group( "Gun" )] public int MaxRounds { get; set; }
	/// <summary>Never empties.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Group( "Gun" )] public bool EndlessRounds { get; set; }
	/// <summary>Nobody else takes it.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Group( "Gun" )] public bool OwnerOnly { get; set; }

	public override void Settings( CapSettings s )
	{
		s.Colour( Mode == TurretMode.Missile ? "Flash colour" : "Shot colour", BoltColor, v => { BoltColor = v; } );
		if ( MaxRounds > 0 ) s.Flag( "Endless ammunition", EndlessRounds, v => { EndlessRounds = v; } );
		s.Flag( "Only I can take it", OwnerOnly, v => { OwnerOnly = v; } );
	}

	[Property, Group( "Aim" )] public float TurnSpeed { get; set; }
	/// <summary>Highest and lowest the barrels point: degrees, negative is up (CAP: DownClamp, UpClamp).</summary>
	[Property, Group( "Aim" )] public float PitchMin { get; set; } = -89f;
	[Property, Group( "Aim" )] public float PitchMax { get; set; } = 89f;
	/// <summary>How far to each side it turns.</summary>
	[Property, Group( "Aim" )] public float YawLimit { get; set; } = 180f;
	/// <summary>Where the barrels point until someone aims.</summary>
	[Property, Group( "Aim" )] public float RestPitch { get; set; }

	[Property, Group( "Model" )] public string StandModel { get; set; }
	[Property, Group( "Model" )] public string TurnModel { get; set; }
	[Property, Group( "Model" )] public string BarrelModel { get; set; }
	/// <summary>The last barrel's model when it differs (Destiny's main gun: three big ones and a small one).</summary>
	[Property, Group( "Model" )] public string LastBarrelModel { get; set; }
	/// <summary>Where the turn part sits on the stand (CAP TurnPos).</summary>
	[Property, Group( "Model" )] public Vector3 TurnPos { get; set; }
	/// <summary>Where each barrel sits on the turn part (CAP BarrelPos).</summary>
	[Property, Group( "Model" )] public List<Vector3> BarrelPositions { get; set; } = new();
	/// <summary>Offset of the barrel model from its pivot, for guns that pitch around a joint off the model origin.</summary>
	[Property, Group( "Model" )] public Vector3 BarrelModelOffset { get; set; }
	/// <summary>Turns the barrel model on its pivot, for one that doesn't point ahead (the .60 cal: -90).</summary>
	[Property, Group( "Model" )] public float BarrelModelYaw { get; set; }
	/// <summary>The barrel model's muzzles (its "Fire" attachments, in the model's own space).</summary>
	[Property, Group( "Model" )] public List<Vector3> Muzzles { get; set; } = new();
	/// <summary>The muzzle of the last barrel, when its model differs.</summary>
	[Property, Group( "Model" )] public Vector3 LastMuzzle { get; set; }
	/// <summary>The sequence each muzzle plays when it fires, "|" between them.</summary>
	[Property, Group( "Model" )] public string FireSequences { get; set; }
	/// <summary>Yaw CAP adds to the turn part and to the barrels on the turn (180 where the model faces back).</summary>
	[Property, Group( "Model" )] public float TurnYaw { get; set; }
	[Property, Group( "Model" )] public float BarrelYaw { get; set; }
	/// <summary>Where the gunner sits and looks from on the turn part (turn frame), for guns with a seat (BaseChair):
	/// the prefab's "sit" and "eye" follow the turn.</summary>
	[Property, Group( "Model" )] public Vector3 SeatOffset { get; set; }
	[Property, Group( "Model" )] public Vector3 SeatEyeOffset { get; set; }
	/// <summary>CAP's shot sound (sounds/...), played at the muzzle.</summary>
	[Property, Group( "Gun" )] public string ShootSound { get; set; }
	/// <summary>The last barrel's own sound.</summary>
	[Property, Group( "Gun" )] public string LastShootSound { get; set; }
	/// <summary>CAP's util.ScreenShake on each shot (amplitude, duration, radius); no shake when 0.</summary>
	[Property, Group( "Gun" )] public Vector3 ShotShake { get; set; }
	/// <summary>The staff cannon's head (staff_stationary.lua): closed at first, attack2 opens it (<see cref="ShowHead"/>), and the operator only fires it open. A wire Fire opens it by itself.</summary>
	[Property, Group( "Gun" )] public bool HasHead { get; set; }
	[Sync( SyncFlags.FromHost )] public bool HeadOpen { get; private set; }
	bool _shownHead;
	TimeSince _sinceHead = 10;
	/// <summary>Lifts the whole gun so a model with its origin mid-body stands on the ground.</summary>
	[Property, Group( "Model" )] public float Lift { get; set; }

	[Property, ClientEditable, Group( "Input" )] public ClientInput FireInput { get; set; } = new() { Action = "attack1" };
	[Property, ClientEditable, Group( "Input" )] public ClientInput HeadInput { get; set; } = new() { Action = "attack2" };
	[Property, ClientEditable, Group( "Input" )] public ClientInput ReloadInput { get; set; } = new() { Action = "reload" };

	[Sync( SyncFlags.FromHost )] public Vector3 Target { get; set; }
	[Sync( SyncFlags.FromHost )] public bool Track { get; set; }
	[Sync( SyncFlags.FromHost )] public bool Firing { get; set; }
	/// <summary>Where the barrels point, in the stand's space.</summary>
	[Sync( SyncFlags.FromHost )] public Angles Pointing { get; private set; }
	public Vector3 AimDirection => (WorldRotation * Pointing.ToRotation()).Forward;
	[Sync( SyncFlags.FromHost )] public int Rounds { get; private set; }
	[Sync( SyncFlags.FromHost )] public bool Reloading { get; private set; }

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
	[SignalInput( Id = nameof( ReloadSignal ) ), Title( "Reload" )]
	public void ReloadSignal() => Reload();

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool( Default = true ), Title( "Firing" )]
	public SignalOutput FiringSignal { get; set; } = new();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog, Title( "Ammo" )]
	public SignalOutput AmmoSignal { get; set; } = new();

	/// <summary>The player standing at the gun (CAP staff_stationary.lua Use / Exit): the gun follows their view.</summary>
	[Sync( SyncFlags.FromHost )] public PlayerController Operator { get; private set; }
	/// <summary>Whoever aims it from a seat.</summary>
	[Sync( SyncFlags.FromHost )] public PlayerController Gunner { get; private set; }
	readonly GunnerLink _link = new();
	bool _operatorFiring;
	TimeSince _sinceMount;
	BaseCombatWeapon _holstered;
	bool _localMounted;

	GameObject _barrel;
	TimeSince _lastShot = 10, _reloadStep;
	float _wait;
	bool _driverFiring;
	bool _charging;
	TimeSince _charged;

	GameObject _turn;
	readonly List<GameObject> _barrels = new();
	readonly List<SkinnedModelRenderer> _barrelModels = new();
	int _shots;

	int MuzzleCount => Math.Max( 1, _barrels.Count ) * Math.Max( 1, Muzzles.Count );

	/// <summary>The muzzle the n-th shot leaves from: each barrel's in turn, barrel after barrel.</summary>
	Vector3 MuzzleAt( int shot )
	{
		if ( _barrels.Count == 0 )
			return WorldPosition + Vector3.Up * (Lift > 0 ? Lift : 24f * Scale) + AimDirection * 30f * Scale;
		var n = shot % MuzzleCount;
		var per = Math.Max( 1, Muzzles.Count );
		var at = Muzzles.Count > 0 ? Muzzles[n % per] : new Vector3( 40, 0, 0 );
		if ( LastMuzzle != Vector3.Zero && n / per == _barrels.Count - 1 ) at = LastMuzzle;
		return _barrels[n / per].WorldTransform.PointToWorld( BarrelModelOffset + at );
	}

	/// <summary>Where the barrels pitch.</summary>
	Vector3 Pivot => _barrels.Count > 0 ? _barrels[_barrels.Count / 2].WorldPosition : WorldPosition + Vector3.Up * 24f * Scale;

	protected override void OnStart()
	{
		if ( Networking.IsHost )
		{
			Pointing = new Angles( RestPitch, 0, 0 );
			Rounds = MaxRounds;
		}
		if ( !string.IsNullOrEmpty( StandModel ) || !string.IsNullOrEmpty( BarrelModel ) ) { BuildModel(); return; }
		if ( DeviceParts.HasModel( this ) ) return;
		var s = Scale;
		DeviceParts.Part( GameObject, "base", DeviceParts.Box, new Vector3( 0, 0, 8 ) * s, new Vector3( 30, 30, 16 ) * s, new Color( 0.35f, 0.35f, 0.38f ) );
		_barrel = new GameObject( GameObject, true, "pivot" ) { NetworkMode = NetworkMode.Never, LocalPosition = new Vector3( 0, 0, 24 ) * s };
		DeviceParts.Part( _barrel, "barrel", DeviceParts.Box, new Vector3( 18, 0, 0 ) * s, new Vector3( 40, 8, 8 ) * s, BoltColor.WithAlpha( 1 ) * 0.6f + Color.Gray * 0.4f, false );
	}

	void BuildModel()
	{
		if ( !string.IsNullOrEmpty( StandModel ) ) DeviceParts.CapModel( GameObject, "stand", StandModel, Vector3.Up * Lift );
		if ( string.IsNullOrEmpty( BarrelModel ) ) return;
		_turn = new GameObject( GameObject, true, "turn" ) { NetworkMode = NetworkMode.Never, LocalPosition = TurnPos + Vector3.Up * Lift };
		if ( !string.IsNullOrEmpty( TurnModel ) ) DeviceParts.CapModel( _turn, "model", TurnModel, Vector3.Zero ); // solid: the turret head blocks too
		var places = BarrelPositions.Count > 0 ? BarrelPositions : new List<Vector3> { Vector3.Zero };
		for ( var i = 0; i < places.Count; i++ )
		{
			var path = i == places.Count - 1 && !string.IsNullOrEmpty( LastBarrelModel ) ? LastBarrelModel : BarrelModel;
			var barrel = new GameObject( _turn, true, "barrel" ) { NetworkMode = NetworkMode.Never, LocalPosition = places[i] };
			// Skinned, so a barrel with sequences (the staff head, the recoil) can play them.
			var bm = new GameObject( barrel, true, "model" ) { NetworkMode = NetworkMode.Never, LocalPosition = BarrelModelOffset, LocalRotation = Rotation.FromYaw( BarrelModelYaw ) * DeviceParts.ModelToSource };
			var bmr = bm.Components.Create<SkinnedModelRenderer>();
			bmr.UseAnimGraph = false;
			bmr.Model = Model.Load( path );
			if ( bmr.Model.Physics is not null ) bm.Components.Create<ModelCollider>().Model = bmr.Model;
			_barrels.Add( barrel );
			_barrelModels.Add( bmr );
		}
	}

	protected override void OnUpdate()
	{
		LocalOperator();
		ShowHead();
		ShowRounds();
		var local = Pointing.ToRotation();
		if ( _barrel.IsValid() ) _barrel.LocalRotation = local;
		if ( !_turn.IsValid() ) return;
		_turn.LocalRotation = Rotation.FromYaw( Pointing.yaw + TurnYaw );
		// A barrel model that faces back (180 in all) pitches the other way, as CAP's Angle(-pitch, yaw + 180).
		var pitch = MathF.Abs( (TurnYaw + BarrelYaw) % 360 ) == 180 ? -Pointing.pitch : Pointing.pitch;
		foreach ( var b in _barrels ) b.LocalRotation = Rotation.FromYaw( BarrelYaw ) * Rotation.FromPitch( pitch );
		FollowSeat();
	}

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

	// ---- The seat's driver (host) ------------------------------------------------------------------------

	bool IPlayerControllable.CanControl( Player player )
	{
		_link.Drives( player );
		return true;
	}

	void IPlayerControllable.OnControl()
	{
		_driverFiring = FireInput.Down();
		if ( HeadInput.Pressed() ) ToggleHead();
		if ( ReloadInput.Pressed() ) Reload();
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
		if ( open ) CapFx.BroadcastGlow( MuzzleAt( 0 ), BoltColor, 16f, 0.3f ); // avon_energy_muzzle
	}

	void ShowHead()
	{
		if ( !HasHead || HeadOpen == _shownHead ) return;
		_shownHead = HeadOpen;
		// CAP's model has the two named the wrong way round: "open" ends shut, "close" ends open.
		foreach ( var r in _barrelModels ) FlightVehicle.PlayOnce( r, HeadOpen ? "close" : "open" );
	}

	/// <summary>Refills the gun, 25 rounds every tenth of a second (stationary_railgun.lua; CAP wants it empty first).</summary>
	[Rpc.Host]
	public void Reload()
	{
		if ( MaxRounds <= 0 || Rounds >= MaxRounds || Reloading ) return;
		Reloading = true;
		_reloadStep = 0;
	}

	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost ) return;

		_link.Touch( this );
		Gunner = _link.Gunner;
		if ( Gunner is null ) _driverFiring = false;
		var aim = _link.Aim( this, Range );
		if ( Operator.IsValid() )
		{
			// CAP drops the driver once they wander 100 units from the stand; big guns get their own size.
			var reach = MathF.Max( 100f, GameObject.GetBounds().Size.WithZ( 0 ).Length * 0.5f + 60f );
			if ( Operator.WorldPosition.WithZ( 0 ).Distance( WorldPosition.WithZ( 0 ) ) > reach ) Operator = null;
			else
			{
				aim = GunnerLink.LooksAt( Operator, this, Range );
				_driverFiring = _operatorFiring;
			}
		}
		if ( !Operator.IsValid() ) _operatorFiring = false;
		if ( aim is null && Track ) aim = Target;
		if ( aim is { } at ) TurnTowards( at );

		if ( MaxRounds > 0 )
		{
			if ( Reloading && _reloadStep > 0.1f )
			{
				_reloadStep = 0;
				Rounds = Math.Min( MaxRounds, Rounds + 25 );
				if ( Rounds == MaxRounds ) Reloading = false;
			}
			AmmoSignal.Emit( this, Rounds );
		}

		if ( HasHead && Firing && !HeadOpen && _sinceHead > 0.5f ) SetHead( true );
		var firing = Firing || _driverFiring && (!HasHead || HeadOpen);
		FiringSignal.Emit( this, firing );
		if ( _charging )
		{
			if ( _charged < ChargeDelay ) return;
			_charging = false;
			Discharge( aim );
		}
		else if ( firing && _lastShot > _wait && !Reloading && (MaxRounds <= 0 || Rounds > 0) ) Shoot( aim );
	}

	/// <summary>Turns at the gun's speed, between its stops (sg_turret_base.lua PhysicsUpdate).</summary>
	void TurnTowards( Vector3 at )
	{
		var want = Rotation.LookAt( WorldRotation.Inverse * (at - Pivot).Normal ).Angles();
		var pitch = MathX.DeltaDegrees( 0f, want.pitch ).Clamp( PitchMin, PitchMax );
		var yaw = MathX.DeltaDegrees( 0f, want.yaw ).Clamp( -YawLimit, YawLimit );
		if ( TurnSpeed > 0f )
		{
			var step = TurnSpeed * Time.Delta;
			pitch = Pointing.pitch + (pitch - Pointing.pitch).Clamp( -step, step );
			var gap = YawLimit < 180f ? yaw - Pointing.yaw : MathX.DeltaDegrees( Pointing.yaw, yaw );
			yaw = MathX.DeltaDegrees( 0f, Pointing.yaw + gap.Clamp( -step, step ) );
		}
		Pointing = new Angles( pitch, yaw, 0 );
	}

	/// <summary>Fires one shot (or volley) the way the barrels point. Host only.</summary>
	public void Shoot( Vector3? aim = null )
	{
		if ( !Networking.IsHost ) return;
		_lastShot = 0;
		_wait = ChargeDelay + (FireIntervalMax > FireInterval ? Game.Random.Float( FireInterval, FireIntervalMax ) : FireInterval);
		if ( ChargeDelay > 0f )
		{
			_charging = true;
			_charged = 0;
			ShowCharge( _shots, ChargeDelay );
			return;
		}
		Discharge( aim );
	}

	void Discharge( Vector3? aim )
	{
		for ( var i = 0; i < Math.Max( 1, Volley ); i++ )
		{
			var shot = _shots++;
			var from = MuzzleAt( shot );
			// Straight at the target once the barrels are on it, so all of them meet there
			var dir = AimDirection;
			if ( aim is { } at && Vector3.Dot( (at - Pivot).Normal, dir ) > 0.9995f && at.Distance( from ) > 200f ) dir = (at - from).Normal;
			ShowShot( shot, from, i == 0 );
			Launch( from, dir );
			if ( MaxRounds > 0 && !EndlessRounds ) Rounds = Math.Max( 0, Rounds - 1 );
		}
	}

	void Launch( Vector3 from, Vector3 dir )
	{
		var attacker = Operator.IsValid() ? Operator.GameObject : Gunner.IsValid() ? Gunner.GameObject : GameObject;
		switch ( Mode )
		{
			case TurretMode.Hitscan:
				CapFx.Bullet( GameObject, attacker, from, dir + Vector3.Random * Spread, Damage, BoltColor, 2f * Scale, Range );
				break;
			case TurretMode.Bolt:
				var color = BoltColor.WithBlue( (BoltColor.b * Game.Random.Float( 0.75f, 1.25f )).Clamp( 0f, 1f ) );
				EnergyPulse.Fire( Scene, from, dir, attacker, PulseSize, BoltSpeed, 0f, color, false, GameObject );
				break;
			case TurretMode.Missile:
				var d = DroneProjectile.Launch( this, from, dir, 1f, DroneProjectile.MissileModel );
				d.Damage = Damage;
				d.Radius = BlastRadius;
				d.MaxVelocity = BoltSpeed;
				break;
		}
	}

	/// <summary>The barrel lights up before it fires (Destiny's main gun: the lit copy of the barrel; Tollan: Energy_glow).</summary>
	[Rpc.Broadcast( NetFlags.HostOnly )]
	void ShowCharge( int shot, float seconds )
	{
		for ( var i = 0; i < Math.Max( 1, Volley ); i++ )
			CapFx.Glow( MuzzleAt( shot + i ), BoltColor, (30f + PulseSize * 3f) * Scale, seconds * 2f );
		if ( Volley > 1 ) { PlaySequence( shot ); PlaySound( shot ); }
		if ( _barrelModels.Count == 0 ) return;
		var barrel = _barrelModels[BarrelOf( shot )];
		var lit = barrel.Model?.ResourcePath.Replace( ".vmdl", "_light.vmdl" );
		if ( string.IsNullOrEmpty( LastBarrelModel ) || Model.Load( lit ) is not { IsError: false } model ) return;
		var go = new GameObject( barrel.GameObject, true, "lit" ) { NetworkMode = NetworkMode.Never };
		go.Components.Create<ModelRenderer>().Model = model;
		go.Components.Create<CapFxLifetime>().Life = seconds * 2f;
	}

	[Rpc.Broadcast( NetFlags.HostOnly )]
	void ShowShot( int shot, Vector3 from, bool first )
	{
		CapFx.Glow( from, BoltColor, Mode == TurretMode.Hitscan ? 10f * Scale : (12f + PulseSize * 2.5f) * Scale, Mode == TurretMode.Hitscan ? 0.08f : 0.25f );
		if ( !first ) return;
		if ( ShotShake.x > 0 ) CapFx.Shake( from, ShotShake.x, ShotShake.y, ShotShake.z );
		if ( ChargeDelay > 0f && Volley > 1 ) return;
		PlaySequence( shot );
		PlaySound( shot );
		if ( Mode == TurretMode.Missile && _barrelModels.Count > 0 ) _ = Rearm( _barrelModels[BarrelOf( shot )].GameObject );
	}

	/// <summary>The missile shown on the launcher is the one that flies off: its place is empty until the next is put on.</summary>
	async Task Rearm( GameObject missile )
	{
		missile.Enabled = false;
		await Task.DelaySeconds( FireInterval * 1.5f );
		if ( missile.IsValid() ) missile.Enabled = true;
	}

	int BarrelOf( int shot ) => shot % MuzzleCount / Math.Max( 1, Muzzles.Count );

	void PlaySequence( int shot )
	{
		if ( string.IsNullOrEmpty( FireSequences ) || _barrelModels.Count == 0 ) return;
		var names = FireSequences.Split( '|' );
		FlightVehicle.PlayOnce( _barrelModels[BarrelOf( shot )], names[shot % names.Length] );
	}

	void PlaySound( int shot )
	{
		if ( string.IsNullOrEmpty( ShootSound ) ) return;
		var last = !string.IsNullOrEmpty( LastShootSound ) && BarrelOf( shot ) == _barrels.Count - 1;
		CapFx.Sound( last ? LastShootSound : ShootSound, MuzzleAt( shot ), 1f, Game.Random.Float( 0.95f, 1.05f ) );
	}

	/// <summary>The gunner's machine: what is left in the gun.</summary>
	void ShowRounds()
	{
		if ( MaxRounds <= 0 || !(Operator is { IsProxy: false } || Gunner is { IsProxy: false }) ) return;
		var text = Reloading ? $"RELOADING  {Rounds} / {MaxRounds}" : Rounds == 0 ? "EMPTY: PRESS R TO RELOAD" : $"AMMO  {Rounds} / {MaxRounds}";
		DebugOverlay.ScreenText( new Vector2( Screen.Width * 0.5f, Screen.Height * 0.8f ), text, 18f, TextFlag.CenterTop | TextFlag.SingleLine, Rounds == 0 ? Color.Red : new Color( 0.6f, 0.85f, 1f ) );
	}

	// ---- The player standing at it ---------------------------------------------------------------------------

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) => Gunner.IsValid() || _localMounted ? null
		: new IPressable.Tooltip( Operator.IsValid() || Seat is { IsOccupied: true } ? "In use" : Seat is { } s ? s.TooltipTitle : "Take the gun", "gps_fixed", HasHead ? $"Right click opens and closes the head   {Hint}" : Hint );
	bool IPressable.CanPress( IPressable.Event e ) => Input.Down( "walk" ) && Hint is not null
		|| !Operator.IsValid() && !Gunner.IsValid() && !_localMounted && (!OwnerOnly || Hint is not null)
			&& (Seat is not { } seat || !seat.IsOccupied && e.Source?.GameObject.GetComponentInParent<BaseChair>( true ) is null);

	/// <summary>The seat of a gun that has one. The game sends the press to this component, the first on the object, and
	/// never to the chair: the gun has to sit the player down itself, as the ships do.</summary>
	BaseChair Seat => Components.Get<BaseChair>();

	bool IPressable.Press( IPressable.Event e )
	{
		if ( Asked( "Gun" ) ) return true;
		var player = e.Source?.GameObject?.Root.Components.Get<PlayerController>( FindMode.EverythingInSelfAndDescendants );
		if ( player is null ) return false;
		_sinceMount = 0;
		if ( Seat.IsValid() ) TakeSeat( player ); else Mount( player );
		return true;
	}

	[Rpc.Host]
	void TakeSeat( PlayerController player )
	{
		if ( !player.IsValid() || player.Network.Owner != Rpc.Caller || OwnerOnly && !CapFind.OwnedBy( GameObject, Rpc.Caller ) ) return;
		if ( Seat is { } seat && seat.CanEnter( player ) ) seat.Sit( player );
	}

	[Rpc.Host]
	void Mount( PlayerController player )
	{
		if ( Operator.IsValid() || !player.IsValid() || player.Network.Owner != Rpc.Caller || OwnerOnly && !CapFind.OwnedBy( GameObject, Rpc.Caller ) ) return;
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
		if ( Input.Pressed( "reload" ) ) Reload();
	}
}
