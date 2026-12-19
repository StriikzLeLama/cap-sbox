// Destiny console. Port of reference/cap_lua/lua/entities/destiny_console/ (Iziraider/Madman07; CC BY-NC-SA 4.0 / GPL, see LICENSE.md).
//
// Ported: the 18 buttons at their CAP positions (shared.lua). 1-8 toggle (lit skin, Toggles output), A/B pulse,
// Screen1/Screen2 pick which four rows (A-D or E-H) the screen shows, DHD dials the nearest gate's Dial Address
// (or closes it), the console lights up while someone is within 400 units, Alarm 1 loops the Destiny alarm and 2 the siren.
// Changed: Kino 1-4 hand the presser control of their Kino N (CAP showed its camera on the screen); the
// settings button's label window is the C menu (NameA..NameH). Not ported: wire I/O other than Alarm/Toggles.

/// <summary>One pressable spot on the Destiny console.</summary>
[Hide]
public sealed class DestinyConsoleButton : Component, Component.IPressable
{
	public DestinyConsole Console { get; set; }
	public int Index { get; set; }

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) => new IPressable.Tooltip( DestinyConsole.Label( Index ), "touch_app", null );
	bool IPressable.Press( IPressable.Event e )
	{
		Console?.RequestPress( Index );
		return true;
	}
}

[Title( "Destiny Console" ), Icon( "keyboard" ), Pip( PipCategory.Device )]
public sealed class DestinyConsole : Component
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

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog, Title( "Toggles" )]
	public SignalOutput TogglesSignal { get; set; } = new();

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
		: "Settings (C menu)";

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
			var go = new GameObject( GameObject, true, "button" ) { NetworkMode = NetworkMode.Never, LocalPosition = Pos[i] };
			go.Components.Create<BoxCollider>().Scale = new Vector3( 2.5f, 2.5f, 2f );
			var b = go.Components.Create<DestinyConsoleButton>();
			b.Console = this;
			b.Index = i;
		}

		// In front of the screen's centre (screen.mdl bounds, turned into the entity frame), so the tilted glass doesn't hide it.
		var display = new GameObject( GameObject, true, "display" ) { NetworkMode = NetworkMode.Never, LocalPosition = new Vector3( 5f, 7.5f, 41f ) };
		_screen = display.Components.Create<TextRenderer>();
		_screen.Billboard = TextRenderer.BillboardMode.Always;
		_screen.Scale = 0.035f;
	}

	public void RequestPress( int i ) => Press( i );

	[Rpc.Host]
	void Press( int i )
	{
		if ( _busy < 0.5f ) return;
		_busy = 0;
		var pos = WorldTransform.PointToWorld( Pos[i] );

		if ( i <= 8 )
		{
			Toggles ^= 1 << (i - 1);
			TogglesSignal.Emit( this, (float)(Toggles & 0xff) );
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
			var me = Rpc.Caller?.Id ?? Guid.Empty;
			var mine = Scene.GetAllComponents<Kino>().Where( k => k.BelongsTo( me ) ).ToList();
			var n = i - 13;
			if ( n < mine.Count ) mine[n].TakeControl( me );
			CapFx.BroadcastSound( "button/button_press3.wav", pos, 1f, 1f );
		}
		else if ( i == 17 )
		{
			CapFind.DialOrClose( CapFind.Gate( Scene, WorldPosition, StargateConfig.MobileDhdRange ) );
			CapFx.BroadcastSound( "button/button_press1.wav", pos, 1f, 1f );
		}
		else CapFx.BroadcastSound( "button/button_press1.wav", pos, 1f, 1f );
	}

	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost ) return;
		var lit = (Toggles & 0xff) | (_pulseA < 0.5f ? 1 << 8 : 0) | (_pulseB < 0.5f ? 1 << 9 : 0);
		if ( lit != Toggles ) Toggles = lit;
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
				lines.Add( $"{names[r]}  {(v < values.Length ? values[v].Trim() : "")}" );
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
public sealed class AppleCore : Component
{
	[Property] public GameObject ConsolePrefab { get; set; }

	protected override void OnStart()
	{
		if ( IsProxy || !ConsolePrefab.IsValid() || GameObject.Children.Any( c => c.Name == "console" ) ) return;
		// SpawnConsole: at the model's "Console" attachment (read from core.mdl, it sits on a bone), turned -90.
		var console = ConsolePrefab.Clone( WorldTransform.ToWorld( new Transform( new Vector3( -15.3f, -37.59f, 8.5f ), Rotation.FromYaw( -120 ) ) ) );
		console.Name = "console";
		console.SetParent( GameObject, true );
		console.NetworkSpawn();
	}
}
