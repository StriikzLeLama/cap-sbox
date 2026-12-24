// The shapes of CAP's shield bubbles (entities/shield_core_buble/modules/sphere.lua, box.lua, atlantis.lua) as
// formulas instead of point clouds, all in the bubble's own frame, for semi-axes `size`.
// Atlantis: CAP's dome, 200 units per semi-axis: an ellipsoid (279, 279, 144) centred 64 up, cut flat at 0.

/// <summary>Shape of a <see cref="CapShield"/> bubble.</summary>
public enum CapShieldShape { Sphere, Box, Atlantis }

/// <summary>What a bubble is showing: nothing, going up, taking a hit or going down.</summary>
public enum CapShieldFlash { None, On, Hit, Off }

public static class CapShieldRules
{
	static readonly Vector3 DomeCentre = new( 0, 0, 0.32f );
	static readonly Vector3 DomeAxes = new( 1.395f, 1.395f, 0.72f );

	/// <summary>The point everything is pushed away from.</summary>
	public static Vector3 Centre( CapShieldShape shape, Vector3 size ) => shape == CapShieldShape.Atlantis ? DomeCentre * size : Vector3.Zero;

	/// <summary>Radius of a sphere at the bubble's origin that holds the whole bubble.</summary>
	public static float Extent( CapShieldShape shape, Vector3 size )
	{
		var max = MathF.Max( size.x, MathF.Max( size.y, size.z ) );
		return shape == CapShieldShape.Sphere ? max : shape == CapShieldShape.Box ? size.Length : max * DomeAxes.x;
	}

	/// <summary>0 at the centre, 1 on the bubble, growing outwards.</summary>
	public static float Depth( CapShieldShape shape, Vector3 p, Vector3 size )
	{
		var q = p / size;
		if ( shape == CapShieldShape.Box ) return MathF.Max( MathF.Abs( q.x ), MathF.Max( MathF.Abs( q.y ), MathF.Abs( q.z ) ) );
		if ( shape == CapShieldShape.Sphere ) return q.Length;
		return MathF.Max( ((q - DomeCentre) / DomeAxes).Length, 1f - q.z / DomeCentre.z );
	}

	/// <summary>Outward direction of the bubble at <paramref name="p"/>, a point on it.</summary>
	public static Vector3 Normal( CapShieldShape shape, Vector3 p, Vector3 size )
	{
		var q = p / size;
		if ( shape == CapShieldShape.Box )
		{
			var a = new Vector3( MathF.Abs( q.x ), MathF.Abs( q.y ), MathF.Abs( q.z ) );
			if ( a.x >= a.y && a.x >= a.z ) return new Vector3( MathF.Sign( q.x ), 0, 0 );
			return a.y >= a.z ? new Vector3( 0, MathF.Sign( q.y ), 0 ) : new Vector3( 0, 0, MathF.Sign( q.z ) );
		}
		if ( shape == CapShieldShape.Sphere ) return (q / size).Normal;
		var d = (q - DomeCentre) / DomeAxes;
		if ( 1f - q.z / DomeCentre.z > d.Length ) return Vector3.Down;
		return (d / DomeAxes / size).Normal;
	}

	/// <summary>
	/// Where the segment a → b enters and leaves the bubble, as fractions of it (the enter one is negative when
	/// <paramref name="a"/> is inside). False when it misses.
	/// </summary>
	public static bool Cross( CapShieldShape shape, Vector3 a, Vector3 b, Vector3 size, out float enter, out float leave )
	{
		enter = float.MinValue;
		leave = float.MaxValue;
		var p = a / size;
		var d = (b - a) / size;
		if ( shape == CapShieldShape.Box )
		{
			Slab( p.x, d.x, -1f, 1f, ref enter, ref leave );
			Slab( p.y, d.y, -1f, 1f, ref enter, ref leave );
			Slab( p.z, d.z, -1f, 1f, ref enter, ref leave );
		}
		else
		{
			if ( shape == CapShieldShape.Atlantis )
			{
				Slab( p.z, d.z, 0f, 100f, ref enter, ref leave );
				p = (p - DomeCentre) / DomeAxes;
				d /= DomeAxes;
			}
			var aa = d.LengthSquared;
			if ( aa < 1e-12f ) return false;
			var half = p.Dot( d );
			var disc = half * half - aa * (p.LengthSquared - 1f);
			if ( disc < 0f ) return false;
			var root = MathF.Sqrt( disc );
			enter = MathF.Max( enter, (-half - root) / aa );
			leave = MathF.Min( leave, (-half + root) / aa );
		}
		return enter < leave && leave > 0f && enter < 1f;
	}

	static void Slab( float p, float d, float min, float max, ref float enter, ref float leave )
	{
		if ( MathF.Abs( d ) < 1e-9f )
		{
			if ( p < min || p > max ) leave = float.MinValue;
			return;
		}
		var t0 = (min - p) / d;
		var t1 = (max - p) / d;
		enter = MathF.Max( enter, MathF.Min( t0, t1 ) );
		leave = MathF.Min( leave, MathF.Max( t0, t1 ) );
	}

	/// <summary>Strength level -5..5 -> n (CAP SetMultiplier): how much harder to break...</summary>
	public static float StrengthMultiplier( float level ) => level > 0 ? level + 1f : MathF.Pow( 1f / (1f - level), 1.5f );

	/// <summary>...and how much slower to regenerate.</summary>
	public static float RegenDivisor( float level ) => level > 0 ? MathF.Pow( level + 1f, 1.5f ) : 1f / (1f - level);

	/// <summary>
	/// Energy a raised shield uses every half second: its surface over 200000, times e^(1.3 n) for the strength
	/// (shield_generator.lua Status: ConsumeAmmount, ExtraConsume).
	/// </summary>
	public static double Upkeep( float radius, float level )
	{
		var n = level > 0 ? level + 1f : 1f / (1f - level);
		return Math.Ceiling( radius * radius * Math.PI * 4 / 200000.0 ) * Math.Exp( Math.Clamp( n * 1.3, 0.2, 600 ) );
	}
}
