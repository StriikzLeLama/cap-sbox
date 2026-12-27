// CAP's Derma windows (the Dakara panel, the shield core options, the bomb yield, the gate settings...): one
// options window built from code, since addons can't ship .razor panels. A device opens it on the presser's
// machine and sends the chosen values to the host itself:
//
//     CapWindow.Open( "Dakara Device Control Panel", GameObject )
//         .Slider( "Faster - Stronger", -5, 5, 0, 0.5f, v => power = v )
//         .Check( "Desintegrate Players", true, v => players = v )
//         .AddCommand( "Launch", () => Launch( power, players ) );
//
// Escape, the close button or walking away from the device closes it.

using Sandbox.UI;

/// <summary>A modal options window on the local screen.</summary>
[Title( "CAP Window" ), Icon( "tune" ), Hide]
public sealed class CapWindow : PanelComponent
{
	public string Title { get; set; } = "";
	/// <summary>The device it belongs to: the window closes when it goes away or the player walks off.</summary>
	public GameObject Owner { get; set; }

	/// <summary>On the left of the screen without darkening it, to see what the options change.</summary>
	public bool Side { get; set; }

	readonly List<Action<Panel>> _rows = new();
	/// <summary>Name of each tab, and the index of its first row.</summary>
	readonly List<string> _tabs = new();
	readonly List<int> _firstRows = new();
	readonly List<Action<Panel>> _buttons = new();
	/// <summary>Rows that follow a changing value, run every frame.</summary>
	readonly List<Action> _live = new();
	bool _built;

	/// <summary>Opens a window (closing any other) for the local player.</summary>
	public static CapWindow Open( string title, GameObject owner )
	{
		var scene = Game.ActiveScene;
		foreach ( var old in scene.GetAllComponents<CapWindow>().ToList() ) old.Close();
		var go = new GameObject( true, "cap_menu" ) { NetworkMode = NetworkMode.Never, Flags = GameObjectFlags.NotSaved };
		go.Components.Create<ScreenPanel>().ZIndex = 300;
		var menu = go.Components.Create<CapWindow>();
		menu.Title = title;
		menu.Owner = owner;
		return menu;
	}

	public void Close() => GameObject.Destroy();

	/// <summary>Starts a tab: the rows added from now on go in it.</summary>
	public CapWindow Tab( string name )
	{
		_tabs.Add( name );
		_firstRows.Add( _rows.Count );
		return this;
	}

	/// <summary>A line of text.</summary>
	public CapWindow Info( string text )
	{
		_rows.Add( p => { p.AddChild( new Label( text ) { Classes = "info" } ); } );
		return this;
	}

	/// <summary>A line of text that is read again every frame.</summary>
	public CapWindow Live( Func<string> text )
	{
		_rows.Add( p =>
		{
			var label = p.AddChild( new Label( text() ) { Classes = "live" } );
			_live.Add( () => { label.Text = text(); } );
		} );
		return this;
	}

	/// <summary>A scrolling list of lines to click.</summary>
	public CapWindow Pick( List<string> lines, Action<int> pick )
	{
		_rows.Add( p =>
		{
			var list = p.AddChild( new Panel { Classes = "list" } );
			for ( var i = 0; i < lines.Count; i++ )
			{
				var index = i;
				list.AddChild( MakeButton( lines[i], "line", () => { pick( index ); } ) );
			}
		} );
		return this;
	}

	/// <summary>
	/// Lists side by side, read again as they change: <paramref name="lines"/> gives the lines of list n, a click on one
	/// marks it and tells <paramref name="chosen"/> (list, line).
	/// </summary>
	public CapWindow Lists( List<string> heads, Func<int, List<string>> lines, Action<int, int> chosen )
	{
		_rows.Add( p =>
		{
			var row = p.AddChild( new Panel { Classes = "columns" } );
			for ( var i = 0; i < heads.Count; i++ )
			{
				var list = i;
				var column = row.AddChild( new Panel { Classes = "column" } );
				if ( heads[i] != "" ) column.AddChild( new Label( heads[i] ) { Classes = "info" } );
				var box = column.AddChild( new Panel { Classes = "list" } );
				var shown = "";
				var marked = "";
				TimeSince read = 10f;
				_live.Add( () =>
				{
					if ( read < 0.3f ) return;
					read = 0f;
					var now = lines( list );
					var all = string.Join( "\n", now );
					if ( all == shown && all != "" ) return;
					shown = all;
					box.DeleteChildren( true );
					if ( now.Count == 0 ) box.AddChild( new Label( "Nothing here" ) { Classes = "info" } );
					var buttons = new List<Sandbox.UI.Button>();
					for ( var n = 0; n < now.Count; n++ )
					{
						var line = n;
						var b = MakeButton( now[n], "line", () =>
						{
							marked = now[line];
							foreach ( var x in buttons ) x.SetClass( "chosen", x == buttons[line] );
							chosen( list, line );
						} );
						b.SetClass( "chosen", now[n] == marked );
						buttons.Add( b );
						box.AddChild( b );
					}
				} );
			}
		} );
		return this;
	}

	public CapWindow Check( string label, bool value, Action<bool> set )
	{
		_rows.Add( p =>
		{
			var c = new Checkbox { LabelText = label, Value = value };
			c.ValueChanged = v => { set( v ); };
			p.AddChild( c );
		} );
		return this;
	}

	public CapWindow Slider( string label, float min, float max, float value, float step, Action<float> set )
	{
		_rows.Add( p =>
		{
			var row = p.AddChild( new Panel { Classes = "row" } );
			row.AddChild( new Label( label ) { Classes = "name" } );
			var s = new SliderControl( min, max, step ) { Value = value, ShowTextEntry = true };
			s.OnValueChanged = v => { set( v ); };
			row.AddChild( s );
		} );
		return this;
	}

	/// <summary>One of several options, as a row of buttons.</summary>
	public CapWindow Choice( string label, List<string> options, int value, Action<int> set )
	{
		_rows.Add( p =>
		{
			var row = p.AddChild( new Panel { Classes = "row" } );
			row.AddChild( new Label( label ) { Classes = "name" } );
			var group = row.AddChild( new Panel { Classes = "choices" } );
			var buttons = new List<Sandbox.UI.Button>();
			for ( var i = 0; i < options.Count; i++ )
			{
				var index = i;
				var b = MakeButton( options[i], "", () => { set( index ); foreach ( var x in buttons ) x.SetClass( "chosen", x == buttons[index] ); } );
				b.SetClass( "chosen", i == value );
				buttons.Add( b );
				group.AddChild( b );
			}
		} );
		return this;
	}

	/// <summary>Options that can be on together, as a row of buttons: a bit for each.</summary>
	public CapWindow Toggles( string label, List<string> options, int bits, Action<int> set )
	{
		_rows.Add( p =>
		{
			var row = p.AddChild( new Panel { Classes = "row" } );
			row.AddChild( new Label( label ) { Classes = "name" } );
			var group = row.AddChild( new Panel { Classes = "choices" } );
			var now = bits;
			var buttons = new List<Sandbox.UI.Button>();
			for ( var i = 0; i < options.Count; i++ )
			{
				var index = i;
				var b = MakeButton( options[i], "", () =>
				{
					now ^= 1 << index;
					buttons[index].SetClass( "chosen", (now & 1 << index) != 0 );
					set( now );
				} );
				b.SetClass( "chosen", (bits & 1 << i) != 0 );
				buttons.Add( b );
				group.AddChild( b );
			}
		} );
		return this;
	}

	/// <summary>A row of buttons that do something and leave the window open.</summary>
	public CapWindow Buttons( List<string> labels, Action<int> click )
	{
		_rows.Add( p =>
		{
			var group = p.AddChild( new Panel { Classes = "choices" } );
			for ( var i = 0; i < labels.Count; i++ )
			{
				var index = i;
				group.AddChild( MakeButton( labels[i], "wide", () => { click( index ); } ) );
			}
		} );
		return this;
	}

	/// <summary>
	/// A keyboard of gate symbols, with the Milky Way's drawings or as letters. Those that <paramref name="lit"/> says are
	/// marked, read every frame.
	/// </summary>
	public CapWindow Keys( string symbols, bool drawn, Action<char> click, Func<char, bool> lit )
	{
		_rows.Add( p =>
		{
			var board = p.AddChild( new Panel { Classes = "keys" } );
			foreach ( var one in symbols )
			{
				var symbol = one;
				var cell = drawn ? CapGateRing.Glyph( symbol ) : -1;
				var key = MakeButton( cell < 0 ? (symbol == '#' ? "⌂" : symbol.ToString()) : "", "key", () => { click( symbol ); } );
				board.AddChild( key );
				if ( cell >= 0 )
				{
					// A hole through which one cell of the sheet shows, 8 a row; a background's position ignores the screen's scale
					var sheet = key.AddChild( new Panel { Classes = "glyph" } ).AddChild( new Panel { Classes = "sheet" } );
					sheet.Style.SetBackgroundImage( Texture.Load( "materials/cap/glyphs_sg1.png" ) );
					sheet.Style.Left = Length.Pixels( -(cell % 8) * 30 );
					sheet.Style.Top = Length.Pixels( -(cell / 8) * 30 );
					key.AddChild( new Label( symbol == '#' ? "" : symbol.ToString() ) { Classes = "letter" } );
				}
				_live.Add( () => { key.SetClass( "chosen", lit( symbol ) ); } );
			}
		} );
		return this;
	}

	/// <summary>
	/// A text field. With <paramref name="live"/>, it shows that value whenever it isn't being typed in; Enter runs
	/// <paramref name="submit"/>.
	/// </summary>
	public CapWindow Text( string label, string value, Action<string> set, Func<string> live = null, Action submit = null )
	{
		_rows.Add( p =>
		{
			var row = p.AddChild( new Panel { Classes = "row" } );
			row.AddChild( new Label( label ) { Classes = "name" } );
			var t = new TextEntry { Value = value ?? "" };
			t.OnTextEdited = v => { set( v ); };
			row.AddChild( t );
			if ( live is not null ) _live.Add( () => { if ( !t.HasFocus && t.Text != live() ) t.Text = live(); } );
			if ( submit is not null )
			{
				Action onSubmit = () => { submit(); };
				t.AddEventListener( "onsubmit", onSubmit );
			}
		} );
		return this;
	}

	/// <summary>A button at the bottom; it closes the window after <paramref name="click"/> unless told to stay.</summary>
	public CapWindow AddCommand( string label, Action click, bool stay = false )
	{
		_buttons.Add( bar => { bar.AddChild( MakeButton( label, "action", () => { click?.Invoke(); if ( !stay ) Close(); } ) ); } );
		return this;
	}

	/// <summary>A colour: three sliders and a sample of it.</summary>
	public CapWindow Tint( string label, Color value, Action<Color> set )
	{
		_rows.Add( p =>
		{
			var row = p.AddChild( new Panel { Classes = "row" } );
			row.AddChild( new Label( label ) { Classes = "name" } );
			var sample = row.AddChild( new Panel { Classes = "sample" } );
			var now = value;
			sample.Style.BackgroundColor = now;
			var parts = new[] { "R", "G", "B" };
			for ( var i = 0; i < 3; i++ )
			{
				var index = i;
				var line = p.AddChild( new Panel { Classes = "row" } );
				line.AddChild( new Label( parts[i] ) { Classes = "name part" } );
				var s = new SliderControl( 0f, 255f, 1f ) { Value = MathF.Round( (i == 0 ? now.r : i == 1 ? now.g : now.b) * 255f ), ShowTextEntry = true };
				s.OnValueChanged = v =>
				{
					now = index == 0 ? now.WithRed( v / 255f ) : index == 1 ? now.WithGreen( v / 255f ) : now.WithBlue( v / 255f );
					sample.Style.BackgroundColor = now;
					set( now );
				};
				line.AddChild( s );
			}
		} );
		return this;
	}

	Sandbox.UI.Button MakeButton( string text, string classes, Action click )
	{
		var b = new Sandbox.UI.Button { Text = text };
		if ( classes != "" ) b.AddClass( classes );
		Action onClick = () => { click(); };
		b.AddEventListener( "onclick", onClick );
		return b;
	}

	const string Css = @"
		.root { position: absolute; left: 0; top: 0; right: 0; bottom: 0; justify-content: center; align-items: center; background-color: rgba(0,0,0,0.35); pointer-events: all; font-family: Poppins; }
		.root.side { justify-content: flex-start; padding-left: 40px; background-color: rgba(0,0,0,0); }
		.page { flex-direction: column; gap: 10px; min-height: 150px; }
		.page.hidden { display: none; }
		.window { flex-direction: column; width: 500px; background-color: rgba(18,24,34,0.96); border: 1px solid rgba(110,170,230,0.5); border-radius: 6px; padding: 14px 18px; gap: 10px; color: #e8eef5; font-size: 15px; }
		.title { flex-direction: row; justify-content: space-between; align-items: center; font-size: 17px; font-weight: 600; color: #9fd0ff; padding-bottom: 6px; border-bottom: 1px solid rgba(110,170,230,0.3); }
		.close { padding: 0 6px; cursor: pointer; color: #c8d4e0; }
		.close:hover { color: white; }
		.row { flex-direction: row; align-items: center; gap: 10px; }
		.name { width: 150px; flex-shrink: 0; }
		.row > SliderControl, .row > TextEntry { flex-grow: 1; }
		.row > TextEntry { height: 28px; padding: 4px 8px; align-items: center; background-color: rgba(0,0,0,0.4); border: 1px solid rgba(110,170,230,0.35); border-radius: 3px; cursor: text; }
		.row > TextEntry:focus { border-color: #9fd0ff; }
		.sample { width: 60px; height: 18px; border-radius: 3px; border: 1px solid rgba(255,255,255,0.3); }
		.part { text-align: right; padding-right: 8px; color: #b8c4d0; font-size: 13px; }
		.info { color: #b8c4d0; font-size: 13px; }
		.live { color: #ffcf7a; }
		.list { flex-direction: column; max-height: 300px; overflow: scroll; gap: 3px; }
		.line { padding: 5px 10px; background-color: rgba(255,255,255,0.06); border-radius: 3px; cursor: pointer; flex-shrink: 0; }
		.line:hover { background-color: rgba(120,180,255,0.25); }
		.line.chosen { background-color: rgba(90,160,230,0.8); color: white; }
		.columns { flex-direction: row; gap: 10px; }
		.column { flex-direction: column; flex-grow: 1; flex-basis: 0; gap: 4px; }
		.column > .list { min-height: 150px; max-height: 200px; padding: 4px; background-color: rgba(0,0,0,0.3); border-radius: 3px; }
		.choices { flex-direction: row; flex-wrap: wrap; gap: 4px; flex-grow: 1; }
		.tabs { flex-grow: 0; }
		.choices > Button { padding: 3px 8px; background-color: rgba(255,255,255,0.08); border-radius: 3px; cursor: pointer; }
		.choices > Button.chosen { background-color: rgba(90,160,230,0.8); color: white; }
		.choices > Button.wide { padding: 5px 12px; }
		.choices > Button:hover { background-color: rgba(120,180,255,0.3); }
		.keys { flex-direction: row; flex-wrap: wrap; gap: 4px; }
		.key { width: 38px; height: 38px; position: relative; justify-content: center; align-items: center; background-color: rgba(255,255,255,0.07); border-radius: 4px; cursor: pointer; }
		.key:hover { background-color: rgba(120,180,255,0.3); }
		.key.chosen { background-color: rgba(230,130,30,0.75); }
		.glyph { width: 30px; height: 30px; position: relative; overflow: hidden; }
		.sheet { position: absolute; width: 240px; height: 150px; background-size: 100% 100%; background-repeat: no-repeat; }
		.letter { position: absolute; right: 3px; bottom: 0px; font-size: 10px; color: rgba(255,255,255,0.45); }
		.buttons { flex-direction: row; flex-wrap: wrap; justify-content: flex-end; gap: 8px; padding-top: 6px; }
		.action { padding: 5px 16px; background-color: rgba(90,160,230,0.85); border-radius: 4px; cursor: pointer; color: white; flex-shrink: 0; white-space: nowrap; }
		.action:hover { background-color: rgba(120,190,255,1); }
		Checkbox { flex-direction: row; align-items: center; gap: 8px; cursor: pointer; }
		Checkbox .checkmark { width: 18px; height: 18px; flex-shrink: 0; justify-content: center; align-items: center; font-size: 15px; border: 1px solid rgba(110,170,230,0.6); border-radius: 3px; background-color: rgba(0,0,0,0.4); color: rgba(0,0,0,0); }
		Checkbox.checked .checkmark { background-color: rgba(90,160,230,0.85); color: white; }
	";

	protected override void OnUpdate()
	{
		if ( Panel is null ) return;
		if ( !_built ) Build();
		foreach ( var update in _live ) update();

		if ( Input.EscapePressed ) { Input.EscapePressed = false; Close(); return; }
		if ( Owner is not null && !Owner.IsValid() ) { Close(); return; }
		var me = Scene.GetAllComponents<PlayerController>().FirstOrDefault( p => !p.IsProxy );
		if ( Owner.IsValid() && me.IsValid() && me.WorldPosition.Distance( Owner.WorldPosition ) > 600f + Owner.GetBounds().Size.Length * 0.5f ) Close();
	}

	void Build()
	{
		_built = true;
		Panel.StyleSheet.Parse( Css );
		Panel.AddClass( "root" );
		var window = Panel.AddChild( new Panel { Classes = "window" } );
		var title = window.AddChild( new Panel { Classes = "title" } );
		title.AddChild( new Label( Title ) );
		title.AddChild( MakeButton( "✕", "close", () => { Close(); } ) );
		Panel.SetClass( "side", Side );
		if ( _tabs.Count == 0 ) foreach ( var row in _rows ) row( window );
		else BuildTabs( window );
		if ( _buttons.Count == 0 ) return;
		var bar = window.AddChild( new Panel { Classes = "buttons" } );
		foreach ( var b in _buttons ) b( bar );
	}

	void BuildTabs( Panel window )
	{
		var head = window.AddChild( new Panel { Classes = "tabs choices" } );
		var pages = new List<Panel>();
		var heads = new List<Sandbox.UI.Button>();
		for ( var i = 0; i < _tabs.Count; i++ )
		{
			var index = i;
			var end = i + 1 < _tabs.Count ? _firstRows[i + 1] : _rows.Count;
			var b = MakeButton( _tabs[i], "", () =>
			{
				foreach ( var x in heads ) x.SetClass( "chosen", x == heads[index] );
				foreach ( var x in pages ) x.SetClass( "hidden", x != pages[index] );
			} );
			heads.Add( b );
			head.AddChild( b );
			var page = window.AddChild( new Panel { Classes = "page" } );
			pages.Add( page );
			for ( var r = _firstRows[i]; r < end; r++ ) _rows[r]( page );
			b.SetClass( "chosen", i == 0 );
			page.SetClass( "hidden", i != 0 );
		}
	}
}
