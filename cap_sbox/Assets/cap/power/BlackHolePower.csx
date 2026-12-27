// Port of CAP's black_hole_power (reference/cap_lua/lua/entities/black_hole_power.lua).
// Ported: an endless energy source, the pull on physics objects within Range, swallowing what reaches
// the core (props removed, players and NPCs killed) and growing with the swallowed mass.
// Not ported: the "disallow" class list (stargates, rings and other energy sources are spared instead). Its look is a
// black ball in a glowing halo (CAP: sprites and refraction); what the physgun grabs is a small ball inside it.

/// <summary>A tiny black hole: infinite energy, and a hazard to everything around it.</summary>
[Title( "Black Hole" ), Icon( "brightness_1" ), SignalOutput( Default = true )]
public class CapBlackHolePower : CapEnergySource, Component.IPressable
{
	protected override void OnFixedUpdate() => SourceTick();

	public CapBlackHolePower() { ExplosionRadius = 0; }

	public override bool Infinite => true;

	/// <summary>CAP: blackHoleMass, starts at 100000 and grows with what it eats.</summary>
	[Sync( SyncFlags.FromHost )] public float Mass { get; private set; } = 100_000;

	/// <summary>Objects closer than this are pulled in (CAP: Range 5000).</summary>
	[Property, ClientEditable, Range( 0, 5000 )] public float Range { get; set; } = 5000;

	/// <summary>Host: a naquadah blast makes it grow (gate_nuke.lua).</summary>
	public void Feed( float mass ) { if ( Networking.IsHost ) Mass += mass; }

	/// <summary>Pull strength; the force is Mass × this / distance.</summary>
	[Property, ClientEditable, Range( 0, 10 )] public float Pull { get; set; } = 1;

	/// <summary>Grows with what it swallows (CAP always does).</summary>
	[Property, ClientEditable] public bool Grows { get; set; } = true;

	public override void Settings( CapSettings s )
	{
		s.Number( "Range", Range, 0f, 5000f, v => { Range = v; }, 50f );
		s.Number( "Pull", Pull, 0f, 10f, v => { Pull = v; }, 0.1f );
		s.Number( "Mass", Mass, 20_000f, 1_000_000f, v => { Mass = v; }, 10_000f );
		s.Flag( "Grows with what it swallows", Grows, v => { Grows = v; } );
	}

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) => new IPressable.Tooltip( "Black Hole", "brightness_1", Hint is null ? Reading : $"{Reading}   Use: options" );
	bool IPressable.CanPress( IPressable.Event e ) => Hint is not null;
	bool IPressable.Press( IPressable.Event e ) { OpenSettings( "Black Hole" ); return true; }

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
		go.Components.Get<CapEnergySource>( FindMode.EverythingInSelfAndDescendants ) is not null
		|| go.Components.Get<CapStargate>( FindMode.EverythingInSelfAndDescendants ) is not null
		|| go.Components.Get<CapRingTransporter>( FindMode.EverythingInSelfAndDescendants ) is not null;

	void Swallow( GameObject go )
	{
		var damageable = CapCombat.DamageablesIn( go );
		var body = go.Components.Get<Rigidbody>();
		if ( damageable.Count > 0 )
		{
			var dmg = new DamageInfo( 999999, GameObject, null );
			foreach ( var d in damageable ) d.OnDamage( dmg );
		}
		else if ( body is { MotionEnabled: true } ) go.Destroy();
		else return; // map geometry and frozen things stay

		if ( _eaten.Add( go ) && Grows ) Mass += body?.Mass ?? 80f; // a survivor (god mode) only counts once
	}

	protected override void OnStart()
	{
		_sphere = Part( "core", "models/dev/sphere.vmdl", Vector3.Zero, Vector3.One, Color.Black, false );
		_sphere.Components.Get<ModelRenderer>().MaterialOverride = Material.Load( "materials/cap/void.vmat" );
		_halo = Halo( new Color( 1f, 0.5f, 0.15f ) * 0.8f );
		_rim = Halo( new Color( 1f, 0.8f, 0.55f ) * 0.7f );
	}

	SpriteRenderer _halo;
	SpriteRenderer _rim;

	SpriteRenderer Halo( Color color )
	{
		var go = new GameObject( GameObject, true, "halo" ) { NetworkMode = NetworkMode.Never, Flags = GameObjectFlags.NotSaved };
		var sprite = go.Components.Create<SpriteRenderer>();
		sprite.Sprite = CapFx.GlowSprite();
		sprite.Color = color;
		sprite.Additive = true;
		sprite.Lighting = false;
		sprite.Shadows = false;
		sprite.Billboard = SpriteRenderer.BillboardMode.Always;
		return sprite;
	}

	protected override void OnUpdate()
	{
		// CAP draws it Mass / 500 units across
		var across = Mass / 500f;
		// The glow fills about a quarter of its sprite
		if ( _halo.IsValid() ) _halo.Size = new Vector2( across, across ) * (5.6f + 0.3f * MathF.Sin( Time.Now * 1.7f ));
		if ( _rim.IsValid() ) _rim.Size = new Vector2( across, across ) * (4.2f + 0.15f * MathF.Sin( Time.Now * 5.3f ));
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
