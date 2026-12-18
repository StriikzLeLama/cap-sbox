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
	GameObject _horizon;
	GameObject _iris;

	public static StargateVisuals Build( Stargate gate )
	{
		var v = new StargateVisuals();
		var box = Model.Load( "models/dev/box.vmdl" );
		var sphere = Model.Load( "models/dev/sphere.vmdl" );
		var r = gate.Radius;
		var mid = (r + gate.InnerRadius) * 0.5f;
		var thickness = r - gate.InnerRadius;

		// Ring: 36 boxes around the circle, each with a collider so the gate is solid.
		const int segments = 36;
		for ( var i = 0; i < segments; i++ )
		{
			var angle = 360f / segments * i;
			var seg = Child( gate, "ring", Polar( gate, angle, mid ), Rotation.FromAxis( Vector3.Forward, angle ) );
			var size = new Vector3( 16, thickness, 2 * MathF.PI * mid / segments * 1.05f );
			Render( seg, box, size, new Color( 0.45f, 0.45f, 0.48f ) );
			seg.Components.Create<BoxCollider>().Scale = box.Bounds.Size; // scaled with the object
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
		v._iris.Components.Create<BoxCollider>().Scale = sphere.Bounds.Size * new Vector3( 1, 0.7f, 0.7f );
		v._iris.Enabled = false;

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
