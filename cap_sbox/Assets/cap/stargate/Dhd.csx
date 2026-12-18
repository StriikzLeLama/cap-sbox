// Port of CAP's dhd_base and the DHD variants (reference/cap_lua/lua/entities/dhd_base, dhd_sg1, dhd_atlantis,
// dhd_city, dhd_concept, dhd_infinity, dhd_universe, mobile_dhd, supergate_dhd, goauld_dhd_prop) and of the
// address list of the dial menu (reference/cap_lua/lua/stargate/vgui/stargatemenus.lua).
//
// s&box addons can't ship .razor panels, so the dial menu is an in-world keypad: one pressable button per
// symbol on the DHD's top, the dome dials (or closes), and three side keys clear the entry, step through the
// address book (non-private gates this gate can reach; blocked ones are skipped, CAP greys them out) and, on
// the concept DHD, dial a random gate ("*"). A text display shows the entry or the address book line.
// Not ported: chevrons locking on the gate as symbols are pressed (the gate dials the whole entry on DIAL),
// DHD energy and destruction, the goa'uld hand DHD weapon (the prop here is a small mobile DHD).

/// <summary>The CAP DHD classes. Each has a prefab.</summary>
public enum DhdType
{
	Sg1,
	Atlantis,
	City,
	Concept,
	Infinity,
	Universe,
	Mobile,
	Supergate,
	Goauld,
}

/// <summary>
/// Dial Home Device. Press symbols, then the dome to dial; press the dome again to close the wormhole.
/// </summary>
[Title( "DHD" ), Icon( "dialpad" )]
public class Dhd : Component
{
	public const string KeyDial = "DIAL", KeyClear = "CLEAR", KeyBook = "BOOK", KeyRandom = "*";

	/// <summary>The 38 keypad symbols: the address symbols, '@' for group addresses, and the point of origin.</summary>
	public static readonly string Keys = StargateAddress.Symbols + "@" + StargateAddress.Origin;

	[Property, Sync( SyncFlags.FromHost )] public DhdType Type { get; set; }

	/// <summary>Link range; 0 uses the config (dhd range, or mobile_dhd range for mobile ones).</summary>
	[Property] public float RangeOverride { get; set; }

	/// <summary>supergate_dhd links within 6000 units.</summary>
	const float SupergateRange = 6000;

	public float Range => RangeOverride > 0 ? RangeOverride : Type switch
	{
		DhdType.Mobile or DhdType.Goauld => StargateConfig.MobileDhdRange,
		DhdType.Supergate => SupergateRange,
		_ => StargateConfig.DhdRange,
	};

	/// <summary>The address the "Dial" signal dials: 6 symbols then '#', or 8/9 symbols for other groups.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Title( "Address to dial" )]
	public string DialAddress { get; set; } = "";

	/// <summary>Symbols pressed on the keypad so far.</summary>
	[Sync( SyncFlags.FromHost )] public string Entered { get; private set; } = "";

	/// <summary>The address book line being shown, if the last key was BOOK.</summary>
	[Sync( SyncFlags.FromHost )] public string BookLine { get; private set; } = "";

	int _bookIndex = -1;

	/// <summary>The linked gate, the nearest one in range (supergate DHDs only link supergates, and the others never do).</summary>
	public Stargate Gate => Stargate.FindAll( Scene )
		.Where( g => g.IsSupergate == (Type == DhdType.Supergate) && g.WorldPosition.Distance( WorldPosition ) <= Range )
		.OrderBy( g => g.WorldPosition.DistanceSquared( WorldPosition ) )
		.FirstOrDefault();

	[SignalInput( Id = nameof( DialInput ), Default = true ), Title( "Dial" )]
	public void DialInput() => Gate?.Dial( DialAddress, fast: true );

	[SignalInput( Id = nameof( CloseInput ) ), Title( "Close" )]
	public void CloseInput() => Gate?.Close();

	TextRenderer _display;
	string _displayText;

	protected override void OnStart() { if ( Type == DhdType.Sg1 ) BuildRealDhd(); else BuildKeypad(); }

	protected override void OnUpdate()
	{
		var gate = Gate;
		var text = !gate.IsValid() ? "NO GATE"
			: BookLine != "" ? BookLine
			: Entered != "" ? Entered
			: gate.State != GateState.Idle ? gate.State.ToString().ToUpperInvariant()
			: "";
		if ( text == _displayText ) return;
		_displayText = text;
		_display.Enabled = text != "";
		_display.TextScope = new TextRendering.Scope( text, Color.White, 24 );
	}

	/// <summary>A keypad key was pressed: a symbol from <see cref="Keys"/>, or one of the Key* names.</summary>
	public void PressKey( string key )
	{
		if ( !Networking.IsHost ) { RequestPressKey( key ); return; }

		var gate = Gate;
		if ( !gate.IsValid() ) return;
		if ( key != KeyBook ) BookLine = "";

		switch ( key )
		{
			case KeyDial:
				if ( gate.IsActive || gate.State == GateState.Dialling )
				{
					// CAP stargate_dhd_close_incoming: an incoming wormhole may be closed from here too
					if ( gate.Outbound || StargateConfig.DhdCloseIncoming ) gate.Close();
				}
				else if ( Entered != "" ) gate.Dial( Entered, fast: true );
				Entered = "";
				return;

			case KeyClear:
				Entered = "";
				return;

			case KeyBook:
			{
				var book = gate.AddressBook().Where( g => !g.Blocked ).ToList();
				if ( book.Count == 0 ) { BookLine = "NO ADDRESSES"; return; }
				_bookIndex = (_bookIndex + 1) % book.Count;
				var g = book[_bookIndex];
				Entered = gate.DialStringTo( g );
				BookLine = $"{(g.GateName == "" ? "N/A" : g.GateName)}  {Entered}";
				return;
			}

			case KeyRandom:
			{
				// dhd_base PressButton "*": any reachable public gate except supergates and Orlin gates; not from a Universe gate
				if ( gate.IsUniverse || gate.State != GateState.Idle ) return;
				var gates = gate.AddressBook().Where( g => g.Type != GateType.Orlin ).ToList();
				if ( gates.Count == 0 ) return;
				gate.Dial( gate.DialStringTo( gates[Game.Random.Next( gates.Count )] ), fast: true );
				Entered = "";
				return;
			}
		}

		if ( key.Length != 1 || !Keys.Contains( key[0] ) || gate.State != GateState.Idle ) return;
		if ( Entered.Length >= 9 || Entered.Contains( key[0] ) ) return;
		Entered += key;
	}

	[Rpc.Host]
	void RequestPressKey( string key ) => PressKey( key );

	// ---- Keypad (built locally on every machine) -------------------------------------------------

	static Color DomeColor( DhdType type ) => type switch
	{
		DhdType.Atlantis or DhdType.City => new Color( 0.2f, 0.5f, 1f ),
		DhdType.Universe => new Color( 0.9f, 0.9f, 0.95f ),
		DhdType.Supergate => new Color( 0.6f, 0.2f, 1f ),
		DhdType.Mobile or DhdType.Goauld => new Color( 1f, 0.75f, 0.2f ),
		_ => new Color( 0.9f, 0.15f, 0.1f ),
	};

	static Color BaseColor( DhdType type ) => type switch
	{
		DhdType.Atlantis or DhdType.City => new Color( 0.3f, 0.35f, 0.4f ),
		DhdType.Universe or DhdType.Supergate => new Color( 0.15f, 0.15f, 0.17f ),
		DhdType.Mobile or DhdType.Goauld => new Color( 0.55f, 0.45f, 0.25f ),
		_ => new Color( 0.4f, 0.35f, 0.3f ),
	};

	// Where each key of MarkJaw's SG-1 DHD model sits, in Source's frame (dhd_base/shared.lua ChevronPositionsGalaxy),
	// and its button model (dhd_base/init.lua ChevronModel). Keys are CAP's symbols, '0' for CAP's "!".
	static readonly Dictionary<string, DhdKeySpot> RealKeys = new()
	{
		["0"] = new DhdKeySpot { Model = "b33", Pos = new Vector3( -5.9916f, -1.4400f, 52.5765f ) },
		["1"] = new DhdKeySpot { Model = "b34", Pos = new Vector3( -6.4918f, -4.1860f, 52.6422f ) },
		["2"] = new DhdKeySpot { Model = "b35", Pos = new Vector3( -7.6213f, -6.9628f, 53.0274f ) },
		["3"] = new DhdKeySpot { Model = "b36", Pos = new Vector3( -9.6784f, -8.9852f, 53.4759f ) },
		["4"] = new DhdKeySpot { Model = "b37", Pos = new Vector3( -12.1340f, -10.2172f, 53.9685f ) },
		["5"] = new DhdKeySpot { Model = "b38", Pos = new Vector3( -15.1579f, -10.5651f, 54.4846f ) },
		["6"] = new DhdKeySpot { Model = "b20", Pos = new Vector3( -17.9682f, -9.5000f, 55.0545f ) },
		["7"] = new DhdKeySpot { Model = "b21", Pos = new Vector3( -19.8674f, -7.9478f, 55.6510f ) },
		["8"] = new DhdKeySpot { Model = "b22", Pos = new Vector3( -21.7267f, -5.5587f, 55.9205f ) },
		["9"] = new DhdKeySpot { Model = "b23", Pos = new Vector3( -22.7824f, -2.8374f, 55.7549f ) },
		["A"] = new DhdKeySpot { Model = "b24", Pos = new Vector3( -23.0255f, -0.2087f, 55.6288f ) },
		["B"] = new DhdKeySpot { Model = "b25", Pos = new Vector3( -22.2049f, 2.4517f, 55.3056f ) },
		["C"] = new DhdKeySpot { Model = "b26", Pos = new Vector3( -20.6056f, 4.6577f, 54.9203f ) },
		["D"] = new DhdKeySpot { Model = "b27", Pos = new Vector3( -18.2240f, 6.5121f, 54.5925f ) },
		["E"] = new DhdKeySpot { Model = "b28", Pos = new Vector3( -15.2521f, 7.2384f, 54.4391f ) },
		["F"] = new DhdKeySpot { Model = "b29", Pos = new Vector3( -12.3034f, 6.8182f, 54.0971f ) },
		["G"] = new DhdKeySpot { Model = "b30", Pos = new Vector3( -9.6883f, 5.9373f, 53.4027f ) },
		["H"] = new DhdKeySpot { Model = "b31", Pos = new Vector3( -7.4578f, 3.9120f, 52.9060f ) },
		["I"] = new DhdKeySpot { Model = "b32", Pos = new Vector3( -6.1105f, 1.3894f, 52.6246f ) },
		["J"] = new DhdKeySpot { Model = "b14", Pos = new Vector3( -0.3310f, -1.5342f, 49.6508f ) },
		["K"] = new DhdKeySpot { Model = "b15", Pos = new Vector3( -0.9333f, -6.2703f, 49.6297f ) },
		["L"] = new DhdKeySpot { Model = "b16", Pos = new Vector3( -3.1289f, -10.9383f, 50.3840f ) },
		["M"] = new DhdKeySpot { Model = "b17", Pos = new Vector3( -6.8106f, -13.9513f, 51.2794f ) },
		["N"] = new DhdKeySpot { Model = "b18", Pos = new Vector3( -10.9387f, -15.9653f, 52.1221f ) },
		["O"] = new DhdKeySpot { Model = "b19", Pos = new Vector3( -15.4151f, -15.9868f, 53.1347f ) },
		["#"] = new DhdKeySpot { Model = "b1", Pos = new Vector3( -20.3015f, -15.0339f, 53.8717f ) },
		["P"] = new DhdKeySpot { Model = "b2", Pos = new Vector3( -24.1817f, -11.9662f, 54.8636f ) },
		["Q"] = new DhdKeySpot { Model = "b3", Pos = new Vector3( -26.1737f, -7.9137f, 55.6503f ) },
		["R"] = new DhdKeySpot { Model = "b4", Pos = new Vector3( -28.2183f, -3.7876f, 55.5180f ) },
		["S"] = new DhdKeySpot { Model = "b5", Pos = new Vector3( -28.2080f, 0.8877f, 55.3551f ) },
		["T"] = new DhdKeySpot { Model = "b6", Pos = new Vector3( -27.1768f, 5.2839f, 54.8367f ) },
		["U"] = new DhdKeySpot { Model = "b7", Pos = new Vector3( -24.7437f, 9.5472f, 54.0941f ) },
		["V"] = new DhdKeySpot { Model = "b8", Pos = new Vector3( -20.3043f, 11.6017f, 53.7054f ) },
		["W"] = new DhdKeySpot { Model = "b9", Pos = new Vector3( -15.2821f, 12.6006f, 53.2243f ) },
		["X"] = new DhdKeySpot { Model = "b10", Pos = new Vector3( -10.7024f, 12.3530f, 52.2391f ) },
		["Y"] = new DhdKeySpot { Model = "b11", Pos = new Vector3( -6.5012f, 10.6867f, 51.2069f ) },
		["Z"] = new DhdKeySpot { Model = "b12", Pos = new Vector3( -3.0627f, 7.6676f, 50.3809f ) },
		["@"] = new DhdKeySpot { Model = "b13", Pos = new Vector3( -0.8726f, 3.1943f, 49.9209f ) },
		[KeyDial] = new DhdKeySpot { Model = "dialorb", Pos = new Vector3( -15.0280f, -1.5217f, 55.1249f ) },
	};

	// The converted CAP models are Source's frame turned 90 degrees, with their base 6.85 above the origin.
	static readonly Rotation ModelToDhd = Rotation.FromYaw( -90 );

	void BuildRealDhd()
	{
		var frame = new GameObject( GameObject, true, "dhd_model" ) { NetworkMode = NetworkMode.Never, LocalPosition = Vector3.Down * 6.85f };
		var body = new GameObject( frame, true, "body" ) { NetworkMode = NetworkMode.Never, LocalRotation = ModelToDhd };
		var model = Model.Load( "models/markjaw/dhd_new/dhd_base.vmdl" );
		body.Components.Create<ModelRenderer>().Model = model;
		var hull = body.Components.Create<BoxCollider>();
		hull.Center = model.Bounds.Center - Vector3.Up * model.Bounds.Size.z * 0.05f;
		hull.Scale = model.Bounds.Size * new Vector3( 1, 1, 0.9f ); // stop short of the key surface so the keys get the hits

		foreach ( var (key, spot) in RealKeys )
		{
			var button = new GameObject( body, true, "button_" + spot.Model ) { NetworkMode = NetworkMode.Never };
			button.Components.Create<ModelRenderer>().Model = Model.Load( $"models/markjaw/dhd_new/buttons/{spot.Model}.vmdl" );

			// The pressable spot: a small box on the key, in the Source frame the positions come from.
			var hit = new GameObject( frame, true, "key" ) { NetworkMode = NetworkMode.Never, LocalPosition = spot.Pos };
			hit.Components.Create<BoxCollider>().Scale = key == KeyDial ? new Vector3( 9, 9, 4 ) : new Vector3( 4, 4, 3 );
			Key( hit, key );
		}

		var display = new GameObject( GameObject, true, "display" ) { NetworkMode = NetworkMode.Never, LocalPosition = new Vector3( -15, 0, 80 ) };
		_display = display.Components.Create<TextRenderer>();
		_display.Billboard = TextRenderer.BillboardMode.Always;
		_display.Enabled = false;
	}

	// ponytail: placeholder pedestal, keys and dome from dev models, for the DHD types whose models aren't converted yet.
	// Mobile DHDs are the same keypad scaled down by their prefab.
	void BuildKeypad()
	{
		var box = Model.Load( "models/dev/box.vmdl" );
		var sphere = Model.Load( "models/dev/sphere.vmdl" );
		const float top = 40;

		if ( Components.Get<ModelRenderer>() is null ) // no real model set on the prefab
			Part( "pedestal", box, new Vector3( 0, 0, top / 2 ), new Vector3( 60, 60, top ), BaseColor( Type ), true );

		// Two rings of 19 keys around the dome, as on a DHD
		for ( var i = 0; i < Keys.Length; i++ )
		{
			var outer = i < 19;
			var angle = (outer ? i : i - 19) * MathF.PI * 2 / 19;
			var r = outer ? 25f : 17f;
			var pos = new Vector3( MathF.Cos( angle ) * r, MathF.Sin( angle ) * r, top + 1 );
			Key( Part( "key", box, pos, new Vector3( 5, 5, 2 ), new Color( 0.75f, 0.7f, 0.6f ), true ), Keys[i].ToString() );
		}

		Key( Part( "dome", sphere, new Vector3( 0, 0, top + 3 ), new Vector3( 16, 16, 8 ), DomeColor( Type ), true ), KeyDial );

		// Side keys on the front face (+X)
		Key( Part( "clear", box, new Vector3( 31, -12, top - 8 ), new Vector3( 2, 8, 5 ), new Color( 0.6f, 0.2f, 0.2f ), true ), KeyClear );
		Key( Part( "book", box, new Vector3( 31, 0, top - 8 ), new Vector3( 2, 8, 5 ), new Color( 0.2f, 0.4f, 0.7f ), true ), KeyBook );
		if ( Type == DhdType.Concept )
			Key( Part( "random", box, new Vector3( 31, 12, top - 8 ), new Vector3( 2, 8, 5 ), new Color( 0.7f, 0.6f, 0.2f ), true ), KeyRandom );

		var display = new GameObject( GameObject, true, "display" ) { NetworkMode = NetworkMode.Never, LocalPosition = new Vector3( 0, 0, top + 24 ) };
		_display = display.Components.Create<TextRenderer>();
		_display.Billboard = TextRenderer.BillboardMode.Always;
		_display.Enabled = false;
	}

	void Key( GameObject go, string key )
	{
		var button = go.Components.Create<DhdButton>();
		button.Dhd = this;
		button.Key = key;
	}

	GameObject Part( string name, Model model, Vector3 pos, Vector3 size, Color tint, bool solid )
	{
		var go = new GameObject( GameObject, true, name ) { NetworkMode = NetworkMode.Never, LocalPosition = pos };
		var mr = go.Components.Create<ModelRenderer>();
		mr.Model = model;
		mr.Tint = tint;
		go.LocalScale = size / model.Bounds.Size;
		if ( solid ) go.Components.Create<BoxCollider>().Scale = model.Bounds.Size;
		return go;
	}
}

/// <summary>One key of a DHD keypad. Built locally by <see cref="Dhd"/>; pressing it sends the key to the host.</summary>
[Hide]
public sealed class DhdButton : Component, Component.IPressable
{
	public Dhd Dhd { get; set; }
	public string Key { get; set; }

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e )
	{
		if ( !Dhd.IsValid() ) return null;
		var gate = Dhd.Gate;
		if ( !gate.IsValid() ) return new IPressable.Tooltip( "No stargate in range", "link_off", null );
		return Key switch
		{
			Dhd.KeyDial => gate.State != GateState.Idle
				? new IPressable.Tooltip( "Close wormhole", "close", null )
				: new IPressable.Tooltip( Dhd.Entered == "" ? "Enter an address first" : $"Dial {Dhd.Entered}", "dialpad", null ),
			Dhd.KeyClear => new IPressable.Tooltip( "Clear", "backspace", null ),
			Dhd.KeyBook => new IPressable.Tooltip( "Address book (next)", "menu_book", null ),
			Dhd.KeyRandom => new IPressable.Tooltip( "Dial a random gate", "casino", null ),
			_ => new IPressable.Tooltip( Key == "#" ? "# (point of origin)" : Key, "radio_button_unchecked", null ),
		};
	}

	bool IPressable.CanPress( IPressable.Event e ) => Dhd.IsValid();

	bool IPressable.Press( IPressable.Event e )
	{
		Dhd.PressKey( Key );
		return true;
	}
}

/// <summary>A key of the real DHD model: its button model and where it sits.</summary>
public class DhdKeySpot
{
	public string Model;
	public Vector3 Pos;
}
