// ponytail: placeholder geometry built from engine dev models (box/sphere) until the CAP models are
// converted (see docs/CONVENTIONS.md, "Assets"). Swap Build() for a ModelRenderer on the real gate model.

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
	GameObject _ring;
	GameObject _horizon;
	GameObject _iris;
	ModelRenderer _irisRenderer;
	TextRenderer _label;
	string _labelText;

	/// <summary>Degrees per second the ring turns while dialling.</summary>
	const float RingSpinSpeed = 40f;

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
			Render( seg, box, size, RingColor( gate.Type ) * (i % 4 == 0 ? 0.7f : 1f) );
			// ponytail: the bottom arc has no collider so players can walk in (the ring is 20 thick, above step height);
			// the real gate model brings its own collision.
			if ( angle is >= 240 and <= 300 ) continue;
			var solid = new GameObject( collision, true, "segment" ) { NetworkMode = NetworkMode.Never };
			solid.LocalTransform = seg.LocalTransform;
			solid.Components.Create<BoxCollider>().Scale = box.Bounds.Size; // scaled with the object
		}

		foreach ( var angle in ChevronAngles )
		{
			var chev = Child( gate, "chevron", Polar( gate, angle, r + 4 ) + Vector3.Forward * 4, Rotation.FromAxis( Vector3.Forward, angle ) );
			v._chevrons.Add( Render( chev, box, new Vector3( 10, 14, 12 ), ChevronOff ) );
		}

		// Event horizon: a thin disc with a trigger that sends travellers on.
		var disc = new Vector3( 4, gate.InnerRadius * 2, gate.InnerRadius * 2 );
		v._horizon = Child( gate, "event_horizon", gate.LocalCenter, Rotation.Identity );
		Render( v._horizon, sphere, disc, new Color( 0.35f, 0.6f, 1f, 0.85f ) );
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
		v._iris.Components.Create<BoxCollider>().Scale = sphere.Bounds.Size * new Vector3( 1, 0.7f, 0.7f );
		v._iris.Enabled = false;

		// Address display above the gate: what is being dialled, or who is calling (inbound address)
		var label = Child( gate, "address", gate.LocalCenter + Vector3.Up * (r + 20), Rotation.Identity );
		v._label = label.Components.Create<TextRenderer>();
		v._label.Billboard = TextRenderer.BillboardMode.Always;

		return v;
	}

	public void Update( Stargate gate )
	{
		var lit = gate.LockedChevrons;
		for ( var i = 0; i < _chevrons.Count; i++ )
		{
			// The top chevron (7) is the master chevron and locks last; 8 and 9 only light on long dials.
			var order = ChevronOrder( i + 1, gate.DialChevrons );
			_chevrons[i].Tint = order > 0 && order <= lit ? ChevronOn : ChevronOff;
		}

		_horizon.Enabled = gate.IsActive;
		_iris.Enabled = gate.IrisClosed;
		_irisRenderer.Tint = gate.IrisKind == IrisKind.GoauldShield ? new Color( 1f, 0.6f, 0.2f, 0.5f ) : new Color( 0.6f, 0.6f, 0.65f );

		// The symbol ring turns while dialling with the ring; the Universe gate turns on every dial.
		var spinning = gate.State == GateState.Dialling && gate.RingRotates && (!gate.FastDial || gate.IsUniverse);
		if ( spinning ) _ring.LocalRotation *= Rotation.FromAxis( Vector3.Forward, RingSpinSpeed * Time.Delta );

		var text = gate.Jammed ? "JAMMED"
			: gate.State == GateState.Idle || gate.DialledAddress == "" ? ""
			: (gate.Outbound ? "" : "IN  ") + gate.DialledAddress;
		_label.Enabled = text != "";
		if ( text != _labelText ) _label.TextScope = new TextRendering.Scope( _labelText = text, Color.White, 32 );
	}

	/// <summary>When chevron <paramref name="chevron"/> locks in a dial of <paramref name="count"/>, or 0 if unused.</summary>
	static int ChevronOrder( int chevron, int count )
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

	static GameObject Child( Stargate gate, string name, Vector3 localPos, Rotation localRot )
	{
		var go = new GameObject( gate.GameObject, true, name );
		go.NetworkMode = NetworkMode.Never; // rebuilt locally on every machine
		go.LocalPosition = localPos;
		go.LocalRotation = localRot;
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
