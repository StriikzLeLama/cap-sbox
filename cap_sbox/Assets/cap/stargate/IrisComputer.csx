// Port of CAP's iris_computer (reference/cap_lua/lua/entities/iris_computer.lua): links to the nearest gate,
// closes its iris on incoming wormholes, and opens it for a known GDO code (weapon_gdo sends codes through
// Stargate.SendIrisCode). Codes are edited in the C menu as "code=description; ..." instead of CAP's Derma menu.
// Not ported: the "GDO Text" wire string and the stand-by status loop of the GDO (status 3).

/// <summary>
/// Iris computer. Press it to toggle the iris of the linked gate.
/// </summary>
[Title( "Iris Computer" ), Icon( "security" )]
public class IrisComputer : Component, Component.IPressable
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

	[SignalInput( Id = nameof( OpenIris ) ), Title( "Open Iris" )]
	public void OpenIris() => Gate?.SetIris( false );

	[SignalInput( Id = nameof( CloseIris ) ), Title( "Close Iris" )]
	public void CloseIris() => Gate?.SetIris( true );

	public Stargate Gate => Stargate.FindAll( Scene )
		.Where( g => g.WorldPosition.Distance( WorldPosition ) <= LinkRange )
		.OrderBy( g => g.WorldPosition.DistanceSquared( WorldPosition ) )
		.FirstOrDefault();

	/// <summary>The computer that guards <paramref name="gate"/>: the nearest in range whose nearest gate it is.</summary>
	public static IrisComputer FindFor( Stargate gate ) => gate.Scene.GetAllComponents<IrisComputer>()
		.Where( c => c.Gate == gate )
		.OrderBy( c => c.WorldPosition.DistanceSquared( gate.WorldPosition ) )
		.FirstOrDefault();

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
		var incoming = gate.IsValid() && !gate.Outbound && (gate.IsActive || gate.State == GateState.Dialling && !gate.CalledSlowly);

		IncomingSignal.Emit( this, incoming );
		CodeStatusSignal.Emit( this, (float)CodeStatus );
		IrisSignal.Emit( this, gate.IsValid() && gate.IrisClosed );

		if ( !gate.IsValid() ) return;

		if ( incoming && AutoClose && !_closedByUs && !gate.IrisClosed )
		{
			gate.SetIris( true );
			_closedByUs = true;
		}
		else if ( gate.State == GateState.Idle && _closedByUs )
		{
			if ( gate.IrisClosed ) gate.SetIris( false );
			_closedByUs = false;
		}

		if ( _recloseArmed && _recloseAt )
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

	/// <summary>
	/// A GDO code arrived (CAP RecieveIrisCode). Returns 1 opened/accepted, 0 wrong code, 2 accepted but
	/// waiting for someone to open the iris, -1 busy, -2 no gate.
	/// </summary>
	public int ReceiveCode( string code )
	{
		if ( !Networking.IsHost ) return -2;
		if ( !_busyEnds ) return -1;
		var gate = Gate;
		if ( !gate.IsValid() ) return -2;

		code = IrisCodes.Clean( code );
		ReceivedCode = code;
		_busyEnds = 4.2f;

		var known = IrisCodes.Parse( Codes ).TryGetValue( code, out var description );
		CodeDescription = known ? description : "";
		if ( !known && !AcceptAll )
		{
			CodeStatus = DontAutoOpen ? 2 : 0;
			return 0;
		}

		CodeStatus = 1;
		if ( !gate.IrisClosed ) return 1;
		if ( DontAutoOpen ) return 2;

		gate.SetIris( false );
		if ( CloseTime > 0 )
		{
			_recloseAt = CloseTime;
			_recloseArmed = true;
		}
		return 1;
	}

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e )
	{
		var gate = Gate;
		if ( !gate.IsValid() ) return new IPressable.Tooltip( "No stargate in range", "link_off", null );
		var text = gate.IrisClosed ? "Open iris" : "Close iris";
		if ( ReceivedCode != "" ) text += $"  (code {ReceivedCode}: {(CodeStatus == 1 ? CodeDescription : "WRONG")})";
		return new IPressable.Tooltip( text, "security", null );
	}

	bool IPressable.CanPress( IPressable.Event e ) => Gate.IsValid();

	bool IPressable.Press( IPressable.Event e )
	{
		var gate = Gate;
		if ( !gate.IsValid() ) return false;
		gate.SetIris( !gate.IrisClosed );
		return true;
	}

	// ponytail: placeholder box until the iris computer model is converted.
	void BuildPlaceholder()
	{
		if ( DeviceParts.HasModel( this ) ) return;
		var box = Model.Load( "models/dev/box.vmdl" );
		var go = new GameObject( GameObject, true, "body" ) { NetworkMode = NetworkMode.Never, LocalPosition = new Vector3( 0, 0, 6 ) };
		var mr = go.Components.Create<ModelRenderer>();
		mr.Model = box;
		mr.Tint = new Color( 0.2f, 0.22f, 0.25f );
		go.LocalScale = new Vector3( 16, 24, 12 ) / box.Bounds.Size;
		go.Components.Create<BoxCollider>().Scale = box.Bounds.Size;
	}
}
