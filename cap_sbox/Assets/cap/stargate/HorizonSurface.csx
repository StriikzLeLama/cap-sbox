// What a stargate's horizon looks like, on every machine (reference/cap_lua/lua/entities/event_horizon/cl_init.lua and the
// effects eventhorizon_open, _stabilize, _collapse, _refract, gate_enter): light closes in from the edge, bursts into the
// moving water, which glows until it settles; it whitens and tears open from the middle as it dies. Drawn by
// shaders/cap_horizon.shader. Its colours are CAP's three EventHorizonTypes, or anything the owner picks.

/// <summary>Which water a horizon is made of (CAP "Event Horizon Type").</summary>
public enum CapHorizonKind
{
	/// <summary>The one of its kind of gate.</summary>
	[Title( "The gate's own" )] Gate,
	[Title( "Blue (SG-1)" )] Sg1,
	[Title( "Spiral (Infinity)" )] Infinity,
	[Title( "White (Universe)" )] Universe,
}

/// <summary>The horizon model of a gate and the light it throws. Local.</summary>
public sealed class CapHorizonSurface
{
	/// <summary>The burst's 18 pictures run at 25 a second; it goes white over half of CollapseTime before it tears.</summary>
	const float BurstRate = 25f, BurstTime = 18f / BurstRate, CollapseTime = 3.3f;

	readonly ModelRenderer _model;
	readonly PointLight _light;
	readonly Vector4[] _ripples = new Vector4[3];
	readonly float[] _rippleBorn = new float[3];
	string _material;
	int _nextRipple;
	float _turned;
	float _brightness;
	bool _formed;
	bool _drawn;
	float _dying = -1f; // seconds since it started to collapse, or -1

	public CapHorizonSurface( CapStargate gate, GameObject model )
	{
		_model = model.Components.Get<ModelRenderer>();
		_model.RenderType = ModelRenderer.ShadowRenderType.Off;
		_model.Enabled = false;
		var lamp = CapStargateVisuals.Child( gate, "horizon_light", gate.LocalCenter + Vector3.Forward * gate.InnerRadius * 0.45f, Rotation.Identity );
		_light = lamp.Components.Create<PointLight>();
		_light.Shadows = false;
		_light.Radius = gate.InnerRadius * 7f;
		lamp.Enabled = false;
		_formed = gate.HorizonFormed;
	}

	/// <summary>The colour of the light it throws, 0 to 1 (LightColor).</summary>
	static Color LightOf( CapStargate gate )
	{
		if ( gate.HorizonColor != Color.White ) return gate.HorizonColor.WithAlpha( 1f );
		if ( gate.IsSupergate ) return new Color( 0.35f, 0.75f, 0.9f );
		return gate.HorizonType switch
		{
			CapHorizonKind.Universe => new Color( 0.85f, 0.9f, 1f ),
			CapHorizonKind.Infinity => new Color( 0.25f, 0.85f, 0.95f ),
			_ => new Color( 0.13f, 0.3f, 0.85f ),
		};
	}

	/// <summary>Something went through at <paramref name="at"/>: a ring runs out from there (gate_enter).</summary>
	public void Touch( Vector3 at )
	{
		_ripples[_nextRipple] = new Vector4( at.x, at.y, at.z, 0.001f );
		_rippleBorn[_nextRipple] = Time.Now;
		_nextRipple = (_nextRipple + 1) % _ripples.Length;
	}

	public void Update( CapStargate gate )
	{
		var formed = gate.HorizonFormed;
		if ( _formed && !formed ) _dying = 0f;
		else if ( formed ) _dying = -1f;
		else if ( _dying >= 0f ) _dying += Time.Delta;
		if ( formed && !_formed ) Touch( gate.WorldCenter );
		_formed = formed;

		// Seconds until it bursts out: the light closes in from the edge just before
		var before = gate.State == CapGateState.Opening && !formed ? gate.FormsIn : -1f;
		var forming = 0f;
		var white = 0f;
		var glow = 0f;
		var drawn = true;
		if ( formed )
		{
			// eventhorizon_stabilize: a white veil that goes away over the last 0.7 s of the opening
			if ( gate.State == CapGateState.Opening ) glow = 0.5f * Math.Clamp( (gate.OpenTime - gate.FormedFor) / 0.7f, 0f, 1f );
		}
		else if ( before >= 0f && before <= BurstTime )
		{
			white = 1f;
			forming = before * BurstRate;
		}
		else if ( _dying >= 0f && _dying < CollapseTime * 0.5f + BurstTime )
		{
			white = MathF.Pow( MathF.Sin( MathF.PI * MathF.Min( _dying, CollapseTime * 0.5f ) / CollapseTime ), 10f );
			forming = MathF.Max( 0f, _dying - CollapseTime * 0.5f ) * BurstRate;
		}
		else
		{
			drawn = false;
			_dying = -1f;
		}

		if ( drawn && !_drawn ) _turned = Game.Random.Float( -0.35f, 0.35f );
		_drawn = drawn;
		_model.Enabled = drawn;
		_brightness = _brightness.Approach( formed ? 1f : drawn && forming < 17f ? 0.6f : 0f, Time.Delta * 3f );
		_light.GameObject.Enabled = _brightness > 0f;
		if ( !drawn ) return;

		var material = MaterialOf( gate );
		if ( material != _material ) _model.MaterialOverride = Material.Load( _material = material );

		// Unstable, it goes grey and flutters (Flicker)
		var shaken = gate.Destabilised ? 0.65f + 0.35f * MathF.Sin( Time.Now * 47f ) * MathF.Sin( Time.Now * 31f ) : 0f;
		var own = gate.HorizonColor;
		var a = _model.Attributes;
		a.Set( "Forming", forming );
		a.Set( "Turned", _turned );
		a.Set( "White", white );
		a.Set( "Glowing", glow );
		a.Set( "Unstable", shaken );
		a.Set( "Recolour", own == Color.White ? 0f : 1f );
		a.Set( "Facing", gate.WorldRotation.Forward );
		a.Set( "RippleSize", gate.InnerRadius * 0.55f );
		for ( var i = 0; i < _ripples.Length; i++ )
		{
			if ( _ripples[i].w > 0f ) _ripples[i].w = Time.Now - _rippleBorn[i] + 0.001f;
			a.Set( $"Ripple{i}", _ripples[i] );
		}
		_model.Tint = own.WithAlpha( 1f );

		// The light of moving water: never quite the same
		var dance = 0.85f + 0.1f * MathF.Sin( Time.Now * 7.3f ) + 0.07f * MathF.Sin( Time.Now * 12.7f + 1f );
		_light.LightColor = Color.Lerp( LightOf( gate ), Color.White, MathF.Max( white, glow ) ) * (3f * dance * _brightness * (1f - 0.5f * shaken));
	}

	static string MaterialOf( CapStargate gate ) => gate.IsSupergate ? "materials/cap/horizon/supergate.vmat" : gate.HorizonType switch
	{
		CapHorizonKind.Universe => "materials/cap/horizon/universe.vmat",
		CapHorizonKind.Infinity => "materials/cap/horizon/infinity.vmat",
		_ => "materials/cap/horizon/sg1.vmat",
	};
}
