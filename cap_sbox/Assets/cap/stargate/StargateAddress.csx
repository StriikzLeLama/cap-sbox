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
public static class StargateAddress
{
	public const char Origin = '#';
	public const string DefaultGroup = "M@";
	public const string Symbols = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";

	/// <summary>
	/// Uppercases and strips anything that is not an address symbol.
	/// </summary>
	public static string Clean( string s ) =>
		new string( (s ?? "").ToUpperInvariant().Where( c => Symbols.Contains( c ) || c == Origin || c == '@' ).ToArray() );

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
	/// </summary>
	public static bool Reaches( string dialled, string fromGroup, string address, string group )
	{
		if ( string.IsNullOrEmpty( address ) || dialled is null || dialled.Length is < 7 or > 9 ) return false;
		if ( !dialled[..6].All( address.Contains ) ) return false;

		switch ( dialled.Length )
		{
			case 7:
				return dialled[6] == Origin && group == fromGroup;
			case 8:
				return dialled[7] == Origin && group != fromGroup && group.Length == 2 && dialled[6] == group[0];
			case 9:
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
	/// </summary>
	public static string DialStringFor( string fromGroup, string address, string group )
	{
		if ( group == fromGroup ) return address + Origin;
		if ( group.Length == 3 && fromGroup.Length == 2 ) return address + group;
		if ( group.Length == 2 && fromGroup.Length == 3 ) return address + group[..2] + Origin;
		return address + group[0] + Origin;
	}
}
