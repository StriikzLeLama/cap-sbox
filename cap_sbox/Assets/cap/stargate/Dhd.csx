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
public class Dhd : Component, Component.IPressable
{
	/// <summary>CAP dials these from a menu (mobile_dhd, supergate_dhd, the goa'uld hand DHD prop), not a keypad.</summary>
	public bool UsesMenu => Type is DhdType.Mobile or DhdType.Supergate or DhdType.Goauld;

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) => UsesMenu ? new IPressable.Tooltip( "Dial menu", "dialpad", null ) : null;
	bool IPressable.CanPress( IPressable.Event e ) => UsesMenu && Gate.IsValid();
	bool IPressable.Press( IPressable.Event e )
	{
		if ( !UsesMenu || !Gate.IsValid() ) return false;
		DialMenu.Open( Gate );
		return true;
	}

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

	protected override void OnStart()
	{
		_look = Look;
		if ( UsesMenu ) BuildDisplay( GameObject.GetBounds().Size.z + 20 );
		else if ( _look is not null ) BuildRealDhd();
		else BuildKeypad();
	}

	protected override void OnUpdate()
	{
		var gate = Gate;
		if ( _look is not null ) UpdateRealDhd( gate );
		var text = !gate.IsValid() ? "" // CAP shows nothing without a gate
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
				else if ( Entered != "" )
				{
					// dhd_base LockSound: the big red button (Atlantis: the incoming lock chime)
					CapFx.BroadcastSound( Type == DhdType.Atlantis ? "stargate/chevron_lock_atlantis_incoming.mp3" : "stargate/stargate/dhd/dhd_usual_dial.wav",
						WorldPosition, 1f, Game.Random.Float( 0.97f, 1.03f ) );
					gate.Dial( Entered, fast: true );
				}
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
		// dhd_sg1 ChevSounds / dhd_atlantis PlorkSound, one per symbol.
		CapFx.BroadcastSound( Type == DhdType.Atlantis ? "stargate/dhd_atlantis.mp3"
			: "stargate/dhd/sg1/press.mp3|stargate/dhd/sg1/press_2.mp3|stargate/dhd/sg1/press_3.mp3|stargate/dhd/sg1/press_4.mp3|stargate/dhd/sg1/press_5.mp3|stargate/dhd/sg1/press_6.mp3|stargate/dhd/sg1/press_7.mp3",
			WorldPosition, 0.8f, Game.Random.Float( 0.97f, 1.03f ) );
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

	/// <summary>The real model for this DHD type, or null when it keeps the placeholder keypad (mobile DHD).</summary>
	DhdLook Look => Type switch
	{
		// dhd_*.lua SkinBase (body) and SkinNumber (buttons; +1 lit)
		DhdType.Sg1 => new DhdLook { Model = NewBase, Layout = DhdLayouts.Galaxy, ButtonOn = "skin1" },
		DhdType.Atlantis => new DhdLook { Model = NewBase, Layout = DhdLayouts.Galaxy, BodySkin = "skin1", ButtonOff = "skin2", ButtonOn = "skin3" },
		DhdType.Universe => new DhdLook { Model = NewBase, Layout = DhdLayouts.Galaxy, BodySkin = "skin2", ButtonOff = "skin4", ButtonOn = "skin5" },
		DhdType.Infinity => new DhdLook { Model = NewBase, Layout = DhdLayouts.Galaxy, BodySkin = "skin3", ButtonOff = "skin6", ButtonOn = "skin7" },
		DhdType.Concept => new DhdLook { Model = "models/markjaw/dhd/dhd_base.vmdl", Layout = DhdLayouts.Concept, ButtonOn = "skin1" },
		// dhd_city: a console with touch keys, skin 1 while the gate is active
		DhdType.City => new DhdLook { Model = "models/zsdaniel/atlantis_console/dhd.vmdl", Layout = DhdLayouts.City, ActiveSkin = "skin1" },
		// ponytail: CAP dials the supergate from a menu; here: the "Address to dial" property and the Dial signal.
		_ => null,
	};

	const string NewBase = "models/markjaw/dhd_new/dhd_base.vmdl";

	DhdLook _look;
	ModelRenderer _body;
	readonly List<ModelRenderer> _buttons = new(); // each named after its key

	void BuildRealDhd()
	{
		// The key positions are in the Source frame of the DHD entity; the models are turned back into it.
		var frame = new GameObject( GameObject, true, "dhd_model" ) { NetworkMode = NetworkMode.Never };
		_body = DeviceParts.CapModel( frame, "body", _look.Model, Vector3.Zero, false );
		SetSkin( _body, _look.BodySkin );
		var model = _body.Model;
		frame.LocalPosition = Vector3.Down * model.Bounds.Mins.z; // stand on the floor: CAP's origin is not the model's bottom
		var hull = _body.GameObject.Components.Create<BoxCollider>();
		hull.Center = model.Bounds.Center - Vector3.Up * model.Bounds.Size.z * 0.05f;
		hull.Scale = model.Bounds.Size * new Vector3( 1, 1, 0.9f ); // stop short of the key surface so the keys get the hits

		foreach ( var (key, spot) in _look.Layout )
		{
			if ( spot.Model is not null )
			{
				var button = DeviceParts.CapModel( frame, key, spot.Model, Vector3.Zero, false );
				SetSkin( button, _look.ButtonOff );
				_buttons.Add( button );
			}

			// The pressable spot: a small box on the key.
			var hit = new GameObject( frame, true, "key" ) { NetworkMode = NetworkMode.Never, LocalPosition = spot.Pos };
			hit.Components.Create<BoxCollider>().Scale = key == KeyDial ? new Vector3( 9, 9, 4 ) : new Vector3( 4, 4, 3 );
			Key( hit, key );
		}

		var display = new GameObject( GameObject, true, "display" ) { NetworkMode = NetworkMode.Never, LocalPosition = model.Bounds.Center.WithZ( model.Bounds.Size.z + 24 ) };
		_display = display.Components.Create<TextRenderer>();
		_display.Billboard = TextRenderer.BillboardMode.Always;
		_display.Enabled = false;
	}

	void BuildDisplay( float height )
	{
		var display = new GameObject( GameObject, true, "display" ) { NetworkMode = NetworkMode.Never, LocalPosition = Vector3.Up * height };
		_display = display.Components.Create<TextRenderer>();
		_display.Billboard = TextRenderer.BillboardMode.Always;
		_display.Enabled = false;
	}

	/// <summary>Lights the pressed keys and the dial button while the gate is busy (CAP: button skin + 1).</summary>
	void UpdateRealDhd( Stargate gate )
	{
		var busy = gate.IsValid() && gate.State != GateState.Idle;
		foreach ( var mr in _buttons )
		{
			var key = mr.GameObject.Name;
			var lit = key == KeyDial ? busy : Entered.Contains( key ) || busy && gate.DialledAddress.Contains( key );
			SetSkin( mr, lit ? _look.ButtonOn : _look.ButtonOff );
		}
		if ( _look.ActiveSkin is not null ) SetSkin( _body, busy ? _look.ActiveSkin : _look.BodySkin );
	}

	static void SetSkin( ModelRenderer mr, string skin )
	{
		skin ??= "default";
		if ( mr.MaterialGroup != skin ) mr.MaterialGroup = skin;
	}

	// ponytail: placeholder pedestal, keys and dome from dev models, for the DHD types whose models aren't converted yet.
	// Mobile DHDs are the same keypad scaled down by their prefab.
	void BuildKeypad()
	{
		var box = Model.Load( "models/dev/box.vmdl" );
		var sphere = Model.Load( "models/dev/sphere.vmdl" );
		// ponytail: CAP dials these (Supergate, Goa'uld) from a menu; here the keypad sits on top of the model.
		var model = GameObject.Children.FirstOrDefault( c => c.Name == "model" )?.Components.Get<ModelRenderer>();
		var top = model?.Model is { IsError: false } m ? m.Bounds.Maxs.z : 40f;

		if ( model is null ) // no real model set on the prefab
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

/// <summary>Which CAP model a DHD type shows, its key layout and the skins its states use.</summary>
public class DhdLook
{
	public string Model, BodySkin, ActiveSkin, ButtonOff, ButtonOn;
	public Dictionary<string, DhdKeySpot> Layout;
}
