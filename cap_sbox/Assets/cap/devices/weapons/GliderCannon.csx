// staff_weapon_glider.lua: the death glider's staff cannon on its own, to weld to anything. It fires along itself (or
// towards a point or a direction given by wire, within 60 degrees), 0.3 s between shots.

/// <summary>A cannon that fires along its up axis.</summary>
[Title( "Glider Staff Cannon" ), Icon( "rocket_launch" ), Pip( PipCategory.Device )]
public sealed class CapGliderCannon : CapDevice, Component.IPressable, IPlayerControllable
{
	const float Delay = 0.4f; // CAP's 0.3, looked at five times a second

	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Group( "Input" ), Title( "Fire" )] public ClientInput FireKey { get; set; }
	/// <summary>Its shots in the air blow up where they are.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Group( "Input" ), Title( "Explode the shots" )] public ClientInput ExplodeKey { get; set; }
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Title( "Colour" )] public Color BoltColor { get; set; } = new( 1f, 200 / 255f, 120 / 255f );
	/// <summary>Its shots end in a fireball.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable] public bool Explosion { get; set; } = true;
	[Property, Sync( SyncFlags.FromHost ), ClientEditable] public bool DisableUse { get; set; }

	[SignalInput( Id = nameof( FireInput ), Default = true ), Title( "Fire" )]
	public void FireInput( bool on ) => _wired = on;
	[SignalInput( Id = nameof( ExplodeInput ) ), Title( "Explode" )]
	public void ExplodeInput() => ExplodeShots();
	[SignalInput( Id = nameof( XInput ) ), Title( "X" )] public void XInput( float v ) => _target.x = v;
	[SignalInput( Id = nameof( YInput ) ), Title( "Y" )] public void YInput( float v ) => _target.y = v;
	[SignalInput( Id = nameof( ZInput ) ), Title( "Z" )] public void ZInput( float v ) => _target.z = v;
	[SignalInput( Id = nameof( DirXInput ) ), Title( "Dir X" )] public void DirXInput( float v ) => _way.x = v;
	[SignalInput( Id = nameof( DirYInput ) ), Title( "Dir Y" )] public void DirYInput( float v ) => _way.y = v;
	[SignalInput( Id = nameof( DirZInput ) ), Title( "Dir Z" )] public void DirZInput( float v ) => _way.z = v;
	[SignalInput( Id = nameof( DisableUseInput ) ), Title( "Disable Use" )]
	public void DisableUseInput( bool on ) { if ( Networking.IsHost ) DisableUse = on; }

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool( Default = true ), Title( "Can Fire" )]
	public SignalOutput CanFireSignal { get; set; } = new();

	// Host only.
	bool _wired, _held;
	Vector3 _target, _way;
	TimeSince _fired;
	Player _gunner;
	readonly List<CapEnergyPulse> _shots = new();

	public bool HasCreatorInput => FireKey.UsesCreator || ExplodeKey.UsesCreator;
	bool IPlayerControllable.CanControl( Player player ) { _gunner = player; return true; }
	void IPlayerControllable.OnControl()
	{
		if ( !Networking.IsHost ) return;
		_held = FireKey.Down();
		if ( ExplodeKey.Pressed() ) ExplodeShots();
	}

	protected override void OnAwake() => _fired = 1f;

	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost ) return;
		CanFireSignal.Emit( this, _fired >= Delay );
		if ( _wired || _held ) Fire( null );
	}

	void Fire( GameObject who )
	{
		if ( _fired < Delay ) return;
		_fired = 0;
		var up = WorldRotation.Up;
		var body = GameObject.Root.Components.Get<Rigidbody>();
		// ahead of its own muzzle, more so when what carries it is fast: the shot mustn't hit the hull
		var from = WorldPosition + up * (90f + (body.IsValid() ? MathF.Max( Vector3.Dot( body.Velocity, up ), 0f ) * 0.05f : 0f));
		var wanted = !_way.IsNearZeroLength ? _way.Normal : !_target.IsNearZeroLength ? (_target - WorldPosition).Normal : up;
		if ( Vector3.Dot( up, wanted ) >= 0.5f && !Scene.Trace.Ray( from, from + wanted * 150f ).IgnoreGameObjectHierarchy( GameObject ).Run().Hit ) up = wanted;

		if ( !who.IsValid() ) who = _gunner.IsValid() ? _gunner.GameObject : CapCombat.PlayerOf( Scene, CapDeviceParts.OwnerOf( GameObject ) )?.GameObject;
		var shot = CapEnergyPulse.Fire( Scene, from, up, who, 10f, 12000f, 10f, BoltColor, false, GameObject );
		if ( shot is null ) return;
		shot.Fireball = Explosion;
		_shots.RemoveAll( s => !s.IsValid() );
		_shots.Add( shot );
		CapFx.BroadcastGlow( from, BoltColor, 60f, 0.15f );
		CapFx.BroadcastSound( "pulse_weapon/staff_weapon.mp3", WorldPosition, 1f, Game.Random.Float( 0.9f, 1.1f ) );
	}

	void ExplodeShots()
	{
		if ( !Networking.IsHost ) return;
		foreach ( var shot in _shots.ToList() ) if ( shot.IsValid() ) shot.Explode();
		_shots.Clear();
	}

	[Rpc.Host]
	void Shoot()
	{
		if ( !DisableUse ) Fire( CapCombat.PlayerOf( Scene, Rpc.Caller )?.GameObject );
	}

	public override void Settings( CapSettings s )
	{
		s.Pick( "Preset", new List<string> { "Custom", "Goa'uld", "Bird of Prey", "Tuned staff", "Quantum torpedo" }, 0, v => { Preset( v ); } );
		s.Colour( "Colour", BoltColor, v => { BoltColor = v; } );
		s.Flag( "Its shots end in a fireball", Explosion, v => { Explosion = v; } );
		s.Flag( "Only keys and wires fire it", DisableUse, v => { DisableUse = v; } );
	}

	void Preset( int which )
	{
		if ( which == 0 ) return;
		BoltColor = PresetColour( which );
		Explosion = which != 4;
	}

	/// <summary>staff_weapon.lua's presets.</summary>
	public static Color PresetColour( int which ) => which == 1 ? new Color( 1f, 128 / 255f, 0f ) : which == 2 ? new Color( 0f, 1f, 100 / 255f )
		: which == 3 ? new Color( 1f, 114 / 255f, 72 / 255f ) : which == 4 ? new Color( 108 / 255f, 1f, 228 / 255f ) : new Color( 1f, 200 / 255f, 120 / 255f );

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) => DisableUse && Hint is null ? null : new IPressable.Tooltip( DisableUse ? "Glider cannon" : "Fire", "rocket_launch", Hint );
	bool IPressable.CanPress( IPressable.Event e ) => !DisableUse || Hint is not null;
	bool IPressable.Press( IPressable.Event e )
	{
		if ( !Asked( "Glider cannon" ) ) Shoot();
		return true;
	}
}
