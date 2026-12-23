// Gates show CAP's converted models, chosen per type by LookFor (stargate_*/init.lua Models tables). The supergate
// still uses placeholder geometry from engine dev models (box/sphere).
// Collision stays the box frame below for every type (its bottom arc is walkable).

/// <summary>
/// Builds a gate's ring, chevrons, event horizon and iris as local child objects, identically on every
/// machine, and shows them from the gate's synced state.
/// </summary>
public sealed class StargateVisuals
{
	// Chevron angles on the ring (degrees, 0 = +Y, 90 = top), in CAP's chevron order 1..9,
	// worked out from stargate_base/shared.lua chev_pos.
	static readonly float[] ChevronAngles = { 50, 10, -30, 210, 170, 130, 90, -70, -110 };

	static readonly Color ChevronOff = new( 0.35f, 0.12f, 0.02f );
	static readonly Color ChevronOn = new( 1f, 0.55f, 0.1f );

	readonly List<ModelRenderer> _chevrons = new();
	ModelRenderer _allChevrons;
	Material _allChevronsOn;
	GameObject _horizonModel;
	GameObject _irisModel;
	SkinnedModelRenderer _irisAnim;
	bool _irisShut;
	GateLook _look;
	ModelRenderer _base;
	readonly List<ModelRenderer> _chevModels = new();
	readonly List<GameObject> _dialParts = new();
	readonly List<GameObject> _incomingParts = new();
	readonly List<ModelRenderer> _symbols = new();
	string _symbolsLit = "";
	Material _symbolOff;
	SkinnedModelRenderer _topAnim;
	bool _topMoved;
	readonly bool[] _shut = new bool[9]; // the film's gate: which of its chevrons are closed
	TimeSince _sparked;
	HorizonSurface _surface;

	const string Mdl = "models/madman07/stargate/";

	// Skins are the MaterialGroups CAP picks with Fire("skin", n): n = 0 is "default", n is "skin<n>" otherwise.
	static GateLook LookFor( GateType type ) => type switch
	{
		GateType.Sg1 => new GateLook { Base = Mdl + "base.vmdl", Ring = Mdl + "ring_sg1.vmdl", Chevron = Mdl + "chevron.vmdl", ChevOn = "skin1" },
		GateType.Infinity => new GateLook { Base = Mdl + "base.vmdl", BaseSkin = "skin1", Ring = Mdl + "ring_sg1.vmdl", RingSkin = "skin1", Chevron = Mdl + "chevron.vmdl", ChevOff = "skin4", ChevOn = "skin5" },
		GateType.Movie => new GateLook { Base = Mdl + "base_movie.vmdl", Ring = Mdl + "ring_sg1.vmdl", Chevron = Mdl + "chevron.vmdl", ChevOff = "skin6", ChevOn = "skin1", TopChevron = Mdl + "chevron_movie.vmdl", TopOff = "skin2", TopOn = "skin1" },
		GateType.Atlantis => new GateLook
		{
			Base = Mdl + "base_atlantis.vmdl", Chevron = Mdl + "chevron.vmdl", ChevOff = "skin2", ChevOn = "skin3",
			DialParts = new[] { "models/zup/stargate/sga_dial_part1.vmdl", "models/zup/stargate/sga_dial_part2.vmdl" },
			IncomingParts = new[] { "models/zup/stargate/sga_incoming_part1.vmdl", "models/zup/stargate/sga_incoming_part2.vmdl" },
		},
		GateType.Tollan => new GateLook { Base = "models/alexalx/stargate_cebt/sgtbase.vmdl", Chevron = "models/alexalx/stargate_cebt/sgtchev.vmdl", ChevOn = "skin1" },
		GateType.Universe => new GateLook { Base = "models/the_sniper_9/universe/stargate/universegate.vmdl", Chevrons = "models/the_sniper_9/universe/stargate/universechevrons.vmdl", SpinWhole = true,
			ChevronsOn = "materials/the_sniper_9/universe/stargate/universechevronon.vmat",
			Symbol = "models/the_sniper_9/universe/stargate/symbolon.vmdl", SymbolOff = "materials/the_sniper_9/universe/stargate/symbols.vmat" },
		// stargate_supergate: 72 segments every 5 degrees, 2375 from the centre; its own horizon
		GateType.Supergate => new GateLook { Segment = "models/iziraider/supergate/segment.vmdl", Horizon = "models/iziraider/supergate/eh.vmdl" },
		GateType.Orlin => new GateLook { Base = "models/iziraider/minigate/minigate.vmdl", ActiveSkin = "skin1", Horizon = "models/sgorlin/stargate_horizon_orlin.vmdl" },
		_ => null,
	};

	// The converted CAP models face +Y with their origin at the ring centre; gates face +X.
	static readonly Rotation ModelToGate = Rotation.FromYaw( -90 );
	GameObject _ring;
	GameObject _horizon;
	GameObject _iris;
	ModelRenderer _irisRenderer;
	ModelRenderer _shieldModel;
	// iris_buble.lua: the Goa'uld shield, two coats of ripples over CAP's dome
	readonly List<ModelRenderer> _bubbles = new();
	float _bubbleSeen;
	// A supergate's 72 arcs, lit one after another
	readonly List<ModelRenderer> _arcs = new();
	float _arcsLit;
	bool _arcsKnown;
	TextRenderer _label;
	string _labelText;

	/// <summary>Placeholder ring colour per gate type.</summary>
	static Color RingColor( GateType type ) => type switch
	{
		GateType.Atlantis => new Color( 0.35f, 0.45f, 0.55f ),
		GateType.Universe => new Color( 0.25f, 0.25f, 0.27f ),
		GateType.Tollan => new Color( 0.7f, 0.7f, 0.72f ),
		GateType.Orlin => new Color( 0.45f, 0.38f, 0.3f ),
		GateType.Supergate => new Color( 0.12f, 0.12f, 0.14f ),
		GateType.Infinity => new Color( 0.5f, 0.42f, 0.35f ),
		_ => new Color( 0.45f, 0.45f, 0.48f ),
	};

	public static StargateVisuals Build( Stargate gate )
	{
		var v = new StargateVisuals();
		v._look = LookFor( gate.Type );
		var look = v._look;
		var box = Model.Load( "models/dev/box.vmdl" );
		var sphere = Model.Load( "models/dev/sphere.vmdl" );
		var r = gate.Radius;
		var mid = (r + gate.InnerRadius) * 0.5f;
		var thickness = r - gate.InnerRadius;

		// Ring: 36 boxes around the circle under one pivot that can spin, each with a collider so the gate is solid.
		v._ring = Child( gate, "ring", gate.LocalCenter, Rotation.Identity );
		var collision = Child( gate, "ring_collision", gate.LocalCenter, Rotation.Identity ); // doesn't spin
		const int segments = 36;
		for ( var i = 0; i < segments; i++ )
		{
			var angle = 360f / segments * i;
			var a = angle.DegreeToRadian();
			var seg = new GameObject( v._ring, true, "segment" ) { NetworkMode = NetworkMode.Never };
			seg.LocalPosition = new Vector3( 0, MathF.Cos( a ), MathF.Sin( a ) ) * mid;
			seg.LocalRotation = Rotation.FromAxis( Vector3.Forward, angle );
			var size = new Vector3( 16, thickness, 2 * MathF.PI * mid / segments * 1.05f );
			// a darker segment every 4 so the spin shows
			var segRenderer = Render( seg, box, size, RingColor( gate.Type ) * (i % 4 == 0 ? 0.7f : 1f) );
			segRenderer.Enabled = look is null;
			// ponytail: the bottom arc has no collider so players can walk in (the ring is 20 thick, above step height);
			// the real gate model brings its own collision.
			if ( angle is >= 240 and <= 300 ) continue;
			var solid = new GameObject( collision, true, "segment" ) { NetworkMode = NetworkMode.Never };
			solid.LocalTransform = seg.LocalTransform;
			solid.Components.Create<BoxCollider>().Scale = box.Bounds.Size; // scaled with the object
		}

		if ( look is not null )
		{
			// Universe: the whole gate turns while dialling. The others: only the symbol ring, when they have one.
			var spinning = look.SpinWhole ? v._ring : null;
			if ( look.Base is not null )
			{
				v._base = Renderer( spinning is null ? AddModel( gate, "gate_model", look.Base ) : AddModelUnder( spinning, "gate_model", look.Base ) );
				SetSkin( v._base, look.BaseSkin );
			}
			if ( look.Symbol is not null )
			{
				// AddSymbols: symbol i comes to the top when the gate has turned by i · 8 degrees
				v._symbolOff = Material.Load( look.SymbolOff );
				for ( var i = 0; i < 45; i++ )
				{
					var sym = new GameObject( v._ring, true, "symbol" ) { NetworkMode = NetworkMode.Never, LocalRotation = Rotation.FromAxis( Vector3.Forward, i * -8 ) * ModelToGate, LocalPosition = Vector3.Forward * 0.05f };
					var mr = sym.Components.Create<ModelRenderer>();
					mr.Model = Model.Load( look.Symbol );
					mr.MaterialOverride = v._symbolOff;
					v._symbols.Add( mr );
				}
			}
			if ( look.Segment is not null )
			{
				for ( var i = 0; i < 72; i++ )
				{
					var rot = Rotation.FromAxis( Vector3.Forward, i * 5 );
					var seg = Child( gate, "segment_model", gate.LocalCenter + Vector3.Forward * 10 + rot * Vector3.Up * 2375, rot * ModelToGate );
					seg.Components.Create<ModelRenderer>().Model = Model.Load( look.Segment );
					var arc = Child( gate, "segment_arc", gate.LocalCenter + Vector3.Forward * 10, Rotation.FromAxis( Vector3.Forward, i * 5 - 2.5f ) * ModelToGate ).Components.Create<ModelRenderer>();
					arc.Model = Model.Load( "models/iziraider/supergate/electric.vmdl" );
					arc.Tint = Color.White.WithAlpha( 0f );
					arc.RenderType = ModelRenderer.ShadowRenderType.Off;
					arc.GameObject.Enabled = false;
					v._arcs.Add( arc );
				}
			}
			if ( look.Ring is not null ) SetSkin( Renderer( AddModelUnder( v._ring, "ring_model", look.Ring ) ), look.RingSkin );
			if ( look.Chevrons is not null ) v._allChevrons = AddModelUnder( v._ring, "chevron_model", look.Chevrons ).Components.Get<ModelRenderer>();
			if ( look.ChevronsOn is not null ) v._allChevronsOn = Material.Load( look.ChevronsOn );
			if ( look.Chevron is not null )
			{
				// CAP places one chevron model per chevron, the same model turned around the gate's forward axis.
				for ( var i = 0; i < ChevronAngles.Length; i++ )
				{
					var top = i == TopChevron && look.TopChevron is not null;
					var chev = Child( gate, "chevron_model", gate.LocalCenter, Rotation.FromAxis( Vector3.Forward, ChevronAngles[i] - 90 ) * ModelToGate );
					// The top one closes on each symbol (Chevron7Animation); the film's gate has all of them move
					var moves = i == TopChevron || gate.Type == GateType.Movie;
					var animated = moves ? chev.Components.Create<SkinnedModelRenderer>() : null;
					ModelRenderer mr = moves ? animated : chev.Components.Create<ModelRenderer>();
					if ( moves ) animated.UseAnimGraph = false;
					if ( i == TopChevron ) v._topAnim = animated;
					mr.Model = Model.Load( top ? look.TopChevron : look.Chevron );
					SetSkin( mr, top ? look.TopOff : look.ChevOff );
					v._chevModels.Add( mr );
				}
			}
			foreach ( var part in look.DialParts ?? Array.Empty<string>() ) { var go = AddModel( gate, "dial_glyphs", part ); go.Enabled = false; v._dialParts.Add( go ); }
			foreach ( var part in look.IncomingParts ?? Array.Empty<string>() ) { var go = AddModel( gate, "incoming_glyphs", part ); go.Enabled = false; v._incomingParts.Add( go ); }
		}

		// Placeholder: the chevrons themselves
		if ( look is null )
		{
			foreach ( var angle in ChevronAngles )
			{
				var chev = Child( gate, "chevron", Polar( gate, angle, r + 4 ) + Vector3.Forward * 4, Rotation.FromAxis( Vector3.Forward, angle ) );
				v._chevrons.Add( Render( chev, box, new Vector3( 10, 14, 12 ), ChevronOff ) );
			}
		}

		// Event horizon: a thin disc with a trigger that sends travellers on.
		var disc = new Vector3( 4, gate.InnerRadius * 2, gate.InnerRadius * 2 );
		v._horizon = Child( gate, "event_horizon", gate.LocalCenter, Rotation.Identity );
		Render( v._horizon, sphere, disc, new Color( 0.35f, 0.6f, 1f, 0.85f ) ).Enabled = look is null;
		if ( look is not null )
		{
			v._horizonModel = AddModel( gate, "horizon_model", look.Horizon );
			// zup's horizon fits the 138-radius gates; shrink it for smaller rings (Tollan). Orlin has its own.
			var size = Renderer( v._horizonModel ).Model.Bounds.Size.z;
			v._horizonModel.LocalScale = MathF.Min( 1f, gate.InnerRadius * 2 / size );
			v._surface = new HorizonSurface( gate, v._horizonModel );
		}
		var trigger = v._horizon.Components.Create<BoxCollider>();
		trigger.Scale = sphere.Bounds.Size * new Vector3( 3, 1, 1 ); // a little deeper than the disc
		trigger.IsTrigger = true;
		v._horizon.Components.Create<EventHorizon>().Gate = gate;
		v._horizon.Enabled = false;

		// Iris: a solid plate just behind the horizon.
		v._iris = Child( gate, "iris", gate.LocalCenter + Vector3.Forward * 3, Rotation.Identity );
		var plate = new Vector3( 2, gate.InnerRadius * 2, gate.InnerRadius * 2 );
		Render( v._iris, sphere, plate, new Color( 0.6f, 0.6f, 0.65f ) );
		v._irisRenderer = v._iris.Components.Get<ModelRenderer>();
		v._irisRenderer.Enabled = look is null;
		if ( look is not null && look.Segment is null ) // supergates have no iris
		{
			// Animated (stargate_iris/modules/iris.lua plays iris_close / iris_open): its rest pose is open, so invisible.
			v._irisModel = Child( gate, "iris_model", gate.LocalCenter, ModelToGate );
			v._irisAnim = v._irisModel.Components.Create<SkinnedModelRenderer>();
			v._irisAnim.UseAnimGraph = false;
			v._irisAnim.Model = Model.Load( "models/zup/stargate/iris.vmdl" );
			v._irisModel.LocalScale = MathF.Min( 1f, gate.Radius / 138f ); // the iris model fits the 138-radius gates
			v._irisModel.Enabled = false;
		}
		if ( look is not null && look.Segment is null )
		{
			foreach ( var coat in new[] { "materials/effects/shielda.vmat", "materials/effects/shieldb.vmat" } )
			{
				var bubble = Child( gate, "iris_bubble", gate.LocalCenter, ModelToGate );
				bubble.LocalScale = gate.Radius / 138f;
				var mr = bubble.Components.Create<ModelRenderer>();
				mr.Model = Model.Load( "models/madman07/shields/goauld_iris.vmdl" );
				mr.MaterialOverride = Material.Load( coat );
				mr.RenderType = ModelRenderer.ShadowRenderType.Off;
				bubble.Enabled = false;
				v._bubbles.Add( mr );
			}
			// sga_shield: the Atlantis gate's blue disc, 214 units across (CAP's goauld_iris draws nothing but its bubble).
			var shield = Child( gate, "iris_shield", gate.LocalCenter, ModelToGate );
			v._shieldModel = shield.Components.Create<ModelRenderer>();
			v._shieldModel.Model = Model.Load( "models/zup/stargate/sga_shield.vmdl" );
			shield.LocalScale = gate.InnerRadius * 2f / 214f;
			shield.Enabled = false;
		}
		v._iris.Components.Create<BoxCollider>().Scale = sphere.Bounds.Size * new Vector3( 1, 0.7f, 0.7f );
		v._iris.Enabled = false;

		// Address display above the gate: what is being dialled, or who is calling (inbound address)
		var label = Child( gate, "address", gate.LocalCenter + Vector3.Up * (r + 20), Rotation.Identity );
		v._label = label.Components.Create<TextRenderer>();
		v._label.Billboard = TextRenderer.BillboardMode.Always;

		return v;
	}

	/// <summary>Something went through the horizon there.</summary>
	public void Touch( Vector3 at ) => _surface?.Touch( at );

	/// <summary>From the middle to chevron <paramref name="index"/> (from 0), in the gate's space.</summary>
	public static Vector3 ChevronDirection( int index )
	{
		var a = ChevronAngles[index].DegreeToRadian();
		return new Vector3( 0, MathF.Cos( a ), MathF.Sin( a ) );
	}

	/// <summary>stargate_movie: a chevron closes when its symbol locks, and only opens again when the gate does.</summary>
	void MoveChevron( int index, bool shut )
	{
		if ( _shut[index] == shut || _chevModels[index] is not SkinnedModelRenderer chevron || !chevron.Enabled ) return;
		_shut[index] = shut;
		chevron.Sequence.Looping = false;
		chevron.Sequence.Name = shut ? "Lock" : "UnLock";
		chevron.Sequence.Time = 0;
	}

	public void Update( Stargate gate )
	{
		var lit = gate.LockedChevrons;
		var resting = gate.State == GateState.Idle && gate.Encoding == "";
		var byHand = resting ? (int)gate.ChevronsByHand : 0;
		for ( var i = 0; i < ChevronAngles.Length; i++ )
		{
			// The top chevron (7) is the master chevron and locks last; 8 and 9 only light on long dials.
			var order = ChevronOrder( i + 1, gate.DialChevrons );
			var on = order > 0 && order <= lit || i == TopChevron && gate.TopEncoding && !gate.ByTheFilm || (byHand & 1 << i) != 0;
			if ( i < _chevrons.Count ) _chevrons[i].Tint = on ? ChevronOn : ChevronOff;
			if ( i < _chevModels.Count )
			{
				if ( gate.Type == GateType.Movie ) MoveChevron( i, on && gate.ByTheFilm );
				var top = i == TopChevron && _look.TopChevron is not null;
				var glows = on && (!gate.ByTheFilm || gate.ChevronLight);
				SetSkin( _chevModels[i], glows ? (top ? _look.TopOn : _look.ChevOn) : (top ? _look.TopOff : _look.ChevOff) );
				// One that was torn off only leaves sparks (stargate_base Sparks)
				var broken = (gate.BrokenChevrons & 1 << i) != 0;
				if ( _chevModels[i].Enabled == broken ) _chevModels[i].Enabled = !broken;
				if ( broken && on && _sparked > 0.12f && Game.Random.Int( 0, 6 ) == 0 )
				{
					_sparked = 0;
					for ( var n = 0; n < 5; n++ ) CapFx.Spark( gate.ChevronSpot( i ), (gate.WorldRotation.Forward + Vector3.Random * 0.8f) * Game.Random.Float( 40f, 140f ), new Color( 1f, 0.8f, 0.45f ), 1.5f, 0.2f, 0.5f );
				}
			}
		}

		// Universe: its chevrons all light when it starts dialling (ChangeSkin 1)
		if ( _allChevronsOn is not null )
		{
			var on = gate.Encoding != "" || gate.State != GateState.Idle && !gate.CalledSlowly || byHand != 0;
			_allChevrons.MaterialOverride = on ? _allChevronsOn : null;
		}

		// Universe: each symbol lights as its chevron locks; a gate that is being called shows none (ChangeSkin)
		if ( _symbols.Count > 0 )
		{
			var typed = gate.State == GateState.Idle ? gate.Encoding : gate.Outbound || gate.InboundSymbols ? gate.DialledAddress : "";
			var symbols = resting && gate.RingLit ? StargateAddress.Symbols + "@#" : typed.Substring( 0, Math.Min( lit, typed.Length ) );
			if ( symbols != _symbolsLit )
			{
				_symbolsLit = symbols;
				foreach ( var mr in _symbols ) mr.MaterialOverride = _symbolOff;
				foreach ( var c in symbols )
				{
					var angle = GateRing.AngleOf( c, true );
					if ( angle >= 0 ) _symbols[(int)(angle / 8f)].MaterialOverride = null; // the model itself is the lit symbol
				}
			}
		}

		// The top chevron slides down on a symbol and back up; long when it locks the address
		if ( _topAnim is not null && _topAnim.Enabled ) // hidden (torn off), it has no sequence
		{
			var closes = !gate.ByTheFilm && (gate.TopEncoding || lit > 0 && lit >= gate.DialChevrons && gate.Outbound);
			if ( closes && !_topMoved )
			{
				_topAnim.Sequence.Looping = false;
				_topAnim.Sequence.Name = gate.TopEncoding ? "LockUnlock" : "LockUnlockLong";
				_topAnim.Sequence.Time = 0;
			}
			_topMoved = closes;
		}

		if ( _look?.ActiveSkin is not null ) SetSkin( _base, gate.IsActive ? _look.ActiveSkin : null );
		var busy = gate.State != GateState.Idle && !gate.CalledSlowly;
		foreach ( var part in _dialParts ) part.Enabled = busy && gate.Outbound;
		foreach ( var part in _incomingParts )
		{
			// Lit dimly while the gate rests, when its owner wants it so (Atlantis Type)
			part.Enabled = busy && !gate.Outbound || resting && gate.RingLit;
			Renderer( part ).Tint = Color.White.WithAlpha( busy ? 1f : 0.4f );
		}

		_horizon.Enabled = gate.HorizonFormed;
		_iris.Enabled = gate.IrisClosed;
		_surface?.Update( gate );
		var energy = gate.IrisKind != IrisKind.Metal;
		if ( _shieldModel is not null ) _shieldModel.GameObject.Enabled = gate.IrisKind == IrisKind.AtlantisShield && gate.IrisClosed;
		if ( _irisModel is not null && energy ) _irisModel.Enabled = false;
		else if ( _irisModel is not null )
		{
			if ( gate.IrisClosed != _irisShut )
			{
				_irisShut = gate.IrisClosed;
				_irisModel.Enabled = true;
				_irisAnim.Sequence.Looping = false;
				_irisAnim.Sequence.Name = _irisShut ? "iris_close" : "iris_open";
			}
			else if ( !_irisShut && _irisModel.Enabled && _irisAnim.Sequence.IsFinished ) _irisModel.Enabled = false;
		}
		var bubbleOn = gate.IrisClosed && gate.IrisKind == IrisKind.GoauldShield;
		if ( bubbleOn || _bubbleSeen > 0f )
		{
			_bubbleSeen = _bubbleSeen.Approach( bubbleOn ? 1f : 0f, Time.Delta / 0.5f );
			var alpha = MathF.Min( 1f, MathF.Sin( _bubbleSeen * MathF.PI * 0.5f ) * 1.3f ) * 140f / 255f;
			foreach ( var b in _bubbles )
			{
				b.GameObject.Enabled = _bubbleSeen > 0f;
				b.Tint = new Color( 200 / 255f, 100 / 255f, 0f, alpha );
			}
		}
		if ( _arcs.Count > 0 ) LightArcs( gate );
		_irisRenderer.Tint = gate.IrisKind == IrisKind.GoauldShield ? new Color( 1f, 0.6f, 0.2f, 0.5f )
			: gate.IrisKind == IrisKind.AtlantisShield ? new Color( 0.5f, 0.8f, 1f, 0.5f ) : new Color( 0.6f, 0.6f, 0.65f );

		if ( gate.RingRotates ) _ring.LocalRotation = Rotation.FromAxis( Vector3.Forward, gate.Ring.Angle % 360f );

		var text = gate.Jammed ? "JAMMED"
			: gate.State == GateState.Idle || gate.DialledAddress == "" || gate.CalledSlowly ? ""
			: (gate.Outbound ? "" : "IN  ") + gate.DialledAddress;
		_label.Enabled = text != "";
		if ( text != _labelText ) _label.TextScope = new TextRendering.Scope( _labelText = text, Color.White, 32 );
	}

	/// <summary>
	/// stargate_supergate LightUp / LightUps: one segment every 0.48 s on a slow dial, every 0.07 s otherwise, each with
	/// sparks; they all go out together.
	/// </summary>
	void LightArcs( Stargate gate )
	{
		var on = gate.State is GateState.Dialling or GateState.Opening or GateState.Open && !gate.CalledSlowly;
		if ( !_arcsKnown ) { _arcsKnown = true; _arcsLit = gate.State == GateState.Open ? _arcs.Count : 0f; }
		var before = (int)_arcsLit;
		_arcsLit = on ? MathF.Min( _arcs.Count, _arcsLit + Time.Delta / (gate.Outbound && !gate.FastDial && gate.State == GateState.Dialling ? 0.48f : 0.07f) ) : 0f;
		var lit = gate.LitSegments = (int)_arcsLit;
		for ( var i = 0; i < _arcs.Count; i++ )
		{
			var alpha = _arcs[i].Tint.a.Approach( i < lit ? 1f : 0f, Time.Delta / 0.2f );
			_arcs[i].Tint = Color.White.WithAlpha( alpha );
			_arcs[i].GameObject.Enabled = alpha > 0f;
		}
		for ( var i = before; i < lit; i++ )
		{
			var at = gate.WorldTransform.PointToWorld( gate.LocalCenter + Rotation.FromAxis( Vector3.Forward, i * 5 ) * Vector3.Up * 2375f );
			for ( var n = 0; n < 4; n++ )
			{
				var points = new List<Vector3> { at + Vector3.Random * 110f };
				for ( var p = 0; p < 4; p++ ) points.Add( points[p] + Vector3.Random * 60f );
				CapFx.Arc( points, new Color( 0.6f, 0.75f, 1f ) * 2f, 8f, 0.35f );
			}
		}
	}

	/// <summary>When chevron <paramref name="chevron"/> locks in a dial of <paramref name="count"/>, or 0 if unused.</summary>
	public static int ChevronOrder( int chevron, int count )
	{
		if ( chevron <= 6 ) return chevron;
		if ( chevron == 7 ) return count;            // master chevron always last
		if ( chevron == 8 ) return count >= 8 ? 7 : 0;
		return count >= 9 ? 8 : 0;                  // chevron 9
	}

	static Vector3 Polar( Stargate gate, float degrees, float radius )
	{
		var a = degrees.DegreeToRadian();
		return gate.LocalCenter + new Vector3( 0, MathF.Cos( a ), MathF.Sin( a ) ) * radius;
	}

	public static GameObject Child( Stargate gate, string name, Vector3 localPos, Rotation localRot )
	{
		var go = new GameObject( gate.GameObject, true, name );
		go.NetworkMode = NetworkMode.Never; // rebuilt locally on every machine
		go.LocalPosition = localPos;
		go.LocalRotation = localRot;
		return go;
	}

	const int TopChevron = 6; // index of the 90-degree chevron in ChevronAngles

	static ModelRenderer Renderer( GameObject go ) => go.Components.Get<ModelRenderer>( true ); // also while it is hidden

	static void SetSkin( ModelRenderer mr, string skin )
	{
		skin ??= "default";
		if ( mr.MaterialGroup != skin ) mr.MaterialGroup = skin;
	}

	/// <summary>A converted CAP model at the ring centre, turned to face the gate's forward.</summary>
	static GameObject AddModel( Stargate gate, string name, string path )
	{
		var go = Child( gate, name, gate.LocalCenter, ModelToGate );
		go.Components.Create<ModelRenderer>().Model = Model.Load( path );
		return go;
	}

	static GameObject AddModelUnder( GameObject parent, string name, string path )
	{
		var go = new GameObject( parent, true, name ) { NetworkMode = NetworkMode.Never, LocalRotation = ModelToGate };
		go.Components.Create<ModelRenderer>().Model = Model.Load( path );
		return go;
	}

	static ModelRenderer Render( GameObject go, Model model, Vector3 size, Color tint )
	{
		var mr = go.Components.Create<ModelRenderer>();
		mr.Model = model;
		mr.Tint = tint;
		var bounds = model.Bounds.Size;
		go.LocalScale = new Vector3( size.x / bounds.x, size.y / bounds.y, size.z / bounds.z );
		return mr;
	}
}

/// <summary>Which converted CAP models make up a gate type, and the skins (material groups) its states use.</summary>
public class GateLook
{
	public string Base, BaseSkin, ActiveSkin;
	public string Ring, RingSkin;                // the symbol ring that turns while dialling
	public string Chevron, ChevOff, ChevOn;      // one model per chevron, turned around the gate
	public string TopChevron, TopOff, TopOn;     // the top chevron, when it differs (movie gate)
	public string ChevronsOn;                    // what those wear when lit
	public string Chevrons;                      // all chevrons in one model (Universe)
	public string Symbol, SymbolOff;             // 45 lit symbol overlays and their unlit material (Universe)
	public string Segment;                       // ring segments (supergate)
	public bool SpinWhole;                       // the whole gate turns (Universe)
	public string[] DialParts, IncomingParts;    // glyph lights shown while dialling out / in (Atlantis)
	public string Horizon = "models/zup/stargate/stargate_horizon.vmdl";
}
