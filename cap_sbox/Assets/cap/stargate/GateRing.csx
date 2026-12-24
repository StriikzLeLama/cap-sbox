// Engine-free rules for the symbol ring (checked by tools/selftest).
// Sources: stargate_sg1/init.lua (SymbolsLockGroup, ActivateRing, RingTickSG1), stargate_sg1/modules/dialling.lua (slow
// dial timings), stargate_universe/init.lua (SymbolsLockGroup, Rotation).

/// <summary>Where each symbol sits on a gate's ring, and how the ring turns to bring one under the top chevron.</summary>
public static class CapGateRing
{
	/// <summary>From the ring stopping on a symbol to the top chevron closing on it, and to the chevron locking.</summary>
	public const float StopDelay = 0.87f, EncodeDelay = 1.7f;
	/// <summary>From a chevron locking to the top one opening again, and from there to the ring turning again.</summary>
	public const float ReleaseDelay = 0.4f, RestDelay = 0.9f;
	/// <summary>Seconds the ring takes to reach full speed, and to stop.</summary>
	public const float RampTime = 0.75f;

	/// <summary>The Milky Way ring, a symbol every 9 degrees from 0 ('?' and '*' aren't on a DHD).</summary>
	public const string MilkyWay = "?0JKNTR3MBZX*H69IGPL#@QFS1E4AU85OCW72YVD";

	/// <summary>The Universe gate, a symbol every 8 degrees from 0; '.' marks the chevrons.</summary>
	const string Universe = ".ZB9J.QNLMFVKO6.DCWY.#R@S.8APU.T7H5X4IG0.12E3";

	/// <summary>
	/// Which cell of materials/cap/glyphs_sg1.png (8 a row, in the ring's order) draws a symbol, or -1. On screens and
	/// keyboards '#' is the point of origin, as in CAP's glyph font.
	/// </summary>
	public static int Glyph( char symbol ) => symbol == '#' ? 0 : symbol == '?' ? 20 : symbol == '!' ? 1 : MilkyWay.IndexOf( symbol );

	/// <summary>Full speed in degrees per second (func_rotating maxspeed 30; the Universe gate's 1 degree a tick).</summary>
	public static float Speed( bool universe ) => universe ? 66f : 30f;

	/// <summary>
	/// The same for a ring speed mode (CAP "Ring Speed Mode"): -1 very slow, 0 slow, 1 normal, 2 fast, 3 very fast. The
	/// Universe gate only has normal and twice that.
	/// </summary>
	public static float Speed( bool universe, float mode ) => universe ? Speed( true ) * (mode >= 1.5f ? 2f : 1f)
		: mode < -0.5f ? 7.5f : mode < 0.5f ? 15f : mode < 1.5f ? 30f : mode < 2.5f ? 45f : 60f;

	/// <summary>
	/// The symbol under the top chevron when the ring is at <paramref name="angle"/>, or a space between two of them. With
	/// <paramref name="earth"/> the point of origin is the ring's first symbol (SymbolsLockConcept), and the other is '?'.
	/// </summary>
	public static char SymbolAt( float angle, bool universe, bool earth )
	{
		var step = universe ? 8f : 9f;
		var ring = universe ? Universe : MilkyWay;
		var slot = MathF.Round( angle / step );
		if ( MathF.Abs( angle - slot * step ) > 2.5f ) return ' ';
		var symbol = ring[(int)((slot % ring.Length + ring.Length) % ring.Length)];
		if ( earth && !universe ) symbol = symbol == '#' ? '?' : symbol == '?' ? '#' : symbol;
		return symbol == '.' ? ' ' : symbol;
	}

	/// <summary>Ring angle that puts <paramref name="symbol"/> at the top, or -1 if the ring doesn't have it.</summary>
	public static float AngleOf( char symbol, bool universe, bool earth = false )
	{
		if ( earth && !universe && symbol is '#' or '?' ) symbol = symbol == '#' ? '?' : '#';
		var i = (universe ? Universe : MilkyWay).IndexOf( symbol );
		return i < 0 || symbol == '.' ? -1f : i * (universe ? 8f : 9f);
	}

	/// <summary>
	/// The next resting angle (not wrapped) from <paramref name="from"/> turning in <paramref name="direction"/>
	/// (1 or -1) until <paramref name="target"/> degrees comes to the top.
	/// </summary>
	public static float Next( float from, float target, int direction )
	{
		var turn = ((target - from) * direction % 360f + 360f) % 360f;
		if ( turn < 1f ) turn += 360f; // already there: once around, as in CAP
		return from + turn * direction;
	}

	/// <summary>Seconds to turn from one resting angle to another.</summary>
	public static float Seconds( float from, float to, float speed )
	{
		var distance = MathF.Abs( to - from );
		return distance >= speed * RampTime ? distance / speed + RampTime : 2f * MathF.Sqrt( distance * RampTime / speed );
	}

	/// <summary>Where a ring at <paramref name="angle"/> comes to rest if it is told to stop now.</summary>
	public static float Coast( float angle, float velocity, float speed ) =>
		angle + velocity * MathF.Abs( velocity ) * RampTime / (2f * speed);

	/// <summary>
	/// Which dial length lights the chevrons for a half-typed address: the seventh symbol lights chevron 8 and the eighth
	/// chevron 9, unless it is the point of origin, which always takes the top one (OnButtonChevron).
	/// </summary>
	public static int ChevronsFor( string entered ) =>
		entered.Length >= 7 && entered[^1] == '#' || entered.Length >= 9 ? entered.Length : 9;
}

/// <summary>The ring's own movement: it speeds up, turns, and slows down to rest exactly on its goal.</summary>
public sealed class CapRingMotion
{
	public float Angle, Velocity;

	public bool Moving => Velocity != 0f;

	public void Step( float goal, float speed, float dt )
	{
		var left = goal - Angle;
		if ( left == 0f || dt <= 0f ) { Velocity = 0f; return; }
		var acceleration = speed / CapGateRing.RampTime;
		var wanted = MathF.Min( speed, MathF.Sqrt( 2f * acceleration * MathF.Abs( left ) ) ) * MathF.Sign( left );
		var change = acceleration * 1.5f * dt; // a little quicker than the braking curve, so it can follow it
		Velocity += Math.Clamp( wanted - Velocity, -change, change );
		var step = Velocity * dt;
		if ( MathF.Sign( step ) == MathF.Sign( left ) && MathF.Abs( step ) >= MathF.Abs( left ) )
		{
			Angle = goal;
			Velocity = 0f;
		}
		else Angle += step;
	}
}
