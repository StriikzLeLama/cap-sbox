// Port of reference/cap_lua/lua/entities/sat_blast_wave.lua (Madman07): the shock wave an AG-3's shot sets off, and an
// overloaded naquadah generator Mk2. CC BY-NC-SA 4.0 / GPL, see LICENSE.md.
// Its light is CapFx.SatelliteBlast, drawn by CapSatelliteBlastEffect.

/// <summary>A ring of fire that runs along the ground for eight seconds: it kills who it reaches, tears props loose and
/// sweeps them away, and beats on the shields. Who is in a shield that holds is safe. Lives on the host.</summary>
[Hide]
public sealed class CapSatelliteBlast : Component
{
	public const float Speed = 1000f, Life = 8f;
	/// <summary>It only hurts what is this near to its height.</summary>
	const float Thickness = 500f;

	GameObject _attacker;
	TimeSince _age, _step;
	readonly HashSet<GameObject> _met = new();
	readonly List<Connection> _dead = new();

	/// <summary>Host.</summary>
	public static void At( Scene scene, Vector3 position, GameObject attacker )
	{
		if ( !Networking.IsHost ) return;
		var go = scene.CreateObject();
		go.Name = "satellite_blast";
		go.NetworkMode = NetworkMode.Never;
		go.Flags |= GameObjectFlags.NotSaved;
		go.WorldPosition = position;
		go.Components.Create<CapSatelliteBlast>()._attacker = attacker;
		CapFx.BroadcastSatelliteBlast( position );
	}

	protected override void OnStart() { _age = 0; _step = 1; }

	protected override void OnFixedUpdate()
	{
		if ( _step < 0.1f ) return;
		_step = 0;
		if ( _age > Life ) { GameObject.Destroy(); return; }
		var reach = 5f + _age * Speed;
		foreach ( var go in CapCombat.UnitsIn( Scene, WorldPosition, reach ) )
		{
			if ( !go.IsValid() ) continue;
			var centre = go.GetBounds().Center;
			if ( MathF.Abs( go.WorldPosition.z - WorldPosition.z ) > Thickness || CapShield.IsInShield( Scene, centre ) ) continue;
			if ( _met.Add( go ) ) Meet( go, centre );
			Sweep( go, centre );
		}
		// DamageShields: those within 2000 units give in at once, the next ones little by little
		foreach ( var shield in Scene.GetAllComponents<CapShield>().ToList() )
		{
			var dist = MathF.Max( shield.BubbleCentre.Distance( WorldPosition ), 10f );
			if ( shield.Up && dist < reach ) shield.HitFrom( MathF.Max( 1f, 4e7f * (20f - reach / 100f) / (dist * dist) ), WorldPosition );
		}
	}

	/// <summary>The front reaches something.</summary>
	void Meet( GameObject go, Vector3 centre )
	{
		if ( go.Components.Get<Player>() is { } player )
		{
			// Once each: who comes back to life while it lasts is left alone
			var who = player.Network.Owner;
			if ( CapCombat.IsUntouchable( player ) || _dead.Contains( who ) ) return;
			_dead.Add( who );
		}
		else if ( !CapCombat.IsLiving( CapCombat.DamageableOf( go ) as Component ) && go.Root == go ) // on a map: glass and crates
		{
			if ( !CapCombat.HasProp( go ) ) return;
			foreach ( var joint in go.Components.GetAll<Joint>( FindMode.EverythingInSelfAndDescendants ).ToList() ) joint.Destroy();
			foreach ( var body in go.Components.GetAll<Rigidbody>( FindMode.EverythingInSelfAndDescendants ).ToList() ) body.MotionEnabled = true;
			return;
		}
		CapCombat.Hurt( go, 999999f, _attacker, GameObject, centre, WorldPosition );
	}

	/// <summary>Whatever is loose flies off, faster and faster. The satellites hold their place.</summary>
	void Sweep( GameObject go, Vector3 centre )
	{
		if ( !go.IsValid() || go.Components.Get<Player>().IsValid() || go.Components.Get<CapWeaponSatellite>().IsValid() ) return;
		if ( go.Components.GetInDescendantsOrSelf<Rigidbody>() is not { MotionEnabled: true } body ) return;
		var away = (centre - WorldPosition).Normal;
		if ( Vector3.Dot( body.Velocity, away ) < 2000f ) CapCombat.Push( go, away * 600f );
	}
}

/// <summary>What it looks like: a band of fire that runs out to 6000 units, and a fireball where it started. Local, made
/// by <see cref="CapFx.SatelliteBlast"/>.</summary>
[Hide]
public sealed class CapSatelliteBlastEffect : Component
{
	const int Flames = 1300;
	/// <summary>It is drawn for six seconds; each flame lives half a second.</summary>
	const float Drawn = 6f, Fade = 0.5f;

	TimeSince _age;
	readonly List<Particle> _ring = new();
	readonly List<Color> _tint = new();
	readonly List<float> _size = new(), _old = new(), _turn = new();
	readonly List<SpriteRenderer> _core = new();
	PointLight _light;

	protected override void OnStart()
	{
		_age = 0;
		var pool = CapFx.Particles( GameObject, Texture.Load( "materials/effects/sprite_white.png" ), Flames, Drawn + 2f, 200f );
		for ( var i = 0; i < Flames; i++ )
		{
			var p = pool.Emit( WorldPosition, 0f );
			if ( p is null ) break;
			p.Angles = new Angles( 0, 0, Game.Random.Float( 0f, 360f ) );
			_ring.Add( p );
			// CAP: 255, 100 to 200, 50 to 100; in between here, so many of them end up white
			_tint.Add( new Color( 1f, Game.Random.Float( 0.3f, 0.5f ), Game.Random.Float( 0.06f, 0.14f ) ) );
			_old.Add( Game.Random.Float( 0f, 1f ) );
			_turn.Add( MathF.Tau * (i + Game.Random.Float( 0f, 1f )) / Flames );
			_size.Add( Game.Random.Float( 640f, 780f ) );
		}
		for ( var i = 0; i < 3; i++ )
		{
			var core = new GameObject( GameObject, true, "core" ).Components.Create<SpriteRenderer>();
			core.Sprite = CapFx.GlowSprite();
			core.Additive = true;
			core.Lighting = false;
			core.Shadows = false;
			core.DepthFeather = 300f;
			core.Billboard = SpriteRenderer.BillboardMode.Always;
			_core.Add( core );
		}
		_light = Components.Create<PointLight>();
		_light.Shadows = false;
		_light.Radius = 6000f;
		Draw();
	}

	protected override void OnUpdate()
	{
		if ( _age > Drawn + Fade ) DestroyGameObject();
		else Draw();
	}

	void Draw()
	{
		float t = _age;
		var last = MathF.Min( t, Drawn ) * CapSatelliteBlast.Speed;
		var left = 1f - ((t - Drawn) / Fade).Clamp( 0f, 1f );
		for ( var i = 0; i < _ring.Count; i++ )
		{
			// The front, and behind it the flames it left there, going out
			var old = _old[i];
			var radius = MathF.Max( 0f, last - old * Fade * CapSatelliteBlast.Speed );
			var a = _turn[i];
			// As many flames as CAP lights for its length: they don't pile up while it is small
			var share = (radius / 2500f).Clamp( 0.08f, 1f );
			var p = _ring[i];
			p.Position = WorldPosition + new Vector3( MathF.Cos( a ), MathF.Sin( a ), 0 ) * radius;
			p.Velocity = Vector3.Zero;
			p.Size = new Vector3( _size[i] * (1f - 0.15f * old) * (t * 4f).Clamp( 0.2f, 1f ) );
			p.Color = _tint[i] * (0.9f * share * (1f - old) * left);
			p.Alpha = left;
		}
		var heart = MathF.Min( 1f, t * 5f ) * left * MathX.Lerp( 1f, 0.55f, t / Drawn );
		var pulse = 1f + 0.05f * MathF.Sin( t * 31f );
		Shine( 0, 2600f * pulse, new Color( 1f, 0.36f, 0.08f ) * (0.9f * heart) );
		Shine( 1, 1300f, new Color( 1f, 0.5f, 0.16f ) * (1.2f * heart) );
		Shine( 2, 560f * pulse, new Color( 1f, 0.9f, 0.7f ) * (2f * heart) );
		_light.LightColor = new Color( 1f, 0.55f, 0.25f ) * (10f * heart + 40f * MathF.Max( 0f, 1f - t * 1.5f ));
	}

	void Shine( int i, float size, Color color )
	{
		_core[i].Size = new Vector2( size, size );
		_core[i].Color = color;
	}
}
