// Destiny console. Port of reference/cap_lua/lua/entities/destiny_console/ (Iziraider/Madman07; CC BY-NC-SA 4.0 / GPL, see LICENSE.md).
//
// Ported: the 18 buttons at their CAP positions (shared.lua). 1-8 toggle (lit skin, Toggles output), A/B pulse,
// Screen1/Screen2 pick which four rows (A-D or E-H) the screen shows, DHD opens the nearest gate's dial menu, the
// screen's button opens the window that names the rows, the console lights up while someone is within 400 units, Alarm 1 loops the Destiny alarm and 2 the siren.
// Changed: Kino 1-4 hand the presser control of their Kino N (CAP showed its camera on the screen).
// Signals: Alarm and the row values A-H in; Toggles, the eight buttons, and A and B (pulses) out.

/// <summary>One pressable spot on the Destiny console.</summary>
[Hide]
public sealed class CapDestinyConsoleButton : Component, Component.IPressable
{
	public CapDestinyConsole Console { get; set; }
	public int Index { get; set; }

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) => new IPressable.Tooltip( CapDestinyConsole.Label( Index ), "touch_app", null );
	bool IPressable.Press( IPressable.Event e )
	{
		if ( Console.IsValid() ) Console.PressedBy( Index );
		return true;
	}
}

[Title( "Destiny Console" ), Icon( "keyboard" ), Pip( PipCategory.Device )]
public sealed class CapDestinyConsole : Component
{
	[Property, ClientEditable] public string NameA { get; set; } = "Power";
	[Property, ClientEditable] public string NameB { get; set; } = "Shields";
	[Property, ClientEditable] public string NameC { get; set; } = "Hull";
	[Property, ClientEditable] public string NameD { get; set; } = "Life support";
	[Property, ClientEditable] public string NameE { get; set; } = "";
	[Property, ClientEditable] public string NameF { get; set; } = "";
	[Property, ClientEditable] public string NameG { get; set; } = "";
	[Property, ClientEditable] public string NameH { get; set; } = "";

	/// <summary>Row values, shown next to the names (CAP: wire inputs A..H).</summary>
	[Property, ClientEditable] public string Values { get; set; } = "100,100,100,100,0,0,0,0";

	/// <summary>0 off, 1 the Destiny alarm, 2 the siren.</summary>
	[Property, ClientEditable, Sync( SyncFlags.FromHost ), Range( 0, 2 )] public int Alarm { get; set; }

	[SignalInput( Id = nameof( AlarmInput ), Default = true ), Title( "Alarm" )]
	public void AlarmInput( float v ) { if ( Networking.IsHost ) Alarm = (int)MathF.Round( v ); }

	/// <summary>Buttons 1-8 as bits (bit 0 = button 1); A/B lit while pulsed (bits 8, 9).</summary>
	[Sync( SyncFlags.FromHost )] public int Toggles { get; set; }
	[Sync( SyncFlags.FromHost )] public int Page { get; set; } = 1;

	// The values the A..H inputs last got; NaN: none, the row shows its Values entry
	[Sync( SyncFlags.FromHost )] public NetList<float> Inputs { get; set; } = new();

	void SetValue( int i, float v )
	{
		if ( !Networking.IsHost ) return;
		while ( Inputs.Count < 8 ) Inputs.Add( float.NaN );
		Inputs[i] = v;
	}

	[SignalInput( Id = nameof( ValueA ) ), Title( "Value A" )] public void ValueA( float v ) => SetValue( 0, v );
	[SignalInput( Id = nameof( ValueB ) ), Title( "Value B" )] public void ValueB( float v ) => SetValue( 1, v );
	[SignalInput( Id = nameof( ValueC ) ), Title( "Value C" )] public void ValueC( float v ) => SetValue( 2, v );
	[SignalInput( Id = nameof( ValueD ) ), Title( "Value D" )] public void ValueD( float v ) => SetValue( 3, v );
	[SignalInput( Id = nameof( ValueE ) ), Title( "Value E" )] public void ValueE( float v ) => SetValue( 4, v );
	[SignalInput( Id = nameof( ValueF ) ), Title( "Value F" )] public void ValueF( float v ) => SetValue( 5, v );
	[SignalInput( Id = nameof( ValueG ) ), Title( "Value G" )] public void ValueG( float v ) => SetValue( 6, v );
	[SignalInput( Id = nameof( ValueH ) ), Title( "Value H" )] public void ValueH( float v ) => SetValue( 7, v );

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog, Title( "Toggles" )]
	public SignalOutput TogglesSignal { get; set; } = new();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool, Title( "Button 1" )] public SignalOutput Out1 { get; set; } = new();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool, Title( "Button 2" )] public SignalOutput Out2 { get; set; } = new();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool, Title( "Button 3" )] public SignalOutput Out3 { get; set; } = new();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool, Title( "Button 4" )] public SignalOutput Out4 { get; set; } = new();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool, Title( "Button 5" )] public SignalOutput Out5 { get; set; } = new();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool, Title( "Button 6" )] public SignalOutput Out6 { get; set; } = new();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool, Title( "Button 7" )] public SignalOutput Out7 { get; set; } = new();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool, Title( "Button 8" )] public SignalOutput Out8 { get; set; } = new();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool, Title( "A" )] public SignalOutput OutA { get; set; } = new();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool, Title( "B" )] public SignalOutput OutB { get; set; } = new();

	// shared.lua ButtonPos, Source frame (forward, left, up). Index 1-18.
	static readonly Vector3[] Pos =
	{
		default,
		new( 7.5f, -38.4f, 33.9f ), new( 6.1f, -35.6f, 33.9f ), new( 4.8f, -32.9f, 33.9f ), new( 3.5f, -30.3f, 33.9f ),
		new( 9.5f, -37.8f, 33.9f ), new( 8.1f, -35.1f, 33.9f ), new( 6.8f, -32.4f, 33.9f ), new( 5.4f, -29.7f, 33.9f ),
		new( 10.8f, -35.3f, 33.9f ), new( 8.7f, -31.2f, 33.9f ),
		new( -1.8f, -21.7f, 34.2f ), new( -0.5f, -20.7f, 34.2f ),
		new( -0.2f, 27.6f, 33.9f ), new( 2.6f, 26.4f, 33.9f ), new( 5.5f, 25.2f, 33.9f ), new( 8.3f, 24.0f, 33.9f ),
		new( 7.4f, 32.8f, 33.8f ), new( -7.8f, -1.4f, 43.7f ),
	};

	// The button models, by index (the converted model's child names).
	static readonly string[] Models =
	{
		"", "butt_1", "butt_2", "butt_3", "butt_4", "butt_5", "butt_6", "butt_7", "butt_8", "butt_a", "butt_b",
		"butt_s1", "butt_s2", "butt_k1", "butt_k2", "butt_k3", "butt_k4", "butt_dhd", "",
	};

	public static string Label( int i ) =>
		i <= 8 ? i.ToString()
		: i == 9 ? "A"
		: i == 10 ? "B"
		: i <= 12 ? $"Screen {i - 10}"
		: i <= 16 ? $"Kino {i - 12}"
		: i == 17 ? "DHD"
		: "Settings";

	TimeSince _busy;
	TimeSince _pulseA, _pulseB;
	TextRenderer _screen;
	SoundHandle _alarm;
	int _alarmPlaying;

	protected override void OnStart()
	{
		_pulseA = 10f; _pulseB = 10f;
		for ( var i = 1; i < Pos.Length; i++ )
		{
			var go = new GameObject( GameObject, true, "button" ) { NetworkMode = NetworkMode.Never, Flags = GameObjectFlags.NotSaved, LocalPosition = Pos[i] };
			go.Components.Create<BoxCollider>().Scale = new Vector3( 2.5f, 2.5f, 2f );
			var b = go.Components.Create<CapDestinyConsoleButton>();
			b.Console = this;
			b.Index = i;
		}

		// In front of the screen's centre (screen.mdl bounds, turned into the entity frame), so the tilted glass doesn't hide it.
		var display = new GameObject( GameObject, true, "display" ) { NetworkMode = NetworkMode.Never, Flags = GameObjectFlags.NotSaved, LocalPosition = new Vector3( 5f, 7.5f, 41f ) };
		_screen = display.Components.Create<TextRenderer>();
		_screen.Billboard = TextRenderer.BillboardMode.Always;
		_screen.Scale = 0.035f;
	}

	/// <summary>On the presser's machine: the DHD and settings buttons open their window there.</summary>
	public void PressedBy( int i )
	{
		Press( i );
		if ( i == 17 && CapFind.Gate( Scene, WorldPosition, CapStargateConfig.MobileDhdRange ) is { } gate ) CapDialMenu.Open( gate, GameObject );
		else if ( i == 18 ) OpenSettings();
	}

	void OpenSettings()
	{
		var names = new List<string> { NameA, NameB, NameC, NameD, NameE, NameF, NameG, NameH };
		var w = CapWindow.Open( "Destiny Console Settings", GameObject );
		w.Info( "The names of the eight values the screen shows: A to D on Screen 1, E to H on Screen 2." );
		for ( var i = 0; i < 8; i++ )
		{
			var row = i;
			w.Text( $"Value{(char)('A' + i)} Description", names[i], v => { names[row] = v; } );
		}
		w.AddCommand( "Save", () => { SetNames( string.Join( "\n", names ) ); } );
		w.AddCommand( "Cancel", null );
	}

	[Rpc.Host]
	void SetNames( string joined )
	{
		var n = (joined ?? "").Split( '\n' );
		if ( n.Length != 8 || CapCombat.PlayerOfCaller( Scene ) is not { } player || player.WorldPosition.Distance( WorldPosition ) > 1000f ) return;
		ShowNames( string.Join( "\n", n.Select( s => s.Length > 40 ? s.Substring( 0, 40 ) : s ) ) );
	}

	[Rpc.Broadcast( NetFlags.HostOnly )]
	void ShowNames( string joined )
	{
		var n = joined.Split( '\n' );
		NameA = n[0]; NameB = n[1]; NameC = n[2]; NameD = n[3]; NameE = n[4]; NameF = n[5]; NameG = n[6]; NameH = n[7];
	}

	[Rpc.Host]
	void Press( int i )
	{
		if ( _busy < 0.5f ) return;
		_busy = 0;
		var pos = WorldTransform.PointToWorld( Pos[i] );

		if ( i <= 8 )
		{
			Toggles ^= 1 << (i - 1);
			CapFx.BroadcastSound( "button/button_press2.wav", pos, 1f, 1f );
		}
		else if ( i <= 10 )
		{
			if ( i == 9 ) _pulseA = 0; else _pulseB = 0;
			CapFx.BroadcastSound( "button/button_press4.wav", pos, 1f, 1f );
		}
		else if ( i <= 12 )
		{
			Page = i - 10;
			CapFx.BroadcastSound( "button/button_press3.wav", pos, 1f, 1f );
		}
		else if ( i <= 16 )
		{
			// Your Kino number i-12.
			var me = Rpc.Caller;
			var mine = Scene.GetAllComponents<CapKino>().Where( k => CapFind.OwnedBy( k.GameObject, me ) ).OrderBy( k => k.GameObject.Id ).ToList();
			var n = i - 13;
			if ( me is not null && n < mine.Count && !mine[n].Controlled ) mine[n].TakeControl( me.Id );
			CapFx.BroadcastSound( "button/button_press3.wav", pos, 1f, 1f );
		}
		else CapFx.BroadcastSound( "button/button_press1.wav", pos, 1f, 1f );
	}

	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost ) return;
		var lit = (Toggles & 0xff) | (_pulseA < 0.5f ? 1 << 8 : 0) | (_pulseB < 0.5f ? 1 << 9 : 0);
		if ( lit != Toggles ) Toggles = lit;
		TogglesSignal.Emit( this, (float)(Toggles & 0xff) );
		var outs = new[] { Out1, Out2, Out3, Out4, Out5, Out6, Out7, Out8, OutA, OutB };
		for ( var i = 0; i < outs.Length; i++ ) outs[i].Emit( this, (Toggles & (1 << i)) != 0 );
	}

	protected override void OnUpdate()
	{
		var near = Scene.GetAllComponents<PlayerController>().Any( p => p.WorldPosition.Distance( WorldPosition ) < 400f );
		var model = GameObject.Children.FirstOrDefault( c => c.Name == "model" );
		if ( model.IsValid() )
		{
			SetSkin( model, near );
			foreach ( var part in model.Children )
			{
				var i = Array.IndexOf( Models, part.Name );
				if ( i <= 0 ) continue;
				var on = i <= 10 ? (Toggles & (1 << (i - 1))) != 0 : i <= 12 && Page == i - 10;
				SetSkin( part, on );
			}
		}

		if ( _screen.IsValid() )
		{
			_screen.Enabled = near;
			var names = Page == 1 ? new[] { NameA, NameB, NameC, NameD } : new[] { NameE, NameF, NameG, NameH };
			var values = (Values ?? "").Split( ',' );
			var lines = new List<string>();
			for ( var r = 0; r < 4; r++ )
			{
				var v = (Page - 1) * 4 + r;
				var wired = v < Inputs.Count && !float.IsNaN( Inputs[v] );
				lines.Add( $"{names[r]}  {(wired ? Inputs[v].ToString( "0.##" ) : v < values.Length ? values[v].Trim() : "")}" );
			}
			_screen.TextScope = new TextRendering.Scope( string.Join( "\n", lines ), new Color( 0.75f, 0.9f, 1f ), 40 );
		}

		// Alarm 1 loops destiny_alarm, 2 the siren, 0 stops them.
		if ( Alarm != _alarmPlaying || Alarm > 0 && (!_alarm.IsValid() || !_alarm.IsPlaying) )
		{
			if ( _alarm.IsValid() ) _alarm.Stop( 0.2f );
			_alarmPlaying = Alarm;
			if ( Alarm > 0 )
			{
				_alarm = Sound.PlayFile( SoundFile.Load( Alarm == 1 ? "sounds/alarm/destiny_alarm.vsnd" : "sounds/alarm/destiny_siren.vsnd" ), 0.8f, 1f );
				_alarm.Position = WorldPosition;
			}
		}
	}

	static void SetSkin( GameObject go, bool on )
	{
		var mr = go.Components.Get<ModelRenderer>();
		if ( mr is null ) return;
		var want = on ? "skin1" : "default";
		if ( mr.MaterialGroup != want ) mr.MaterialGroup = want;
	}

	protected override void OnDestroy()
	{
		if ( _alarm.IsValid() ) _alarm.Stop( 0f );
	}
}

/// <summary>
/// Apple Core (apple_core.lua, assassin21/Madman07): the Destiny's core pillar, which comes with a Destiny console.
/// Not ported: its resource network (RD3), which has no equivalent here.
/// </summary>
[Title( "Apple Core" ), Icon( "settings_input_component" ), Pip( PipCategory.Device )]
public sealed class CapAppleCore : Component
{
	[Property] public GameObject ConsolePrefab { get; set; }

	protected override void OnStart()
	{
		if ( IsProxy || !ConsolePrefab.IsValid() ) return;
		if ( GameObject.Children.FirstOrDefault( c => c.Name == "console" ) is { } there ) { Join( there ); return; }
		// SpawnConsole: at the model's "Console" attachment (read from core.mdl, it sits on a bone), turned -90.
		var console = ConsolePrefab.Clone( WorldTransform.ToWorld( new Transform( new Vector3( -15.3f, -37.59f, 8.5f ), Rotation.FromYaw( -120 ) ) ) );
		console.Name = "console";
		console.SetParent( GameObject, true );
		Join( console );
		console.NetworkSpawn();
	}

	/// <summary>One piece with the core, as CAP welds it: with a body of its own it pushed the core around once loose.
	/// After it was parented: the other way round its colliders belong to no body.</summary>
	static void Join( GameObject console ) => console.Components.Get<Rigidbody>( true )?.Destroy();
}
