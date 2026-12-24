// Port of CAP's iris_computer (reference/cap_lua/lua/entities/iris_computer.lua): links to the nearest gate,
// closes its iris on incoming wormholes, and opens it for a known GDO code (weapon_gdo sends codes through
// Stargate.SendIrisCode). Use opens CAP's window: the codes and who they belong to, the close time, and a button for
// the iris. An SGC server (CapSgcServer) takes over the check of the codes: the GDO shows how it goes (GdoText).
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

	protected override void OnStart() => BuildPlaceholder();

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

	// ponytail: placeholder box until the iris computer model is converted.
	void BuildPlaceholder()
	{
		if ( CapDeviceParts.HasModel( this ) ) return;
		var box = Model.Load( "models/dev/box.vmdl" );
		var go = new GameObject( GameObject, true, "body" ) { NetworkMode = NetworkMode.Never, LocalPosition = new Vector3( 0, 0, 6 ) };
		var mr = go.Components.Create<ModelRenderer>();
		mr.Model = box;
		mr.Tint = new Color( 0.2f, 0.22f, 0.25f );
		go.LocalScale = new Vector3( 16, 24, 12 ) / box.Bounds.Size;
		go.Components.Create<BoxCollider>().Scale = box.Bounds.Size;
	}
}
