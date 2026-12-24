// Port of CAP's unstable vortex (reference/cap_lua/lua/effects/stargate_kawoosh.lua) and of the event_horizon's
// KawooshTypes (stargate_*/init.lua): a cylinder of puffs thrown out of the horizon that falls back into it.
// CAP draws them with a refracting water material; here they are lit puffs of its other one (cl_kawoosh_material 0).

/// <summary>The vortex bursting out of a gate as its wormhole forms. Built locally on every machine.</summary>
[Hide]
public sealed class CapKawoosh : Component
{
	/// <summary>Seconds it lasts, units it reaches (a quarter of Length · Life), and how wide it is.</summary>
	public float Life = 1.6f, Length = 500f, Radius = 55f;
	public float Size = 4f, Grow = 3.5f;
	public int Count = 500;
	public Color Tint = Color.White;

	TimeSince _age;
	ParticleEffect _effect;
	PointLight _light;
	readonly List<Particle> _puffs = new();
	readonly List<Vector3> _starts = new();
	readonly List<Color> _colors = new();

	/// <summary>The vortex of <paramref name="gate"/>; the movie gate also has a small one behind it.</summary>
	public static void Burst( CapStargate gate )
	{
		var blue = new Color( 180 / 255f, 225 / 255f, 1f );
		switch ( gate.Type )
		{
			case CapGateType.Movie:
				Create( gate, 2.1f, 4f, 350f, 500, 55f, blue, false );
				Create( gate, 2.4f, 4f, 100f, 200, 55f, blue, true );
				break;
			case CapGateType.Supergate: Create( gate, 4.6f, 35f, 3600f, 1800, 1600f, blue, false ); break;
			case CapGateType.Orlin: Create( gate, 1.6f, 2f, 200f, 500, 18f, blue, false ); break;
			case CapGateType.Universe: Create( gate, 1.6f, 4f, 500f, 500, 55f, new Color( 209 / 255f, 218 / 255f, 234 / 255f ), false ); break;
			default: Create( gate, 1.6f, 4f, 500f, 500, 55f, blue, false ); break;
		}
		CapFx.Shake( gate.WorldCenter, 2f, 3f, 1000f );
	}

	static void Create( CapStargate gate, float life, float size, float length, int count, float radius, Color tint, bool back )
	{
		var go = CapStargateVisuals.Child( gate, "kawoosh", gate.LocalCenter, back ? Rotation.FromYaw( 180 ) : Rotation.Identity );
		var vortex = go.Components.Create<CapKawoosh>();
		vortex.Life = life;
		vortex.Size = size;
		vortex.Length = length;
		vortex.Count = count;
		vortex.Radius = radius;
		vortex.Tint = tint;
	}

	protected override void OnStart()
	{
		_age = 0;
		_effect = Components.Create<ParticleEffect>();
		_effect.MaxParticles = Count + 1;
		_effect.Lifetime = Life + 1f; // this component moves them and ends them
		_effect.ApplyAlpha = false;
		_effect.ApplyColor = false;
		_effect.ApplyShape = false;
		_effect.ApplyRotation = false;
		_effect.Collision = false;
		_effect.Force = false;

		var sprites = Components.Create<ParticleSpriteRenderer>();
		sprites.Sprite = Sprite.FromTexture( Texture.Load( "materials/particle/smoke01_g.png" ) );
		sprites.Lighting = false;
		sprites.Shadows = false;
		sprites.Scale = 1f;

		_light = Components.Create<PointLight>();
		_light.LightColor = Tint * 3f;
		_light.Radius = Radius * 12f;

		for ( var i = 0; i < Count; i++ )
		{
			var r = Game.Random.Float( 0f, Radius );
			var a = Game.Random.Float( 0f, MathF.PI * 2f );
			// The far end closes to a point: the wider a puff, the less it starts ahead
			_starts.Add( new Vector3( (Radius - r) * i / Count, MathF.Cos( a ) * r, MathF.Sin( a ) * r ) );
			var puff = _effect.Emit( WorldTransform.PointToWorld( _starts[i] ), 0f );
			if ( puff is null ) { _starts.RemoveAt( i ); break; }
			puff.Angles = new Angles( 0, 0, Game.Random.Float( 0f, 360f ) );
			_puffs.Add( puff );
			// Water: deep blue on the outside, foam at the heart and here and there
			var foam = MathF.Max( 1f - r / Radius * 1.3f, Game.Random.Float( 0f, 1f ) < 0.25f ? 0.8f : 0f );
			_colors.Add( Color.Lerp( Tint * new Color( 0.22f, 0.5f, 1f ), Tint * 1.35f, foam ) );
		}
		Place();
	}

	protected override void OnUpdate()
	{
		if ( _age > Life ) { DestroyGameObject(); return; }
		Place();
	}

	void Place()
	{
		float t = _age;
		var left = 1f - t / Life;
		var transform = WorldTransform;
		var glow = 0.9f + 0.5f * left;
		var startSize = Size * MathF.Pow( Grow, 1.5f );
		for ( var i = 0; i < _puffs.Count; i++ )
		{
			var along = (float)i / Count;
			var puff = _puffs[i];
			// Thrown out at Length · along, pulled back so that it is home again at the end of its life
			puff.Position = transform.PointToWorld( _starts[i] + Vector3.Forward * (Length * along * (t - t * t / Life)) );
			puff.Velocity = Vector3.Zero;
			var end = Size * (along * (MathF.Pow( Grow, 2.2f ) - 1f) + 1f);
			puff.Size = new Vector3( MathX.Lerp( startSize, end, t / Life ) * 2f );
			puff.Alpha = left;
			puff.Color = _colors[i] * glow;
		}
		_light.LightColor = Tint * 3f * left;
	}
}
