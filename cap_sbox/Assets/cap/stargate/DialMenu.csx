// The stargate dial menu: Use on a gate, on a menu DHD or on the dome of an empty DHD (CAP: stargate_base/cl_init.lua,
// stargatemenus.lua). "Dial": address book of the gates this one reaches, an address field, Dial (slow, the ring turns),
// Fast dial (DHD) and Close gate. "Gate": the gate's own name, address, group and flags, for its owner.
// Not ported: CAP's Nox dial mode.

public static class DialMenu
{
	/// <summary>Opens the menu for <paramref name="gate"/> on this machine. It closes when the player walks away from
	/// the gate, or from <paramref name="from"/> (a remote).</summary>
	public static void Open( Stargate gate, GameObject from = null )
	{
		var book = gate.AddressBook().ToList();
		var address = "";
		var window = CapWindow.Open( gate.GateName == "" ? "Stargate" : gate.GateName, from ?? gate.GameObject );
		window.Tab( "Dial" );
		window.Live( () => Status( gate ) );
		if ( book.Count == 0 ) window.Info( "No gate in the address book." );
		else window.Pick( book.Select( g => $"{(g.GateName == "" ? "N/A" : g.GateName)}    {(g.Blocked ? "blocked" : gate.DialStringTo( g ))}" ).ToList(),
			i => { if ( book[i].IsValid() && !book[i].Blocked ) address = gate.DialStringTo( book[i] ); } );
		window.Text( "Address", "", v => { address = v; }, () => address, () => { gate.Dial( address, false ); } );

		if ( CapFind.OwnedBy( gate.GameObject, Connection.Local ) )
		{
			var name = gate.GateName;
			var own = gate.Address;
			var group = gate.Group;
			var isPrivate = gate.Private;
			var blocked = gate.Blocked;
			var local = gate.Local;
			Action send = () => { gate.RequestSettings( name, own, group, isPrivate, blocked, local ); };
			window.Tab( "Gate" );
			window.Text( "Name", name, v => { name = v; send(); } );
			window.Text( "Address", own, v => { own = v; send(); } );
			window.Text( "Group", group, v => { group = v; send(); } );
			window.Live( () => gate.IsValid() ? $"In use: {gate.Address} in {gate.Group}" : "" );
			window.Info( "Six different symbols, none of them in the group. Groups: M@ Milky Way, P@ Pegasus, U@# Universe, O@ Ori..." );
			window.Check( "Private: not in address books, and it doesn't say who is calling", isPrivate, v => { isPrivate = v; send(); } );
			window.Check( "Blocked: listed, but can't be picked", blocked, v => { blocked = v; send(); } );
			window.Check( "Local: only 7-chevron dials", local, v => { local = v; send(); } );
		}

		window.AddCommand( "Dial", () => { gate.Dial( address, false ); } );
		window.AddCommand( "Fast dial", () => { gate.Dial( address, true ); } );
		window.AddCommand( "Close gate", () => { gate.Close(); }, true );
		window.AddCommand( "Iris", () => { gate.ToggleIris(); }, true );
	}

	static string Status( Stargate gate ) => !gate.IsValid() ? ""
		: gate.Jammed ? "Jammed"
		: gate.State == GateState.Idle || gate.CalledSlowly ? $"{gate.Address}  {gate.Group}   idle"
		: $"{gate.State}  {gate.DialledAddress}  {gate.LockedChevrons}/{gate.DialChevrons}";
}
