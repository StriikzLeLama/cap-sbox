// Port of CAP's dhd_base and the DHD variants (reference/cap_lua/lua/entities/dhd_base, dhd_sg1, dhd_atlantis,
// dhd_city, dhd_concept, dhd_infinity, dhd_universe, mobile_dhd, supergate_dhd, goauld_dhd_prop) and of the
// address list of the dial menu (reference/cap_lua/lua/stargate/vgui/stargatemenus.lua).
//
// Each key of the model is a pressable spot. A symbol lights its key and a chevron on the gate (Stargate.Encode),
// pressing it again takes it back, the dome opens the wormhole at once, closes it, or shows the dial menu when nothing is
// typed. The concept DHD and the city one have a "*" key that dials a random gate, the city one also an iris key.
// Blasts hurt it, make its gate flicker and in the end break it open: a gate without a working DHD keeps fluttering and
// drops its wormhole now and then (OnTakeDamage, DestroyEffect). Alt + Use opens its options: CAP's Wire inputs.
// Not ported: DHD energy, which CAP only asks for with a resource mod.

/// <summary>The CAP DHD classes. Each has a prefab.</summary>
public enum CapDhdType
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
public class CapDhd : CapDevice, Component.IPressable
{
	/// <summary>CAP dials these from a menu (mobile_dhd, supergate_dhd, the goa'uld hand DHD prop), not a keypad.</summary>
	public bool UsesMenu => Type is CapDhdType.Mobile or CapDhdType.Supergate or CapDhdType.Goauld;

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) => UsesMenu ? new IPressable.Tooltip( "Dial menu", "dialpad", Hint )
		: Broken ? new IPressable.Tooltip( "Broken DHD", "broken_image", Hint ) : null;
	bool IPressable.CanPress( IPressable.Event e ) => UsesMenu && Gate.IsValid() || Hint is not null && (Broken || Input.Down( "walk" ));
	bool IPressable.Press( IPressable.Event e )
	{
		if ( Asked( "DHD" ) || !UsesMenu || !Gate.IsValid() ) return true;
		CapDialMenu.Open( Gate );
		return true;
	}

	public const string KeyDial = "DIAL", KeyRandom = "*", KeyIris = "IRIS";

	/// <summary>The 38 keypad symbols: the address symbols, '@' for group addresses, and the point of origin.</summary>
	public static readonly string Keys = CapStargateAddress.Symbols + "@" + CapStargateAddress.Origin;

	[Property, Sync( SyncFlags.FromHost )] public CapDhdType Type { get; set; }

	/// <summary>Link range; 0 uses the config (dhd range, or mobile_dhd range for mobile ones).</summary>
	[Property] public float RangeOverride { get; set; }

	/// <summary>supergate_dhd links within 6000 units.</summary>
	const float SupergateRange = 6000;

	public float Range => RangeOverride > 0 ? RangeOverride : Type switch
	{
		CapDhdType.Mobile or CapDhdType.Goauld => CapStargateConfig.MobileDhdRange,
		CapDhdType.Supergate => SupergateRange,
		_ => CapStargateConfig.DhdRange,
	};

	/// <summary>The address the "Dial" signal dials: 6 symbols then '#', or 8/9 symbols for other groups.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Title( "Address to dial" )]
	public string DialAddress { get; set; } = "";

	/// <summary>
	/// The linked gate: the one it is locked to, or the nearest in range that no other DHD is locked to (supergate DHDs only
	/// link supergates, and the others never do). None while it is off or only a keyboard.
	/// </summary>
	public CapStargate Gate
	{
		get
		{
			if ( TurnedOff || ButtonsOnly ) return null;
			if ( LockedGate.IsValid() ) return LockedGate;
			var others = Scene.GetAllComponents<CapDhd>().Where( d => d != this && d.LockedGate.IsValid() ).Select( d => d.LockedGate ).ToList();
			return CapStargate.FindAll( Scene )
				.Where( g => g.IsSupergate == (Type == CapDhdType.Supergate) && g.WorldPosition.Distance( WorldPosition ) <= Range && !others.Contains( g ) )
				.OrderBy( g => g.WorldPosition.DistanceSquared( WorldPosition ) )
				.FirstOrDefault();
		}
	}

	// ---- Options (CreateWireInputs) ----------------------------------------------------------------

	/// <summary>The only gate it serves, and nobody else's then (CAP "Lock to Gate").</summary>
	[Sync( SyncFlags.FromHost )] public CapStargate LockedGate { get; private set; }

	[Property, Sync( SyncFlags.FromHost ), ClientEditable, SignalInput, Title( "Disable DHD" )]
	public bool TurnedOff { get; set; }

	/// <summary>Only a keyboard: its keys light up and are told to the wires, no gate hears of it (CAP "Buttons Mode").</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, SignalInput, Title( "Buttons Mode" )]
	public bool ButtonsOnly { get; set; }

	[Property, Sync( SyncFlags.FromHost ), ClientEditable, SignalInput, Title( "Lock Buttons" )]
	public bool KeysLocked { get; set; }

	[Property, Sync( SyncFlags.FromHost ), ClientEditable, SignalInput, Title( "Lock Main Button" )]
	public bool MainLocked { get; set; }

	[Property, Sync( SyncFlags.FromHost ), ClientEditable, SignalInput, Title( "Disable DHD Sound" )]
	public bool Silent { get; set; }

	/// <summary>Its keys don't tell which letter they are.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, SignalInput, Title( "Hide Letters" )]
	public bool HideLetters { get; set; }

	/// <summary>The gate's ring doesn't turn while symbols are typed here. On an Atlantis gate the light takes its time to each
	/// symbol instead (CAP "Slow Mode").</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, SignalInput, Title( "Disable Ring Rotation / Slow Mode" )]
	public bool RingStays { get; set; }

	[Property, Sync( SyncFlags.FromHost ), ClientEditable, SignalInput, Title( "Disable Iris Toggle" )]
	public bool NoIris { get; set; }

	/// <summary>The character code of the last key pressed, 0 when one is taken back.</summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog( Default = true ), Title( "Pressed Button" )]
	public SignalOutput KeySignal { get; set; } = new();

	/// <summary>How many of its keys are lit.</summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog, Title( "Pressed Buttons" )]
	public SignalOutput CountSignal { get; set; } = new();

	[SignalInput( Id = nameof( LockInput ) ), Title( "Lock To Gate" )]
	public void LockInput( bool locked )
	{
		if ( !Networking.IsHost || locked == LockedGate.IsValid() ) return;
		LockedGate = locked ? Gate : null;
	}

	/// <summary>Presses a key by its character code, as from a keyboard: Enter for the dome, Backspace takes the last back.</summary>
	[SignalInput( Id = nameof( CodeInput ) ), Title( "Press Button" )]
	public void CodeInput( float code )
	{
		if ( !Networking.IsHost || code < 1f ) return;
		var key = char.ToUpperInvariant( (char)code );
		if ( key is '\n' or '\r' ) PressKey( KeyDial );
		else if ( key == '*' ) PressKey( KeyRandom );
		else if ( key != '\b' ) PressKey( key.ToString() );
		else if ( Gate is { State: not CapGateState.Idle } ) PressKey( KeyDial );
		else if ( Gate is { } gate && gate.Encoding != "" ) PressKey( gate.Encoding.Substring( gate.Encoding.Length - 1 ) );
	}

	public override void Settings( CapSettings s )
	{
		s.Flag( LockedGate.IsValid() ? $"Only for {(LockedGate.GateName == "" ? "its gate" : LockedGate.GateName)}, and nobody else's" : "Only for the gate it has now, and nobody else's", LockedGate.IsValid(), LockInput );
		s.Flag( "Turned off", TurnedOff, v => TurnedOff = v );
		s.Flag( "Only buttons: they light up and tell the wires", ButtonsOnly, v => { ButtonsOnly = v; Pressed = ""; } );
		s.Flag( "Buttons locked", KeysLocked, v => KeysLocked = v );
		s.Flag( "Main button locked", MainLocked, v => MainLocked = v );
		s.Flag( "No sound", Silent, v => Silent = v );
		s.Flag( "No letters on its keys", HideLetters, v => HideLetters = v );
		s.Flag( Pegasus ? "Slow mode: the light takes its time to each symbol" : "The gate's ring stays still while dialling here", RingStays, v => RingStays = v );
		if ( Type == CapDhdType.City ) s.Flag( "No iris key", NoIris, v => NoIris = v );
		s.Word( "Address for the wires", DialAddress, v => DialAddress = CapStargateAddress.Clean( v ) );
		if ( Broken ) s.Window?.AddCommand( "Repair it", RequestRepair );
	}

	// ---- Damage ------------------------------------------------------------------------------------

	/// <summary>dhd_base Healthh, of which a blast takes a quarter of its damage; the concept and city ones don't break.</summary>
	const float FullHealth = 500f;
	const string OpenModel = "models/markjaw/dhd_new/dhd_open.vmdl";
	bool CanBreak => !UsesMenu && Type is not (CapDhdType.Concept or CapDhdType.City);

	/// <summary>It was blown open: no more dialling from it.</summary>
	[Sync( SyncFlags.FromHost )] public bool Broken { get; private set; }
	float _health = FullHealth;
	bool _shownBroken;
	TimeUntil _nextFlutter, _nextDrop;

	/// <summary>Host: a blast makes the gate flutter, and in the end breaks the DHD.</summary>
	void TakeBlast( float damage )
	{
		var gate = Gate;
		if ( gate.IsValid() )
		{
			gate.Flicker( damage <= 30f ? 0.5f : damage <= 60f ? 1f : 1.5f );
			if ( Broken && damage > 100f ) gate.Close();
		}
		if ( Broken || !CanBreak ) return;
		_health -= damage * 0.25f;
		if ( _health >= 1f ) return;
		Broken = true;
		_nextDrop = 40f;
		if ( gate.IsValid() && gate.State == CapGateState.Idle && gate.Encoding != "" ) gate.Encode( "" );
		CapDeviceParts.Explode( GameObject, WorldPosition + Vector3.Up * 40f, 150f, 40f );
	}

	/// <summary>Host: with no other DHD to steady it, the gate flutters and loses its wormhole every 40 seconds.</summary>
	void LeaveGateAlone()
	{
		if ( !_nextFlutter ) return;
		_nextFlutter = Game.Random.Float( 0.8f, 2f );
		var gate = Gate;
		if ( !gate.IsValid() || Scene.GetAllComponents<CapDhd>().Any( d => d != this && !d.Broken && d.Gate == gate ) ) { _nextDrop = 40f; return; }
		gate.Flicker();
		if ( !_nextDrop ) return;
		_nextDrop = 40f;
		gate.Close();
	}

	[Rpc.Host]
	void RequestRepair()
	{
		if ( !CapFind.OwnedBy( GameObject, Rpc.Caller ) ) return;
		_health = FullHealth;
		Broken = false;
	}

	[SignalInput( Id = nameof( DialInput ), Default = true ), Title( "Dial" )]
	public void DialInput() { if ( !Broken ) Gate?.Dial( DialAddress, fast: true ); }

	[SignalInput( Id = nameof( CloseInput ) ), Title( "Close" )]
	public void CloseInput() => Gate?.Close();

	TextRenderer _display;
	string _displayText;

	protected override void OnStart()
	{
		_look = Look;
		if ( _look is null ) BuildDisplay( GameObject.GetBounds().Size.z + 20 );
		else BuildRealDhd();
		if ( !UsesMenu ) CapHull.Add( GameObject, d => { if ( d.Tags.Contains( DamageTags.Explosion ) ) TakeBlast( d.Damage ); } );
	}

	protected override void OnUpdate()
	{
		if ( Broken && Networking.IsHost ) LeaveGateAlone();
		var gate = Broken ? null : Gate;
		if ( _look is not null ) UpdateRealDhd( gate );
		var text = ButtonsOnly ? Pressed.Replace( "!", " DIAL" )
			: !gate.IsValid() ? "" // CAP shows nothing without a gate
			: gate.Encoding != "" ? gate.Encoding
			: gate.State != CapGateState.Idle && !gate.CalledSlowly ? gate.State.ToString().ToUpperInvariant()
			: "";
		if ( text == _displayText ) return;
		_displayText = text;
		_display.Enabled = text != "";
		_display.TextScope = new TextRendering.Scope( text, Color.White, 24 );
	}

	// dhd_*.lua PlorkSound / ChevSounds, one per symbol, and LockSound for the dome
	string KeySound => Type switch
	{
		CapDhdType.Atlantis or CapDhdType.City => "stargate/dhd_atlantis.mp3",
		CapDhdType.Universe => "stargate/universe/chevron.mp3",
		_ => "stargate/dhd/sg1/press.mp3|stargate/dhd/sg1/press_2.mp3|stargate/dhd/sg1/press_3.mp3|stargate/dhd/sg1/press_4.mp3|stargate/dhd/sg1/press_5.mp3|stargate/dhd/sg1/press_6.mp3|stargate/dhd/sg1/press_7.mp3",
	};

	bool Pegasus => Type is CapDhdType.Atlantis or CapDhdType.City;

	string DomeSound => Type switch
	{
		CapDhdType.Atlantis or CapDhdType.City => "stargate/chevron_lock_atlantis_incoming.mp3",
		CapDhdType.Universe => "",
		_ => "stargate/stargate/dhd/dhd_usual_dial.wav",
	};

	/// <summary>A key was pressed: a symbol from <see cref="Keys"/>, or one of the Key* names (dhd_base PressButton).</summary>
	public void PressKey( string key )
	{
		if ( !Networking.IsHost ) { RequestPressKey( key ); return; }
		if ( Broken || (key == KeyDial ? MainLocked : KeysLocked && key != KeyIris) ) return;
		if ( ButtonsOnly ) { TogglePressed( key ); return; }

		var gate = Gate;
		if ( !gate.IsValid() ) return;
		var typed = gate.Encoding;
		if ( !_busy && gate.State == CapGateState.Idle && key != KeyIris ) return;
		var slowly = RingStays && gate.Type == CapGateType.Atlantis;

		switch ( key )
		{
			case KeyIris:
				if ( !NoIris ) gate.ToggleIris();
				return;

			case KeyDial:
				if ( gate.State != CapGateState.Idle )
				{
					// CAP stargate_dhd_close_incoming: an incoming wormhole may be closed from here too
					if ( gate.Outbound || CapStargateConfig.DhdCloseIncoming ) gate.Close();
				}
				else if ( typed.Length < 6 ) gate.Encode( "" );
				else if ( Type == CapDhdType.City && typed.Length < 9 && !typed.EndsWith( CapStargateAddress.Origin ) )
				{
					// It has no key for the point of origin: the main one adds it, then opens the gate
					gate.Encode( typed + CapStargateAddress.Origin, RingStays );
					if ( !Silent && !RingStays ) CapFx.BroadcastSound( KeySound, WorldPosition, 0.8f, Game.Random.Float( 0.97f, 1.03f ) );
					_busy = slowly ? 2.9f : 1.6f;
					_ = DialSoon( gate, gate.Encoding, slowly ? 2.5f : 1.2f );
				}
				else
				{
					if ( gate.FindTarget( CapStargateAddress.Complete( typed ) ).IsValid() && !Silent ) CapFx.BroadcastSound( DomeSound, WorldPosition, 1f, Game.Random.Float( 0.97f, 1.03f ) );
					gate.DialEncoded( typed );
				}
				return;

			case KeyRandom:
			{
				// dhd_base PressButton "*": any reachable public gate except supergates and Orlin gates; not from a Universe gate
				if ( gate.IsUniverse || gate.State != CapGateState.Idle || typed != "" ) return;
				var gates = gate.AddressBook().Where( g => g.Type != CapGateType.Orlin ).ToList();
				if ( gates.Count > 0 ) gate.Dial( gate.DialStringTo( gates[Game.Random.Next( gates.Count )] ), fast: true );
				return;
			}
		}

		if ( key.Length != 1 || !Keys.Contains( key[0] ) || gate.State != CapGateState.Idle || gate.Jammed ) return;
		var complete = typed.EndsWith( CapStargateAddress.Origin );
		if ( typed.Contains( key[0] ) )
		{
			// Pressed again: taken back. Once the point of origin is in, only that one can be.
			if ( complete && key[0] != CapStargateAddress.Origin ) return;
			gate.Encode( typed.Replace( key, "" ) );
			Tell( "", typed.Length - 1 );
			return;
		}
		if ( complete || typed.Length >= (gate.Local ? 7 : 9) || key[0] == CapStargateAddress.Origin && typed.Length is < 6 or > 8 ) return;
		if ( gate.Local && typed.Length == 6 && key[0] != CapStargateAddress.Origin ) return;
		gate.Encode( typed + key, RingStays );
		if ( slowly ) _busy = 2f;
		Tell( key, typed.Length + 1 );
		if ( !Silent && !(Pegasus && RingStays) ) CapFx.BroadcastSound( KeySound, WorldPosition, 0.8f, Game.Random.Float( 0.97f, 1.03f ) );
	}

	/// <summary>Keys don't answer until then: the light of an Atlantis gate is still on its way (SetBusy).</summary>
	TimeUntil _busy;

	async Task DialSoon( CapStargate gate, string typed, float after )
	{
		await Task.DelaySeconds( after );
		if ( !gate.IsValid() || gate.State != CapGateState.Idle || gate.Encoding != typed ) return;
		if ( gate.FindTarget( typed ).IsValid() && !Silent ) CapFx.BroadcastSound( DomeSound, WorldPosition, 1f, Game.Random.Float( 0.97f, 1.03f ) );
		await Task.DelaySeconds( 0.4f );
		if ( gate.IsValid() && gate.State == CapGateState.Idle && gate.Encoding == typed ) gate.DialEncoded( typed );
	}

	/// <summary>What is pressed while it is only a keyboard, '!' for the main button.</summary>
	[Sync( SyncFlags.FromHost )] public string Pressed { get; private set; } = "";

	/// <summary>dhd_base ButtonMode.</summary>
	void TogglePressed( string key )
	{
		if ( key == KeyIris ) return;
		var one = key == KeyDial ? "!" : key;
		if ( one.Length != 1 || one != "!" && one != KeyRandom && !Keys.Contains( one[0] ) ) return;
		var on = !Pressed.Contains( one );
		Pressed = on ? Pressed + one : Pressed.Replace( one, "" );
		Tell( on ? one : "", Pressed.Length );
		if ( on && !Silent ) CapFx.BroadcastSound( key == KeyDial && DomeSound != "" ? DomeSound : KeySound, WorldPosition, 0.8f, Game.Random.Float( 0.97f, 1.03f ) );
	}

	void Tell( string key, int lit )
	{
		KeySignal.Emit( this, key == "" ? 0f : key == "!" ? 13f : (float)key[0] );
		CountSignal.Emit( this, (float)lit );
	}

	[Rpc.Host]
	void RequestPressKey( string key ) => PressKey( key );

	// ---- Model and keys (built locally on every machine) -----------------------------------------

	/// <summary>The model and keys of this DHD type, or null for those dialled from a menu.</summary>
	CapDhdLook Look => Type switch
	{
		// dhd_*.lua SkinBase (body) and SkinNumber (buttons; +1 lit)
		CapDhdType.Sg1 => new CapDhdLook { Model = NewBase, Layout = CapDhdLayouts.Galaxy, ButtonOn = "skin1" },
		CapDhdType.Atlantis => new CapDhdLook { Model = NewBase, Layout = CapDhdLayouts.Galaxy, BodySkin = "skin1", ButtonOff = "skin2", ButtonOn = "skin3" },
		CapDhdType.Universe => new CapDhdLook { Model = NewBase, Layout = CapDhdLayouts.Galaxy, BodySkin = "skin2", ButtonOff = "skin4", ButtonOn = "skin5" },
		CapDhdType.Infinity => new CapDhdLook { Model = NewBase, Layout = CapDhdLayouts.Galaxy, BodySkin = "skin3", ButtonOff = "skin6", ButtonOn = "skin7" },
		CapDhdType.Concept => new CapDhdLook { Model = "models/markjaw/dhd/dhd_base.vmdl", Layout = CapDhdLayouts.Concept, ButtonOn = "skin1" },
		// dhd_city: a console that lights up when someone is near (LightThink)
		CapDhdType.City => new CapDhdLook { Model = "models/zsdaniel/atlantis_console/dhd.vmdl", Layout = CapDhdLayouts.City, NearSkin = "skin1", ButtonOn = "skin1", KeysInBody = true },
		_ => null,
	};

	const string NewBase = "models/markjaw/dhd_new/dhd_base.vmdl";

	/// <summary>Where CAP's origin of this DHD is: ours is the bottom of its model, to stand on the floor.</summary>
	public Vector3 CapOrigin => Look is { } look ? Vector3.Down * Model.Load( look.Model ).Bounds.Mins.z : Vector3.Zero;

	CapDhdLook _look;
	ModelRenderer _body;
	readonly List<ModelRenderer> _buttons = new(); // each named after its key
	readonly List<GameObject> _hits = new();
	TimeSince _nearCheck;

	void BuildRealDhd()
	{
		// The key positions are in the Source frame of the DHD entity; the models are turned back into it.
		var frame = new GameObject( GameObject, true, "dhd_model" ) { NetworkMode = NetworkMode.Never, Flags = GameObjectFlags.NotSaved };
		_body = CapDeviceParts.CapModel( frame, "body", _look.Model, Vector3.Zero, false );
		SetSkin( _body, _look.BodySkin );
		var model = _body.Model;
		frame.LocalPosition = CapOrigin;
		_body.GameObject.Components.Create<ModelCollider>().Model = model; // the key boxes stick out of it, so they get the hits

		foreach ( var (key, spot) in _look.Layout )
		{
			if ( spot.Model is not null )
			{
				var button = CapDeviceParts.CapModel( frame, key, spot.Model, _look.KeysInBody ? Vector3.Up * 0.05f : Vector3.Zero, false );
				SetSkin( button, _look.ButtonOff );
				_buttons.Add( button );
			}

			// The pressable spot: a small box on the key.
			var hit = new GameObject( frame, true, "key" ) { NetworkMode = NetworkMode.Never, Flags = GameObjectFlags.NotSaved, LocalPosition = spot.Pos };
			hit.Components.Create<BoxCollider>().Scale = key == KeyDial ? new Vector3( 9, 9, 4 ) : new Vector3( 4, 4, 3 );
			Key( hit, key );
			_hits.Add( hit );
		}

		var display = new GameObject( GameObject, true, "display" ) { NetworkMode = NetworkMode.Never, Flags = GameObjectFlags.NotSaved, LocalPosition = model.Bounds.Center.WithZ( model.Bounds.Size.z + 24 ) };
		_display = display.Components.Create<TextRenderer>();
		_display.Billboard = TextRenderer.BillboardMode.Always;
		_display.Scale = 0.1f;
		_display.Enabled = false;
	}

	void BuildDisplay( float height )
	{
		var display = new GameObject( GameObject, true, "display" ) { NetworkMode = NetworkMode.Never, Flags = GameObjectFlags.NotSaved, LocalPosition = Vector3.Up * height };
		_display = display.Components.Create<TextRenderer>();
		_display.Billboard = TextRenderer.BillboardMode.Always;
		_display.Scale = 0.1f;
		_display.Enabled = false;
	}

	/// <summary>Lights the pressed keys and the dial button while the gate is busy (CAP: button skin + 1).</summary>
	void UpdateRealDhd( CapStargate gate )
	{
		if ( Broken != _shownBroken )
		{
			_shownBroken = Broken;
			_body.Model = Model.Load( Broken ? OpenModel : _look.Model );
			SetSkin( _body, _look.BodySkin );
			foreach ( var button in _buttons ) button.GameObject.Enabled = !Broken;
			foreach ( var hit in _hits ) hit.Enabled = !Broken;
		}
		if ( Broken ) return;
		var busy = gate.IsValid() && gate.State != CapGateState.Idle && !gate.CalledSlowly || ButtonsOnly && Pressed.Contains( '!' );
		var symbols = ButtonsOnly ? Pressed : !gate.IsValid() ? "" : busy ? gate.DialledAddress : gate.Encoding;
		// A dial lights the keys one by one, with the chevrons
		if ( busy && !ButtonsOnly && gate.State == CapGateState.Dialling ) symbols = symbols.Substring( 0, Math.Min( gate.LockedChevrons, symbols.Length ) );
		foreach ( var mr in _buttons )
		{
			var key = mr.GameObject.Name;
			// the dome last, after the last chevron
			var lit = key == KeyDial ? busy && (ButtonsOnly || gate.State != CapGateState.Dialling || gate.LockedChevrons >= gate.DialChevrons) : symbols.Contains( key );
			SetSkin( mr, lit ? _look.ButtonOn : _look.ButtonOff );
			if ( _look.KeysInBody )
			{
				mr.Enabled = lit;
				mr.Tint = new Color( 0.25f, 0.7f, 1f ); // its lit skin barely shows in daylight
			}
		}
		if ( _look.NearSkin is null || _nearCheck < 0.5f || TurnedOff ) return;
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
		var button = go.Components.Create<CapDhdButton>();
		button.Dhd = this;
		button.Key = key;
	}
}

/// <summary>One key of a DHD keypad. Built locally by <see cref="CapDhd"/>; pressing it sends the key to the host.</summary>
[Hide]
public sealed class CapDhdButton : Component, Component.IPressable
{
	public CapDhd Dhd { get; set; }
	public string Key { get; set; }

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e )
	{
		if ( !Dhd.IsValid() ) return null;
		var letter = Dhd.HideLetters && Key.Length == 1 && Key != CapDhd.KeyRandom ? "Symbol" : Key == "#" ? "# (point of origin)" : Key;
		if ( Dhd.ButtonsOnly ) return new IPressable.Tooltip( Key == CapDhd.KeyDial ? "Main button" : letter, "radio_button_unchecked", Dhd.Hint );
		if ( Dhd.TurnedOff ) return new IPressable.Tooltip( "Turned off", "power_off", Dhd.Hint );
		var gate = Dhd.Gate;
		if ( !gate.IsValid() ) return new IPressable.Tooltip( "No stargate in range", "link_off", Dhd.Hint );
		return Key switch
		{
			CapDhd.KeyDial => gate.State != CapGateState.Idle
				? new IPressable.Tooltip( "Close wormhole", "close", null )
				: new IPressable.Tooltip( gate.Encoding == "" ? "Dial menu" : $"Dial {gate.Encoding}", "dialpad", Dhd.Hint ),
			CapDhd.KeyIris => new IPressable.Tooltip( gate.IrisClosed ? "Open iris" : "Close iris", "security", null ),
			CapDhd.KeyRandom => new IPressable.Tooltip( "Dial a random gate", "casino", null ),
			_ => new IPressable.Tooltip( letter, "radio_button_unchecked", null ),
		};
	}

	bool IPressable.CanPress( IPressable.Event e ) => Dhd.IsValid();

	bool IPressable.Press( IPressable.Event e )
	{
		if ( Dhd.Asked( "DHD" ) ) return true;
		var gate = Dhd.Gate;
		if ( Key == CapDhd.KeyDial && !Dhd.MainLocked && gate.IsValid() && gate.State == CapGateState.Idle && gate.Encoding == "" ) CapDialMenu.Open( gate );
		else Dhd.PressKey( Key );
		return true;
	}
}

/// <summary>A key of the real DHD model: its button model and where it sits.</summary>
public class CapDhdKeySpot
{
	public string Model;
	public Vector3 Pos;
}

/// <summary>Which CAP model a DHD type shows, its key layout and the skins its states use.</summary>
public class CapDhdLook
{
	public string Model, BodySkin, NearSkin, ButtonOff, ButtonOn;
	/// <summary>The body model has the keys too: the key models only show when lit, a hair above it.</summary>
	public bool KeysInBody;
	public Dictionary<string, CapDhdKeySpot> Layout;
}
