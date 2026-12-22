// Port of CAP's ring_panel, ring_panel_goauld/ancient/ori (reference/cap_lua/lua/entities/ring_panel*.lua).
// Ported: the keypad (digit buttons + DIAL, CAP's button layouts), links to the nearest ring base within
// 500 units, DIAL with no digits dials the nearest ring, the entry clears 2 s after dialling.
// Not ported: the dial menu window (type the address in the C menu instead, "Address to dial"),
// the laser easter egg, button skins. Sounds: CAP's button sounds (Goa'uld / Ancient and Ori), press and DIAL.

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

	protected virtual Color Tint => new( 0.75f, 0.6f, 0.3f );

	/// <summary>The ring base this panel controls.</summary>
	public RingTransporter Ring => RingTransporter.FindAll( Scene )
		.Where( r => r.WorldPosition.Distance( WorldPosition ) <= Range )
		.OrderBy( r => r.WorldPosition.DistanceSquared( WorldPosition ) )
		.FirstOrDefault();

	bool _dialling;

	/// <summary>Presses key <paramref name="key"/>: 1..9, or 0 for DIAL. Any machine.</summary>
	public void PressKey( int key )
	{
		if ( !Networking.IsHost ) { RequestKey( key ); return; }
		var ring = Ring;
		if ( _dialling || !ring.IsValid() || ring.Busy ) return;

		var ancient = this is RingPanelAncient || this is RingPanelOri;
		if ( key != 0 )
		{
			Entered += key.ToString();
			CapFx.BroadcastSound( ancient ? "button/ancient_button1.wav" : "button/ring_button1.mp3", WorldPosition, 1f, 1f );
			return;
		}

		CapFx.BroadcastSound( ancient ? "button/ancient_button2.wav" : "button/ring_button2.mp3", WorldPosition, 1f, 1f );
		_dialling = true;
		ring.Dial( Entered ); // "" = nearest
		_ = ClearAfter( 2f );
	}

	[Rpc.Host]
	public void RequestKey( int key ) => PressKey( key );

	async Task ClearAfter( float seconds )
	{
		await Task.DelaySeconds( seconds );
		Entered = "";
		_dialling = false;
	}

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) =>
		Ring.IsValid() ? new IPressable.Tooltip( $"Dial {(DialAddress == "" ? "nearest" : DialAddress)}", "dialpad", null )
		: new IPressable.Tooltip( "No rings within range", "link_off", null );

	bool IPressable.CanPress( IPressable.Event e ) => Ring is { Busy: false };

	bool IPressable.Press( IPressable.Event e )
	{
		DialInput();
		return true;
	}

	// ---- Placeholder geometry (local) -----------------------------------------------------------

	// ponytail: placeholder panel on a post from dev boxes until the panel models are converted.
	const float Lift = 40f;

	protected override void OnStart()
	{
		if ( DeviceParts.HasModel( this ) ) return;
		var box = Model.Load( "models/dev/box.vmdl" );
		var buttons = Buttons;
		var min = buttons.Aggregate( buttons[0], ( a, b ) => new Vector3( 0, Math.Min( a.y, b.y ), Math.Min( a.z, b.z ) ) );
		var max = buttons.Aggregate( buttons[0], ( a, b ) => new Vector3( 0, Math.Max( a.y, b.y ), Math.Max( a.z, b.z ) ) );

		Part( "post", box, new Vector3( 0, 0, Lift / 2 ), new Vector3( 4, 4, Lift ), Tint * 0.6f, true );
		var plateSize = new Vector3( 2, max.y - min.y + 6, max.z - min.z + 6 );
		Part( "plate", box, new Vector3( 0, (min.y + max.y) / 2, Lift + (min.z + max.z) / 2 ), plateSize, Tint, true );

		for ( var i = 0; i < buttons.Length; i++ )
		{
			var isDial = i == buttons.Length - 1;
			var b = Part( isDial ? "dial" : $"key{i + 1}", box, buttons[i] + Vector3.Up * Lift, new Vector3( 1.5f, 2.4f, 2.4f ),
				isDial ? new Color( 0.9f, 0.2f, 0.1f ) : new Color( 0.9f, 0.85f, 0.6f ), true );
			var button = b.Components.Create<RingPanelButton>();
			button.Panel = this;
			button.Key = isDial ? 0 : i + 1;
		}
	}

	public GameObject Part( string name, Model model, Vector3 pos, Vector3 size, Color tint, bool solid )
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

	protected override Color Tint => new( 0.7f, 0.75f, 0.8f );
}

[Title( "Ring Panel (Ori)" ), Icon( "dialpad" )]
public class RingPanelOri : RingPanel
{
	protected override Vector3[] Buttons => new Vector3[]
	{
		new( 1.40f, -9.97f, 3.31f ), new( 1.36f, -8.98f, 5.82f ), new( 1.38f, -7.46f, 7.76f ),
		new( 1.42f, -5.17f, 9.24f ), new( 1.46f, -2.95f, 10.12f ), new( 2.15f, 0.09f, 2.25f ),
	};

	protected override Color Tint => new( 0.5f, 0.45f, 0.4f );
}
