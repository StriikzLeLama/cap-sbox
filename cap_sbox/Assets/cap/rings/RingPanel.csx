// Port of CAP's ring_panel, ring_panel_goauld/ancient/ori (reference/cap_lua/lua/entities/ring_panel*.lua).
// Ported: the keypad (digit buttons + DIAL, CAP's button layouts, sounds and lit keys), links to the nearest ring base
// within 500 units, DIAL with no digits dials the nearest ring, a digit counts once, the entry clears 3 s after the
// last digit and 2 s after dialling, the dial window (Use beside the keys), the digits on the keys, faint when looked
// at and bright on the one aimed at or entered.
// And of control_panel.lua (AlexALX): the same panels as a keypad for wires.

/// <summary>A panel with keys that light up: the ring panels and the control panel.</summary>
[Hide]
public class CapKeyPanel : CapDevice
{
	public static readonly Vector3[] GoauldKeys =
	{
		new Vector3( 2.55f, -3.3f, 12.1f ), new Vector3( 2.55f, 3.3f, 12.1f ), new Vector3( 2.55f, -3.3f, 9.1f ),
		new Vector3( 2.55f, 3.3f, 9.1f ), new Vector3( 2.55f, -3.3f, 6.1f ), new Vector3( 2.55f, 3.3f, 6.1f ),
	};
	public static readonly Vector3[] AncientKeys =
	{
		new Vector3( 1.53f, -1.5f, 19.38f ), new Vector3( 1.53f, 1.5f, 19.38f ), new Vector3( 1.53f, 0, 15.68f ), new Vector3( 1.53f, -1.5f, 11.98f ),
		new Vector3( 1.53f, 1.5f, 11.98f ), new Vector3( 1.53f, -2.5f, 4.57f ), new Vector3( 1.53f, 0, 4.57f ), new Vector3( 1.53f, 2.5f, 4.57f ),
		new Vector3( 1.53f, 0, 8.28f ),
	};
	public static readonly Vector3[] OriKeys =
	{
		new Vector3( 1.40f, -9.97f, 3.31f ), new Vector3( 1.36f, -8.98f, 5.82f ), new Vector3( 1.38f, -7.46f, 7.76f ),
		new Vector3( 1.42f, -5.17f, 9.24f ), new Vector3( 1.46f, -2.95f, 10.12f ), new Vector3( 2.15f, 0.09f, 2.25f ),
	};

	/// <summary>Key positions on the panel model (CAP's ENT.ButtonPos).</summary>
	public virtual Vector3[] KeyPlaces => GoauldKeys;
	/// <summary>The number of the key at a place: 1..9 or 0.</summary>
	public virtual int KeyAt( int place ) => place + 1;
	public virtual string KeyText( int key ) => key.ToString();
	public virtual string KeyHint( int key ) => key.ToString();
	/// <summary>Written bright, whoever looks.</summary>
	public virtual bool KeyShown( int key ) => false;
	public virtual bool KeysReadable => true;
	/// <summary>A key pressed on this machine.</summary>
	public virtual void KeyPressed( int key ) { }

	readonly List<CapPanelKey> _keys = new();

	/// <summary>An unseen box on each key of the model, a little proud of it so that it gets the hits, and its digit.</summary>
	public void MakeKeys()
	{
		foreach ( var k in _keys ) if ( k.IsValid() ) k.GameObject.Destroy();
		_keys.Clear();
		var places = KeyPlaces;
		for ( var i = 0; i < places.Length; i++ )
		{
			var number = KeyAt( i );
			var go = new GameObject( GameObject, true, $"key{number}" ) { NetworkMode = NetworkMode.Never, Flags = GameObjectFlags.NotSaved, LocalPosition = places[i] };
			go.Components.Create<BoxCollider>().Scale = new Vector3( 1.5f, 2.4f, 2.4f );
			var key = go.Components.Create<CapPanelKey>();
			key.Panel = this;
			key.Key = number;
			key.WriteLabel();
			_keys.Add( key );
		}
	}

	/// <summary>Each frame: the digits, faint while the player looks within 20 units of the panel's middle.</summary>
	public void ShowLabels()
	{
		var camera = Scene.Camera;
		if ( _keys.Count == 0 || !camera.IsValid() ) return;
		var looked = false;
		CapPanelKey aimed = null;
		if ( KeysReadable && camera.WorldPosition.Distance( WorldPosition ) < 150f )
		{
			var tr = Scene.Trace.Ray( camera.WorldPosition, camera.WorldPosition + camera.WorldRotation.Forward * 200f )
				.WithoutTags( "player", "playercontroller", "trigger" ).Run();
			if ( tr.Hit && tr.Collider.IsValid() )
			{
				looked = tr.HitPosition.Distance( WorldTransform.PointToWorld( new Vector3( 2f, 0, 12f ) ) ) < 20f && tr.Collider.GameObject.Root == GameObject.Root;
				aimed = tr.Collider.GameObject.Components.Get<CapPanelKey>();
			}
		}
		foreach ( var k in _keys )
			if ( k.IsValid() ) k.Show( KeysReadable && (k == aimed || KeyShown( k.Key )) ? 200f / 255f : looked ? 50f / 255f : 0f );
	}
}

/// <summary>One key of a <see cref="CapKeyPanel"/> (a local child object).</summary>
[Hide]
public sealed class CapPanelKey : Component, Component.IPressable
{
	public CapKeyPanel Panel { get; set; }
	/// <summary>1..9 for digits, 0 for DIAL.</summary>
	public int Key { get; set; }

	TextRenderer _text;
	string _written;

	public void WriteLabel()
	{
		var go = new GameObject( GameObject, false, "label" ) { NetworkMode = NetworkMode.Never, Flags = GameObjectFlags.NotSaved, LocalPosition = new Vector3( 0.05f, 0, 0 ), LocalRotation = Rotation.FromYaw( 180 ) };
		_text = go.Components.Create<TextRenderer>();
		_written = Panel.KeyText( Key );
		_text.TextScope = new TextRendering.Scope( _written, Color.White, 40, "Consolas" );
		_text.Scale = _written.Length > 1 ? 0.02f : 0.035f;
	}

	public void Show( float alpha )
	{
		if ( !_text.IsValid() ) return;
		_text.GameObject.Enabled = alpha > 0f;
		_text.Color = Color.White.WithAlpha( alpha );
	}

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) => new IPressable.Tooltip( Panel.KeyHint( Key ), "dialpad", null );

	bool IPressable.CanPress( IPressable.Event e ) => Panel.IsValid();

	bool IPressable.Press( IPressable.Event e )
	{
		Panel.KeyPressed( Key );
		return true;
	}
}

/// <summary>A ring control panel. Press digits, then DIAL.</summary>
[Title( "Ring Panel" ), Icon( "dialpad" )]
public class CapRingPanel : CapKeyPanel, Component.IPressable
{
	/// <summary>CAP: a panel controls the nearest ring base within this range.</summary>
	[Property] public float Range { get; set; } = 500f;

	/// <summary>Digits entered so far.</summary>
	[Sync( SyncFlags.FromHost )] public string Entered { get; private set; } = "";

	/// <summary>Dialled with the DIAL signal or by pressing the panel body (C menu).</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Title( "Address to dial" )]
	public string DialAddress { get; set; } = "";

	[SignalInput( Id = nameof( DialInput ), Default = true ), Title( "Dial" )]
	public void DialInput() => Ring?.Dial( DialAddress );

	// digit 1 first, DIAL last
	public override int KeyAt( int place ) => place == KeyPlaces.Length - 1 ? 0 : place + 1;
	public override string KeyText( int key ) => key == 0 ? "DIAL" : key.ToString();
	public override string KeyHint( int key ) => key != 0 ? $"{key}   ({Entered})" : Entered == "" ? "DIAL (nearest)" : $"DIAL {Entered}";
	public override bool KeyShown( int key ) => key == 0 ? _dialling || LitKey == 0 : Entered.Contains( key.ToString() );
	public override void KeyPressed( int key ) => PressKey( key );

	/// <summary>The ring base this panel controls.</summary>
	public CapRingTransporter Ring => CapRingTransporter.FindAll( Scene )
		.Where( r => r.WorldPosition.Distance( WorldPosition ) <= Range )
		.OrderBy( r => r.WorldPosition.DistanceSquared( WorldPosition ) )
		.FirstOrDefault();

	/// <summary>Which key is lit (-1: none, 0: DIAL).</summary>
	[Sync( SyncFlags.FromHost )] public int LitKey { get; private set; } = -1;

	TimeUntil _entryEnds;
	TimeUntil _litEnds;
	bool _dialling;
	ModelRenderer _model;

	/// <summary>Presses key <paramref name="key"/>: 1..9, or 0 for DIAL. Any machine.</summary>
	public void PressKey( int key )
	{
		if ( !Networking.IsHost ) { RequestKey( key ); return; }
		var ring = Ring;
		if ( _dialling || !ring.IsValid() || ring.Busy ) return;
		if ( key != 0 && Entered.Contains( key.ToString() ) ) return;

		LitKey = key;
		_litEnds = 0.5f;
		var ancient = this is CapRingPanelAncient || this is CapRingPanelOri;
		CapFx.BroadcastSound( key == 0 ? (ancient ? "button/ancient_button1.wav" : "button/ring_button1.mp3")
			: ancient ? "button/ancient_button2.wav" : "button/ring_button2.mp3", WorldPosition, 1f, 1f );

		_dialling = key == 0;
		_entryEnds = _dialling ? 2f : 3f;
		if ( _dialling ) ring.Dial( Entered ); // "" = nearest
		else Entered += key.ToString();
	}

	[Rpc.Host]
	public void RequestKey( int key ) => PressKey( key );

	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost ) return;
		if ( LitKey >= 0 && _litEnds ) LitKey = -1;
		if ( (Entered != "" || _dialling) && _entryEnds )
		{
			Entered = "";
			_dialling = false;
		}
	}

	protected override void OnUpdate()
	{
		ShowLabels();
		if ( !_model.IsValid() ) return;
		// ring_panel_*.lua Fire("skin", n): one skin per lit key, and past the last one all dark
		var skin = LitKey < 0 ? "default" : LitKey == 0 ? "skin6" : SkinOf( LitKey );
		if ( _model.MaterialGroup != skin ) _model.MaterialGroup = skin;
	}

	/// <summary>The panel model's skin with that key lit; DIAL is its sixth.</summary>
	protected virtual string SkinOf( int key ) => $"skin{key}";

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) =>
		Ring.IsValid() ? new IPressable.Tooltip( "Ring dial window", "dialpad", null )
		: new IPressable.Tooltip( "No rings within range", "link_off", null );

	bool IPressable.CanPress( IPressable.Event e ) => Ring is { Busy: false };

	bool IPressable.Press( IPressable.Event e )
	{
		Ring?.OpenWindow( GameObject );
		return true;
	}

	protected override void OnStart()
	{
		_model = GameObject.Children.FirstOrDefault( c => c.Name == "model" )?.Components.Get<ModelRenderer>();
		MakeKeys();
	}
}

[Title( "Ring Panel (Goa'uld)" ), Icon( "dialpad" )]
public class CapRingPanelGoauld : CapRingPanel { }

[Title( "Ring Panel (Ancient)" ), Icon( "dialpad" )]
public class CapRingPanelAncient : CapRingPanel
{
	public override Vector3[] KeyPlaces => AncientKeys;
	protected override string SkinOf( int key ) => $"skin{(key > 5 ? key + 1 : key)}"; // DIAL comes before its 6, 7 and 8
}

[Title( "Ring Panel (Ori)" ), Icon( "dialpad" )]
public class CapRingPanelOri : CapRingPanel
{
	public override Vector3[] KeyPlaces => OriKeys;
}

public enum CapPanelLook { Goauld, Ori, Ancient }

/// <summary>CAP's control panel: a ring panel's keys as a keypad for wires.</summary>
[Title( "Control Panel" ), Icon( "dialpad" ), Pip( PipCategory.Device )]
public class CapControlPanel : CapKeyPanel, Component.IPressable
{
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Title( "Model" )]
	public CapPanelLook Look { get; set; } = CapPanelLook.Ancient;

	/// <summary>The key held down (-1: none).</summary>
	[Sync( SyncFlags.FromHost )] public int Pressed { get; private set; } = -1;
	/// <summary>Pressed while the "Valid" input was on: it lights longer and sounds different.</summary>
	[Sync( SyncFlags.FromHost )] public bool WasValid { get; private set; }
	[Sync( SyncFlags.FromHost )] public bool Labels { get; private set; } = true;

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog( Default = true ), Title( "Button Pressed" )] public SignalOutput ButtonSignal { get; set; } = new();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool, Title( "Panel Pressed" )] public SignalOutput PanelSignal { get; set; } = new();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool, Title( "1" )] public SignalOutput Key1Signal { get; set; } = new();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool, Title( "2" )] public SignalOutput Key2Signal { get; set; } = new();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool, Title( "3" )] public SignalOutput Key3Signal { get; set; } = new();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool, Title( "4" )] public SignalOutput Key4Signal { get; set; } = new();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool, Title( "5" )] public SignalOutput Key5Signal { get; set; } = new();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool, Title( "6" )] public SignalOutput Key6Signal { get; set; } = new();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool, Title( "7" )] public SignalOutput Key7Signal { get; set; } = new();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool, Title( "8" )] public SignalOutput Key8Signal { get; set; } = new();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool, Title( "9" )] public SignalOutput Key9Signal { get; set; } = new();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool, Title( "0" )] public SignalOutput Key0Signal { get; set; } = new();

	[SignalInput( Id = nameof( PressInput ), Default = true ), Title( "Press Button" )]
	public void PressInput( float value )
	{
		if ( !Networking.IsHost || value == _pressInput ) return;
		_pressInput = value;
		if ( value != 0 ) Press( value < 0 ? 0 : (int)value );
	}
	[SignalInput( Id = nameof( ValidInput ) ), Title( "Valid" )]
	public void ValidInput( bool on ) { if ( Networking.IsHost ) _valid = on; }
	[SignalInput( Id = nameof( NoDrawInput ) ), Title( "No Draw" )]
	public void NoDrawInput( bool on ) { if ( Networking.IsHost ) Labels = !on; }

	float _pressInput;
	bool _valid;
	TimeUntil _released;
	TimeSince _beside = 10f;
	ModelRenderer _model;
	CapPanelLook _made;

	public override Vector3[] KeyPlaces => Look == CapPanelLook.Ori ? OriKeys : Look == CapPanelLook.Ancient ? AncientKeys : GoauldKeys;
	// the Ancient panel's middle key, last in the list of places, is DIAL on ring panels; here every key counts
	public override int KeyAt( int place )
	{
		if ( Look == CapPanelLook.Ori ) return place == 5 ? 0 : place + 1;
		if ( Look == CapPanelLook.Ancient && place >= 5 ) return place == 8 ? 6 : place + 2;
		return place + 1;
	}
	public override bool KeyShown( int key ) => key == Pressed;
	public override bool KeysReadable => Labels;
	public override void KeyPressed( int key ) => Press( key );

	[Rpc.Host]
	void Press( int key )
	{
		if ( Pressed >= 0 ) return;
		var known = false;
		for ( var i = 0; i < KeyPlaces.Length; i++ ) known |= KeyAt( i ) == key;
		if ( !known ) return;
		Pressed = key;
		WasValid = _valid;
		_released = _valid ? 0.5f : 0.25f;
		CapFx.BroadcastSound( Look == CapPanelLook.Goauld ? (_valid ? "button/ring_button1.mp3" : "button/ring_button2.mp3")
			: _valid ? "button/ancient_button1.wav" : "button/ancient_button2.wav", WorldPosition, 1f, 1f );
	}

	protected override void OnStart()
	{
		_beside = 10f;
		_model = GameObject.Children.FirstOrDefault( c => c.Name == "model" )?.Components.Get<ModelRenderer>();
		Remake();
	}

	void Remake()
	{
		_made = Look;
		var path = Look == CapPanelLook.Ori ? "models/zsdaniel/ori-ringpanel/panel.vmdl"
			: Look == CapPanelLook.Ancient ? "models/madman07/ring_panel/ancient_panel.vmdl" : "models/madman07/ring_panel/goauld_panel.vmdl";
		if ( _model.IsValid() && _model.Model?.ResourcePath != path )
		{
			_model.Model = Model.Load( path );
			var collider = GameObject.Components.Get<ModelCollider>( FindMode.EverythingInSelfAndDescendants );
			if ( collider.IsValid() ) collider.Model = _model.Model;
		}
		MakeKeys();
	}

	protected override void OnUpdate()
	{
		if ( _made != Look ) Remake();
		ShowLabels();
		if ( !_model.IsValid() ) return;
		var skin = Pressed < 0 ? "default" : Look == CapPanelLook.Ori && WasValid ? "skin7" : Pressed == 0 ? "skin6" : $"skin{Pressed}";
		if ( _model.MaterialGroup != skin ) _model.MaterialGroup = skin;
	}

	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost ) return;
		if ( Pressed >= 0 && _released ) Pressed = -1;
		ButtonSignal.Emit( this, (float)Pressed );
		PanelSignal.Emit( this, _beside < 0.25f );
		Key1Signal.Emit( this, Pressed == 1 );
		Key2Signal.Emit( this, Pressed == 2 );
		Key3Signal.Emit( this, Pressed == 3 );
		Key4Signal.Emit( this, Pressed == 4 );
		Key5Signal.Emit( this, Pressed == 5 );
		Key6Signal.Emit( this, Pressed == 6 );
		Key7Signal.Emit( this, Pressed == 7 );
		Key8Signal.Emit( this, Pressed == 8 );
		Key9Signal.Emit( this, Pressed == 9 );
		Key0Signal.Emit( this, Pressed == 0 );
	}

	public override void Settings( CapSettings s )
	{
		s.Pick( "Model", new List<string> { "Goa'uld", "Ori", "Ancient" }, (int)Look, v => { Look = (CapPanelLook)v; } );
	}

	[Rpc.Host]
	void Beside() => _beside = 0;

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) => new IPressable.Tooltip( "Control Panel", "dialpad", Hint );
	bool IPressable.CanPress( IPressable.Event e ) => true;
	bool IPressable.Press( IPressable.Event e )
	{
		if ( !Asked( "Control Panel" ) ) Beside();
		return true;
	}
}
