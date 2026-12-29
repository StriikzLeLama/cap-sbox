// The stargate dial menu: Use on a gate, on a menu DHD or on the dome of an empty DHD (CAP: stargate_base/cl_init.lua,
// stargatemenus.lua). "Dial": address book of the gates this one reaches, an address field, Dial (slow, the ring turns),
// Fast dial (DHD), Nox dial and Close gate. "By hand": the ring is turned and its symbols are taken one after another, as
// CAP lets one do through Wire (wire_lib.lua). "Gate": the gate's own name, address, group and flags, and "Looks": its
// horizon, ring and chevrons (the Stargate tool's and the C menu's options), both for its owner.

public static class CapDialMenu
{
	/// <summary>Opens the menu for <paramref name="gate"/> on this machine. It closes when the player walks away from
	/// the gate, or from <paramref name="from"/> (a remote).</summary>
	public static void Open( CapStargate gate, GameObject from = null )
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
		// The Pegasus and Universe gates have symbols of their own, which only their models show
		var drawn = !gate.IsUniverse && gate.Type != CapGateType.Atlantis;
		window.Keys( CapStargateAddress.Symbols + "@#", drawn, s =>
		{
			if ( address.Contains( s ) ) address = address.Replace( s.ToString(), "" );
			else if ( address.Length < 9 ) address += s;
		}, s => address.Contains( s ) );

		if ( gate.RingRotates )
		{
			window.Tab( "By hand" );
			window.Live( () => ByHand( gate ) );
			window.Buttons( new List<string> { "⟲ Turn", "Stop", "Turn ⟳", "Encode", "Clear" },
				i => { gate.RequestByHand( i == 0 ? "left" : i == 1 ? "stop" : i == 2 ? "right" : i == 3 ? "encode" : "clear" ); } );
			window.Info( "A symbol turns the ring to it. Encode takes the one under the top chevron; the point of origin opens the gate." );
			window.Keys( CapStargateAddress.Symbols + "@#", drawn, s => { gate.RequestByHand( s.ToString() ); }, s => gate.IsValid() && gate.TopSymbol == s );
		}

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
			window.Check( "Only dials, and is only reached, with 9 chevrons", gate.NineOnly, v => { gate.RequestLook( "NineOnly", v ? 1f : 0f, default ); } );
			window.Check( "Stays open after somebody went through", gate.DisableAutoClose, v => { gate.RequestLook( "DisableAutoClose", v ? 1f : 0f, default ); } );
			Looks( window, gate );
		}

		window.AddCommand( "Dial", () => { gate.Dial( address, false ); } );
		window.AddCommand( "Fast dial", () => { gate.Dial( address, true ); } );
		window.AddCommand( "Nox dial", () => { gate.DialQuietly( address ); } );
		window.AddCommand( "Close", () => { gate.Close(); }, true );
		window.AddCommand( "Iris", () => { gate.ToggleIris(); }, true );
	}

	static void Looks( CapWindow window, CapStargate gate )
	{
		Action<string, float> set = ( what, value ) => { gate.RequestLook( what, value, default ); };
		window.Tab( "Looks" );
		if ( !gate.IsSupergate ) window.Choice( "Event horizon", new List<string> { "Its own", "Blue", "Spiral", "White" }, (int)gate.Horizon, i => { set( "Horizon", i ); } );
		window.Tint( "Horizon colour", gate.HorizonColor, c => { gate.RequestLook( "HorizonColor", 0f, c ); } );
		if ( gate.RingRotates )
		{
			window.Choice( "Ring speed", new List<string> { "Very slow", "Slow", "Normal", "Fast", "Very fast" }, (int)gate.RingSpeed + 1, i => { set( "RingSpeed", i - 1 ); } );
			if ( !gate.IsUniverse ) window.Choice( "Point of origin", new List<string> { "Its DHD's", "Earth's", "The other" }, (int)gate.PointOfOrigin, i => { set( "PointOfOrigin", i ); } );
		}
		if ( gate.IsSupergate ) return;
		if ( gate.IsUniverse ) window.Check( "Chevrons lit while it rests", gate.ChevronsByHand > 0f, v => { set( "ChevronsByHand", v ? 511f : 0f ); } );
		else window.Toggles( "Chevrons lit at rest", Enumerable.Range( 1, 9 ).Select( n => n.ToString() ).ToList(), (int)gate.ChevronsByHand, bits => { set( "ChevronsByHand", bits ); } );
		if ( gate.Type is CapGateType.Sg1 or CapGateType.Movie or CapGateType.Infinity )
			window.Check( "SGC: its ring turns for incoming calls", gate.SgcType, v => { set( "SgcType", v ? 1f : 0f ); } );
		if ( gate.Type is CapGateType.Atlantis or CapGateType.Universe )
			window.Check( "Symbols lit while it rests", gate.RingLit, v => { set( "RingLit", v ? 1f : 0f ); } );
		if ( gate.Type == CapGateType.Atlantis ) window.Check( "Shorter slow dial", gate.QuickSlowDial, v => { set( "QuickSlowDial", v ? 1f : 0f ); } );
		if ( gate.IsUniverse ) window.Check( "Symbols light up for incoming calls", gate.InboundSymbols, v => { set( "InboundSymbols", v ? 1f : 0f ); } );
		if ( gate.Type == CapGateType.Movie )
		{
			window.Check( "Chevrons light up", gate.ChevronLight, v => { set( "ChevronLight", v ? 1f : 0f ); } );
			window.Check( "Classic: sounds and opens like the SG-1 gate", gate.Classic, v => { set( "Classic", v ? 1f : 0f ); } );
		}
		if ( gate.BrokenChevrons != 0 ) window.Buttons( new List<string> { "Repair the chevrons" }, i => { set( "BrokenChevrons", 0f ); } );
	}

	static string ByHand( CapStargate gate )
	{
		if ( !gate.IsValid() ) return "";
		var top = gate.TopSymbol;
		var under = top == ' ' ? "nothing" : top == '#' ? "the point of origin" : top.ToString();
		return $"Under the top chevron: {under}   Taken: {(gate.Encoding == "" ? "none" : gate.Encoding)}";
	}

	static string Status( CapStargate gate ) => !gate.IsValid() ? ""
		: gate.Jammed ? "Jammed"
		: gate.State == CapGateState.Idle || gate.CalledSlowly ? $"{gate.Address}  {gate.Group}   {(gate.BrokenChevrons != 0 ? "chevron torn off: it can't dial. Repair it under Looks" : "idle")}"
		: $"{gate.State}  {gate.DialledAddress}  {gate.LockedChevrons}/{gate.DialChevrons}";
}
