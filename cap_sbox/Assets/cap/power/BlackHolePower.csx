// Port of CAP's black_hole_power (reference/cap_lua/lua/entities/black_hole_power.lua).
// Ported: an endless energy source, the pull on physics objects within Range, swallowing what reaches
// the core (props removed, players and NPCs killed) and growing with the swallowed mass.
// Not ported: the "disallow" class list (stargates, rings and other energy sources are spared instead),
// the sprite/refraction effect.

/// <summary>A tiny black hole: infinite energy, and a hazard to everything around it.</summary>
[Title( "Black Hole" ), Icon( "brightness_1" ), SignalOutput( Default = true )]
public class BlackHolePower : EnergySource
{
	public BlackHolePower() { ExplosionRadius = 0; }

	public override bool Infinite => true;

	/// <summary>CAP: blackHoleMass, starts at 100000 and grows with what it eats.</summary>
	[Sync( SyncFlags.FromHost )] public float Mass { get; private set; } = 100_000;

	/// <summary>Objects closer than this are pulled in (CAP: Range 5000).</summary>
	[Property, ClientEditable, Range( 0, 5000 )] public float Range { get; set; } = 5000;

	/// <summary>Pull strength; the force is Mass × this / distance.</summary>
	[Property, ClientEditable, Range( 0, 10 )] public float Pull { get; set; } = 1;

	/// <summary>Radius of the core that swallows things (CAP: mass / 1000).</summary>
	public float CoreRadius => Mass / 1000f;

	GameObject _sphere;
	readonly HashSet<GameObject> _eaten = new();

	protected override void HostTick()
	{
		var center = WorldPosition;
		foreach ( var body in Scene.FindInPhysics( new Sphere( center, Range ) ).Select( o => o.Root ).Distinct().ToList() )
		{
			if ( body == GameObject || Spared( body ) ) continue;
			var offset = center - body.WorldPosition;
			var distance = offset.Length;

			if ( distance <= CoreRadius + 8 ) { Swallow( body ); continue; }
			if ( body.Components.Get<Rigidbody>() is { MotionEnabled: true } rb && !body.IsProxy )
				rb.ApplyForce( offset.Normal * (Mass * Pull / Math.Max( distance, 1 )) * rb.Mass );
		}
	}

	static bool Spared( GameObject go ) =>
		go.Components.Get<EnergySource>( FindMode.EverythingInSelfAndDescendants ) is not null
		|| go.Components.Get<Stargate>( FindMode.EverythingInSelfAndDescendants ) is not null
		|| go.Components.Get<RingTransporter>( FindMode.EverythingInSelfAndDescendants ) is not null;

	void Swallow( GameObject go )
	{
		var damageable = go.Components.GetAll<IDamageable>( FindMode.EnabledInSelfAndDescendants ).ToList();
		var body = go.Components.Get<Rigidbody>();
		if ( damageable.Count > 0 )
		{
			var dmg = new DamageInfo( 999999, GameObject, null );
			foreach ( var d in damageable ) d.OnDamage( dmg );
		}
		else if ( body is { MotionEnabled: true } ) go.Destroy();
		else return; // map geometry and frozen things stay

		if ( _eaten.Add( go ) ) Mass += body?.Mass ?? 80f; // a survivor (god mode) only counts once
	}

	protected override void OnStart()
	{
		_sphere = Part( "core", "models/dev/sphere.vmdl", Vector3.Zero, Vector3.One, Color.Black, false );
	}

	protected override void OnUpdate()
	{
		// CAP draws it Mass / 500 units across
		if ( _sphere.IsValid() ) _sphere.LocalScale = Vector3.One * (Mass / 500f) / Model.Load( "models/dev/sphere.vmdl" ).Bounds.Size.x;

		// Sounds.Loop: tech/background_loop.wav, all the time
		if ( !_loop.IsValid() || !_loop.IsPlaying ) _loop = Sound.PlayFile( SoundFile.Load( "sounds/tech/background_loop.vsnd" ), 0.8f, 1f );
		_loop.Position = WorldPosition;
	}

	SoundHandle _loop;

	protected override void OnDisabled()
	{
		if ( _loop.IsValid() ) _loop.Stop( 0.3f );
	}
}
