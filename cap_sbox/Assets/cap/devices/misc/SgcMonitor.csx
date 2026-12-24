// A monitor of the SGC's computer: reference/cap_lua/lua/entities/sgc_monitor (glebqip / AlexALX; CC BY-NC-SA 4.0 / GPL,
// see LICENSE.md). It shows what an CapSgcServer near it knows, on one of eleven screens (SgcScreens.csx).
//
// As in CAP: Use turns it on and off, its keyboard (CapSgcKeyboard) picks the program with Ctrl, dials, scrolls and arms the
// self-destruct. CAP kept each screen's state in the screen; here what the host decides is on the monitor and what is only
// drawn is on every machine. CAP put its screen on any of Wiremod's screens; here on s&box's monitor, its television, or a
// wall screen of two sizes.

/// <summary>What the monitor looks like.</summary>
public enum CapSgcLook
{
	[Title( "Monitor" )] Monitor,
	[Title( "Television" )] Television,
	[Title( "Wall screen" )] Wall,
	[Title( "Big wall screen" )] BigWall,
}

[Title( "SGC Monitor" ), Icon( "monitor" ), Pip( PipCategory.Device )]
public sealed class CapSgcMonitor : CapDevice, Component.IPressable
{
	/// <summary>In CAP's order: number 1 is the first.</summary>
	public static readonly string[] Programs = { "Dialing computer", "Address book", "Gate data monitor", "Gate integrity monitor", "Galaxy map", "7 Chevron", "Gate active", "Energy output (movie)", "Energy output (series)", "Energy flux", "MALP Screen" };

	/// <summary>Which of <see cref="Programs"/> it shows, from 1.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Range( 1, 11 ), Step( 1 )] public int Program { get; set; } = 1;
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Title( "Model" )] public CapSgcLook Look { get; set; }
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Title( "Find a server" )] public bool FindServer { get; set; } = true;
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, SignalInput, Title( "Disable Use" )] public bool UseDisabled { get; set; }
	/// <summary>It comes with a keyboard in front of it, and takes it along when it goes.</summary>
	[Property] public bool WithKeyboard { get; set; } = true;

	// ---- What the host decides -------------------------------------------------------------------

	[Sync( SyncFlags.FromHost )] public bool On { get; private set; } = true;
	[Sync( SyncFlags.FromHost )] public CapSgcServer Server { get; private set; }
	/// <summary>The line of the program menu, 0 when it is closed, and the first line it shows.</summary>
	[Sync( SyncFlags.FromHost )] public int Menu { get; private set; }
	[Sync( SyncFlags.FromHost )] public int MenuScroll { get; private set; }
	/// <summary>What is typed on the dialing computer.</summary>
	[Sync( SyncFlags.FromHost )] public string Entered { get; private set; } = "";
	/// <summary>The address book: the line picked, and where it is scrolled to.</summary>
	[Sync( SyncFlags.FromHost )] public int Picked { get; private set; }
	[Sync( SyncFlags.FromHost )] public float Scroll { get; private set; }
	[Sync( SyncFlags.FromHost )] public float MapX { get; private set; }
	[Sync( SyncFlags.FromHost )] public float MapY { get; private set; }
	[Sync( SyncFlags.FromHost )] public float MapZoom { get; private set; }
	/// <summary>Arming the self-destruct: 0 not, 1 typing a code, 2 checking it, -1 good, -2 wrong.</summary>
	[Sync( SyncFlags.FromHost )] public int ArmStage { get; private set; }
	/// <summary>How long the code is: only the host knows what it is.</summary>
	[Sync( SyncFlags.FromHost )] public int ArmLength { get; private set; }
	[Sync( SyncFlags.FromHost )] public string ArmName { get; private set; } = "";
	/// <summary>Stopping it: 0 typing a code, 1 good, 3 it has stopped.</summary>
	[Sync( SyncFlags.FromHost )] public int AbortStage { get; private set; }
	[Sync( SyncFlags.FromHost )] public string AbortCode { get; private set; } = "";
	[Sync( SyncFlags.FromHost )] public string AbortName { get; private set; } = "";
	/// <summary>Whose camera the MALP screen shows.</summary>
	[Sync( SyncFlags.FromHost )] public CapMalp Malp { get; private set; }

	public string ArmCode { get; private set; } = "";
	/// <summary>The self-destruct key is held down.</summary>
	public bool HoldsKey { get; private set; }

	/// <summary>The program on screen, or 0 without a server that runs.</summary>
	public int Screen => On && Server.IsValid() && Server.Running ? Program.Clamp( 1, Programs.Length ) : 0;

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool( Default = true ), Title( "On" )]
	public SignalOutput OnSignal { get; set; } = new();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog, Title( "Program" )]
	public SignalOutput ProgramSignal { get; set; } = new();

	[SignalInput( Id = nameof( ToggleInput ), Default = true ), Title( "Toggle" )]
	public void ToggleInput( bool toggle ) { if ( Networking.IsHost && toggle ) On = !On; }

	TimeSince _linked, _checked, _wrong, _aborted;
	int _scrolling, _mapX, _mapY, _mapZoom, _malp;
	int _count;
	bool _wasDestructing;

	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost ) return;
		OnSignal.Emit( this, On );
		ProgramSignal.Emit( this, (float)Screen );
		if ( _linked > 1f )
		{
			_linked = 0;
			if ( FindServer && !Server.IsValid() )
				Server = Scene.GetAllComponents<CapSgcServer>().Where( s => s.WorldPosition.Distance( WorldPosition ) < CapSgcServer.Reach )
					.OrderBy( s => s.WorldPosition.DistanceSquared( WorldPosition ) ).FirstOrDefault();
			if ( Screen == 11 && (!Malp.IsValid() || Malp.SignalLost) ) NextMalp( 0 );
		}
		if ( Screen == 0 ) { Menu = 0; return; }
		if ( Entered != "" && Server.Gate.IsValid() && Busy( Server.Gate ) ) Entered = "";
		if ( Program == 2 ) ScrollBook();
		if ( Program == 5 ) MoveMap();
		ThinkDestruct();
	}

	/// <summary>Is the gate doing something? A slow call doesn't show until its last chevron.</summary>
	public static bool Busy( CapStargate gate ) => gate.State is CapGateState.Dialling or CapGateState.Opening or CapGateState.Open && !gate.CalledSlowly || gate.Encoding != "";

	void ScrollBook()
	{
		var count = MathF.Max( Server.Addresses().Count - 1, 0f ).FloorToInt();
		if ( _scrolling != 0 ) Scroll += Time.Delta * 4f * _scrolling;
		Scroll = Scroll.Clamp( 0f, MathF.Max( count - 1, 0f ) );
		var top = Scroll.FloorToInt();
		Picked = Picked.Clamp( top, top + (Scroll > top ? 7 : 6) ).Clamp( 0, Math.Max( count - 1, 0 ) );
		_count = count;
	}

	void MoveMap()
	{
		MapZoom = (MapZoom + Time.Delta * 2f * _mapZoom).Clamp( 0f, 2f );
		var far = MapZoom * 1.11f;
		MapX = (MapX + Time.Delta * _mapX).Clamp( -far, far );
		MapY = (MapY + Time.Delta * _mapY).Clamp( -far, far );
	}

	void NextMalp( int step )
	{
		var all = Scene.GetAllComponents<CapMalp>().Where( m => !m.Destroyed ).OrderBy( m => m.Id ).ToList();
		if ( all.Count == 0 ) { Malp = null; return; }
		_malp = ((Malp.IsValid() ? all.IndexOf( Malp ) : _malp) + step + all.Count) % all.Count;
		Malp = all[_malp];
	}

	/// <summary>gate_active.lua Think</summary>
	void ThinkDestruct()
	{
		if ( ArmStage == 2 && _checked > 0.8f )
		{
			var who = Server.Destructing ? null : Server.Accept( this, ArmCode, false );
			ArmName = who ?? "";
			ArmStage = who is null ? -2 : -1;
			_wrong = 0;
		}
		if ( ArmStage == -2 && _wrong > 3f ) Disarm();
		// It has begun: those who watched the gate's data see it, the others only its warning
		if ( Server.Destructing && ArmStage != 0 )
		{
			if ( Program == 3 ) Program = 7;
			Disarm();
		}
		if ( _wasDestructing && !Server.Destructing )
		{
			if ( Program == 7 && AbortStage == 1 )
			{
				AbortStage = 3;
				_aborted = 0;
				CapFx.BroadcastSound( "glebqip/self_destruct_off.wav", WorldPosition, 1f, 1f );
			}
			else ClearAbort();
		}
		if ( AbortStage == 3 && _aborted > 10f ) ClearAbort();
		_wasDestructing = Server.Destructing;
	}

	void Disarm()
	{
		ArmStage = 0;
		ArmCode = "";
		ArmLength = 0;
	}

	void ClearAbort()
	{
		AbortStage = 0;
		AbortCode = "";
	}

	// ---- Keys (host) -----------------------------------------------------------------------------

	/// <summary>
	/// Host: a key of its keyboard goes down or up: "enter", "backspace", "up", "down", "left", "right", "pageup", "pagedown",
	/// "menu" (Ctrl), "destruct" (Delete), "iris" (Insert or \).
	/// </summary>
	public void Press( string key, bool down )
	{
		if ( !Networking.IsHost ) return;
		if ( key == "destruct" ) HoldsKey = down;
		if ( Screen == 0 ) return;
		var gate = Server.Gate;
		if ( down ) Server.Acknowledge();

		if ( key == "enter" && down && Menu > 0 )
		{
			Program = Menu;
			Menu = 0;
			Release();
			return;
		}
		if ( key == "menu" && down )
		{
			Menu = Menu > 0 ? 0 : Screen;
			MenuScroll = 0;
		}
		if ( Menu > 0 )
		{
			if ( key == "down" && down ) Menu = Math.Min( Programs.Length, Menu + 1 );
			if ( key == "up" && down ) Menu = Math.Max( 1, Menu - 1 );
			MenuScroll = Math.Clamp( MenuScroll, Math.Max( Menu - 8, 0 ), Menu - 1 );
			return;
		}

		if ( Program is 1 or 2 && gate.IsValid() && down )
		{
			if ( key == "iris" ) gate.ToggleIris();
			if ( key == "backspace" && Busy( gate ) )
			{
				if ( gate.Encoding != "" ) gate.Encode( "" );
				else gate.Close();
				return;
			}
		}
		var step = down ? 1 : 0;
		switch ( Program )
		{
			case 1:
				if ( !down || gate.IsValid() && Busy( gate ) ) break;
				if ( key == "backspace" && Entered != "" ) Entered = Entered.Substring( 0, Entered.Length - 1 );
				if ( key != "enter" || Entered.Length < 6 ) break;
				// Once for the point of origin, once more to dial
				if ( !Entered.EndsWith( CapStargateAddress.Origin ) ) Entered += CapStargateAddress.Origin;
				else
				{
					Server.Dial( Entered );
					Entered = "";
				}
				break;
			case 2:
				if ( key == "pagedown" ) _scrolling = step;
				if ( key == "pageup" ) _scrolling = -step;
				if ( !down || _count == 0 ) break;
				if ( key == "up" ) Pick( Picked - 1 );
				if ( key == "down" ) Pick( Picked + 1 );
				if ( key != "enter" || Picked + 1 >= Server.Addresses().Count ) break;
				Entered = Server.Addresses()[Picked + 1].Address;
				Program = 1;
				break;
			case 5:
				if ( key == "pageup" ) _mapZoom = step;
				if ( key == "pagedown" ) _mapZoom = -step;
				if ( key == "up" ) _mapY = -step;
				if ( key == "down" ) _mapY = step;
				if ( key == "left" ) _mapX = -step;
				if ( key == "right" ) _mapX = step;
				break;
			case 6:
				if ( key == "enter" && down && gate.IsValid() ) gate.RotateRing( !gate.Ring.Moving );
				break;
			case 11:
				if ( down && key is "left" or "right" ) NextMalp( key == "left" ? -1 : 1 );
				break;
		}
		if ( down ) DestructKey( key );
	}

	/// <summary>The line picked stays in sight: CAP only moved it within the lines shown.</summary>
	void Pick( int line )
	{
		Picked = line.Clamp( 0, _count - 1 );
		if ( Picked < Scroll ) Scroll = Picked;
		if ( Picked > Scroll + 6 ) Scroll = Picked - 6;
	}

	/// <summary>gate_active.lua Trigger: on the gate data and "Gate active" screens.</summary>
	void DestructKey( string key )
	{
		if ( Program is not (3 or 7) )
		{
			if ( ArmStage != 0 ) Disarm();
			return;
		}
		if ( key == "destruct" && ArmStage is not (-1 or -2) && !Server.Destructing )
		{
			var typing = ArmStage == 0;
			Disarm();
			ArmStage = typing ? 1 : 0;
			return;
		}
		if ( ArmStage == 1 )
		{
			if ( key == "backspace" && ArmCode != "" ) ArmCode = ArmCode.Substring( 0, ArmCode.Length - 1 );
			ArmLength = ArmCode.Length;
			if ( key != "enter" || ArmCode == "" ) return;
			ArmStage = 2;
			_checked = 0;
		}
		else if ( ArmStage != 0 )
		{
			if ( key == "enter" ) Disarm();
		}
		else if ( Server.Destructing && AbortStage == 0 )
		{
			if ( key == "backspace" && AbortCode != "" ) AbortCode = AbortCode.Substring( 0, AbortCode.Length - 1 );
			if ( key != "enter" || AbortCode == "" ) return;
			if ( Server.Accept( this, AbortCode, true ) is { } who )
			{
				AbortName = who;
				AbortStage = 1;
			}
			else AbortCode = "";
		}
	}

	/// <summary>Host: a character is typed.</summary>
	public void Type( char typed )
	{
		if ( !Networking.IsHost || Screen == 0 || Menu > 0 ) return;
		var c = char.ToUpperInvariant( typed );
		if ( c == '\\' ) { Press( "iris", true ); return; }
		Server.Acknowledge();
		if ( char.IsAsciiDigit( c ) && Program is (3 or 7) )
		{
			if ( ArmStage == 1 && ArmCode.Length < 8 )
			{
				ArmCode += c;
				ArmLength = ArmCode.Length;
			}
			else if ( ArmStage == 0 && Server.Destructing && AbortStage == 0 && AbortCode.Length < 8 ) AbortCode += c;
		}
		if ( Program != 1 || Server.Gate.IsValid() && Busy( Server.Gate ) ) return;
		if ( !CapStargateAddress.Symbols.Contains( c ) && c is not ('#' or '@' or '*') ) return;
		// Six symbols, up to eight for another galaxy, and the point of origin ends it
		if ( Entered.Contains( c ) || Entered.Contains( '#' ) || Entered.Length >= 9 || c == '#' && Entered.Length < 6 || c != '#' && Entered.Length >= 8 ) return;
		Entered += c;
	}

	/// <summary>Host: nobody is at the keyboard any more.</summary>
	public void Release()
	{
		_scrolling = _mapX = _mapY = _mapZoom = 0;
		HoldsKey = false;
	}

	// ---- Use, options ----------------------------------------------------------------------------

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) => new IPressable.Tooltip( On ? "Turn it off" : "Turn it on", "monitor", Hint );
	bool IPressable.CanPress( IPressable.Event e ) => !UseDisabled || Hint is not null;
	bool IPressable.Press( IPressable.Event e )
	{
		if ( !Asked( "SGC Monitor" ) && !UseDisabled ) RequestPower();
		return false;
	}

	[Rpc.Host]
	public void RequestPower() { if ( !UseDisabled ) On = !On; }

	public override void Settings( CapSettings s )
	{
		s.Pick( "Program", Programs.ToList(), Program - 1, v => { Program = v + 1; Menu = 0; } );
		s.Pick( "Model", new List<string> { "Monitor", "Television", "Wall screen", "Big wall screen" }, (int)Look, v => { Look = (CapSgcLook)v; } );
		s.Flag( "Find a server", FindServer, v => { FindServer = v; if ( !v ) Server = null; } );
		s.Flag( "Disable Use", UseDisabled, v => { UseDisabled = v; } );
	}

	// ---- Its body --------------------------------------------------------------------------------

	GameObject _body, _glass;
	CapSgcLook _built;
	CapSgcKeyboard _keyboard;

	/// <summary>How far its keyboard stands in front of it.</summary>
	public float Front => Look switch { CapSgcLook.Monitor => 22f, CapSgcLook.Television => 24f, _ => 12f };
	/// <summary>Host: made by it, so it goes with it.</summary>
	public void Own( CapSgcKeyboard keyboard ) => _keyboard = keyboard;

	/// <summary>s&amp;box's own monitor and television, or null for a wall screen.</summary>
	public static Model ModelOf( CapSgcLook look ) => look == CapSgcLook.Monitor ? Model.Load( "models/sbox/office/computer_monitor_01/computer_monitor_01.vmdl" ) : look == CapSgcLook.Television ? Model.Load( "models/sbox/home/tv/tv.vmdl" ) : null;
	/// <summary>How wide its picture is.</summary>
	public static float WidthOf( CapSgcLook look ) => look switch { CapSgcLook.Monitor => 19.4f, CapSgcLook.Television => 20.4f, CapSgcLook.Wall => 64f, _ => 128f };

	void Build()
	{
		if ( _body.IsValid() ) _body.Destroy();
		if ( _glass.IsValid() ) _glass.Destroy();
		_built = Look;
		_body = new GameObject( GameObject, true, "body" ) { NetworkMode = NetworkMode.Never };
		// The glass bulges: the picture stands just before it
		var at = Look == CapSgcLook.Television ? new Vector3( 14.5f, 0f, 16f ) : new Vector3( 12.7f, 0f, 14.6f );
		var width = WidthOf( Look );
		if ( ModelOf( Look ) is { } model )
		{
			_body.Components.Create<ModelRenderer>().Model = model;
			_body.Components.Create<ModelCollider>().Model = model;
		}
		else
		{
			var height = width * 0.75f;
			CapDeviceParts.Part( _body, "frame", CapDeviceParts.Box, new Vector3( 1f, 0f, height * 0.5f + 1.5f ), new Vector3( 2f, width + 3f, height + 3f ), new Color( 0.1f, 0.1f, 0.11f ) );
			at = new Vector3( 2.1f, 0f, height * 0.5f + 1.5f );
		}
		_glass = new GameObject( GameObject, true, "glass" ) { NetworkMode = NetworkMode.Never, LocalPosition = at, LocalScale = width / 51.2f };
		_glass.Components.Create<Sandbox.WorldPanel>().PanelSize = new Vector2( CapSgcCanvas.Width, CapSgcCanvas.Height ) * CapSgcCanvas.Fineness;
		_canvas.Start();
		_canvas.Paint();
		_glass.Components.Create<CapSgcDisplay>().Picture = _canvas.Target;
	}

	protected override void OnStart()
	{
		_linked = 10f;
		Build();
		if ( !Networking.IsHost || !WithKeyboard || Scene.GetAllComponents<CapSgcKeyboard>().Any( k => k.Monitor == this ) ) return;
		WithKeyboard = false; // a copy of it has the copy of its keyboard
		CapSgcKeyboard.Place( this );
	}

	protected override void OnDestroy()
	{
		_canvas.Dispose();
		_film?.Dispose();
		if ( _scrollSound.IsValid() ) _scrollSound.Stop();
		if ( _signalSound.IsValid() ) _signalSound.Stop();
		if ( Networking.IsHost && _keyboard.IsValid() ) _keyboard.GameObject.Destroy();
	}

	// ---- The picture (every machine) ---------------------------------------------------------------

	readonly CapSgcCanvas _canvas = new();
	readonly List<CapSgcScreen> _screens = new();
	int _shown = -1;
	TimeSince _painted;
	/// <summary>The colours of its server's gate: the film's, the first series' for a gate that only dials seven, or the later series'.</summary>
	public Color Main { get; private set; }
	public Color Second { get; private set; }
	public static readonly Color Red = new( 239 / 255f, 0f, 0f );

	SoundHandle _scrollSound, _signalSound;
	int _lastTime;

	/// <summary>A sound of the screen, for whoever is near it.</summary>
	public void Play( string name, float volume ) => CapFx.Sound( $"glebqip/{name}.wav", WorldPosition, volume * 0.6f );

	SoundHandle Loop( SoundHandle handle, bool on, string name, float volume )
	{
		if ( !on )
		{
			if ( handle.IsValid() ) handle.Stop();
			return handle;
		}
		if ( !handle.IsValid() || !handle.IsPlaying ) handle = Sound.PlayFile( SoundFile.Load( $"sounds/glebqip/{name}.vsnd" ), volume, 1f );
		handle.Position = WorldPosition;
		handle.Distance = 600f;
		return handle;
	}

	protected override void OnUpdate()
	{
		if ( _built != Look ) Build();
		var eye = Scene.Camera;
		if ( !eye.IsValid() ) return;
		var size = Look == CapSgcLook.BigWall ? 6f : Look == CapSgcLook.Wall ? 3f : 1f;
		var distance = eye.WorldPosition.Distance( WorldPosition ) / size;
		var near = On && distance < 1500f;
		_glass.Enabled = On;

		var screen = near ? Screen : 0;
		if ( _screens.Count == 0 && near ) CapSgcScreen.Fill( _screens, this );
		if ( screen != 0 )
		{
			var movie = Server.Gate.IsValid() && Server.Gate.Type == CapGateType.Movie;
			var local = Server.Gate.IsValid() && Server.Gate.Local;
			Main = movie ? Colour( 30, 120, 240 ) : local ? Colour( 40, 167, 240 ) : Colour( 30, 180, 200 );
			Second = movie ? Colour( 229, 238, 179 ) : local ? Colour( 200, 200, 200 ) : Colour( 200, 200, 182 );
			if ( _shown != screen ) _screens[screen - 1].Start();
			_screens[screen - 1].Think();
			if ( Server.Destructing && Server.DestructTime != _lastTime ) CapFx.Sound( "glebqip/self_destruct_beep3.wav", WorldPosition, 0.2f );
			_lastTime = Server.DestructTime;
		}
		_shown = screen;
		_scrollSound = Loop( _scrollSound, screen is 2 or 5 && _screens[screen - 1].Moved < 0.15f, "scroll", 0.6f );
		_signalSound = Loop( _signalSound, screen == 4 && Server.CodeStage == 2, "idc_loop", 0.4f );

		if ( !near || _painted < (distance < 400f ? 1f / 40f : 0.1f) ) return;
		if ( Vector3.Dot( eye.WorldRotation.Forward, WorldPosition - eye.WorldPosition ) < -100f * size ) return;
		_painted = 0;
		_canvas.Start();
		Draw( _canvas, screen );
		_canvas.Paint();
	}

	public static Color Colour( int r, int g, int b, float a = 1f ) => new( r / 255f, g / 255f, b / 255f, a );

	void Draw( CapSgcCanvas c, int screen )
	{
		if ( screen > 0 )
		{
			_screens[screen - 1].Draw( c );
			c.Alpha = 1f;
			DrawDestruct( c, screen );
			if ( Menu > 0 ) DrawMenu( c );
		}
		else if ( !Server.IsValid() ) DrawNoSignal( c );
		else if ( Server.On ) DrawBoot( c, Server.Stage );
	}

	/// <summary>No server: a card that wanders over the screen.</summary>
	void DrawNoSignal( CapSgcCanvas c )
	{
		var x = Bounce( Time.Now * 30f, 512f - 210f );
		var y = Bounce( Time.Now * 30f, 384f - 130f );
		c.Rect( x, y, 210f, 30f, Colour( 200, 200, 220 ) );
		c.Text( "NO SIGNAL", 30f, x + 105f, y + 15f, Color.Black, 1 );
		c.Rect( x, y + 30f, 70f, 100f, new Color( 1f, 0f, 0f ) );
		c.Rect( x + 70f, y + 30f, 70f, 100f, new Color( 0f, 1f, 0f ) );
		c.Rect( x + 140f, y + 30f, 70f, 100f, new Color( 0f, 0f, 1f ) );
	}

	static float Bounce( float way, float length ) => length - MathF.Abs( way % (2f * length) - length );

	TimeSince _memory, _resources;

	void DrawBoot( CapSgcCanvas c, int stage )
	{
		if ( stage < 5 ) _resources = 0;
		if ( stage < 4 ) _memory = 0;
		if ( stage == -2 )
		{
			// The colour bars
			for ( var i = 0; i < 8; i++ )
			{
				var bar = new Color( i % 4 < 2 ? 1f : 0f, i < 4 ? 1f : 0f, i % 2 == 0 ? 1f : 0f );
				c.Rect( 64f * i, 1f, 64f, 253f, bar );
				for ( var n = 1; n <= 4; n++ ) c.Rect( 64f * i, 334f - 20f * n, 64f, 20f, new Color( bar.r / 5f * n, bar.g / 5f * n, bar.b / 5f * n ) );
				var grey = 1f - i / 7f;
				c.Rect( 64f * i, 334f, 64f, 49f, new Color( grey, grey, grey ) );
			}
		}
		if ( stage < 2 ) return;
		var ink = Colour( 200, 200, 200 );
		c.Image( "energystar", 437f, 45f, 256f, 128f, 0f, Color.White );
		c.Image( "sgc", 34f, 25f, 64f, 64f, 0f, Color.White );
		c.Text( "Stargate command BIOS", 21f, 60f, 5f, ink, 0, 0 );
		c.Text( "Copyright (C) 1990-99", 21f, 60f, 25f, ink, 0, 0 );
		if ( stage > 2 ) c.Text( "Processor: Intel Pentium MMX 233 MHz", 21f, 10f, 60f, ink, 0, 0 );
		if ( stage > 3 )
		{
			var tested = (int)MathF.Min( 25000f, _memory.Relative * 25000f / 3f );
			c.Text( $"Memory test: {tested} {(tested == 25000 ? "OK" : "")}", 21f, 10f, 80f, ink, 0, 0 );
		}
		if ( stage > 4 )
		{
			var found = (int)(0x25A80 * MathF.Min( 1f, _resources.Relative / 2f )) * 0x1000;
			c.Text( $"Checking resources: 0x{found.ToString( "X" )} {(found == 0x25A80000 ? "OK" : "")}", 21f, 10f, 100f, ink, 0, 0 );
		}
		if ( stage > 5 ) c.Text( "Booting" + new string( '.', (int)(Time.Now % 0.5f * 6f + 0.5f) ), 21f, 10f, 140f, ink, 0, 0 );
	}

	/// <summary>Boxes come out of the lower right corner, and go back there: 0 there, 1 in place.</summary>
	float _codeBox, _standByBox;
	TimeSince _enteredFor;

	void DrawDestruct( CapSgcCanvas c, int screen )
	{
		if ( screen != 7 && Server.Destructing && Time.Now % 1f > 0.5f )
		{
			var red = Colour( 200, 40, 40 );
			c.Rect( 46f, 106f, 420f, 172f, Color.White );
			c.Rect( 52f, 112f, 408f, 160f, red );
			c.Rect( 58f, 118f, 396f, 148f, Colour( 45, 165, 235 ) );
			c.Text( "DESTRUCT", 61f, 256f, 165f, red, 1 );
			c.Text( "SEQUENCE ACTIVATED", 35f, 256f, 212f, red, 1 );
			c.Text( "CODE 2165132146", 21f, 256f, 236f, red, 1 );
		}

		var step = _codeBox + _standByBox == 0f && ArmStage == 0 ? 0f : 6f / 40f;
		_codeBox = (_codeBox + (ArmStage is 1 or 2 or -2 ? step : -step)).Clamp( 0f, 1f );
		_standByBox = ArmStage == -1 && _codeBox == 0f ? (_standByBox + step).Clamp( 0f, 1f ) : 0f;
		if ( ArmStage != 2 ) _enteredFor = 0;
		if ( _codeBox > 0f )
		{
			var ink = ArmStage == -2 ? Colour( 114, 55, 37 ) : Colour( 200, 200, 182 );
			var x = 556f - 300f * _codeBox;
			var y = 466f - 300f * _codeBox;
			c.Push( x, y, _codeBox );
			c.Rect( -163f, -70f, 327f, 140f, Color.Black );
			for ( var i = 1; i <= ArmLength; i++ ) c.Text( "X", 35f, -143f + i * 32f, -32f, ink, 1 );
			if ( ArmStage == 2 && _enteredFor < 0.2f ) c.Rect( -127f, -50f, 256f * _enteredFor.Relative * 5f, 36f, ink );
			else if ( ArmStage == 2 && _enteredFor < 0.6f && _enteredFor.Relative % 0.2f > 0.1f ) c.Rect( -127f, -50f, 256f, 36f, ink );
			else if ( ArmStage == -2 )
			{
				c.Rect( -127f, -50f, 256f, 36f, ink );
				c.Text( "Entered code is not valid", 21f, -143f, 45f, Colour( 200, 100, 100 ) );
			}
			c.Image( "active_screen_1/sd_code", 0f, 0f, 512f, 256f, 0f, Main );
			c.Pop( x, y, _codeBox );
		}
		if ( _standByBox > 0f )
		{
			var ink = Colour( 114, 55, 37 );
			var x = 556f - 300f * _standByBox;
			var y = 466f - 300f * _standByBox;
			c.Push( x, y, _standByBox );
			c.Rect( -163f, -70f, 327f, 140f, Color.Black );
			c.Image( "active_screen_1/sd_standby", 0f, 0f, 512f, 256f, 0f, ink );
			c.Text( ArmName, 22f, 0f, -23f, ink, 1 );
			c.Pop( x, y, _standByBox );
		}
	}

	void DrawMenu( CapSgcCanvas c )
	{
		var hidden = Math.Max( 0, Programs.Length - 8 );
		var bar = MathF.Floor( 75f / (hidden + 1) );
		c.Rect( 292f, 168f, 9f, 79f, Color.Black );
		c.Rect( 293f, 171f + (75f - bar) / hidden * MenuScroll, 7f, bar, Main );
		c.Image( "select", 256f, 192f, 256f, 256f, 0f, Main );
		c.Rect( 156f, 149f + (Menu - MenuScroll) * 12f, 132f, 11f, Second );
		for ( var i = 1 + MenuScroll; i <= Math.Min( 8 + MenuScroll, Programs.Length ); i++ )
			c.Text( Programs[i - 1], 15f, 157f, 154f + (i - MenuScroll) * 12f, Menu == i ? Color.Black : Second );
	}

	// ---- Its cameras -----------------------------------------------------------------------------

	CameraComponent _camera;
	Texture _film;

	/// <summary>What a camera placed there sees (render.RenderView).</summary>
	public Texture Film( Vector3 at, Rotation look, float fov )
	{
		if ( !_camera.IsValid() )
		{
			var go = new GameObject( GameObject, true, "camera" ) { NetworkMode = NetworkMode.Never };
			_camera = go.Components.Create<CameraComponent>( false );
			_camera.IsMainCamera = false;
			_camera.RenderExcludeTags.Add( "viewmodel" );
		}
		_film ??= Texture.CreateRenderTarget( "sgc film", ImageFormat.RGBA8888, new Vector2( 680, 510 ) );
		_camera.WorldPosition = at;
		_camera.WorldRotation = look;
		_camera.FieldOfView = fov;
		_camera.RenderToTexture( _film );
		return _film;
	}
}
