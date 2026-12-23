// SGC computer monitor. A short take on reference/cap_lua/lua/entities/sgc_monitor and sgc_server.lua
// (glebqip / AlexALX; CC BY-NC-SA 4.0 / GPL, see LICENSE.md).
//
// Ported: a screen that follows the nearest stargate, with three of CAP's screens (dialing computer, gate data,
// address book), Use to change screen. Not ported: the separate server box (the monitor reads the gate itself),
// the self-destruct codes, IDC, the drawn galaxy map and animations; CAP drew on any prop model, this one is its own box.

[Title( "SGC Monitor" ), Icon( "monitor" ), Pip( PipCategory.Device )]
public sealed class SgcMonitor : CapDevice, Component.IPressable
{
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Range( 100, 10000 )] public float Range { get; set; } = 3000f;
	[Sync( SyncFlags.FromHost )] public int Screen { get; set; }

	static readonly string[] Screens = { "Dialing computer", "Gate data", "Address book" };

	TextRenderer _text;
	string _shown;

	public override void Settings( CapSettings s )
	{
		s.Number( "Range", Range, 100f, 10000f, v => { Range = v; } );
	}

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) => new IPressable.Tooltip( $"Next screen ({Screens[(Screen + 1) % Screens.Length]})", "monitor", Hint );
	bool IPressable.Press( IPressable.Event e )
	{
		if ( !Asked( "SGC Monitor" ) ) NextScreen();
		return true;
	}

	[Rpc.Host]
	void NextScreen()
	{
		Screen = (Screen + 1) % Screens.Length;
		CapFx.BroadcastSound( "button/button_press1.wav", WorldPosition, 0.6f, 1f );
	}

	protected override void OnStart()
	{
		// A monitor on a foot: frame, dark glass, stand.
		var frame = new Color( 0.18f, 0.19f, 0.2f );
		DeviceParts.Part( GameObject, "frame", DeviceParts.Box, new Vector3( 0, 0, 30 ), new Vector3( 3, 40, 28 ), frame ).NetworkMode = NetworkMode.Never;
		DeviceParts.Part( GameObject, "glass", DeviceParts.Box, new Vector3( 1.6f, 0, 30 ), new Vector3( 0.3f, 37, 25 ), new Color( 0.02f, 0.05f, 0.08f ), false ).NetworkMode = NetworkMode.Never;
		DeviceParts.Part( GameObject, "neck", DeviceParts.Box, new Vector3( -1, 0, 10 ), new Vector3( 2, 4, 12 ), frame ).NetworkMode = NetworkMode.Never;
		DeviceParts.Part( GameObject, "foot", DeviceParts.Box, new Vector3( -1, 0, 1 ), new Vector3( 12, 18, 2 ), frame ).NetworkMode = NetworkMode.Never;

		var display = new GameObject( GameObject, true, "display" ) { NetworkMode = NetworkMode.Never, LocalPosition = new Vector3( 1.9f, 0, 30 ), LocalRotation = Rotation.FromYaw( 180 ) };
		_text = display.Components.Create<TextRenderer>();
		_text.Scale = 0.06f;
		_text.FontFamily = "Consolas";
	}

	protected override void OnUpdate()
	{
		if ( !_text.IsValid() ) return;
		var text = Render();
		if ( text == _shown ) return;
		_shown = text;
		_text.TextScope = new TextRendering.Scope( text, new Color( 0.3f, 0.85f, 1f ), 28 );
	}

	string Render()
	{
		var gate = CapFind.Gate( Scene, WorldPosition, Range );
		var title = $"SGC  -  {Screens[Screen]}\n";
		if ( gate is null ) return title + "\nNO GATE CONNECTED";

		switch ( Screen )
		{
			case 0:
				var status = gate.State switch
				{
					GateState.Dialling => gate.Outbound ? "DIALING" : "INCOMING WORMHOLE",
					GateState.Opening => "ESTABLISHING",
					GateState.Open => gate.Outbound ? "WORMHOLE ACTIVE" : "OFFWORLD ACTIVATION",
					GateState.Closing => "DISENGAGING",
					_ => "IDLE",
				};
				var chevrons = string.Concat( Enumerable.Range( 1, 7 ).Select( i => i <= gate.LockedChevrons ? "[#]" : "[-]" ) );
				return title + $"\n{status}\n\n{(gate.DialledAddress == "" ? "------" : gate.DialledAddress)}\n{chevrons}\n\nIRIS {(gate.IrisClosed ? "CLOSED" : "OPEN")}";
			case 1:
				var target = gate.Target;
				return title + $"\nNAME     {Or( gate.GateName )}\nADDRESS  {Or( gate.Address )}\nGROUP    {gate.Group}\nTYPE     {gate.Type}\n"
					+ $"IRIS     {gate.IrisKind}\nLINK     {(target.IsValid() ? Or( target.GateName ) + "  " + target.Address : "none")}";
			default:
				var others = Stargate.FindAll( Scene ).Where( g => g != gate && !g.Private && g.Address != "" ).Take( 8 )
					.Select( g => $"{g.Address,-9} {Or( g.GateName )}" );
				var list = string.Join( "\n", others );
				return title + "\n" + (list == "" ? "NO KNOWN ADDRESSES" : list);
		}
	}

	static string Or( string s ) => string.IsNullOrEmpty( s ) ? "---" : s;
}
