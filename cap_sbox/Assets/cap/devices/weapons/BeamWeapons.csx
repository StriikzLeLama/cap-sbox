// Port of CAP's beam weapons and satellites: ori_beam_cannon.lua, asgard_beam.lua, ori_satellite.lua, ag_3.lua and
// ashen_defence.lua (Madman07, Iziraider, PyroSpirit). They fire CapEnergyBeam (energy_beam2.lua), but the Ashen gun,
// which fires bullets. The gate weapons are in GateWeapons.csx, Dakara in Dakara.csx.
// Not ported: energy (CAP asks for it with Resource Distribution only) and the "Entity" target input, which Sandbox's
// signals can't carry.

/// <summary>
/// Ori beam cannon and Asgard beam weapon: charges for 6 to 10 seconds, then fires a beam for a second and a half that
/// kills what it touches. Aimed by the driver of a chair set against it (or linked to it), by X Y Z with Lock, or where
/// you look when you use it.
/// </summary>
[Title( "CAP Beam Weapon" ), Icon( "flare" ), Pip( PipCategory.Device )]
public class CapBeamWeapon : CapDevice, Component.IPressable, IPlayerControllable
{
	/// <summary>Seconds to recharge after a shot, give or take two (picked when it spawns).</summary>
	[Property, Group( "Beam" )] public float ChargeTime { get; set; } = 8f;
	[Property, Group( "Beam" )] public float Range { get; set; } = 30000f;
	[Property, Group( "Beam" )] public float Width { get; set; } = 24f;
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Group( "Beam" )] public Color BeamColor { get; set; } = new( 0.94f, 0.78f, 0.47f );
	/// <summary>Nobody else fires it by hand.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Group( "Beam" )] public bool OwnerOnly { get; set; }

	public override void Settings( CapSettings s )
	{
		s.Colour( "Beam colour", BeamColor, v => { BeamColor = v; } );
		s.Number( "Beam width", Width, 8f, 60f, v => { Width = v; } );
		s.Flag( "Only I can fire it", OwnerOnly, v => { OwnerOnly = v; } );
	}

	/// <summary>The muzzle, above the base (Ori 30, Asgard 70).</summary>
	[Property, Group( "Beam" )] public float MuzzleHeight { get; set; } = 30f;
	[Property, Group( "Beam" )] public string ShootSound { get; set; } = "weapons/ori_beam.wav";

	[Property, ClientEditable, Group( "Input" )] public ClientInput FireInput { get; set; } = new() { Action = "attack1" };

	[Sync( SyncFlags.FromHost )] public float Power { get; private set; }
	[Sync( SyncFlags.FromHost )] public Vector3 Target { get; set; }
	[Sync( SyncFlags.FromHost )] public bool Track { get; set; }
	[Sync( SyncFlags.FromHost )] public bool Firing { get; set; }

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

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog( Default = true ), Title( "Charged %" )]
	public SignalOutput ChargedSignal { get; set; } = new();

	readonly CapGunnerLink _link = new();
	bool _driverFiring;
	float _charge = 8f;

	Vector3 Muzzle => WorldPosition + WorldRotation.Up * MuzzleHeight;

	protected override void OnStart()
	{
		_charge = MathF.Max( 0.5f, ChargeTime + Game.Random.Float( -2f, 2f ) );
		if ( CapDeviceParts.HasModel( this ) ) return;
		CapDeviceParts.Part( GameObject, "body", CapDeviceParts.Box, new Vector3( 0, 0, 12 ), new Vector3( 50, 50, 24 ), new Color( 0.75f, 0.7f, 0.6f ) );
		CapDeviceParts.Part( GameObject, "lens", CapDeviceParts.Sphere, new Vector3( 0, 0, 30 ), new Vector3( 16, 16, 16 ), BeamColor, false );
	}

	bool IPlayerControllable.CanControl( Player player )
	{
		_link.Drives( player );
		return true;
	}

	void IPlayerControllable.OnControl() => _driverFiring = FireInput.Down();

	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost ) return;
		Power = (Power + 100f / _charge * Time.Delta).Clamp( 0, 100 );
		ChargedSignal.Emit( this, MathF.Floor( Power ) );

		_link.Touch( this );
		var gunner = _link.Aim( this, Range );
		if ( gunner is null ) _driverFiring = false;
		if ( Power < 100 || !(Firing || _driverFiring) ) return;
		Vector3 ahead = Muzzle + WorldRotation.Forward * Range;
		if ( _driverFiring && gunner is { } eyes ) Shoot( eyes, _link.Gunner?.GameObject );
		else Shoot( Track ? Target : ahead, null );
	}

	/// <summary>Fires at <paramref name="at"/> if charged. Host only.</summary>
	public void Shoot( Vector3 at, GameObject attacker )
	{
		if ( !Networking.IsHost || Power < 100 ) return;
		Power = 0f;
		var from = Muzzle;
		CapEnergyBeam.Fire( GameObject, attacker, from, (at - from).Normal, 1.5f, Width, BeamColor, Range, speed: CapEnergyBeam.CannonSpeed );
		CapFx.BroadcastSound( ShootSound, from, 1f, Game.Random.Float( 0.98f, 1.02f ) );
		CapFx.BroadcastGlow( from, BeamColor, 90f, 1.5f ); // energy_glow
	}

	[Rpc.Host]
	void RequestShot( Vector3 at )
	{
		var player = CapCombat.PlayerOfCaller( Scene );
		Shoot( at, player.IsValid() ? player.GameObject : null );
	}

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) =>
		new IPressable.Tooltip( Power >= 100 ? "Fire where you look" : $"Charging {MathF.Floor( Power )}%", "flare", Hint is null ? "Set a chair against it to aim from there" : $"Set a chair against it to aim from there   {Hint}" );
	bool IPressable.CanPress( IPressable.Event e ) => Power >= 100 && !OwnerOnly || Hint is not null;

	bool IPressable.Press( IPressable.Event e )
	{
		if ( Asked( "Beam Weapon" ) ) return true;
		if ( Power < 100 || CapDeviceParts.PresserAim( this, e, Range ) is not { } at ) return false;
		RequestShot( at );
		return true;
	}
}

/// <summary>
/// The Ori satellite and the AG-3. They rise above where they were spawned and float there, turn towards what the
/// driver of a linked chair looks at (or X Y Z with Lock; down otherwise) and fire once a minute.
/// The Ori one fires down its own axis and has a shield for two minutes (right click); the AG-3s of one owner circle
/// the first of them, up to five, and fire together: their lasers meet ahead of the first one, 1.7 s later the shot leaves
/// from there, and where it hits it sets off a shock wave.
/// </summary>
[Title( "CAP Satellite" ), Icon( "satellite_alt" ), Pip( PipCategory.Device )]
public class CapWeaponSatellite : CapDevice, IPlayerControllable
{
	/// <summary>True: AG-3, flying in formation. False: Ori satellite.</summary>
	[Property] public bool Swarm { get; set; }
	/// <summary>How far above its spawn it floats.</summary>
	[Property, Sync( SyncFlags.FromHost )] public float Altitude { get; set; } = 800f;
	/// <summary>Seconds to recharge.</summary>
	[Property] public float ChargeTime { get; set; } = 60f;
	/// <summary>Seconds the shield holds, and takes to come back.</summary>
	[Property] public float ShieldTime { get; set; } = 120f;
	[Property] public float Width { get; set; } = 40f;
	[Property, Sync( SyncFlags.FromHost ), ClientEditable] public Color BeamColor { get; set; } = new( 0.94f, 0.78f, 0.47f );
	/// <summary>An AG-3's shot sets off a shock wave that kills everyone within 8000 units, out of a shield.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable] public bool ShockWave { get; set; } = true;
	/// <summary>The device options of the toolgun open these: it floats out of reach.</summary>
	public override void Settings( CapSettings s )
	{
		s.Number( "Height", Altitude, 100f, 6000f, v => { _home.z += v - Altitude; Altitude = v; }, 50f );
		s.Colour( "Beam colour", BeamColor, v => { BeamColor = v; } );
		if ( Swarm ) s.Flag( "Shock wave where it hits", ShockWave, v => { ShockWave = v; } );
		else s.Flag( "Shield", Shielded, v => { SetShield( v ); } );
	}

	/// <summary>It has gone up already (kept in copies).</summary>
	[Property, Hide] public bool Risen { get; set; }

	[Property, ClientEditable, Group( "Input" )] public ClientInput FireInput { get; set; } = new() { Action = "attack1" };
	[Property, ClientEditable, Group( "Input" )] public ClientInput ShieldKey { get; set; } = new() { Action = "attack2" };

	[Sync( SyncFlags.FromHost )] public float Power { get; private set; }
	[Sync( SyncFlags.FromHost )] public float ShieldPower { get; private set; } = 100f;
	[Sync( SyncFlags.FromHost )] public PlayerController Gunner { get; private set; }
	/// <summary>An AG-3's small laser is on, onto this point.</summary>
	[Sync( SyncFlags.FromHost )] public bool Lasing { get; private set; }
	[Sync( SyncFlags.FromHost )] public Vector3 Focus { get; private set; }
	/// <summary>The AG-3 this one circles.</summary>
	[Sync( SyncFlags.FromHost )] public CapWeaponSatellite Master { get; private set; }

	Vector3 _target;
	bool _track, _fire;

	[SignalInput( Id = nameof( FireSignal ), Default = true ), Title( "Fire" )]
	public void FireSignal( bool on ) => _fire = on;
	[SignalInput( Id = nameof( LockInput ) ), Title( "Lock" )]
	public void LockInput( bool on ) => _track = on;
	[SignalInput( Id = nameof( XInput ) ), Title( "X" )]
	public void XInput( float v ) => _target.x = v;
	[SignalInput( Id = nameof( YInput ) ), Title( "Y" )]
	public void YInput( float v ) => _target.y = v;
	[SignalInput( Id = nameof( ZInput ) ), Title( "Z" )]
	public void ZInput( float v ) => _target.z = v;
	[SignalInput( Id = nameof( ShieldInput ) ), Title( "Shield" )]
	public void ShieldInput( bool on ) => SetShield( on );

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog( Default = true ), Title( "Weapon Status" )]
	public SignalOutput WeaponSignal { get; set; } = new();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog, Title( "Shield Status" )]
	public SignalOutput ShieldSignal { get; set; } = new();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog, Title( "Health" )]
	public SignalOutput HealthSignal { get; set; } = new();

	readonly CapGunnerLink _link = new();
	CapShield _shield;
	CapHealth _health;
	Rigidbody _body;
	Vector3 _home, _dir = Vector3.Down;
	bool _driverFiring, _salvo, _beamed;
	TimeSince _sinceSalvo, _sinceShot = 100, _sinceSought = 10;
	float _orbit;

	public bool Shielded => _shield.IsValid() && _shield.Active;

	/// <summary>Along the beam: the AG-3's nose, the Ori satellite's belly.</summary>
	Rotation Facing( Vector3 dir ) => Swarm ? Rotation.LookAt( dir ) : Rotation.LookAt( dir ) * Rotation.FromPitch( -90 );
	/// <summary>Where the model points now.</summary>
	Vector3 Pointing => Swarm ? WorldRotation.Forward : WorldRotation.Down;

	protected override void OnStart()
	{
		_shield = Components.Get<CapShield>();
		_health = Components.Get<CapHealth>();
		_body = Components.Get<Rigidbody>();
		if ( _health is not null )
		{
			_health.Spared = () => !Swarm && (Shielded || _sinceShot < 5f);
			_health.Broken = () =>
			{
				CapDeviceParts.Explode( GameObject, WorldPosition, _health.BlastRadius, _health.BlastDamage );
				CapFx.BroadcastDirtyBlast( WorldPosition );
				GameObject.Destroy();
			};
		}
		if ( !Swarm )
		{
			Lamp( new Vector3( 0, 0, 67.5f ), 250f );
			Lamp( new Vector3( 0, 0, -120f ), 250f );
			if ( Components.Get<SkinnedModelRenderer>( FindMode.EverythingInDescendants ) is { } model )
			{
				model.UseAnimGraph = false;
				model.Sequence.Name = "Spin";
				model.Sequence.Looping = true;
			}
		}
		if ( !Networking.IsHost ) return;
		_home = WorldPosition;
		if ( Risen ) _dir = Pointing;
		else
		{
			Risen = true;
			_home += Vector3.Up * Altitude;
		}
	}

	/// <summary>ori_satellite.lua: its two orange lights and their glow.</summary>
	void Lamp( Vector3 at, float size )
	{
		var glow = Shine();
		glow.LocalPosition = at;
		glow.Color = new Color( 1f, 0.33f, 0f, 0.6f );
		glow.Size = new Vector2( size, size );
		var light = glow.GameObject.Components.Create<PointLight>();
		light.LightColor = new Color( 1f, 0.33f, 0f ) * 6f;
		light.Radius = 400f;
		light.Shadows = false;
	}

	bool IPlayerControllable.CanControl( Player player )
	{
		_link.Drives( player );
		return true;
	}

	void IPlayerControllable.OnControl()
	{
		_driverFiring = FireInput.Down();
		if ( ShieldKey.Pressed() ) SetShield( !Shielded );
	}

	/// <summary>It only comes up fully charged (ori_satellite.lua LowProrityThink).</summary>
	void SetShield( bool on )
	{
		if ( !Networking.IsHost || Swarm || !_shield.IsValid() || on == Shielded || on && ShieldPower < 100f ) return;
		_shield.SetActive( on );
	}

	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost ) return;
		if ( Swarm && _sinceSought > 1f ) FindMaster();
		_link.Touch( this );
		Gunner = _link.Gunner;
		if ( Gunner is null ) _driverFiring = false;
		Power = (Power + 100f / ChargeTime * Time.Delta).Clamp( 0, 100 );
		if ( Shielded ) ShieldPower -= 100f / ShieldTime * Time.Delta;
		else ShieldPower += 100f / ShieldTime * Time.Delta;
		ShieldPower = ShieldPower.Clamp( 0, 100 );
		if ( Shielded && ShieldPower <= 0f ) _shield.SetActive( false );
		WeaponSignal.Emit( this, MathF.Floor( Power ) );
		ShieldSignal.Emit( this, MathF.Floor( ShieldPower ) );
		if ( _health is not null ) HealthSignal.Emit( this, _health.Health );

		if ( Master.IsValid() ) { Turn( Focus - WorldPosition ); Float(); return; }

		Vector3 at = _target;
		var aimed = _track;
		if ( _link.Aim( this, 50000f ) is { } eyes ) { at = eyes; aimed = true; }
		if ( aimed && !_beamed ) Turn( at - WorldPosition );
		Float();
		if ( Swarm ) Formation();
		if ( Swarm && _salvo ) Salvo();
		else if ( Power >= 100f && (_fire || _driverFiring) ) Fire();
	}

	/// <summary>Holds its place in the sky. The physics gun moves it to another one, and turns it: it fires where it points.</summary>
	void Float()
	{
		if ( _body.IsValid() && _body.MotionEnabled )
		{
			_body.Gravity = false;
			_body.LinearDamping = 3f;
			_body.AngularDamping = 3f;
			_home = WorldPosition;
			if ( Scene.GetAllComponents<Physgun>().Any( g => g._state.Active && g._state.Body == _body ) ) { _dir = Pointing; return; }
			// Welded to something, it goes where that goes
			if ( _body.Joints.Any( j => j is FixedJoint ) ) return;
			// Let go of: the physics gun leaves it loose, and it couldn't turn
			_body.MotionEnabled = false;
			_body.Network.Refresh( _body );
		}
		WorldPosition = Vector3.Lerp( WorldPosition, _home, MathF.Min( 1f, Time.Delta * 1.5f ) );
		var to = Facing( _dir );
		var off = WorldRotation.Distance( to );
		WorldRotation = off < 0.05f ? to : Rotation.Slerp( WorldRotation, to, MathF.Min( 1f, 90f * Time.Delta / off ) );
	}

	void Turn( Vector3 to )
	{
		if ( to.IsNearZeroLength ) return;
		to = to.Normal;
		var angle = Vector3.GetAngle( _dir, to );
		_dir = angle < 0.01f ? to : Rotation.Slerp( Rotation.LookAt( _dir ), Rotation.LookAt( to ), MathF.Min( 1f, 60f * Time.Delta / angle ) ).Forward;
	}

	/// <summary>One shot. Host.</summary>
	public void Fire()
	{
		if ( Power < 100f ) return;
		Power = 0f;
		_sinceShot = 0;
		if ( !Swarm )
		{
			var from = WorldPosition + _dir * 240f;
			CapEnergyBeam.Fire( GameObject, Gunner?.GameObject, from, _dir, 1.5f, Width, BeamColor, 50000f, speed: CapEnergyBeam.SatelliteSpeed );
			CapFx.BroadcastSound( "weapons/ori_beam.wav", from, 1f, 1f );
			CapFx.BroadcastGlow( from, BeamColor, 160f, 1.5f );
			return;
		}
		_salvo = true;
		_sinceSalvo = 0;
		_beamed = false;
		CapFx.BroadcastShake( WorldPosition, 2f, 8f, 700f );
	}

	/// <summary>ag_3.lua Think: every satellite's laser onto the point 250 units ahead, 1.7 s later the shot from there. They
	/// hold still until it has left.</summary>
	void Salvo()
	{
		if ( !_beamed ) Focus = WorldPosition + _dir * 250f;
		var on = _sinceSalvo < 3.2f;
		Lasing = on;
		foreach ( var s in Wing() ) s.Lasing = on;
		if ( !_beamed && _sinceSalvo > 1.7f )
		{
			_beamed = true;
			var shot = CapEnergyBeam.Fire( GameObject, Gunner?.GameObject, Focus, _dir, 1.5f, Width, BeamColor, 50000f, speed: CapEnergyBeam.SatelliteSpeed );
			shot.ShockWave = ShockWave;
			CapFx.BroadcastSound( "weapons/ag3_fire.wav", WorldPosition, 1f, Game.Random.Float( 0.98f, 1.02f ) );
			CapFx.BroadcastGlow( Focus, BeamColor, 200f, 1.5f );
		}
		if ( !on ) _salvo = _beamed = false;
	}

	List<CapWeaponSatellite> Wing() => Scene.GetAllComponents<CapWeaponSatellite>().Where( s => s.Master == this ).Take( 5 ).ToList();

	/// <summary>Joins the owner's first AG-3, if it has room.</summary>
	void FindMaster()
	{
		_sinceSought = 0;
		if ( Master.IsValid() ) return;
		var owner = CapDeviceParts.OwnerOf( GameObject );
		if ( Wing().Count > 0 ) return;
		var lead = Scene.GetAllComponents<CapWeaponSatellite>().FirstOrDefault( s => s != this && s.Swarm && !s.Master.IsValid()
			&& CapDeviceParts.OwnerOf( s.GameObject ) == owner && s.Wing().Count < 5 );
		Master = lead;
	}

	/// <summary>ag_3.lua Orbit: a ring of 200 units around the first one, looking where it looks.</summary>
	void Formation()
	{
		_orbit = (_orbit + 5f * Time.Delta) % 360f;
		if ( !_salvo ) Focus = WorldPosition + _dir * 250f;
		var wing = Wing();
		var turn = Rotation.LookAt( _dir );
		for ( var i = 0; i < wing.Count; i++ )
		{
			var ring = Rotation.FromRoll( _orbit + i * 72f ).Up * 200f;
			wing[i]._home = WorldPosition + turn * ring;
			wing[i].Focus = Focus;
		}
	}

	readonly CapBeamVisual _laser = new();
	readonly List<SpriteRenderer> _glows = new();
	float _glow;

	/// <summary>effects/ag3_beams.lua: its laser, and a glow at both ends that swells while it is on and lingers after it.</summary>
	void DrawLaser()
	{
		_glow = (_glow + (Lasing ? 1.2f : -1.2f) * Time.Delta).Clamp( 0f, 1f );
		var lead = Master.IsValid() ? Master : this;
		var from = WorldPosition + WorldRotation.Forward * 35f;
		if ( Lasing ) _laser.Set( from, Focus, 6f, lead.BeamColor );
		else _laser.Destroy();
		_glows.RemoveAll( g => !g.IsValid() );
		while ( _glow > 0f && _glows.Count < 2 ) _glows.Add( Shine() );
		for ( var i = 0; i < _glows.Count; i++ )
		{
			// The one where the lasers meet is the first satellite's
			_glows[i].GameObject.Enabled = _glow > 0f && (i == 0 || lead == this);
			_glows[i].WorldPosition = i == 0 ? from : Focus;
			_glows[i].Size = new Vector2( 1f, 1f ) * ((i == 0 ? 200f : 260f) * _glow);
			_glows[i].Color = lead.BeamColor * _glow;
		}
	}

	SpriteRenderer Shine()
	{
		var go = new GameObject( GameObject, true, "glow" ) { NetworkMode = NetworkMode.Never, Flags = GameObjectFlags.NotSaved };
		var glow = go.Components.Create<SpriteRenderer>();
		glow.Sprite = CapFx.GlowSprite();
		glow.Additive = true;
		glow.Lighting = false;
		glow.Shadows = false;
		glow.Billboard = SpriteRenderer.BillboardMode.Always;
		return glow;
	}

	protected override void OnUpdate()
	{
		if ( Swarm ) DrawLaser();
		if ( Gunner is not { IsProxy: false } ) return;
		var text = Power >= 100f ? "WEAPON READY" : $"CHARGING  {Power:0}%";
		if ( !Swarm ) text += Shielded ? $"  ·  SHIELD {ShieldPower:0}%" : ShieldPower < 100f ? $"  ·  SHIELD CHARGING {ShieldPower:0}%" : "  ·  SHIELD READY";
		DebugOverlay.ScreenText( new Vector2( Screen.Width * 0.5f, Screen.Height * 0.8f ), text, 18f, TextFlag.CenterTop | TextFlag.SingleLine, new Color( 0.6f, 0.85f, 1f ) );
	}

	protected override void OnDestroy() => _laser.Destroy();
}

/// <summary>
/// Ashen defence (ashen_defence.lua): while on it fires a 10-damage bullet every half second at the nearest player or NPC
/// it can see. 100 health: then it blows up and stays as a wreck. CAP needed a wired target; here it finds its own.
/// </summary>
[Title( "Ashen Defence System" ), Icon( "security" ), Pip( PipCategory.Device )]
public class CapAshenDefence : CapDevice, Component.IPressable
{
	[Property, ClientEditable] public float Range { get; set; } = 2000f;
	[Property, ClientEditable] public bool SpareOwner { get; set; } = true;
	[Property] public string WreckModel { get; set; } = "models/madman07/ashen_defence/ashen_defence_gib.vmdl";

	[Sync( SyncFlags.FromHost )] public bool Active { get; set; }
	[Sync( SyncFlags.FromHost )] public bool Destroyed { get; private set; }

	[SignalInput( Id = nameof( ActiveInput ), Default = true ), Title( "Active" )]
	public void ActiveInput( bool on ) { if ( Networking.IsHost ) Active = on; }

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool( Default = true ), Title( "Firing" )]
	public SignalOutput FiringSignal { get; set; } = new();

	TimeSince _lastShot;
	bool _wrecked;

	Vector3 Muzzle => WorldPosition + WorldRotation.Up * 5f;

	protected override void OnStart()
	{
		if ( Components.Get<CapHealth>() is { } health ) health.Broken = Wreck;
	}

	void Wreck()
	{
		Destroyed = true;
		Active = false;
		CapDeviceParts.Explode( GameObject, WorldPosition, 100f, 20f );
	}

	protected override void OnUpdate()
	{
		if ( !Destroyed || _wrecked ) return;
		_wrecked = true;
		if ( Components.Get<ModelRenderer>( FindMode.EverythingInDescendants ) is { } r ) r.Model = Model.Load( WreckModel );
	}

	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost || _lastShot < 0.5f ) return;
		_lastShot = 0;
		var target = Active && !Destroyed ? FindTarget() : null;
		FiringSignal.Emit( this, target.IsValid() );
		if ( !target.IsValid() ) return;
		var from = Muzzle;
		var to = CapCombat.ChestOf( target );
		CapFx.Bullet( GameObject, GameObject, from, (to - from).Normal + Vector3.Random * 0.01f, 10f, new Color( 1f, 0.15f, 0.1f ), 2f, Range * 1.5f );
		CapFx.BroadcastSound( "weapons/aschen_fire.wav", from, 1f, Game.Random.Float( 0.98f, 1.02f ) );
		CapFx.BroadcastGlow( from, new Color( 1f, 0.2f, 0.1f ), 16f, 0.12f );
		CapFx.BroadcastShake( from, 2f, 1f, 300f );
	}

	GameObject FindTarget()
	{
		var owner = CapDeviceParts.OwnerOf( GameObject );
		var living = Scene.GetAllComponents<Player>().Where( p => !(SpareOwner && owner is not null && p.Network.Owner == owner) && !CapCombat.IsUntouchable( p ) ).Select( p => p.GameObject )
			.Concat( Scene.GetAllComponents<Sandbox.Npcs.BaseNpc>().Select( n => n.GameObject ) )
			.Where( g => g.WorldPosition.Distance( WorldPosition ) < Range )
			.OrderBy( g => g.WorldPosition.DistanceSquared( WorldPosition ) );
		foreach ( var go in living ) if ( Sees( go ) ) return go;
		return null;
	}

	bool Sees( GameObject go )
	{
		var tr = Scene.Trace.Ray( Muzzle, CapCombat.ChestOf( go ) ).IgnoreGameObjectHierarchy( GameObject.Root ).WithoutTags( "trigger" ).UseHitboxes().Run();
		return !tr.Hit || tr.GameObject.IsValid() && tr.GameObject.Root == go.Root;
	}

	[Rpc.Host]
	void Toggle() { if ( !Destroyed ) Active = !Active; }

	public override void Settings( CapSettings s )
	{
		s.Number( "Range", Range, 200f, 10000f, v => { Range = v; } );
		s.Flag( "Spare you", SpareOwner, v => { SpareOwner = v; } );
	}

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) =>
		Destroyed ? null : new IPressable.Tooltip( Active ? "Switch the defence off" : "Switch the defence on", "security", Hint ?? "It fires at whoever it sees" );
	bool IPressable.CanPress( IPressable.Event e ) => !Destroyed;
	bool IPressable.Press( IPressable.Event e )
	{
		if ( !Asked( "Ashen Defence" ) ) Toggle();
		return true;
	}
}
