// Port of CAP's iris_computer (reference/cap_lua/lua/entities/iris_computer.lua): links to the nearest gate,
// closes its iris on incoming wormholes, and opens it for a known GDO code (weapon_gdo sends codes through
// Stargate.SendIrisCode). Use opens CAP's window: the codes and who they belong to, the close time, and a button for
// the iris. An SGC server (CapSgcServer) takes over the check of the codes: the GDO shows how it goes (GdoText).
// CAP's was Half-Life 2's receiver, with a menu icon of the SGC's screen of the iris: here it is that screen.
// Not ported: the "GDO Text" wire input, as signals carry no text.

/// <summary>Who may use a window.</summary>
public enum CapMenuFor { Everyone, Owner, Nobody }

/// <summary>
/// Iris computer of the nearest gate: Use opens its codes and options.
/// </summary>
[Title( "Iris Computer" ), Icon( "security" )]
public class CapIrisComputer : Component, Component.IPressable
{
	/// <summary>CAP links to the nearest gate within 1000 units.</summary>
	[Property] public float LinkRange { get; set; } = 1000f;

	/// <summary>Accepted codes (digits 1-9): "1234=SG-1; 5678=Tok'ra".</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable] public string Codes { get; set; } = "";

	/// <summary>Close the iris when a wormhole comes in, open it again when it ends.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Title( "Auto-close" )] public bool AutoClose { get; set; } = true;

	/// <summary>A correct code only reports "stand-by"; someone opens the iris by hand.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Title( "Don't auto-open" )] public bool DontAutoOpen { get; set; }

	/// <summary>Seconds after a code opened the iris before it closes again. 0 = stays open.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable] public float CloseTime { get; set; }

	/// <summary>Accept any code (CAP "GDO Status" input).</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable] public bool AcceptAll { get; set; }

	/// <summary>0 nothing, 1 accepted, 2 wrong (CAP "Code Status").</summary>
	[Sync( SyncFlags.FromHost )] public int CodeStatus { get; private set; }
	[Sync( SyncFlags.FromHost )] public string ReceivedCode { get; private set; } = "";
	[Sync( SyncFlags.FromHost )] public string CodeDescription { get; private set; } = "";

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool( Default = true ), Title( "Incoming Wormhole" )]
	public SignalOutput IncomingSignal { get; set; } = new();

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog, Title( "Code Status" )]
	public SignalOutput CodeStatusSignal { get; set; } = new();

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool, Title( "Iris Active" )]
	public SignalOutput IrisSignal { get; set; } = new();

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool, Title( "Gate Active" )]
	public SignalOutput ActiveSignal { get; set; } = new();

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog, Title( "Received Code" )]
	public SignalOutput ReceivedSignal { get; set; } = new();

	/// <summary>Who may open its window (CAP's Disable Menu Mode: 0, 1, 2).</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Title( "Window for" )] public CapMenuFor MenuFor { get; set; }

	[SignalInput( Id = nameof( IrisControl ) ), Title( "Iris Control" )]
	public void IrisControl( bool closed ) => Gate?.SetIris( closed );

	[SignalInput( Id = nameof( AcceptAllInput ) ), Title( "GDO Status" )]
	public void AcceptAllInput( bool on ) { if ( Networking.IsHost ) AcceptAll = on; }

	[SignalInput( Id = nameof( OpenIris ) ), Title( "Open Iris" )]
	public void OpenIris() => Gate?.SetIris( false );

	[SignalInput( Id = nameof( CloseIris ) ), Title( "Close Iris" )]
	public void CloseIris() => Gate?.SetIris( true );

	public CapStargate Gate => CapStargate.FindAll( Scene )
		.Where( g => g.WorldPosition.Distance( WorldPosition ) <= LinkRange )
		.OrderBy( g => g.WorldPosition.DistanceSquared( WorldPosition ) )
		.FirstOrDefault();

	/// <summary>The computer that guards <paramref name="gate"/>: the nearest in range whose nearest gate it is.</summary>
	public static CapIrisComputer FindFor( CapStargate gate ) => gate.Scene.GetAllComponents<CapIrisComputer>()
		.Where( c => c.Gate == gate )
		.OrderBy( c => c.WorldPosition.DistanceSquared( gate.WorldPosition ) )
		.FirstOrDefault();

	/// <summary>Host: the SGC server that checks the codes in its place (CAP ManualOpen).</summary>
	public CapSgcServer Server { get; set; }
	/// <summary>What the GDO that sent a code shows while the server checks it.</summary>
	[Sync( SyncFlags.FromHost )] public string GdoText { get; set; } = "";

	/// <summary>Host: opens the iris for a good code, as soon as it has finished moving.</summary>
	public void Accept() => _openAsked = true;

	bool _closedByUs;
	TimeUntil _busyEnds;
	TimeUntil _recloseAt;
	bool _recloseArmed;

	protected override void OnStart() => Build();

	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost ) return;
		var gate = Gate;
		// From the first chevron of a fast call; a slow one only shows once it is complete
		var incoming = gate.IsValid() && !gate.Outbound && (gate.IsActive || gate.State == CapGateState.Dialling && !gate.CalledSlowly);

		IncomingSignal.Emit( this, incoming );
		CodeStatusSignal.Emit( this, (float)CodeStatus );
		IrisSignal.Emit( this, gate.IsValid() && gate.IrisClosed );
		ActiveSignal.Emit( this, gate.IsValid() && gate.IsActive );
		ReceivedSignal.Emit( this, float.TryParse( ReceivedCode, out var number ) ? number : 0f );

		if ( !gate.IsValid() ) return;

		if ( incoming && AutoClose && !_closedByUs && !gate.IrisClosed && !gate.IrisMoving )
		{
			gate.SetIris( true );
			_closedByUs = true;
		}
		else if ( gate.State == CapGateState.Idle && _closedByUs && !gate.IrisMoving )
		{
			if ( gate.IrisClosed ) gate.SetIris( false );
			_closedByUs = false;
		}

		if ( _openAsked && !gate.IrisMoving )
		{
			_openAsked = false;
			gate.SetIris( false );
			_recloseAt = CloseTime;
			_recloseArmed = CloseTime > 0;
		}

		if ( _recloseArmed && _recloseAt && !gate.IrisMoving )
		{
			_recloseArmed = false;
			if ( gate.IsActive && !gate.IrisClosed ) gate.SetIris( true );
		}

		if ( _busyEnds && ReceivedCode != "" )
		{
			ReceivedCode = CodeDescription = "";
			CodeStatus = 0;
		}
	}

	bool _openAsked;

	/// <summary>
	/// A GDO code arrived (CAP RecieveIrisCode). Returns 1 opened/accepted, 0 wrong code, 2 accepted but
	/// waiting for someone to open the iris, 3 an SGC server is checking it (<see cref="GdoText"/>), -1 busy, -2 no gate.
	/// </summary>
	public int ReceiveCode( string code )
	{
		if ( !Networking.IsHost ) return -2;
		if ( !_busyEnds ) return -1;
		var gate = Gate;
		if ( !gate.IsValid() ) return -2;

		code = CapIrisCodes.Clean( code );
		var known = CapIrisCodes.Parse( Codes ).TryGetValue( code, out var description );
		if ( Server.IsValid() && Server.Checks( gate ) )
		{
			if ( code == "" || !Server.CheckCode( code, known || AcceptAll, known ? description : "" ) ) return -1;
			ReceivedCode = code;
			CodeDescription = known ? description : "";
			_busyEnds = 9f;
			CodeStatus = known || AcceptAll ? 1 : 2;
			return 3;
		}

		ReceivedCode = code;
		_busyEnds = 4.2f;
		CodeDescription = known ? description : "";
		if ( !known && !AcceptAll )
		{
			CodeStatus = DontAutoOpen ? 2 : 0;
			return 0;
		}

		CodeStatus = 1;
		if ( !gate.IrisClosed ) return 1;
		if ( DontAutoOpen ) return 2;

		_openAsked = true; // as soon as the iris has finished what it is doing
		return 1;
	}

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e )
	{
		var gate = Gate;
		if ( !gate.IsValid() ) return new IPressable.Tooltip( "No stargate in range", "link_off", null );
		var text = $"Iris Computer: iris {(gate.IrisClosed ? "closed" : "open")}";
		if ( ReceivedCode != "" ) text += $"  (code {ReceivedCode}: {(CodeStatus == 1 ? CodeDescription : "WRONG")})";
		return new IPressable.Tooltip( text, "security", null );
	}

	bool Allows( Connection who ) => MenuFor == CapMenuFor.Everyone || MenuFor == CapMenuFor.Owner && CapFind.OwnedBy( GameObject, who );

	bool IPressable.CanPress( IPressable.Event e ) => Allows( Connection.Local );

	bool IPressable.Press( IPressable.Event e )
	{
		OpenWindow();
		return true;
	}

	/// <summary>iris_computer.lua's window. The changes go to the host as they are made.</summary>
	void OpenWindow()
	{
		var codes = CapIrisCodes.Parse( Codes );
		var code = "";
		var who = "";
		var closeTime = CloseTime;
		var autoClose = AutoClose;
		var byHand = DontAutoOpen;
		void Save() => RequestSettings( CapIrisCodes.Write( codes ), closeTime, autoClose, byHand );

		var window = CapWindow.Open( "Iris Computer", GameObject );
		window.Live( () => !IsValid ? "" : !Gate.IsValid() ? "No stargate within reach" : $"{(Gate.IrisClosed ? "Iris closed" : "Iris open")}{(ReceivedCode == "" ? "" : $"   code {ReceivedCode}: {(CodeStatus == 1 ? CodeDescription : "WRONG")}")}" );
		window.Lists( new List<string> { "Codes" }, _ => codes.OrderBy( c => c.Key ).Select( c => $"{c.Key}   {c.Value}" ).ToList(), ( _, line ) =>
		{
			var picked = codes.OrderBy( c => c.Key ).ElementAt( line );
			code = picked.Key;
			who = picked.Value;
		} );
		window.Text( "Code (1 to 9)", "", v => { code = v; }, () => code );
		window.Text( "Who", "", v => { who = v; }, () => who );
		window.Slider( "Close after (s)", 0f, 10f, closeTime, 1f, v => { closeTime = v; Save(); } );
		window.Check( "Close the iris on an incoming wormhole", autoClose, v => { autoClose = v; Save(); } );
		window.Check( "A good code doesn't open it: someone does", byHand, v => { byHand = v; Save(); } );
		window.AddCommand( "Add", () =>
		{
			var clean = CapIrisCodes.Clean( code );
			if ( clean == "" ) return;
			codes[clean] = who.Trim() == "" ? "?" : who.Trim();
			code = who = "";
			Save();
		}, true );
		window.AddCommand( "Remove", () =>
		{
			if ( !codes.Remove( CapIrisCodes.Clean( code ) ) ) return;
			code = who = "";
			Save();
		}, true );
		window.AddCommand( "Open / close the iris", () => { RequestToggle(); }, true );
	}

	[Rpc.Host]
	public void RequestToggle()
	{
		if ( Allows( Rpc.Caller ) && Gate is { } gate && gate.IsValid() ) gate.SetIris( !gate.IrisClosed );
	}

	[Rpc.Host]
	public void RequestSettings( string codes, float closeTime, bool autoClose, bool byHand )
	{
		if ( !Allows( Rpc.Caller ) || !float.IsFinite( closeTime ) || codes is null || codes.Length > 4000 ) return;
		Codes = CapIrisCodes.Write( CapIrisCodes.Parse( codes ) );
		CloseTime = closeTime.Clamp( 0f, 10f );
		AutoClose = autoClose;
		DontAutoOpen = byHand;
	}

	// ---- Its screen (every machine) ----------------------------------------------------------------

	readonly CapSgcCanvas _canvas = new();
	TimeSince _painted, _looked;
	CapStargate _shown;
	/// <summary>How far the iris on the screen is closed.</summary>
	float _shut;

	void Build()
	{
		// The first version wore the panel of the Atlantis DHD, and saved copies still have it
		foreach ( var old in GameObject.Children.Where( c => c.Name == "model" ) ) old.Enabled = false;
		var body = new GameObject( GameObject, true, "body" ) { NetworkMode = NetworkMode.Never, Flags = GameObjectFlags.NotSaved };
		var model = CapSgcMonitor.ModelOf( CapSgcLook.Monitor );
		body.Components.Create<ModelRenderer>().Model = model;
		body.Components.Create<ModelCollider>().Model = model;
		CapSgcDisplay.Hang( GameObject, new Vector3( 12.7f, 0f, 14.6f ), CapSgcMonitor.WidthOf( CapSgcLook.Monitor ), _canvas );
	}

	protected override void OnDestroy() => _canvas.Dispose();

	protected override void OnUpdate()
	{
		var eye = Scene.Camera;
		if ( !eye.IsValid() ) return;
		var distance = eye.WorldPosition.Distance( WorldPosition );
		if ( distance > 1500f || _painted < (distance < 300f ? 0.04f : 0.2f) ) return;
		if ( _looked > 0.5f || !_shown.IsValid() )
		{
			_looked = 0;
			_shown = Gate;
		}
		// 3.8 seconds to close, as the iris itself
		_shut = _shut.Approach( _shown.IsValid() && _shown.IrisClosed ? 1f : 0f, _painted / 3.7f );
		_painted = 0;
		_canvas.Start();
		Draw( _canvas, _shown );
		_canvas.Paint();
	}

	static readonly Color Frame = CapSgcMonitor.Colour( 30, 180, 200 );
	static readonly Color Ink = CapSgcMonitor.Colour( 200, 200, 182 );
	static readonly Color Dim = CapSgcMonitor.Colour( 18, 70, 78 );

	void Draw( CapSgcCanvas c, CapStargate gate )
	{
		const float X = 200f, Y = 172f;
		var linked = gate.IsValid();
		var busy = linked && CapSgcMonitor.Busy( gate );
		var incoming = busy && !gate.Outbound && gate.Encoding == "";
		var blink = Time.Now % 1f < 0.6f;

		c.Rect( 0f, 0f, 512f, 384f, CapSgcMonitor.Colour( 4, 12, 14 ) );
		c.Box( 8f, 8f, 496f, 368f, 2f, Dim );
		c.Box( 40f, 16f, 320f, 312f, 2f, Frame );

		// What is behind the iris, the iris, and the gate around them
		if ( linked && gate.HorizonFormed )
			for ( var i = 0; i < 24; i++ )
			{
				var way = i * MathF.PI / 24f;
				c.Line( X - MathF.Cos( way ) * 82f, Y - MathF.Sin( way ) * 82f, X + MathF.Cos( way ) * 82f, Y + MathF.Sin( way ) * 82f, 13f, CapSgcMonitor.Colour( 24, 92 + i % 3 * 8, 170 ) );
			}
		const int Blades = 20;
		if ( _shut > 0.01f )
			for ( var pass = 0; pass < 2; pass++ )
				for ( var i = 0; i < Blades; i++ )
				{
					// A blade lies askew; the edge that shows is drawn over the blades
					var from = i * MathF.PI * 2f / Blades;
					var to = from + 0.55f * _shut;
					var inner = 86f * (1f - _shut);
					var shade = 96 + i % 2 * 14;
					c.Line( X + MathF.Cos( from ) * 86f, Y + MathF.Sin( from ) * 86f, X + MathF.Cos( to ) * inner, Y + MathF.Sin( to ) * inner, pass == 0 ? 30f : 1.5f,
						pass == 0 ? CapSgcMonitor.Colour( shade, shade, shade - 14 ) : CapSgcMonitor.Colour( 40, 40, 34 ) );
				}
		c.Image( "data_screen_1/gate_back", X, Y, 300f, 300f, 0f, Frame );
		c.Image( "dial_screen_1/ringarcs", X, Y, 230f, 230f, 0f, Ink );
		c.Image( "dial_screen_1/ring", X, Y, 231f, 231f, linked ? gate.Ring.Angle % 360f - 4.615f : 0f, Ink );
		for ( var i = 1; i <= 9; i++ )
		{
			var angle = 180f - 40f * i;
			var way = angle.DegreeToRadian();
			var lit = linked && gate.Lit( CapSgcScreen.ChevronAt( i ) );
			c.Image( i < 9 ? "dial_screen_1/chevron" : "dial_screen_1/chevron7", X + MathF.Sin( way ) * 101f, Y + MathF.Cos( way ) * 101f, 30f, 30f, i < 9 ? angle + 180f : 0f, lit ? CapSgcMonitor.Red : Ink );
			c.Image( "dial_screen_1/chevronbox", X + MathF.Sin( way ) * 110f, Y + MathF.Cos( way ) * 110f, 15f, 15f, angle + 180f, lit ? CapSgcMonitor.Red : Frame );
		}

		// One box for each chevron of the address
		var boxes = linked ? gate.DialChevrons.Clamp( 7, 9 ) : 7;
		for ( var i = 0; i < boxes; i++ )
		{
			var y = 16f + i * 35f;
			var lit = busy && i < gate.LockedChevrons;
			c.Rect( 376f, y, 60f, 29f, lit ? CapSgcMonitor.Red : CapSgcMonitor.Colour( 10, 34, 38 ) );
			c.Box( 376f, y, 60f, 29f, 1.5f, lit ? CapSgcMonitor.Red : Frame );
			c.Text( $"{i + 1}", 21f, 470f, y + 15f, lit ? CapSgcMonitor.Red : Dim, 1 );
		}

		var state = !linked ? "NO STARGATE" : incoming ? "INCOMING" : gate.HorizonFormed ? "WORMHOLE ACTIVE" : busy ? "DIALING" : "STANDBY";
		if ( !incoming || blink ) c.Text( state, 40f, 200f, 352f, incoming || !linked ? CapSgcMonitor.Red : Frame, 1 );
		if ( !linked ) return;
		c.Text( "IRIS", 18f, 440f, 338f, Ink, 1 );
		c.Text( gate.IrisMoving ? gate.IrisClosed ? "CLOSING" : "OPENING" : gate.IrisClosed ? "CLOSED" : "OPEN", 25f, 440f, 358f, gate.IrisClosed ? CapSgcMonitor.Red : CapSgcMonitor.Colour( 40, 200, 80 ), 1 );
		if ( ReceivedCode == "" ) return;
		var good = CodeStatus == 1;
		c.Rect( 70f, 142f, 260f, 60f, Color.Black );
		c.Box( 70f, 142f, 260f, 60f, 2f, good ? CapSgcMonitor.Colour( 40, 200, 80 ) : CapSgcMonitor.Red );
		c.Text( $"CODE {ReceivedCode}", 25f, 200f, 158f, Ink, 1 );
		c.Text( good ? CapSgcCanvas.Cut( CodeDescription == "" ? "ACCEPTED" : CodeDescription, 250f, 25f ) : CodeStatus == 2 ? "WAITING" : "REFUSED", 25f, 200f, 184f, good ? CapSgcMonitor.Colour( 40, 200, 80 ) : CapSgcMonitor.Red, 1 );
	}
}
