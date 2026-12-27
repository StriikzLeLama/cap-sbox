// What CAP's hand-held weapons and personal devices look like when used: effects/zat_tracer.lua, zat_impact.lua,
// energy_muzzle.lua, hd_push.lua, sodan_cloak.lua and pshield.lua (aVoN, jdm12989, Madman07, GPL) and the electric arcs
// of Half-Life 2's TeslaHitBoxes, which CAP lays on whatever is stunned. Local: CapFx makes them on every machine.

/// <summary>
/// effects/zat_tracer.lua: a bolt that flies to where the shot hit, in a paler beam that grows out of the zat and then
/// shrinks after the bolt, with a wave of blue specks behind it. The shot itself has already hit.
/// </summary>
[Hide]
public sealed class CapFxZatBolt : Component
{
	public Vector3 From { get; set; }
	public Vector3 To { get; set; }

	const float Speed = 15000f;
	/// <summary>The beam is a sine over this long; the bolt leaves once it is bright enough.</summary>
	const float BeamLife = 0.4189f, BoltDelay = 0.084f;
	const float BoltLength = 130f, WaveLength = 440f, WaveLife = 0.133f;

	static readonly Color Dark = new( 40 / 255f, 142 / 255f, 1f ), Pale = new( 138 / 255f, 193 / 255f, 1f );

	TimeSince _born;
	float _grown, _side;
	LineRenderer _beam, _bolt, _core, _wave;

	protected override void OnStart()
	{
		_born = 0;
		_side = Game.Random.Int( 0, 1 ) == 0 ? 1f : -1f;
		_beam = CapFx.Streak( GameObject );
		_beam.Width = Pointed( 10f );
		_wave = CapFx.Streak( GameObject );
		_wave.Width = Pointed( 5f );
		_bolt = CapFx.Streak( GameObject );
		_bolt.Width = new Curve( new Curve.Frame( 0f, 1f ), new Curve.Frame( 0.7f, 24f ), new Curve.Frame( 1f, 2f ) );
		_bolt.Color = Pale * 1.6f;
		_core = CapFx.Streak( GameObject );
		_core.Width = new Curve( new Curve.Frame( 0f, 0.5f ), new Curve.Frame( 0.7f, 8f ), new Curve.Frame( 1f, 1f ) );
		_core.Color = Color.White * 2f;
		Draw();
	}

	protected override void OnUpdate()
	{
		if ( _born > BeamLife && Way > From.Distance( To ) + Speed * WaveLife ) { GameObject.Destroy(); return; }
		Draw();
	}

	/// <summary>How far the bolt's tail has come.</summary>
	float Way => MathF.Max( 0f, _born - BoltDelay ) * Speed;

	void Draw()
	{
		var far = From.Distance( To );
		var dir = (To - From).Normal;
		var glow = _born < BeamLife ? MathF.Sin( _born * 7.5f ) : 0f;
		_grown = MathF.Max( _grown, glow );
		var back = MathF.Min( Way / 5f, far );
		_beam.Enabled = glow > 0f && back < far * _grown;
		if ( _beam.Enabled ) Line( _beam, From + dir * back, From + dir * far * _grown );
		_beam.Color = Dark * 1.4f * glow;

		var tail = MathF.Min( Way, far );
		var head = MathF.Min( Way + BoltLength, far );
		_bolt.Enabled = _core.Enabled = _born > BoltDelay && head - tail > 1f;
		if ( _bolt.Enabled )
		{
			Line( _bolt, From + dir * tail, From + dir * head );
			Line( _core, From + dir * tail, From + dir * head );
		}

		// Specks up and down behind the bolt, gone after a seventh of a second
		var last = MathF.Min( Way, far );
		var first = MathF.Max( 0f, Way - Speed * WaveLife );
		_wave.Enabled = _born > BoltDelay && last - first > 10f;
		if ( !_wave.Enabled ) return;
		var points = new List<Vector3>();
		for ( var i = 0; i <= 48; i++ )
		{
			var at = first + (last - first) * i / 48f;
			points.Add( From + dir * at + Vector3.Up * _side * 10f * MathF.Sin( at / WaveLength * MathF.Tau ) );
		}
		_wave.VectorPoints = points;
		_wave.Color = new Gradient( new Gradient.ColorFrame( 0f, Color.Black ), new Gradient.ColorFrame( 1f, Dark * 2f ) );
	}

	/// <summary>Thin at both ends, which would be cut off square.</summary>
	static Curve Pointed( float width ) => new( new Curve.Frame( 0f, 0.2f ), new Curve.Frame( 0.15f, width ), new Curve.Frame( 0.8f, width ), new Curve.Frame( 1f, 0.2f ) );

	static void Line( LineRenderer line, Vector3 from, Vector3 to )
	{
		var points = new List<Vector3>();
		for ( var i = 0; i <= 20; i++ ) points.Add( Vector3.Lerp( from, to, i / 20f ) );
		line.VectorPoints = points;
	}
}

/// <summary>TeslaHitBoxes: small electric arcs that crawl over what was hit, ten times a second. Without a target they
/// play about the place.</summary>
[Hide]
public sealed class CapFxZap : Component
{
	public GameObject On { get; set; }
	public Vector3 At { get; set; }
	public float Life { get; set; } = 1f;

	TimeSince _born, _last;
	bool _follows;

	protected override void OnStart()
	{
		_born = 0;
		_last = 1;
		_follows = On.IsValid();
	}

	protected override void OnUpdate()
	{
		if ( _born > Life || _follows && !On.IsValid() ) { GameObject.Destroy(); return; }
		if ( _last < 0.1f ) return;
		_last = 0;
		for ( var i = 0; i < 3; i++ )
		{
			var a = Spot();
			var b = Spot();
			// a big thing gets short arcs here and there, not one across it
			if ( a.Distance( b ) > 60f ) b = a + (b - a).Normal * 60f;
			var points = new List<Vector3>();
			var bends = Math.Clamp( (int)(a.Distance( b ) / 6f), 3, 8 );
			for ( var n = 0; n <= bends; n++ )
				points.Add( Vector3.Lerp( a, b, n / (float)bends ) + (n == 0 || n == bends ? Vector3.Zero : Vector3.Random * a.Distance( b ) * 0.13f) );
			CapFx.Arc( points, new Color( 0.35f, 0.62f, 1f ) * 1.5f, 1.8f, 0.13f );
			CapFx.Arc( points, new Color( 0.8f, 0.9f, 1f ) * 1.6f, 0.6f, 0.13f );
		}
	}

	/// <summary>A place on it: a bone of a body, else somewhere on its faces.</summary>
	Vector3 Spot()
	{
		if ( !_follows ) return At + Vector3.Random * 22f;
		var body = On.Components.Get<PlayerController>() is { } walker ? walker.Renderer : On.Components.Get<SkinnedModelRenderer>( FindMode.EnabledInSelfAndDescendants );
		if ( body.IsValid() && body.Model.BoneCount > 8 )
		{
			var bones = body.Model.Bones.AllBones;
			if ( body.TryGetBoneTransform( bones[Game.Random.Int( 0, bones.Count - 1 )], out Transform bone ) ) return bone.Position + Vector3.Random * 3f;
		}
		var box = On.GetBounds();
		var at = box.RandomPointInside;
		var face = Game.Random.Int( 0, 2 );
		var high = Game.Random.Int( 0, 1 ) == 1;
		if ( face == 0 ) at.x = high ? box.Maxs.x : box.Mins.x;
		else if ( face == 1 ) at.y = high ? box.Maxs.y : box.Mins.y;
		else at.z = high ? box.Maxs.z : box.Mins.z;
		return Vector3.Lerp( at, box.Center, -0.05f );
	}
}

/// <summary>effects/energy_muzzle.lua: a glow on the muzzle that shrinks away in under half a second and stays on it.</summary>
[Hide]
public sealed class CapFxMuzzle : Component
{
	public CapWeapon Gun { get; set; }
	public Color Color { get; set; }
	public float Size { get; set; } = 64f;
	SpriteRenderer _glow;
	PointLight _light;

	protected override void OnStart()
	{
		_glow = Components.Create<SpriteRenderer>();
		_glow.Sprite = CapFx.GlowSprite();
		_glow.Color = Color * 1.3f;
		_glow.Additive = true;
		_glow.Lighting = false;
		_glow.Shadows = false;
		_glow.Billboard = SpriteRenderer.BillboardMode.Always;
		_light = Components.Create<PointLight>();
		_light.Shadows = false;
		_light.Radius = 120f;
		Draw();
	}

	protected override void OnUpdate()
	{
		Size -= 150f * Time.Delta;
		if ( Size <= 0f ) { GameObject.Destroy(); return; }
		if ( Gun.IsValid() && Gun.Active )
		{
			Vector3 now = Gun.GetMuzzleTransform().Position;
			if ( now.Distance( WorldPosition ) < 60f ) WorldPosition = now;
		}
		Draw();
	}

	void Draw()
	{
		_glow.Size = new Vector2( Size, Size );
		_light.LightColor = Color * 1.5f * (Size / 64f);
	}
}

/// <summary>CAP's refract_ring: a ring of bent air that swells and goes (materials/cap/ripple.vmat).</summary>
[Hide]
public sealed class CapFxRipple : Component
{
	/// <summary>It moves with this, at the same place beside it.</summary>
	public GameObject With { get; set; }
	/// <summary>The way it faces; zero: it faces whoever looks.</summary>
	public Vector3 Normal { get; set; }
	public Vector3 Velocity { get; set; }
	public Vector2 Start { get; set; }
	public Vector2 End { get; set; }
	public float Life { get; set; } = 0.7f;
	public float Strength { get; set; } = 0.2f;

	TimeSince _born;
	Vector3 _at;
	ModelRenderer _ring;

	protected override void OnStart()
	{
		_born = 0;
		_at = With.IsValid() ? WorldPosition - With.WorldPosition : WorldPosition;
		_ring = Components.Create<ModelRenderer>();
		_ring.Model = Model.Load( "models/dev/plane.vmdl" );
		_ring.MaterialOverride = Material.Load( "materials/cap/ripple.vmat" );
		_ring.RenderType = ModelRenderer.ShadowRenderType.Off;
		Draw();
	}

	protected override void OnUpdate()
	{
		if ( _born > Life ) { GameObject.Destroy(); return; }
		Draw();
	}

	void Draw()
	{
		var t = _born / Life;
		WorldPosition = _at + Velocity * _born + (With.IsValid() ? With.WorldPosition : Vector3.Zero);
		if ( !Scene.Camera.IsValid() ) return;
		var toEye = (Scene.Camera.WorldPosition - WorldPosition).Normal;
		var face = Normal.IsNearZeroLength ? toEye : Vector3.Dot( Normal, toEye ) < 0f ? -Normal : Normal;
		WorldRotation = Rotation.LookAt( face ) * Rotation.FromPitch( 90f );
		var size = Vector2.Lerp( Start, End, t );
		WorldScale = new Vector3( size.y / 100f, size.x / 100f, 1f );
		_ring.Attributes.Set( "Amount", MathF.Sin( t * MathF.PI ) * Strength );
	}
}

/// <summary>effects/pshield.lua and pshield_hit.lua: the bubble of a personal shield, only seen while it grows, shrinks or
/// is hit.</summary>
[Hide]
public sealed class CapFxBubble : Component
{
	public GameObject On { get; set; }
	/// <summary>1: it goes up, -1: down, 0: hit.</summary>
	public int Way { get; set; }

	TimeSince _born;
	readonly List<ModelRenderer> _coats = new();

	float Life => Way == 0 ? 0.5f : 1f;

	protected override void OnStart()
	{
		_born = 0;
		foreach ( var coat in new[] { "materials/effects/shielda.vmat", "materials/effects/shieldb.vmat" } )
		{
			var r = new GameObject( GameObject, true, "coat" ).Components.Create<ModelRenderer>();
			r.Model = Model.Load( "models/zup/shields/200_shield.vmdl" );
			r.MaterialOverride = Material.Load( coat );
			r.RenderType = ModelRenderer.ShadowRenderType.Off;
			_coats.Add( r );
		}
		Draw();
	}

	protected override void OnUpdate()
	{
		if ( _born > Life || !On.IsValid() ) { GameObject.Destroy(); return; }
		Draw();
	}

	void Draw()
	{
		if ( !On.IsValid() ) return;
		var t = _born / Life;
		WorldPosition = On.WorldPosition + Vector3.Up * 38f;
		var size = 0.7f * (Way == 0 ? 0.9f : Way > 0 ? t : 1f - t);
		WorldScale = new Vector3( 0.5f, 0.5f, 1f ) * MathF.Max( size, 0.01f );
		foreach ( var r in _coats ) r.Tint = Color.White.WithAlpha( 0.55f * MathF.Sin( MathF.PI * (0.15f + 0.85f * t) ) );
	}
}

/// <summary>The strands of the Wraith's culling beam (dart_harvester.lua Draw): from here to about <see cref="To"/>.</summary>
[Hide]
public sealed class CapFxStrands : Component
{
	public Vector3 To { get; set; }
	readonly List<LineRenderer> _lines = new();
	TimeSince _born, _moved;

	protected override void OnStart()
	{
		_born = 0;
		_moved = 1f;
		for ( var i = 0; i < 5; i++ )
		{
			var line = CapFx.Streak( GameObject );
			line.Width = 7f;
			line.Color = new Color( 1f, 1f, 200 / 255f );
			_lines.Add( line );
		}
	}

	protected override void OnUpdate()
	{
		if ( _born > 0.23f ) { GameObject.Destroy(); return; }
		if ( _moved < 0.03f ) return;
		_moved = 0;
		foreach ( var line in _lines ) line.VectorPoints = new List<Vector3> { WorldPosition, To + Vector3.Random * 50f };
	}
}
