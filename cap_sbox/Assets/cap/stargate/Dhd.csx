// Port of CAP's dhd_base and the DHD variants (reference/cap_lua/lua/entities/dhd_base, dhd_sg1, dhd_atlantis,
// dhd_city, dhd_concept, dhd_infinity, dhd_universe, mobile_dhd, supergate_dhd, goauld_dhd_prop) and of the
// address list of the dial menu (reference/cap_lua/lua/stargate/vgui/stargatemenus.lua).
//
// Each key of the model is a pressable spot. A symbol lights its key and a chevron on the gate (Stargate.Encode),
// pressing it again takes it back, the dome opens the wormhole at once, closes it, or shows the dial menu when nothing is
// typed. The concept DHD and the city one have a "*" key that dials a random gate, the city one also an iris key.
// Not ported: DHD energy and destruction, buttons mode, locking a DHD to one gate.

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

	public const string KeyDial = "DIAL", KeyRandom = "*", KeyIris = "IRIS";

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
		if ( _look is null ) BuildDisplay( GameObject.GetBounds().Size.z + 20 );
		else BuildRealDhd();
	}

	protected override void OnUpdate()
	{
		var gate = Gate;
		if ( _look is not null ) UpdateRealDhd( gate );
		var text = !gate.IsValid() ? "" // CAP shows nothing without a gate
			: gate.Encoding != "" ? gate.Encoding
			: gate.State != GateState.Idle && !gate.CalledSlowly ? gate.State.ToString().ToUpperInvariant()
			: "";
		if ( text == _displayText ) return;
		_displayText = text;
		_display.Enabled = text != "";
		_display.TextScope = new TextRendering.Scope( text, Color.White, 24 );
	}

	// dhd_*.lua PlorkSound / ChevSounds, one per symbol, and LockSound for the dome
	string KeySound => Type switch
	{
		DhdType.Atlantis or DhdType.City => "stargate/dhd_atlantis.mp3",
		DhdType.Universe => "stargate/universe/chevron.mp3",
		_ => "stargate/dhd/sg1/press.mp3|stargate/dhd/sg1/press_2.mp3|stargate/dhd/sg1/press_3.mp3|stargate/dhd/sg1/press_4.mp3|stargate/dhd/sg1/press_5.mp3|stargate/dhd/sg1/press_6.mp3|stargate/dhd/sg1/press_7.mp3",
	};

	string DomeSound => Type switch
	{
		DhdType.Atlantis or DhdType.City => "stargate/chevron_lock_atlantis_incoming.mp3",
		DhdType.Universe => "",
		_ => "stargate/stargate/dhd/dhd_usual_dial.wav",
	};

	/// <summary>A key was pressed: a symbol from <see cref="Keys"/>, or one of the Key* names (dhd_base PressButton).</summary>
	public void PressKey( string key )
	{
		if ( !Networking.IsHost ) { RequestPressKey( key ); return; }

		var gate = Gate;
		if ( !gate.IsValid() ) return;
		var typed = gate.Encoding;

		switch ( key )
		{
			case KeyIris:
				gate.ToggleIris();
				return;

			case KeyDial:
				if ( gate.State != GateState.Idle )
				{
					// CAP stargate_dhd_close_incoming: an incoming wormhole may be closed from here too
					if ( gate.Outbound || StargateConfig.DhdCloseIncoming ) gate.Close();
				}
				else if ( typed.Length < 6 ) gate.Encode( "" );
				else
				{
					if ( gate.FindTarget( StargateAddress.Complete( typed ) ).IsValid() ) CapFx.BroadcastSound( DomeSound, WorldPosition, 1f, Game.Random.Float( 0.97f, 1.03f ) );
					gate.DialEncoded( typed );
				}
				return;

			case KeyRandom:
			{
				// dhd_base PressButton "*": any reachable public gate except supergates and Orlin gates; not from a Universe gate
				if ( gate.IsUniverse || gate.State != GateState.Idle || typed != "" ) return;
				var gates = gate.AddressBook().Where( g => g.Type != GateType.Orlin ).ToList();
				if ( gates.Count > 0 ) gate.Dial( gate.DialStringTo( gates[Game.Random.Next( gates.Count )] ), fast: true );
				return;
			}
		}

		if ( key.Length != 1 || !Keys.Contains( key[0] ) || gate.State != GateState.Idle || gate.Jammed ) return;
		var complete = typed.EndsWith( StargateAddress.Origin );
		if ( typed.Contains( key[0] ) )
		{
			// Pressed again: taken back. Once the point of origin is in, only that one can be.
			if ( !complete || key[0] == StargateAddress.Origin ) gate.Encode( typed.Replace( key, "" ) );
			return;
		}
		if ( complete || typed.Length >= (gate.Local ? 7 : 9) || key[0] == StargateAddress.Origin && typed.Length is < 6 or > 8 ) return;
		if ( gate.Local && typed.Length == 6 && key[0] != StargateAddress.Origin ) return;
		gate.Encode( typed + key );
		CapFx.BroadcastSound( KeySound, WorldPosition, 0.8f, Game.Random.Float( 0.97f, 1.03f ) );
	}

	[Rpc.Host]
	void RequestPressKey( string key ) => PressKey( key );

	// ---- Model and keys (built locally on every machine) -----------------------------------------

	/// <summary>The model and keys of this DHD type, or null for those dialled from a menu.</summary>
	DhdLook Look => Type switch
	{
		// dhd_*.lua SkinBase (body) and SkinNumber (buttons; +1 lit)
		DhdType.Sg1 => new DhdLook { Model = NewBase, Layout = DhdLayouts.Galaxy, ButtonOn = "skin1" },
		DhdType.Atlantis => new DhdLook { Model = NewBase, Layout = DhdLayouts.Galaxy, BodySkin = "skin1", ButtonOff = "skin2", ButtonOn = "skin3" },
		DhdType.Universe => new DhdLook { Model = NewBase, Layout = DhdLayouts.Galaxy, BodySkin = "skin2", ButtonOff = "skin4", ButtonOn = "skin5" },
		DhdType.Infinity => new DhdLook { Model = NewBase, Layout = DhdLayouts.Galaxy, BodySkin = "skin3", ButtonOff = "skin6", ButtonOn = "skin7" },
		DhdType.Concept => new DhdLook { Model = "models/markjaw/dhd/dhd_base.vmdl", Layout = DhdLayouts.Concept, ButtonOn = "skin1" },
		// dhd_city: a console that lights up when someone is near (LightThink)
		DhdType.City => new DhdLook { Model = "models/zsdaniel/atlantis_console/dhd.vmdl", Layout = DhdLayouts.City, NearSkin = "skin1", ButtonOn = "skin1", KeysInBody = true },
		_ => null,
	};

	const string NewBase = "models/markjaw/dhd_new/dhd_base.vmdl";

	DhdLook _look;
	ModelRenderer _body;
	readonly List<ModelRenderer> _buttons = new(); // each named after its key
	TimeSince _nearCheck;

	void BuildRealDhd()
	{
		// The key positions are in the Source frame of the DHD entity; the models are turned back into it.
		var frame = new GameObject( GameObject, true, "dhd_model" ) { NetworkMode = NetworkMode.Never };
		_body = DeviceParts.CapModel( frame, "body", _look.Model, Vector3.Zero, false );
		SetSkin( _body, _look.BodySkin );
		var model = _body.Model;
		frame.LocalPosition = Vector3.Down * model.Bounds.Mins.z; // stand on the floor: CAP's origin is not the model's bottom
		_body.GameObject.Components.Create<ModelCollider>().Model = model; // the key boxes stick out of it, so they get the hits

		foreach ( var (key, spot) in _look.Layout )
		{
			if ( spot.Model is not null )
			{
				var button = DeviceParts.CapModel( frame, key, spot.Model, _look.KeysInBody ? Vector3.Up * 0.05f : Vector3.Zero, false );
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
		_display.Scale = 0.1f;
		_display.Enabled = false;
	}

	void BuildDisplay( float height )
	{
		var display = new GameObject( GameObject, true, "display" ) { NetworkMode = NetworkMode.Never, LocalPosition = Vector3.Up * height };
		_display = display.Components.Create<TextRenderer>();
		_display.Billboard = TextRenderer.BillboardMode.Always;
		_display.Scale = 0.1f;
		_display.Enabled = false;
	}

	/// <summary>Lights the pressed keys and the dial button while the gate is busy (CAP: button skin + 1).</summary>
	void UpdateRealDhd( Stargate gate )
	{
		var busy = gate.IsValid() && gate.State != GateState.Idle && !gate.CalledSlowly;
		var symbols = !gate.IsValid() ? "" : busy ? gate.DialledAddress : gate.Encoding;
		// A dial lights the keys one by one, with the chevrons
		if ( busy && gate.State == GateState.Dialling ) symbols = symbols.Substring( 0, Math.Min( gate.LockedChevrons, symbols.Length ) );
		foreach ( var mr in _buttons )
		{
			var key = mr.GameObject.Name;
			var lit = key == KeyDial ? busy : symbols.Contains( key );
			SetSkin( mr, lit ? _look.ButtonOn : _look.ButtonOff );
			if ( _look.KeysInBody )
			{
				mr.Enabled = lit;
				mr.Tint = new Color( 0.25f, 0.7f, 1f ); // its lit skin barely shows in daylight
			}
		}
		if ( _look.NearSkin is null || _nearCheck < 0.5f ) return;
		_nearCheck = 0;
		var near = Scene.GetAllComponents<Player>().Any( p => p.WorldPosition.DistanceSquared( WorldPosition ) < 300f * 300f );
		SetSkin( _body, near ? _look.NearSkin : _look.BodySkin );
	}

	static void SetSkin( ModelRenderer mr, string skin )
	{
		skin ??= "default";
		if ( mr.MaterialGroup != skin ) mr.MaterialGroup = skin;
	}

	void Key( GameObject go, string key )
	{
		var button = go.Components.Create<DhdButton>();
		button.Dhd = this;
		button.Key = key;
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
				: new IPressable.Tooltip( gate.Encoding == "" ? "Dial menu" : $"Dial {gate.Encoding}", "dialpad", null ),
			Dhd.KeyIris => new IPressable.Tooltip( gate.IrisClosed ? "Open iris" : "Close iris", "security", null ),
			Dhd.KeyRandom => new IPressable.Tooltip( "Dial a random gate", "casino", null ),
			_ => new IPressable.Tooltip( Key == "#" ? "# (point of origin)" : Key, "radio_button_unchecked", null ),
		};
	}

	bool IPressable.CanPress( IPressable.Event e ) => Dhd.IsValid();

	bool IPressable.Press( IPressable.Event e )
	{
		var gate = Dhd.Gate;
		if ( Key == Dhd.KeyDial && gate.IsValid() && gate.State == GateState.Idle && gate.Encoding == "" ) DialMenu.Open( gate );
		else Dhd.PressKey( Key );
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
	public string Model, BodySkin, NearSkin, ButtonOff, ButtonOn;
	/// <summary>The body model has the keys too: the key models only show when lit, a hair above it.</summary>
	public bool KeysInBody;
	public Dictionary<string, DhdKeySpot> Layout;
}
