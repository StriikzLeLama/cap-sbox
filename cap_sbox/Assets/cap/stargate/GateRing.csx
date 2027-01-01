// Engine-free rules for the symbol ring (checked by tools/selftest).
// Sources: stargate_sg1/init.lua (SymbolsLockGroup, ActivateRing, RingTickSG1), stargate_sg1/modules/dialling.lua (slow
// dial timings), stargate_universe/init.lua (SymbolsLockGroup, Rotation), stargate_atlantis/init.lua (ChevronLocks, RingLight,
// DialSlowTime) and stargate_atlantis/modules/dialling.lua (the steps of its light).

/// <summary>Where each symbol sits on a gate's ring, and how the ring turns to bring one under the top chevron.</summary>
public static class CapGateRing
{
	/// <summary>From the ring stopping on a symbol to the top chevron closing on it, and to the chevron locking.</summary>
	public const float StopDelay = 0.87f, EncodeDelay = 1.7f;
	/// <summary>From a chevron locking to the top one opening again, and from there to the ring turning again.</summary>
	public const float ReleaseDelay = 0.4f, RestDelay = 0.9f;
	/// <summary>
	/// The Universe gate is quicker: from its chevrons lighting up to the whole gate turning, from it stopping on a symbol to
	/// that one lighting, and from there to it turning again (stargate_universe/modules/dialling.lua).
	/// </summary>
	public const float UniverseWait = 1.4f, UniverseStopDelay = 0.25f, UniverseRestDelay = 0.7f;
	/// <summary>It doesn't look for its symbol in the first 1.3 seconds (RingTickDelay): one nearer than this many degrees takes
	/// another turn.</summary>
	public const float UniverseLeast = 85f;
	/// <summary>In a fast dial it turns once, and is back at its start as the wormhole opens: seconds before that.</summary>
	public const float UniverseRoll = 6.5f;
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
	/// (1 or -1) until <paramref name="target"/> degrees comes to the top, after <paramref name="least"/> degrees or more.
	/// </summary>
	public static float Next( float from, float target, int direction, float least = 1f )
	{
		var turn = ((target - from) * direction % 360f + 360f) % 360f;
		if ( turn < least ) turn += 360f; // already there: once around, as in CAP
		return from + turn * direction;
	}

	/// <summary>Where the Universe gate rests again after a fast dial: back at its start (StopAtStartPos), as far round as it
	/// gets before the wormhole opens, even if it was still on its way back from another dial.</summary>
	public static float Home( float from, float speed ) =>
		MathF.Floor( (from + speed * (UniverseRoll - RampTime - 0.2f)) / 360f ) * 360f;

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

/// <summary>What sends the light over an Atlantis gate's glyphs.</summary>
public enum CapGlyphRun
{
	None,
	/// <summary>A slow dial: once around and more for each chevron.</summary>
	Slow,
	/// <summary>CAP's "Alternative Slow Dial": faster, and without a rest.</summary>
	Quick,
	/// <summary>A DHD's dial, all in seven seconds.</summary>
	Fast,
	/// <summary>A symbol typed on a DHD, and the same in its slow mode.</summary>
	Typed, TypedSlowly,
	/// <summary>A call from elsewhere: the glyphs light one after another, and stay lit.</summary>
	Incoming,
}

/// <summary>
/// The Atlantis gate's ring doesn't turn: a light runs over its 36 glyphs, from one chevron to the next. Places go from 1 to
/// 36, 0 is no light. Orders count the chevrons of a dial as they lock, from 1.
/// </summary>
public static class CapGlyphRing
{
	public const int Glyphs = 36;

	/// <summary>Where chevrons 1 to 9 sit (ChevronLocks); the glyph there stays lit when the chevron locks.</summary>
	static readonly int[] Places = { 4, 8, 12, 24, 28, 32, 36, 16, 20 };

	/// <summary>Which chevron locks at that point of a dial. A call from elsewhere lights them in the order they sit in.</summary>
	public static int Chevron( int order, int count, bool incoming )
	{
		if ( order >= count ) return 7;
		if ( !incoming ) return order <= 6 ? order : order + 1;
		var lower = count - 7; // the two at the bottom come after the third
		return order <= 3 ? order : order <= 3 + lower ? order + 4 : order - lower;
	}

	/// <summary>When chevron <paramref name="chevron"/> lights in a call from elsewhere, or 0 if it doesn't.</summary>
	public static int IncomingOrder( int chevron, int count )
	{
		for ( var order = 1; order <= count; order++ )
			if ( Chevron( order, count, true ) == chevron ) return order;
		return 0;
	}

	/// <summary>How many glyphs the light passes on its way to a chevron.</summary>
	public static int Steps( CapGlyphRun run, int order, int count )
	{
		switch ( run )
		{
			case CapGlyphRun.Slow:
			case CapGlyphRun.Quick:
				if ( order == 7 ) return count == 7 ? 32 : 52;
				if ( order == 8 ) return count == 8 ? 56 : 40;
				return order == 9 ? 56 : order == 4 ? 48 : order is 2 or 6 ? 40 : 32;
			case CapGlyphRun.Fast: return order == 1 ? 14 : count == 9 ? 4 : 10;
			case CapGlyphRun.Typed: return 16;
			case CapGlyphRun.TypedSlowly: return 32;
			case CapGlyphRun.Incoming: return Long( order, count ) ? (count == 7 ? 12 : 8) : 4;
			default: return 0;
		}
	}

	/// <summary>An incoming call has further to go past the chevrons at the bottom that it doesn't use.</summary>
	static bool Long( int order, int count ) => count == 7 && order == 4 || count == 8 && order == 5;

	/// <summary>Seconds on each glyph.</summary>
	static float StepTime( CapGlyphRun run, int order, int count )
	{
		if ( run == CapGlyphRun.Slow ) return 0.07f;
		if ( run == CapGlyphRun.TypedSlowly ) return 0.06f;
		if ( run != CapGlyphRun.Incoming ) return 0.05f;
		return !Long( order, count ) ? 0.155f : count == 7 ? 0.12f : 0.1375f;
	}

	/// <summary>Seconds before the light sets off, after the last chevron or the start.</summary>
	static float Pause( CapGlyphRun run, int order, int count )
	{
		if ( run == CapGlyphRun.Incoming ) return order > 1 ? 0f : FastTime - 0.4f - IncomingTime( count );
		if ( order == 1 ) return 0f;
		return run == CapGlyphRun.Slow ? 0.5f : run == CapGlyphRun.Fast ? 0.4f : 0f;
	}

	/// <summary>A fast dial, and an incoming call, take as long as on every other gate (DialFastTime).</summary>
	const float FastTime = 7f;

	/// <summary>Seconds that an incoming call's light takes for all 36 glyphs.</summary>
	static float IncomingTime( int count )
	{
		var time = 0f;
		for ( var order = 1; order <= count; order++ ) time += Steps( CapGlyphRun.Incoming, order, count ) * StepTime( CapGlyphRun.Incoming, order, count );
		return time;
	}

	/// <summary>Seconds from one chevron (or the start) to the next one locking.</summary>
	public static float Until( CapGlyphRun run, int order, int count ) =>
		Pause( run, order, count ) + Steps( run, order, count ) * StepTime( run, order, count );

	/// <summary>Seconds from the start of a dial to the gate opening (DialSlowTime).</summary>
	public static float Total( CapGlyphRun run, int count )
	{
		if ( run == CapGlyphRun.Slow ) return count == 7 ? 21.33f : count == 8 ? 27.15f : 31.65f;
		if ( run == CapGlyphRun.Quick ) return count == 7 ? 12.8f : count == 8 ? 16.6f : 19.7f;
		return FastTime;
	}

	/// <summary>Where the light is, that long after the last chevron locked (or the dial began).</summary>
	public static int Light( CapGlyphRun run, int order, int count, float since )
	{
		var incoming = run == CapGlyphRun.Incoming;
		if ( run == CapGlyphRun.None || order < 1 ) return 0;
		if ( order > count ) return incoming ? Glyphs : 0;
		var place = Places[Chevron( order, count, incoming ) - 1];
		var steps = Steps( run, order, count );
		var gone = since - Pause( run, order, count );
		var step = gone < 0f ? 0 : (int)(gone / StepTime( run, order, count )) + 1;
		if ( incoming ) return place - steps + Math.Min( step, steps ); // those behind it stay lit
		if ( step == 0 || step > steps ) return 0;
		// It turns back at every chevron; a DHD's dial starts the other way
		var way = order % 2 == 1 ? -1 : 1;
		if ( run == CapGlyphRun.Fast ) way = -way;
		return Wrap( place - way * (steps - step) );
	}

	static int Wrap( int place ) => ((place - 1) % Glyphs + Glyphs) % Glyphs + 1;

	/// <summary>Which body group of the gate lights the glyphs at its locked chevrons (ActivateChevron's "body").</summary>
	public static int LockedGlyphs( int locked, int count )
	{
		if ( locked <= 0 ) return 0;
		if ( locked >= count ) return count <= 7 ? 8 : count == 8 ? 11 : 12;
		return locked <= 6 ? locked + 1 : locked + 2;
	}
}

/// <summary>The light on an Atlantis gate's ring, as this machine shows it: it sets off again each time a chevron locks.</summary>
public sealed class CapGlyphLight
{
	/// <summary>Where it is, or how far a call from elsewhere has lit the ring; 0 is nowhere.</summary>
	public int Place { get; private set; }
	public CapGlyphRun Run { get; private set; }
	int _order;
	float _since;

	public void Step( CapGlyphRun run, int order, int count, float dt )
	{
		if ( run != Run || order != _order )
		{
			Run = run;
			_order = order;
			_since = 0f;
		}
		else _since += dt;
		Place = CapGlyphRing.Light( run, order, count, _since );
	}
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
