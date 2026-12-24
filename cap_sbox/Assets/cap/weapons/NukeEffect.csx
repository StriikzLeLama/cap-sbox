// Port of effects/gate_nuke_explosion.lua and gate_nuke_explosion_bits.lua (Teta_Bonita, aVoN, DrFattyJr): what a
// naquadah blast looks like. CC BY-NC-SA 4.0 / GPL, see LICENSE.md.

/// <summary>A blinding light at the centre, a dome and two rings of plasma racing out, a violet cloud with ten spikes
/// that hangs there for 20 seconds, and burning blue lumps thrown up that fall back and glow where they land.
/// Local, made by <see cref="CapFx.Nuke"/>.</summary>
[Hide]
public sealed class CapNukeEffect : Component
{
	const float Life = 25f, CloudLife = 20f, RingLife = 10f, DomeLife = 5f, BitLife = 15f;
	const int PerRing = 96;

	/// <summary>1 for a yield of 100.</summary>
	public float Scale = 1f;

	TimeSince _age;
	readonly List<Particle> _clouds = new(), _rings = new(), _bits = new(), _hearts = new();
	readonly List<Vector3> _cloudAt = new(), _ringTo = new(), _bitSpeed = new();
	readonly List<Vector2> _cloudSize = new();
	readonly List<Color> _cloudTint = new();
	readonly List<SpriteRenderer> _cores = new();
	readonly List<ModelRenderer> _domes = new();
	PointLight _light;

	/// <summary>Particles this component moves and sizes itself.</summary>
	ParticleEffect Pool( Texture texture, int count )
	{
		var go = new GameObject( GameObject, true, "particles" );
		var pool = go.Components.Create<ParticleEffect>();
		pool.MaxParticles = count + 1;
		pool.Lifetime = Life + 1f;
		pool.ApplyAlpha = false;
		pool.ApplyColor = false;
		pool.ApplyShape = false;
		pool.ApplyRotation = false;
		pool.Collision = false;
		pool.Force = false;
		var sprites = go.Components.Create<ParticleSpriteRenderer>();
		sprites.Sprite = Sprite.FromTexture( texture );
		sprites.Additive = true;
		sprites.Lighting = false;
		sprites.Shadows = false;
		sprites.DepthFeather = 150f * Scale;
		sprites.Scale = 1f;
		return pool;
	}

	SpriteRenderer Core()
	{
		var go = new GameObject( GameObject, true, "core" ) { LocalPosition = Vector3.Up * 250f * Scale }; // clear of the ground
		var core = go.Components.Create<SpriteRenderer>();
		core.Sprite = CapFx.GlowSprite();
		core.Additive = true;
		core.Lighting = false;
		core.Shadows = false;
		core.DepthFeather = 400f * Scale;
		core.Billboard = SpriteRenderer.BillboardMode.Always;
		return core;
	}

	protected override void OnStart()
	{
		_age = 0;
		var share = Scale.Clamp( 0.3f, 1.5f );
		var smoke = Pool( Texture.Load( "materials/particle/smoke01_g.png" ), 1000 );
		var glow = Pool( Texture.Load( "materials/effects/sprite_white.png" ), 200 );

		for ( var i = 0; i < 40 * share; i++ )
		{
			var dir = new Vector3( Game.Random.Float( -32, 32 ), Game.Random.Float( -32, 32 ), Game.Random.Float( -18, 18 ) ).Normal;
			AddCloud( smoke, dir * Game.Random.Float( 250, 690 ), Game.Random.Float( 130, 190 ), Game.Random.Float( 310, 450 ) );
		}
		for ( var i = 0; i < 10; i++ )
		{
			var dir = Vector3.Random.Normal;
			for ( var k = 5; k <= 26; k++ )
				AddCloud( smoke, dir * (256 - 50 * k), MathF.Pow( (31 - k) * Game.Random.Float( 3, 4 ), 1.2f ), MathF.Pow( (31 - k) * Game.Random.Float( 5, 6 ), 1.2f ) );
		}

		var tilt = Rotation.From( Game.Random.Float( 25, 165 ), Game.Random.Float( 0, 360 ), 0 );
		for ( var i = 0; i < PerRing * 2; i++ )
		{
			var a = MathF.Tau * (i / 2) / PerRing;
			var dir = new Vector3( MathF.Cos( a ), MathF.Sin( a ), 0 );
			if ( Emit( smoke, _rings ) ) _ringTo.Add( i % 2 == 0 ? dir : tilt * dir );
		}

		for ( var i = 0; i < 30 * share; i++ )
		{
			if ( !Emit( glow, _bits ) || !Emit( glow, _hearts ) ) break;
			_bitSpeed.Add( new Vector3( Game.Random.Float( -1, 1 ), Game.Random.Float( -1, 1 ), Game.Random.Float( 0.5f, 1 ) ) * 1750f * MathF.Sqrt( Scale ) );
		}

		for ( var i = 0; i < 4; i++ ) _cores.Add( Core() );
		for ( var i = 0; i < 2; i++ )
		{
			var go = new GameObject( GameObject, true, "dome" );
			var dome = go.Components.Create<ModelRenderer>();
			dome.Model = Model.Load( "models/madman07/shields/sphere.vmdl" );
			dome.MaterialOverride = Material.Load( i == 0 ? "materials/effects/shielda.vmat" : "materials/effects/shieldb.vmat" );
			dome.RenderType = ModelRenderer.ShadowRenderType.Off;
			_domes.Add( dome );
		}
		_light = Components.Create<PointLight>();
		_light.Shadows = false;
		_light.Radius = 9000f * Scale;
		Draw();
	}

	bool Emit( ParticleEffect pool, List<Particle> into )
	{
		var p = pool.Emit( WorldPosition, 0f );
		if ( p is null ) return false;
		p.Angles = new Angles( 0, 0, Game.Random.Float( 0f, 360f ) );
		into.Add( p );
		return true;
	}

	void AddCloud( ParticleEffect pool, Vector3 at, float from, float to )
	{
		if ( !Emit( pool, _clouds ) ) return;
		_cloudAt.Add( at * Scale );
		_cloudSize.Add( new Vector2( from, to ) * Scale );
		_cloudTint.Add( new Color( Game.Random.Float( 100, 200 ) / 255f, Game.Random.Float( 50, 150 ) / 255f, 1f ) );
	}

	protected override void OnUpdate()
	{
		if ( _age > Life ) { DestroyGameObject(); return; }
		Draw();
	}

	void Draw()
	{
		float t = _age;
		var centre = WorldPosition;

		// CAP's cloud is there at once; it bursts out of the centre here
		var burst = 1f - MathF.Pow( 1f - (t / 1.2f).Clamp( 0f, 1f ), 3f );
		var cloud = (1f - t / CloudLife).Clamp( 0f, 1f );
		for ( var i = 0; i < _clouds.Count; i++ )
		{
			var p = _clouds[i];
			p.Position = centre + _cloudAt[i] * (burst * 1.3f + t * 0.03f) + Vector3.Up * (200f * Scale * burst);
			p.Velocity = Vector3.Zero;
			p.Size = new Vector3( MathX.Lerp( _cloudSize[i].x, _cloudSize[i].y, t / CloudLife ) * 3f * (0.3f + 0.7f * burst) );
			p.Color = _cloudTint[i] * (0.8f * cloud);
			p.Alpha = cloud;
		}

		var ring = (1f - t / RingLife).Clamp( 0f, 1f );
		for ( var i = 0; i < _rings.Count; i++ )
		{
			var p = _rings[i];
			p.Position = centre + _ringTo[i] * (1000f * Scale * t);
			p.Velocity = Vector3.Zero;
			p.Size = new Vector3( 1000f * Scale * (0.2f + 0.8f * (t / 0.8f).Clamp( 0f, 1f )) );
			p.Color = new Color( 0.6f, 0.6f, 1f ) * (0.7f * MathF.Sqrt( ring ));
			p.Alpha = ring > 0f ? 1f : 0f;
		}

		var lumps = ((BitLife - t) * 20f / 255f).Clamp( 0f, 1f );
		for ( var i = 0; i < _bitSpeed.Count; i++ )
		{
			if ( _bitSpeed[i] != Vector3.Zero && lumps > 0f )
			{
				_bitSpeed[i] += Vector3.Down * 400f * Time.Delta;
				var next = _bits[i].Position + _bitSpeed[i] * Time.Delta;
				var tr = Scene.Trace.Ray( _bits[i].Position, next ).IgnoreDynamic().IgnoreKeyframed().Run();
				if ( tr.Hit && t > 0.2f ) _bitSpeed[i] = Vector3.Zero;
				_bits[i].Position = _hearts[i].Position = tr.Hit ? tr.EndPosition + tr.Normal * 20f : next;
			}
			_bits[i].Velocity = _hearts[i].Velocity = Vector3.Zero;
			_bits[i].Size = new Vector3( 700f * MathF.Sqrt( Scale ) );
			_hearts[i].Size = new Vector3( 280f * MathF.Sqrt( Scale ) );
			_bits[i].Color = new Color( 0.16f, 0.47f, 1f ) * lumps;
			_hearts[i].Color = new Color( 0.47f, 0.7f, 1f ) * lumps;
		}

		// effects Render: four sprites that shrink over 25 s, fading from the fourth second. Faster at first than CAP's,
		// that hide the cloud behind them.
		var size = (30f - t) * Scale * MathF.Min( 1f, 0.3f + t * 3f ) * MathX.Lerp( 0.22f, 1f, MathF.Exp( -t * 0.7f ) );
		var a = ((Life - t) * 12f / 255f).Clamp( 0f, 1f );
		Shine( 0, new Vector2( 400f, 240f ) * size, Color.White * a );
		Shine( 1, new Vector2( 150f, 100f ) * size, Color.White * a );
		Shine( 2, new Vector2( 200f, 400f ) * size, new Color( 0.6f, 0.6f, 1f ) * (a / 1.5f) );
		Shine( 3, new Vector2( 400f, 200f ) * size, new Color( 0.6f, 0.6f, 1f ) * a );
		_light.LightColor = new Color( 0.75f, 0.78f, 1f ) * (12f * a * a + 60f * MathF.Max( 0f, 1f - t ));

		var dome = (1f - t / DomeLife).Clamp( 0f, 1f );
		foreach ( var d in _domes )
		{
			d.GameObject.Enabled = dome > 0f;
			d.WorldScale = MathF.Max( 0.05f, t * 4000f * Scale / 201f ); // the model is a sphere of 201 units
			d.Tint = new Color( 0.75f, 0.8f, 1f ).WithAlpha( MathF.Sqrt( dome ) );
		}
	}

	void Shine( int i, Vector2 size, Color color )
	{
		_cores[i].Size = size;
		_cores[i].Color = color;
	}
}
