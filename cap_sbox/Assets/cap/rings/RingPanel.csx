// Port of CAP's ring_panel, ring_panel_goauld/ancient/ori (reference/cap_lua/lua/entities/ring_panel*.lua).
// Ported: the keypad (digit buttons + DIAL, CAP's button layouts, sounds and lit keys), links to the nearest ring base
// within 500 units, DIAL with no digits dials the nearest ring, a digit counts once, the entry clears 3 s after the
// last digit and 2 s after dialling, the dial window (Use beside the keys). Not ported: the laser easter egg.

/// <summary>A ring control panel. Press digits, then DIAL.</summary>
[Title( "Ring Panel" ), Icon( "dialpad" )]
public class RingPanel : Component, Component.IPressable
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

	/// <summary>Button positions on the panel model (CAP's ENT.ButtonPos), digit 1 first, DIAL last.</summary>
	protected virtual Vector3[] Buttons => new Vector3[]
	{
		new( 2.55f, -3.3f, 12.1f ), new( 2.55f, 3.3f, 12.1f ), new( 2.55f, -3.3f, 9.1f ),
		new( 2.55f, 3.3f, 9.1f ), new( 2.55f, -3.3f, 6.1f ), new( 2.55f, 3.3f, 6.1f ),
	};

	/// <summary>The ring base this panel controls.</summary>
	public RingTransporter Ring => RingTransporter.FindAll( Scene )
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
		var ancient = this is RingPanelAncient || this is RingPanelOri;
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
		if ( !_model.IsValid() ) return;
		// ring_panel_*.lua Fire("skin", n): one skin per lit key, and past the last one all dark
		var skin = LitKey < 0 ? "default" : LitKey == 0 ? DialSkin : $"skin{LitKey}";
		if ( _model.MaterialGroup != skin ) _model.MaterialGroup = skin;
	}

	/// <summary>The panel model's skin with DIAL lit.</summary>
	protected virtual string DialSkin => "skin6";

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) =>
		Ring.IsValid() ? new IPressable.Tooltip( "Ring dial window", "dialpad", null )
		: new IPressable.Tooltip( "No rings within range", "link_off", null );

	bool IPressable.CanPress( IPressable.Event e ) => Ring is { Busy: false };

	bool IPressable.Press( IPressable.Event e )
	{
		Ring?.OpenWindow( GameObject );
		return true;
	}

	/// <summary>An unseen box on each key of the model, a little proud of it so that it gets the hits.</summary>
	protected override void OnStart()
	{
		_model = GameObject.Children.FirstOrDefault( c => c.Name == "model" )?.Components.Get<ModelRenderer>();
		var buttons = Buttons;
		for ( var i = 0; i < buttons.Length; i++ )
		{
			var isDial = i == buttons.Length - 1;
			var go = new GameObject( GameObject, true, isDial ? "dial" : $"key{i + 1}" ) { NetworkMode = NetworkMode.Never, LocalPosition = buttons[i] };
			go.Components.Create<BoxCollider>().Scale = new Vector3( 1.5f, 2.4f, 2.4f );
			var button = go.Components.Create<RingPanelButton>();
			button.Panel = this;
			button.Key = isDial ? 0 : i + 1;
		}
	}
}

/// <summary>One key of a <see cref="RingPanel"/> (a local child object).</summary>
[Hide]
public sealed class RingPanelButton : Component, Component.IPressable
{
	public RingPanel Panel { get; set; }
	/// <summary>1..9 for digits, 0 for DIAL.</summary>
	public int Key { get; set; }

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) =>
		Key == 0 ? new IPressable.Tooltip( Panel.Entered == "" ? "DIAL (nearest)" : $"DIAL {Panel.Entered}", "dialpad", null )
		: new IPressable.Tooltip( $"{Key}   ({Panel.Entered})", "dialpad", null );

	bool IPressable.CanPress( IPressable.Event e ) => Panel.IsValid();

	bool IPressable.Press( IPressable.Event e )
	{
		Panel.PressKey( Key );
		return true;
	}
}

[Title( "Ring Panel (Goa'uld)" ), Icon( "dialpad" )]
public class RingPanelGoauld : RingPanel { }

[Title( "Ring Panel (Ancient)" ), Icon( "dialpad" )]
public class RingPanelAncient : RingPanel
{
	protected override Vector3[] Buttons => new Vector3[]
	{
		new( 1.53f, -1.5f, 19.38f ), new( 1.53f, 1.5f, 19.38f ), new( 1.53f, 0, 15.68f ), new( 1.53f, -1.5f, 11.98f ),
		new( 1.53f, 1.5f, 11.98f ), new( 1.53f, -2.5f, 4.57f ), new( 1.53f, 0, 4.57f ), new( 1.53f, 2.5f, 4.57f ),
		new( 1.53f, 0, 8.28f ),
	};

	protected override string DialSkin => "skin9";
}

[Title( "Ring Panel (Ori)" ), Icon( "dialpad" )]
public class RingPanelOri : RingPanel
{
	protected override Vector3[] Buttons => new Vector3[]
	{
		new( 1.40f, -9.97f, 3.31f ), new( 1.36f, -8.98f, 5.82f ), new( 1.38f, -7.46f, 7.76f ),
		new( 1.42f, -5.17f, 9.24f ), new( 1.46f, -2.95f, 10.12f ), new( 2.15f, 0.09f, 2.25f ),
	};
}
