// Engine-free energy rules (checked by tools/selftest). Numbers come from CAP's StarGate.CFG defaults
// in reference/cap_lua/lua/entities (zpm_mk3, tampered_zpm, naquadah_generator, naq_gen_mk2,
// naquadah_bottle, transporter). CAP thinks per tick; everything here is per second or per event.

public static class CapEnergyRules
{
	// ---- Capacities, in one energy unit shared by every source --------------------------------------

	/// <summary>zpm_mk3 "capacity" (also the tampered ZPM's).</summary>
	public const double ZpmCapacity = 88_000_000;
	/// <summary>naq_gen_mk1: 12000 naquadah × multiplier 20.</summary>
	public const double NaquadahGeneratorCapacity = 12_000 * 20;
	/// <summary>naq_gen_mk2: 500000 naquadah × multiplier 25.</summary>
	public const double NaquadahGeneratorMk2Capacity = 500_000 * 25;
	/// <summary>naquadah_bottle "capacity".</summary>
	public const double NaquadahBottleCapacity = 30_000;

	/// <summary>
	/// How much of <paramref name="wanted"/> each source gives (in order, from <paramref name="available"/>),
	/// or null when together they don't hold enough (then nothing is taken).
	/// </summary>
	public static double[] Plan( double[] available, double wanted )
	{
		if ( wanted <= 0 ) return new double[available.Length];
		if ( available.Sum( a => Math.Max( a, 0 ) ) < wanted ) return null;

		var take = new double[available.Length];
		for ( var i = 0; i < available.Length && wanted > 0; i++ )
		{
			take[i] = Math.Min( Math.Max( available[i], 0 ), wanted );
			wanted -= take[i];
		}
		return take;
	}

	// ---- naq_gen_mk2 overload (Think runs once a second) --------------------------------------------

	public const int OverloadStart = 60;
	/// <summary>Below this the generator is overloaded and can't be switched off.</summary>
	public const int OverloadThreshold = 6;
	/// <summary>Seconds from overload to the blast (CAP: Countdown).</summary>
	public const int OverloadCountdown = 5;

	/// <summary>
	/// One second of naq_gen_mk2's Detonation counter: it drops while the generator is on and being drawn
	/// from, recovers by 1 when on but idle and by 3 when off.
	/// </summary>
	public static int StepOverload( int detonation, bool on, bool supplying, bool overloaded )
	{
		if ( on && supplying ) return detonation - 1;
		if ( on ) return overloaded || detonation < OverloadThreshold ? detonation : Math.Clamp( detonation + 1, OverloadThreshold, OverloadStart );
		return Math.Clamp( detonation + 3, OverloadThreshold, OverloadStart );
	}

	// ---- tampered_zpm ------------------------------------------------------------------------------

	/// <summary>Seconds a tampered ZPM can stay connected (CAP: the TZPME timer).</summary>
	public const float TamperedFuse = 60f;

	/// <summary>The charge (%) under which a tampered ZPM blows.</summary>
	public const float TamperedCharge = 10f;

	/// <summary>A tampered ZPM blows when it drops under <paramref name="below"/> % while supplying, or after
	/// <paramref name="fuse"/> seconds of it (0: no fuse).</summary>
	public static bool TamperedShouldBlow( double percent, float secondsConnected, float below = TamperedCharge, float fuse = TamperedFuse ) =>
		percent < below || fuse > 0f && secondsConnected >= fuse;

	// ---- transporter (Asgard) ----------------------------------------------------------------------

	/// <summary>Energy to beam <paramref name="count"/> objects <paramref name="distance"/> units (distance/5*num).</summary>
	public static double AsgardBeamCost( float distance, int count ) => distance / 5.0 * count;
}
