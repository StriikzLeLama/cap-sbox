// Port of CAP's address rules (reference/cap_lua/lua/entities/stargate_base/modules/lib.lua:
// SetGateAddress, CheckAddress, CheckGroup, FindGate). Group system only; CAP's legacy
// "galaxy" system (FindGateGalaxy) is not ported.
//
// Address: 6 distinct symbols from A-Z / 0-9. '#' is the point of origin and is never part of an address.
// Group:   2 characters for Milky Way / Pegasus style gates (default "M@"), 3 for Universe gates.
// Dialling string (what a DHD sends):
//   7 chevrons: ABCDEF#            same group
//   8 chevrons: ABCDEF + G1 + #    other 2-char group, G1 = its first character
//   9 chevrons: ABCDEF + G1 G2 G3  a 3-char (Universe) group, or ABCDEF + G1 G2 + # for a 2-char group from a 3-char one

/// <summary>
/// Address and group validation, and the rule deciding whether a dialled string reaches a gate.
/// </summary>
public static class CapStargateAddress
{
	public const char Origin = '#';
	public const string DefaultGroup = "M@";
	/// <summary>CAP's secret address (lib.lua ScrAddress): only the ring gives its symbols, one by one, with Earth's point of
	/// origin; it leads to no gate (see Elsewhere.csx).</summary>
	public const string Secret = "H5C?W#3E*";

	/// <summary>Is <paramref name="symbol"/>, taken from the ring after <paramref name="typed"/>, the next one of the secret address? (CheckWireSymbol)</summary>
	public static bool IsSecretSoFar( string typed, char symbol ) => typed.Length < Secret.Length && Secret.StartsWith( typed ) && Secret[typed.Length] == symbol;
	public const string Symbols = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";

	/// <summary>
	/// Uppercases and strips anything that is not an address symbol.
	/// </summary>
	public static string Clean( string s ) =>
		new string( (s ?? "").ToUpperInvariant().Where( c => Symbols.Contains( c ) || c == Origin || c == '@' ).ToArray() );

	/// <summary>What was typed, with the point of origin added when it was left out (stargate_base SetAddress).</summary>
	public static string Complete( string dialled )
	{
		dialled = Clean( dialled );
		return dialled.Length == 6 || dialled.Length == 7 && dialled[6] != Origin ? dialled + Origin : dialled;
	}

	/// <summary>
	/// Six distinct symbols that don't use the group's characters (CheckAddress). Empty is allowed (unaddressed gate).
	/// </summary>
	public static bool IsValidAddress( string address, string group )
	{
		if ( string.IsNullOrEmpty( address ) ) return true;
		if ( address.Length != 6 ) return false;
		if ( address.Any( c => !Symbols.Contains( c ) ) ) return false;
		if ( address.Distinct().Count() != 6 ) return false;
		return !address.Any( (group ?? "").Contains );
	}

	/// <summary>
	/// 2 or 3 distinct characters, none of them in the address (CheckGroup).
	/// </summary>
	public static bool IsValidGroup( string group, string address )
	{
		if ( string.IsNullOrEmpty( group ) || group.Length is < 2 or > 3 ) return false;
		if ( group.Distinct().Count() != group.Length ) return false;
		return !(address ?? "").Any( c => group.Contains( c ) );
	}

	/// <summary>
	/// Does dialling <paramref name="dialled"/> from a gate in <paramref name="fromGroup"/> reach
	/// a gate with <paramref name="address"/>/<paramref name="group"/>? Mirrors FindGate's three cases.
	/// CAP matches the first six symbols in any order, so this does too.
	/// <paramref name="isLocal"/>: either gate is "local" (CAP GetLocale), so only 7-chevron dials work.
	/// <paramref name="fromUniverse"/>: dialling from a Universe gate, which reaches gates within
	/// <paramref name="universeRange"/> (0 = anywhere) with 7 chevrons whatever their group, and 3-symbol
	/// groups beyond that range with 8 (CAP: stargate_sgu_find_range).
	/// </summary>
	public static bool Reaches( string dialled, string fromGroup, string address, string group,
		bool isLocal = false, bool fromUniverse = false, float distance = 0, float universeRange = 0 )
	{
		if ( string.IsNullOrEmpty( address ) || dialled is null || dialled.Length is < 7 or > 9 ) return false;
		if ( !dialled[..6].All( address.Contains ) ) return false;
		var bothUniverse = group.Length == 3 && fromGroup.Length == 3;

		switch ( dialled.Length )
		{
			case 7:
				if ( dialled[6] != Origin ) return false;
				if ( !fromUniverse ) return group == fromGroup;
				return universeRange <= 0 || bothUniverse && distance <= universeRange;
			case 8:
				if ( isLocal || dialled[7] != Origin || dialled[6] != group[0] ) return false;
				return fromGroup.Length == 2 && group.Length == 2 && group != fromGroup
					|| universeRange > 0 && bothUniverse && distance > universeRange;
			case 9:
				if ( isLocal ) return false;
				if ( group.Length == 3 && fromGroup.Length == 2 )
					return dialled[6] == group[0] && dialled[7] == group[1] && dialled[8] == group[2];
				if ( group.Length == 2 && fromGroup.Length == 3 )
					return dialled[6] == group[0] && dialled[7] == group[1] && dialled[8] == Origin;
				return false;
		}
		return false;
	}

	/// <summary>
	/// The string a gate in <paramref name="fromGroup"/> dials to reach <paramref name="address"/>/<paramref name="group"/>.
	/// Parameters as in <see cref="Reaches"/>. The result may not reach the gate at all (e.g. a local one):
	/// check it with <see cref="Reaches"/>.
	/// </summary>
	public static string DialStringFor( string fromGroup, string address, string group,
		bool fromUniverse = false, float distance = 0, float universeRange = 0 )
	{
		var bothUniverse = group.Length == 3 && fromGroup.Length == 3;
		if ( fromUniverse && (universeRange <= 0 || bothUniverse && distance <= universeRange) ) return address + Origin;
		if ( group == fromGroup && !fromUniverse ) return address + Origin;
		if ( bothUniverse ) return address + group[0] + Origin;
		if ( group.Length == 3 && fromGroup.Length == 2 ) return address + group;
		if ( group.Length == 2 && fromGroup.Length == 3 ) return address + group[..2] + Origin;
		return address + group[0] + Origin;
	}

	/// <summary>
	/// What an incoming gate shows as dialled-in (CAP stargate_show_inbound_address):
	/// mode 0 never, 1 unless the caller is private, 2 always.
	/// </summary>
	public static string InboundDisplay( int mode, bool callerPrivate, string dialString ) =>
		mode >= 2 || mode == 1 && !callerPrivate ? dialString : "";
}

/// <summary>
/// The iris computer's code list (reference/cap_lua/lua/entities/iris_computer.lua). Codes are digits 1-9
/// (CAP strips anything else); the list is written "code=description; code=description".
/// </summary>
public static class CapIrisCodes
{
	public static string Clean( string code ) => new string( (code ?? "").Where( c => c is >= '1' and <= '9' ).ToArray() );

	public static Dictionary<string, string> Parse( string list )
	{
		var codes = new Dictionary<string, string>();
		foreach ( var entry in (list ?? "").Split( ';', ',', '\n' ) )
		{
			var parts = entry.Split( '=', 2 );
			var code = Clean( parts[0] );
			if ( code != "" ) codes[code] = parts.Length > 1 ? parts[1].Trim() : "";
		}
		return codes;
	}

	/// <summary>The list as <see cref="Parse"/> reads it.</summary>
	public static string Write( Dictionary<string, string> codes ) =>
		string.Join( "; ", codes.Select( c => $"{c.Key}={new string( c.Value.Where( x => x is not (';' or ',' or '\n') ).ToArray() )}" ) );
}
