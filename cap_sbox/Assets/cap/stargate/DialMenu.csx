// The stargate dial menu: Use on a gate (CAP: stargate_base/cl_init.lua, stargatemenus.lua "Dial Address" window).
// Address book of the gates this one reaches, an address field, Dial (slow, the ring turns), Fast dial (DHD) and
// Close gate. Built in code on a local ScreenPanel: scripts have no Razor.
// Not ported: CAP's Nox dial mode, editing the gate's own name/address here (it is in the C menu).

using Sandbox.UI;

[Hide]
public sealed class DialMenu : Component
{
	public Stargate Gate { get; set; }

	const string Css = @"
.capdial { position: absolute; left: 50%; top: 50%; width: 560px; transform: translate( -50% -50% );
  flex-direction: column; background-color: rgba( 12, 18, 28, 0.94 ); border: 2px solid #4a6d8f; border-radius: 6px;
  padding: 16px; gap: 10px; pointer-events: all; font-family: Poppins; color: #dfe9f3; font-size: 15px; }
.capdial .title { font-size: 22px; font-weight: 700; color: #9fd0ff; }
.capdial .status { color: #ffcf7a; }
.capdial .list { flex-direction: column; max-height: 300px; overflow: scroll; gap: 3px; }
.capdial .entryrow { flex-direction: row; gap: 8px; align-items: center; }
.capdial .row { flex-direction: row; gap: 8px; }
.capdial .gate { padding: 6px 10px; background-color: rgba( 255, 255, 255, 0.06 ); border-radius: 4px; cursor: pointer; }
.capdial .gate:hover { background-color: rgba( 120, 180, 255, 0.25 ); }
.capdial .btn { padding: 8px 14px; background-color: #2b4a6b; border-radius: 4px; cursor: pointer; }
.capdial .btn:hover { background-color: #3d6994; }
.capdial .btn.red { background-color: #6b2b2b; }
.capdial .entry { flex-grow: 1; padding: 6px 10px; background-color: rgba( 0, 0, 0, 0.5 ); border: 1px solid #4a6d8f; font-size: 18px; }
";

	Panel _root;
	TextEntry _entry;
	Label _status;

	/// <summary>Opens the menu for <paramref name="gate"/> on this machine (one at a time).</summary>
	public static void Open( Stargate gate )
	{
		foreach ( var old in gate.Scene.GetAllComponents<DialMenu>().ToList() ) old.GameObject.Destroy();
		var go = new GameObject( true, "cap_dial_menu" ) { NetworkMode = NetworkMode.Never };
		var screen = go.Components.Create<ScreenPanel>();
		screen.ZIndex = 200;
		go.Components.Create<DialMenu>().Gate = gate;
	}

	public void Close() => GameObject.Destroy();

	protected override void OnStart()
	{
		var root = Components.Get<ScreenPanel>().GetPanel();
		root.StyleSheet.Parse( Css );
		_root = root.AddChild<Panel>( "capdial" );

		var title = _root.AddChild<Label>( "title" );
		title.Text = $"{(Gate.GateName == "" ? "Stargate" : Gate.GateName)}  ({Gate.Address})";
		_status = _root.AddChild<Label>( "status" );

		var list = _root.AddChild<Panel>( "list" );
		var book = Gate.AddressBook().Where( g => !g.Blocked ).ToList();
		if ( book.Count == 0 ) list.AddChild<Label>().Text = "No gate in the address book.";
		foreach ( var g in book )
		{
			var dial = Gate.DialStringTo( g );
			var row = list.AddChild<Label>( "gate" );
			row.Text = $"{(g.GateName == "" ? "N/A" : g.GateName)}    {dial}";
			row.AddEventListener( "onclick", () => _entry.Text = dial );
		}

		var entryRow = _root.AddChild<Panel>( "entryrow" );
		entryRow.AddChild<Label>().Text = "Address";
		_entry = entryRow.AddChild<TextEntry>( "entry" );
		_entry.Placeholder = "ABCDEF#";

		var buttons = _root.AddChild<Panel>( "row" );
		AddButton( buttons, "Dial", "", () => { Gate.Dial( _entry.Text, fast: false ); } );
		AddButton( buttons, "Fast dial", "", () => { Gate.Dial( _entry.Text, fast: true ); } );
		AddButton( buttons, "Close gate", "red", () => { Gate.Close(); } );
		AddButton( buttons, "Exit", "", () => { Close(); } );
	}

	static void AddButton( Panel parent, string text, string extra, Action onClick )
	{
		var b = parent.AddChild<Label>( "btn" );
		if ( extra != "" ) b.AddClass( extra );
		b.Text = text;
		b.AddEventListener( "onclick", onClick );
	}

	protected override void OnUpdate()
	{
		if ( !Gate.IsValid() ) { Close(); return; }
		_status.Text = Gate.State == GateState.Idle ? "Idle"
			: $"{Gate.State}  {Gate.DialledAddress}  {Gate.LockedChevrons}/{Gate.DialChevrons}";
		// walking away closes it, like leaving CAP's window open does nothing useful
		if ( Scene.Camera is { } cam && cam.WorldPosition.Distance( Gate.WorldCenter ) > 1500 ) Close();
	}
}
