// Engine-free rules for rings and transporters (checked by tools/selftest).
// Sources: reference/cap_lua/lua/entities/ring_base/init.lua (DoRings, ReturnRings, SetRingAddress),
// ring_ring.lua (secondstoarrive = 1), atlantis_transporter/init.lua (FindTransporter).

public static class CapRingRules
{
	public const int RingCount = 5;
	/// <summary>Height between two raised rings (CAP: num = 20).</summary>
	public const float RingSpacing = 20f;
	/// <summary>Seconds a ring takes to reach its place (ring_ring: secondstoarrive = 1).</summary>
	public const float MoveTime = 1f;
	/// <summary>When ring k (0 = lowest) starts rising; the top ring leaves first.</summary>
	static readonly float[] RiseStart = { 3.7f, 3.5f, 3.0f, 2.5f, 2.0f };
	/// <summary>When ring k starts dropping back after the teleport; the lowest goes first.</summary>
	static readonly float[] ReturnStart = { 0.2f, 0.7f, 1.0f, 1.2f, 1.4f };

	/// <summary>Seconds from the dial to the teleport: last ring up (3.7 + 1), then ReadyChecks' 0.3.</summary>
	public const float TeleportAt = 5.0f;
	/// <summary>Seconds from the teleport until the rings are home and usable again (ReturnRings: 3).</summary>
	public const float ReturnTime = 3f;
	/// <summary>Radius of the transported volume, around the ring's centre (DoTeleport: FindInSphere 80).</summary>
	public const float TransportRadius = 80f;

	/// <summary>Where ring <paramref name="ring"/> stops above the base. Ori rings sit one step higher (OriFix).</summary>
	public static float RaisedHeight( int ring, bool ori ) => RingSpacing * (ring + 1 + (ori ? 1 : 0));

	/// <summary>
	/// The same for rings on a ceiling, whose floor is <paramref name="drop"/> below them: they come down to a stack that
	/// ends just above it (DoRings with dir = -1).
	/// </summary>
	public static float DroppedHeight( int ring, float drop, bool ori ) => drop - 110f + RingSpacing * (ring + 1 - (ori ? 1 : 0));

	/// <summary>Centre of the transported volume above the base (EndPos: 50, + 25 for Ori), or below one on a ceiling.</summary>
	public static float CentreHeight( bool ori, float drop = 0f ) => drop > 0f ? drop - 50f : 50f + (ori ? 25f : 0f);

	/// <summary>The tube of a ring lies between these distances from its centre.</summary>
	public const float InnerRadius = 60f, OuterRadius = 80f;
	public const float HalfHeight = 8f;

	/// <summary>Is ring <paramref name="ring"/> on its way, that long into the rise or the return?</summary>
	public static bool Moving( int ring, float t, bool returning )
	{
		var into = t - (returning ? ReturnStart[ring] : RiseStart[ring]);
		return into > 0f && into < MoveTime;
	}

	/// <summary>Height of ring <paramref name="ring"/>, <paramref name="t"/> seconds into the rise or the return.</summary>
	public static float Height( int ring, float t, bool returning, bool ori, float drop = 0f )
	{
		var start = returning ? ReturnStart[ring] : RiseStart[ring];
		var s = Math.Clamp( (t - start) / MoveTime, 0f, 1f );
		s = s * s * (3 - 2 * s); // ease in and out, like ComputeShadowControl's damping
		return (drop > 0f ? DroppedHeight( ring, drop, ori ) : RaisedHeight( ring, ori )) * (returning ? 1 - s : s);
	}

	/// <summary>A random address the 5-key panels can type: three different digits from 1 to 5.</summary>
	public static string RandomAddress( Random random ) =>
		new string( "12345".OrderBy( _ => random.Next() ).Take( 3 ).ToArray() );

	/// <summary>CAP's secret code: dialled from Goa'uld or Ancient rings, it makes the nearest ones of the same kind fire a
	/// laser instead (config: [ring] code, class).</summary>
	public const string LaserCode = "3571";

	/// <summary>Ring addresses are digits only (SetRingAddress: gsub "[^0-9]").</summary>
	public static string CleanAddress( string s ) => new string( (s ?? "").Where( c => char.IsAsciiDigit( c ) ).ToArray() );

	/// <summary>
	/// Whether dialling <paramref name="dialled"/> from a transporter in <paramref name="myGroup"/> reaches one
	/// named <paramref name="name"/>. Groups only separate "local" transporters (TLocal); an empty dial means
	/// "nearest", which skips private transporters.
	/// </summary>
	public static bool TransporterReaches( string dialled, string myGroup, bool myLocal, string name, string group, bool local, bool isPrivate )
	{
		if ( (group ?? "") != (myGroup ?? "") && (myLocal || local) ) return false;
		if ( string.IsNullOrEmpty( dialled ) ) return !isPrivate;
		return name == dialled;
	}
}
