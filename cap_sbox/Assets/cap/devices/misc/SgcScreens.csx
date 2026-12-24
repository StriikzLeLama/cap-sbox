// The eleven screens of the SGC's computer: reference/cap_lua/lua/entities/sgc_monitor/screens (glebqip; CC BY-NC-SA 4.0 /
// GPL, see LICENSE.md). Every machine draws its own: the digits that run by are random, the rest is read from the gate and
// the server. The numbers are CAP's, in its 512 x 384 pixels.
//
// CAP's server watched the gate's wires to guess when a symbol flies into the list; here the gate says so itself: a symbol
// comes up when the ring stops on it, and flies when its chevron locks. Its mistakes are not kept: the galaxy map divided by
// a mix of both sizes, the address book scrolled the wrong way, the signal's sound belonged to another screen.

/// <summary>What the screens share.</summary>
[Hide]
public class CapSgcScreen
{
	public CapSgcMonitor M;
	public CapSgcServer Server => M.Server;
	public CapStargate Gate => M.Server.Gate;
	public Color Main => M.Main;
	public Color Second => M.Second;
	public static readonly Color Red = new( 239 / 255f, 0f, 0f );
	/// <summary>Seconds since its picture was moved.</summary>
	public TimeSince Moved;

	public bool Connected => Gate.IsValid();
	public bool Active => Connected && CapSgcMonitor.Busy( Gate );
	public bool Open => Connected && Gate.HorizonFormed;
	public bool Inbound => Active && !Gate.Outbound && Gate.Encoding == "";
	/// <summary>All the chevrons of the address are locked.</summary>
	public bool Locked => Active && Gate.State != CapGateState.Idle && Gate.LockedChevrons >= Gate.DialChevrons;
	public bool Turning => Connected && Gate.Ring.Moving;
	/// <summary>The ring's drawing starts between two symbols.</summary>
	public float RingAngle => (Connected ? Gate.Ring.Angle % 360f : 0f) - 4.615f;

	public float Now => Time.Now;
	public static float Rand( float from, float to ) => Game.Random.Float( from, to );
	public static bool Chance( float over ) => Game.Random.Float() > over;
	public static string Digits( int count, int most = 9 )
	{
		var text = new char[count];
		for ( var i = 0; i < count; i++ ) text[i] = (char)('0' + Game.Random.Int( 0, most ));
		return new string( text );
	}

	/// <summary>It comes on screen.</summary>
	public virtual void Start() { }
	/// <summary>Every frame while it is on screen.</summary>
	public virtual void Think() { }
	public virtual void Draw( CapSgcCanvas c ) { }

	public static void Fill( List<CapSgcScreen> screens, CapSgcMonitor monitor )
	{
		screens.Add( new CapSgcDialling() );
		screens.Add( new CapSgcAddressBook() );
		screens.Add( new CapSgcGateData() );
		screens.Add( new CapSgcIntegrity() );
		screens.Add( new CapSgcGalaxyMap() );
		screens.Add( new CapSgcSeventhChevron() );
		screens.Add( new CapSgcGateActive() );
		screens.Add( new CapSgcEnergyMovie() );
		screens.Add( new CapSgcEnergySeries() );
		screens.Add( new CapSgcEnergyFlux() );
		screens.Add( new CapSgcMalpScreen() );
		foreach ( var s in screens ) s.M = monitor;
	}

	/// <summary>A new line on top, the last one goes.</summary>
	public static void Push( List<string> lines, string line, int most )
	{
		lines.Insert( 0, line );
		while ( lines.Count > most ) lines.RemoveAt( lines.Count - 1 );
	}

	/// <summary>Four groups of little lamps, 36 of them.</summary>
	public static void Lamps( CapSgcCanvas c, bool[] on, float x, float y, float size, float step, float group, Color tint )
	{
		for ( var i = 1; i <= 36; i++ )
		{
			if ( !on[i - 1] ) continue;
			var right = i > 18 ? group : 0f;
			var down = i > 9 && i < 19 || i > 27 ? group - 2f : 0f;
			c.Rect( x + i % 3 * step + right, y + (i - 1) / 3 % 3 * step + down, size, size, tint );
		}
	}

	public static void Blink( bool[] lamps, float over ) { for ( var i = 0; i < lamps.Length; i++ ) lamps[i] = Chance( over ); }

	/// <summary>Which chevron stands at place <paramref name="i"/> of nine, clockwise from the top right.</summary>
	public static int ChevronAt( int i ) => i == 9 ? 7 : i > 5 ? i - 2 : i > 3 ? i + 4 : i;

	/// <summary>
	/// The nine chevrons and their boxes around a point: <paramref name="open"/> is how far they are apart, 0 to 1.
	/// </summary>
	public void Chevrons( CapSgcCanvas c, float x, float y, float inner, float outer, float play, float size, float open, bool allRed )
	{
		for ( var i = 1; i <= 9; i++ )
		{
			var angle = 180f - 40f * i;
			var sin = MathF.Sin( angle.DegreeToRadian() );
			var cos = MathF.Cos( angle.DegreeToRadian() );
			var lit = allRed || Connected && Gate.Lit( ChevronAt( i ) );
			var a = inner - open * play;
			var b = outer + open * play;
			c.Image( i < 9 ? "dial_screen_1/chevron" : "dial_screen_1/chevron7", x + sin * a, y + cos * a, size, size, i < 9 ? angle + 180f : 0f, lit ? Red : Second );
			c.Image( "dial_screen_1/chevronbox", x + sin * b, y + cos * b, size * 0.5f, size * 0.5f, angle + 180f, lit ? Red : Main );
		}
	}

	/// <summary>The little gate of the data screens, around 0,0.</summary>
	public void SmallGate( CapSgcCanvas c, float x, float y, bool open, float openFor, float apart )
	{
		c.Image( "data_screen_1/gate_back", x, y, 256f, 256f, 0f, Main );
		c.Image( "dial_screen_1/ringarcs", x, y, 196f, 196f, 0f, Second );
		c.Image( "dial_screen_1/ring", x, y, 197f, 197f, RingAngle, Second );
		if ( open )
		{
			for ( var i = 0; i <= (openFor > 2f ? 2 : 0); i++ )
			{
				var wave = (openFor + i * 2f) % 4f;
				if ( wave < 3f ) c.Image( "data_screen_1/openred", x, y, 256f * wave / 3f, 256f * wave / 3f, 0f, Red );
				else c.Image( "data_screen_1/openred", x, y, 256f, 256f, 0f, new Color( 220 / 255f, 0f, 0f, 4f - wave ) );
			}
			c.Rect( x - 1f, y - 74f, 2f, 148f, Red );
			c.Rect( x - 75f, y - 1f, 150f, 2f, Red );
		}
		else
		{
			c.Rect( x - 1f, y - 22f, 2f, 44f, Main );
			c.Rect( x - 22f, y - 1f, 44f, 2f, Main );
		}
		Chevrons( c, x, y, 86f, 93f, 4.5f, 25f, apart, false );
	}
}

/// <summary>When the horizon formed or went away, for the chevrons that open and close.</summary>
public sealed class CapSgcOpening
{
	bool _was;
	TimeSince _changed;
	public float For => _changed.Relative;

	public void Start( bool open )
	{
		_was = open;
		_changed = 10f;
	}

	public void Watch( bool open )
	{
		if ( open != _was ) _changed = 0;
		_was = open;
	}

	/// <summary>0 shut, 1 apart.</summary>
	public float Apart => _was ? (For * 4f).Clamp( 0f, 1f ) : 1f - (For * 4f).Clamp( 0f, 1f );
}

// ---- 1 ---------------------------------------------------------------------------------------------

/// <summary>dial_comp.lua</summary>
public sealed class CapSgcDialling : CapSgcScreen
{
	readonly bool[] _boxes = new bool[24], _lamps = new bool[36];
	readonly List<string> _digits = new();
	readonly float[] _barStart = new float[9], _barTime = new float[9];
	readonly CapSgcOpening _opening = new();
	float _boxesAt, _lampsAt, _digitsAt;
	bool _decimal;
	/// <summary>A symbol comes up from the top chevron, and flies into the list. Negative: it doesn't.</summary>
	float _upAt = -1f, _flyAt = -1f;
	string _flying = "", _heard = "";
	int _locked;
	/// <summary>When the last symbol was in the list, and when an eighth one came.</summary>
	float _doneAt = -1f, _eighthAt = -1f;
	bool _done, _blink;
	int _fault;
	float _faultAt, _boxAt;
	bool _faultStarted, _faultEnded;

	bool Movie => Connected && Gate.Type == CapGateType.Movie;
	bool OneGalaxy => Connected && Gate.Local;
	bool Flying => _flyAt >= 0f && Now - _flyAt < 0.6f;

	public override void Start()
	{
		_boxesAt = _lampsAt = _digitsAt = -10f;
		_digits.Clear();
		if ( Active ) for ( var i = 0; i < 13; i++ ) _digits.Add( Digits( Game.Random.Int( 4, 10 ), Chance( 0.3f ) ? 9 : 1 ) );
		_opening.Start( Open );
		_upAt = _flyAt = _doneAt = _eighthAt = -1f;
		_done = _blink = false;
		_locked = Connected ? Gate.LockedChevrons : 0;
		_heard = Shown();
		_fault = 0;
		for ( var i = 0; i < 9; i++ )
		{
			_barTime[i] = Rand( 0.4f, 0.8f );
			_barStart[i] = Now - _barTime[i];
		}
	}

	/// <summary>The symbols in the list: those locked, but not the one that is on its way there.</summary>
	string Shown()
	{
		if ( Server.Fault != 0 ) return Server.FaultAddress;
		if ( !Connected || Inbound ) return "";
		if ( Gate.Encoding != "" ) return Gate.Encoding;
		var count = Math.Min( Gate.LockedChevrons, Gate.DialledAddress.Length );
		return Gate.DialledAddress.Substring( 0, Flying ? Math.Max( count - 1, 0 ) : count );
	}

	/// <summary>The ring rests on the next symbol of the address.</summary>
	bool OnSymbol()
	{
		if ( !Connected || Gate.State != CapGateState.Dialling || !Gate.Outbound || Gate.FastDial || Gate.LockedChevrons >= Gate.DialledAddress.Length ) return false;
		var angle = CapGateRing.AngleOf( Gate.DialledAddress[Gate.LockedChevrons], false );
		return angle >= 0f && MathF.Abs( Gate.RingGoal - Gate.Ring.Angle ) < 0.01f && MathF.Abs( MathX.DeltaDegrees( Gate.Ring.Angle, angle ) ) < 1f;
	}

	public override void Think()
	{
		_opening.Watch( Open );
		if ( Connected && Now - _boxesAt > (Movie ? 0.25f : 0.5f) )
		{
			_boxesAt = Now;
			Blink( _boxes, 0.6f );
		}
		if ( Connected && Now - _lampsAt > 0.15f )
		{
			_lampsAt = Now;
			Blink( _lamps, 0.4f );
		}
		if ( Now - _digitsAt > (Movie ? 0.1f : 0.15f) )
		{
			_digitsAt = Now;
			var line = "";
			if ( Active && Chance( 0.15f ) )
			{
				if ( Chance( 0.8f ) ) _decimal = Chance( 0.5f );
				line = !Movie || _decimal ? Digits( Game.Random.Int( 4, 10 ), _decimal ? 9 : 1 ) : new string( Chance( 0.5f ) ? '1' : '0', 11 );
			}
			Push( _digits, line, 13 );
		}
		for ( var i = 0; i < 9; i++ )
		{
			if ( Now - _barStart[i] <= _barTime[i] || !Active || !Inbound && !Open && !Turning ) continue;
			_barTime[i] = Rand( 0.4f, 0.7f );
			_barStart[i] = Now;
		}

		ThinkFault();
		ThinkSymbols();
		ThinkEnd();
	}

	void ThinkFault()
	{
		if ( Server.Fault != _fault )
		{
			_fault = Server.Fault;
			_faultAt = Now;
			_faultEnded = false;
			_faultStarted = _fault < 3 && !Server.FaultFlies;
			_boxAt = Now + (Server.FaultFlies ? 0.6f : _fault >= 3 ? 2f : 0f);
			if ( _fault >= 3 ) M.Play( "error_start", 0.6f );
		}
		if ( _fault == 0 ) return;
		if ( Now > _boxAt && !_faultEnded )
		{
			_faultEnded = true;
			M.Play( "error_end", 0.6f );
		}
		if ( Now > _boxAt - 0.6f && !_faultStarted )
		{
			_faultStarted = true;
			M.Play( "dial_chevron_encode2", 1f );
		}
	}

	void ThinkSymbols()
	{
		var locked = Connected ? Gate.LockedChevrons : 0;
		if ( locked > _locked && _upAt >= 0f )
		{
			_upAt = -1f;
			_flyAt = Now;
			_flying = Gate.DialledAddress.Substring( Math.Min( locked, Gate.DialledAddress.Length ) - 1, 1 );
			if ( !Movie ) M.Play( "dial_chevron_encode2", 1f );
		}
		_locked = locked;
		if ( !OnSymbol() ) _upAt = -1f;
		else if ( _upAt < 0f )
		{
			_upAt = Now;
			M.Play( Movie ? "f_chevron_encode" : "dial_chevron_encode2", Movie ? 0.6f : 1f );
		}

		var shown = Shown();
		if ( shown == _heard ) return;
		if ( shown.Length > _heard.Length && Server.Fault == 0 )
		{
			M.Play( Movie ? "f_chevron_lock" : "dial_chevron_beep2", Movie ? 0.6f : 0.8f );
			if ( Movie ) _digits.Clear();
		}
		_heard = shown;
	}

	void ThinkEnd()
	{
		// The whole address flashes once it is in. CAP stops when the gate opens, but its gates took longer to
		if ( !Active || Inbound || !Locked ) { _doneAt = -1f; _done = _blink = false; }
		else if ( _doneAt < 0f && !_done && !Flying && !Open ) _doneAt = Now - (Movie ? 0f : 0.2f);
		else if ( _doneAt >= 0f && Now - _doneAt > 1.2f ) { _doneAt = -1f; _done = true; }
		var blink = _doneAt >= 0f && (Now - _doneAt) % (Movie ? 0.6f : 0.4f) > (Movie ? 0.3f : 0.2f);
		if ( blink && !_blink )
		{
			if ( Movie ) M.Play( "f_complete", 0.6f );
			else CapFx.Sound( "alexalx/glebqip/dp_lock.wav", M.WorldPosition, 0.5f );
		}
		_blink = blink;

		// The eighth box opens for another galaxy ("The Fifth Race")
		var shown = Shown();
		var more = !OneGalaxy && !Inbound && (shown.Length > 7 || shown.Length == 7 && shown[6] != '#');
		if ( !more ) _eighthAt = -1f;
		else if ( _eighthAt < 0f ) _eighthAt = Now;
	}

	public override void Draw( CapSgcCanvas c )
	{
		var fault = _fault != 0;
		var list = Shown();
		if ( list == "" ) list = M.Entered;
		if ( fault && Server.FaultSymbol != "" ) list += " ";
		var long8 = !OneGalaxy || M.Entered.Length >= 8 || _fault == 3 || list.Length >= 8;
		// Eight boxes fill the screen: nine have to be smaller
		var step = !long8 ? 43f : list.Length > 8 ? 36f : 39f;
		var top = long8 ? 35f : 37f;
		var tall = long8 ? step + 1f : 40f;

		c.Image( "dial_screen_1/mainframe", 256f, 192f, 512f, 512f, 0f, Main );
		for ( var i = 0; i < 9; i++ )
		{
			var state = (Now - _barStart[i]) / _barTime[i];
			if ( state >= 1f ) continue;
			var size = MathF.Min( 1f, state * 1.4f ) * 45f;
			c.Slot( 10f + i * 17f, 299f, 14f, 47f, 344f - size, 344f, Main.WithAlpha( 1f - MathF.Max( 0f, state * 1.4f - 1f ) * 2.5f ) );
		}
		c.Image( "dial_screen_1/ringarcs", 257f, 166f, 256f, 256f, 0f, Second );
		c.Image( "dial_screen_1/ring", 257f, 166f, 256f, 256f, RingAngle, Second );
		Lamps( c, _lamps, 24f, 229f, 4f, 6f, 34f, Second );
		for ( var i = 0; i < _digits.Count; i++ ) c.Text( _digits[i], 15f, 87f, 45f + (12 - i) * 13f, Main, 2 );
		for ( var i = 1; i <= 24; i++ ) if ( _boxes[i - 1] ) c.Rect( 171f + i % 8 * 8f, 298f + (i - 1) / 8 * 16f, 6f, 15f, Color.White );
		c.Image( "dial_screen_1/boxes", 202f, 322f, 128f, 64f, 0f, Main );
		Chevrons( c, 257f, 166f, 113f, 122f, 6f, 32f, fault ? 1f - (0.6f - (Now - _faultAt)).Clamp( 0f, 1f ) : 1f - _opening.Apart, fault );

		DrawList( c, list, long8, step, top, tall, fault );
		DrawSymbol( c, list, step, top, tall, fault );
		DrawStatus( c, fault );
	}

	void DrawList( CapSgcCanvas c, string list, bool long8, float step, float top, float tall, bool fault )
	{
		if ( long8 )
		{
			var eighth = _eighthAt < 0f ? 0f : (Now - _eighthAt) * 3f;
			if ( eighth < 1f )
			{
				for ( var i = 1; i <= 7; i++ )
				{
					var state = (Now - _barStart[i]) / _barTime[i];
					if ( state >= 1f ) continue;
					var size = MathF.Min( 1f, state * 1.4f ) * 40f;
					c.Slot( 433f + i * 8f, 349f - size, 6f, size, 349f - size, 349f, Main.WithAlpha( 1f - MathF.Max( 0f, state * 1.4f - 1f ) * 2.5f ) );
				}
				if ( eighth > 0f ) c.Rect( 440f, 348f - 40f * eighth, 64f, 40f * eighth, Color.Black );
			}
		}
		var boxes = long8 ? Math.Max( list.Length, 8 ) : 7;
		for ( var i = 0; i < boxes; i++ ) c.Box( 440f, top + i * step, 64f, tall, 2f, Main );

		var filled = list.TrimEnd().Length;
		var since = Now - _doneAt;
		if ( Movie && _doneAt >= 0f && since % 0.6f > 0.3f ) for ( var i = 0; i < filled; i++ ) c.Rect( 439f, top + i * step, 65f, tall + 1f, Main );
		var ink = Color.White;
		if ( fault )
		{
			var white = MathF.Max( 0f, 0.6f - (Now - _faultAt) );
			ink = new Color( 1f, white, white );
		}
		for ( var i = 0; i < filled; i++ ) c.Glyph( list[i], MathF.Min( tall - 6f, 34f ), 472f, top + i * step + tall * 0.5f, ink );
		if ( !Movie && _doneAt >= 0f )
			for ( var i = 0; i < filled; i++ ) c.Rect( 439f, top + i * step, 65f, tall + 1f, CapSgcMonitor.Colour( 12, 96, 104, MathF.Abs( MathF.Sin( since % 0.4f / 0.4f * MathF.PI ) ) * 0.94f ) );

		var numbers = list.Length + (_eighthAt >= 0f && list.Length < 8 ? 1 : 0);
		for ( var i = 1; i <= numbers; i++ )
		{
			if ( !long8 ) { c.Text( i.ToString(), 25f, 436f, 33f + i * 43f, Second, 2, 2 ); continue; }
			var eighth = i == 8 && _eighthAt >= 0f;
			c.Text( i.ToString(), 29f, 436f, top - 20f + i * step, eighth ? Red : Second, 2 );
			if ( eighth && (Now - _eighthAt) * 3f < 1f ) c.Rect( 420f, 316f, 20f, 20f - 60f * (Now - _eighthAt), Color.Black );
		}
	}

	/// <summary>The big symbol in the middle of the ring: it comes from the top chevron and goes to the list.</summary>
	void DrawSymbol( CapSgcCanvas c, string list, float step, float top, float tall, bool fault )
	{
		if ( fault )
		{
			var at = new Vector2( 258f, 165f );
			var size = 2.4f;
			if ( Now >= _boxAt )
			{
				c.Rect( 158f, 240f, 200f, 50f, Color.Black );
				c.Box( 158f, 240f, 200f, 50f, 2f, Red );
				c.Text( _fault < 3 ? "DIAL ERROR" : "FATAL ERROR", 19f, 258f, 250f, Red, 1 );
				c.Text( _fault < 3 ? "LINE 352" : _fault == 3 ? "LINE 230" : "LINE 152", 19f, 258f, 265f, Red, 1 );
				c.Text( _fault switch { 1 => "\"NOT FOUND\"", 2 => "\"OCCUPIED\"", 3 => "\"DATA PARSE FAILURE\"", _ => "\"LOW ENERGY INPUT\"" }, 19f, 258f, 280f, Red, 1 );
			}
			else
			{
				// It comes back out of the list
				var way = ((_boxAt - Now) * 1.66f).Clamp( 0f, 1f );
				at = Vector2.Lerp( new Vector2( 258f, 167f ), new Vector2( 472f, top + (list.Length - 1) * step + tall * 0.5f ), way );
				size = 2.4f - way * 2.4f / 90f * 76f;
			}
			if ( Server.FaultSymbol != "" ) c.Glyph( Server.FaultSymbol[0], 90f * size, at.x, at.y, Red );
			return;
		}
		if ( Flying )
		{
			var way = MathF.Min( 1f, (Now - _flyAt) * 1.66f );
			var at = Vector2.Lerp( new Vector2( 258f, 167f ), new Vector2( 472f, top + list.Length * step + tall * 0.5f ), way );
			var wide = 1f - way * 0.8f;
			var high = 1f - way * 0.842f;
			Frame( c, at.x + way * 0.8f - 162.5f * wide, at.y - 128f * high, 325f * wide, 257f * high, wide );
			c.Glyph( _flying[0], 90f * (2.4f - way * 2.4f / 90f * 76f), at.x, at.y, Color.White );
		}
		else if ( _upAt >= 0f && Gate.LockedChevrons < Gate.DialledAddress.Length )
		{
			var way = MathF.Min( 1f, (Now - _upAt) * 1.5f );
			var y = 59f + way * 106f;
			Frame( c, 258f - 162.5f * way, y - 128.5f * way + 1f, 325f * way, 257f * way, way );
			c.Glyph( Gate.DialledAddress[Gate.LockedChevrons], 216f * way, 258f, y, Color.White );
		}
	}

	void Frame( CapSgcCanvas c, float x, float y, float w, float h, float alpha ) =>
		c.Box( x, y, w, h, Movie ? 1f : 2f, Movie ? CapSgcMonitor.Colour( 239, 50, 50, alpha ) : Color.White.WithAlpha( alpha ) );

	void DrawStatus( CapSgcCanvas c, bool fault )
	{
		c.Alpha = MathF.Abs( MathF.Sin( Now * MathF.PI / 2f ) );
		if ( fault )
		{
			c.Rect( 246f, 296f, 172f, 7f, Red );
			c.Text( "ERROR", 56f, 330f, 322f, Red, 1 );
			c.Rect( 246f, 340f, 172f, 7f, Red );
		}
		else if ( Inbound )
		{
			c.Rect( 97f, 39f, 38f, 38f, Red );
			c.Rect( 97f, 254f, 38f, 38f, Red );
			c.Rect( 380f, 39f, 38f, 38f, Red );
			c.Rect( 380f, 254f, 38f, 38f, Red );
			c.Text( "OFFWORLD", 27f, 328f, 310f, Red, 1 );
			c.Text( "ACTIVATION", 29f, 328f, 332f, Red, 1 );
		}
		else if ( Open )
		{
			c.Rect( 246f, 296f, 168f, 9f, Red );
			c.Text( "LOCKED", 46f, 330f, 322f, Red, 1 );
			c.Rect( 246f, 338f, 168f, 9f, Red );
		}
		else if ( Locked )
		{
			c.Text( "SEQUENCE", 22f, 328f, 311f, Main, 1 );
			c.Text( "COMPLETE", 27f, 328f, 331f, Main, 1 );
		}
		else if ( Active )
		{
			c.Text( "SEQUENCE", 25f, 328f, 311f, Main, 1 );
			c.Text( "IN PROGRESS", 25f, 328f, 331f, Main, 1 );
		}
		else if ( Connected ) c.Text( "IDLE", 22f, 238f, 297f, Main, 0, 0 );
		else c.Text( "DISCONNECTED", 22f, 328f, 320f, Red, 1 );
	}
}

// ---- 2 ---------------------------------------------------------------------------------------------

/// <summary>address_book.lua</summary>
public sealed class CapSgcAddressBook : CapSgcScreen
{
	readonly char[] _symbols = new char[14];
	float _symbolsAt;
	float _scroll;

	public override void Start()
	{
		_symbolsAt = -1f;
		Moved = 10f;
		_scroll = M.Scroll;
	}

	public override void Think()
	{
		if ( MathF.Abs( M.Scroll - _scroll ) > 0.001f ) Moved = 0;
		_scroll = M.Scroll;
		if ( Now - _symbolsAt < 0.1f ) return;
		_symbolsAt = Now;
		for ( var i = 0; i < 14; i++ ) if ( Chance( 0.5f ) ) _symbols[i] = CapGateRing.MilkyWay[Game.Random.Int( 0, CapGateRing.MilkyWay.Length - 1 )];
	}

	public override void Draw( CapSgcCanvas c )
	{
		c.Image( "address_book_1/mainframe", 256f, 192f, 512f, 512f, 0f, Main );
		var book = Server.Addresses();
		var count = Connected ? Math.Max( book.Count - 1, 0 ) : 0;
		var top = _scroll.FloorToInt();
		var part = _scroll - top;
		c.Clip( 14f, 54f, 470f, 302f );
		for ( var i = 0; i <= Math.Min( 7, count - top - 1 ); i++ )
		{
			var a = book[i + top + 1];
			var y = (i - part) * 35f;
			var more = Math.Clamp( a.Address.Length - 6, 1, 3 );
			c.Image( more > 2 ? "address_book_1/address9" : more == 2 ? "address_book_1/address8" : "address_book_1/address", 212f, 73f + y, 512f, 32f, 0f, a.Blocked ? Red : Main );
			for ( var n = 0; n < a.Address.Length; n++ ) c.Glyph( a.Address[n], 17f, 293f + (n - more) * 21f, 79f + y, Color.White );
			c.Text( CapSgcCanvas.Cut( a.Name, 90f, 15f ), 15f, 19f, 65f + y, Color.White );
			if ( a.Blocked ) c.Text( "BLOCKED!", 12f, 19f, 80f + y, Red );
			c.Text( "Dist:", 12f, 113f, 63f + y, Color.White );
			c.Text( "Group:", 12f, 113f, 72f + y, Color.White );
			c.Text( "Type:", 12f, 113f, 81f + y, Color.White );
			c.Text( $"{a.Distance:0.00} kU", 12f, 147f, 63f + y, Second );
			c.Text( a.Group, 12f, 147f, 72f + y, Second );
			c.Text( a.Kind, 12f, 147f, 81f + y, Second );
			c.Text( $"0x{(a.Checksum / 2u).ToString( "X8" )}", 10f, 421f, 65f + y, Main );
		}
		if ( count > 0 ) c.Box( 14f, 57f + (M.Picked - _scroll) * 35f, 396f, 32f, 1f, book[Math.Clamp( M.Picked + 1, 0, book.Count - 1 )].Blocked ? Second : Red );
		c.Unclip();
		for ( var i = 1; i <= 14; i++ ) if ( _symbols[i - 1] != default( char ) ) c.Glyph( _symbols[i - 1], 19f, i < 8 ? 1f + i * 28f : 262f + (i - 7) * 28f, 352f, Color.White );
		c.Text( "BILINEAR SEARCH ALGORITHM", 15f, 18f, 333f, Second, 0, 2 );
		c.Text( DateTime.UtcNow.ToString( "dd.MM.yy HH:mm:ss" ), 12f, 473f, 30f, Main, 2, 2 );
		c.Text( "1", 12f, 226f, 346f, Second, 1 );
		c.Text( "2", 12f, 261f, 357f, Second, 1 );
	}
}

// ---- 3 ---------------------------------------------------------------------------------------------

/// <summary>gate_data.lua</summary>
public sealed class CapSgcGateData : CapSgcScreen
{
	readonly bool[] _lamps = new bool[36];
	readonly List<string> _digits = new();
	readonly string[] _more = { "", "", "", "" };
	readonly CapSgcOpening _opening = new();
	float _lampsAt, _digitsAt, _moreAt;

	public override void Start()
	{
		_lampsAt = Now;
		_digitsAt = Now - 1f;
		_moreAt = Now - 4f;
		_digits.Clear();
		if ( Active ) for ( var i = 0; i < 32; i++ ) _digits.Add( Digits( 25 ) );
		_opening.Start( Open );
	}

	public override void Think()
	{
		_opening.Watch( Open );
		if ( Connected && Now - _lampsAt > 0.15f )
		{
			_lampsAt = Now;
			Blink( _lamps, 0.4f );
		}
		if ( Now - _digitsAt > 0.5f )
		{
			_digitsAt = Now;
			Push( _digits, Active ? Digits( 25 ) : "", 32 );
		}
		if ( Now - _moreAt > 4f )
		{
			_moreAt = Now;
			for ( var i = 0; i < 4; i++ ) _more[i] = Active ? Digits( 36 ) : "";
		}
	}

	public override void Draw( CapSgcCanvas c )
	{
		c.Image( "data_screen_1/main_left", 127f, 192f, 256f, 512f, 0f, Main );
		c.Image( "data_screen_1/main_right", 380f, 303f, 256f, 256f, 0f, Main );
		c.Image( "data_screen_1/gate_frame", 380f, 105f, 256f, 256f, 0f, Main );
		SmallGate( c, 381f, 105f, Open, _opening.For, 1f - _opening.Apart );
		Lamps( c, _lamps, 436f, 313f, 4f, 6f, 34f, Second );
		c.Text( "RECEIVING DATA", 21f, 90f, 19f, Second );
		c.Text( "CONDITION:", 15f, 255f, 210f, Main );

		// Lines that are wiped in from the left, and out again
		var wipe = Now - _moreAt;
		var from = wipe > 3f ? MathF.Min( wipe - 3f, 1f ) : 0f;
		c.Clip( 255f + 152f * from, 332f, 255f + 152f * MathF.Min( wipe, 1f ), 373f );
		for ( var i = 0; i < 4; i++ ) c.Text( _more[i], 10f, 259f, 338f + i * 10f, Second );
		c.Clip( 88f, 33f, 246f, 371f );
		var roll = (Now - _digitsAt) * 2f - 1f;
		for ( var i = 0; i < _digits.Count; i++ ) c.Text( _digits[i], 12f, 92f, 35f + (i + roll) * 11f, Second );
		c.Unclip();
		if ( Open )
		{
			c.Rect( 88f, 350f, 158f, 22f, CapSgcMonitor.Colour( 109, 196, 255, 0.39f ) );
			c.Text( "ACTIVE", 15f, 330f, 210f, CapSgcMonitor.Colour( 20, 160, 20 ) );
			c.Text( "PROCESSING", 15f, 8f, 366f, Second );
			return;
		}
		c.Alpha = MathF.Abs( MathF.Sin( Now * MathF.PI / 2f ) );
		c.Text( Connected ? "IDLE" : "UNKNOWN", 15f, 330f, 210f, Connected ? Main : Red );
	}
}

// ---- 4 ---------------------------------------------------------------------------------------------

/// <summary>gate_integrity.lua: the signal of a traveller's code.</summary>
public sealed class CapSgcIntegrity : CapSgcScreen
{
	readonly bool[] _lamps = new bool[36];
	readonly List<string> _digits = new();
	readonly float[] _wave = new float[200];
	readonly char[] _found = new char[14];
	float _lampsAt, _digitsAt, _stageAt;
	int _stage;
	/// <summary>1 incoming traveller, 2 receiving, 3 accepted, 4 expired, 5 unknown; since when, and for how long (0: until told).</summary>
	int _warning;
	bool _warns;
	float _warnedAt = -10f, _warnFor;

	public override void Start()
	{
		_lampsAt = _digitsAt = _stageAt = Now;
		_stage = 0;
		_warning = 0;
		_warns = false;
		_warnedAt = -10f;
	}

	public override void Think()
	{
		if ( Connected && Now - _lampsAt > 0.15f )
		{
			_lampsAt = Now;
			Blink( _lamps, 0.4f );
		}
		if ( Now - _digitsAt > 0.1f )
		{
			_digitsAt = Now;
			var line = "";
			if ( Inbound ) for ( var i = Game.Random.Int( 15, 37 ); i > 0; i-- ) line += Game.Random.Int( 0, 15 ).ToString( "X" );
			Push( _digits, line, 19 );
		}
		if ( _stage != Server.CodeStage ) Next();
		if ( _stage > 2 && Now - _stageAt > 0.1f ) Find();

		if ( Inbound && _stage != 3 && _stage != 6 )
		{
			var warning = _stage is 1 or 2 ? 2 : _stage == 4 ? 3 + Server.CodeAnswer : 1;
			if ( warning != _warning )
			{
				_warning = warning;
				_warns = true;
				_warnedAt = Now;
				_warnFor = warning == 1 ? 11f : warning == 2 ? 1.5f : 0f;
				M.Play( warning < 3 ? "idc_incomming" : warning == 3 ? "idc_accept" : "idc_error", 0.6f );
			}
			if ( _warns && _warnFor > 0f && Now - _warnedAt > _warnFor ) Hide();
		}
		else
		{
			if ( _warns ) Hide();
			// The next code is announced again, the traveller only once
			_warning = Inbound ? _stage == 6 ? 1 : 2 : 0;
		}
	}

	void Hide()
	{
		_warns = false;
		_warnedAt = Now;
	}

	void Next()
	{
		_stage = Server.CodeStage;
		_stageAt = Now;
		var code = Server.Code;
		if ( _stage == 1 )
			for ( var i = 0; i < 200; i++ )
			{
				var at = i * 14 / 200;
				var most = (1f + 4.4f * (at < code.Length ? code[at] - '0' : 0)) * (i % 2 == 0 ? 1f : -1f);
				_wave[i] = MathF.Floor( Rand( 0.25f, 1f ) * most );
			}
		if ( _stage is 1 or 2 ) for ( var i = 0; i < 14; i++ ) _found[i] = default;
		if ( _stage == 2 )
		{
			M.Play( "idc_beep_start", 0.3f );
			_stageAt = Now + 0.15f;
		}
		if ( _stage == 3 )
		{
			M.Play( "idc_numb_start", 0.3f );
			_stageAt = Now - 0.1f;
		}
		if ( _stage is 0 or 6 ) for ( var i = 0; i < 14; i++ ) _found[i] = default;
	}

	/// <summary>One more digit of the code, anywhere in it.</summary>
	void Find()
	{
		var code = Server.Code;
		var left = Enumerable.Range( 0, Math.Min( code.Length, 14 ) ).Where( i => _found[i] == default( char ) ).ToList();
		if ( left.Count == 0 ) return;
		var place = left[Game.Random.Int( 0, left.Count - 1 )];
		_found[place] = code[place];
		_stageAt = Now;
		M.Play( "idc_number_beep", 0.2f );
	}

	public override void Draw( CapSgcCanvas c )
	{
		c.Image( "integrity_screen_1/mainframe", 256f, 192f, 512f, 512f, 0f, Main );
		if ( _warns && _warning == 1 ) c.Box( 0f, 0f, 512f, 384f, 7f, CapSgcMonitor.Colour( 196, 33, 33 ) );
		Lamps( c, _lamps, 21f, 305f, 3f, 5f, 27f, Second );
		c.Text( "SIGNAL DATA", 21f, 305f, 32f, Second, 0, 2 );
		c.Text( "DECODING", 16f, 305f, 38f, Second );
		c.Clip( 306f, 45f, 493f, 205f );
		var roll = (Now - _digitsAt) * 10f - 1f;
		for ( var i = 0; i < _digits.Count; i++ ) c.Text( _digits[i], 10f, 306f, 49f + (i + roll) * 9f, Second );
		if ( _stage == 2 && Now - _stageAt is >= 0f and < 2.14f ) Sweep( c, 305f, 196f - (Now - _stageAt) * 75f, 189f, 10f, false );
		c.Unclip();

		if ( _stage is 1 or 2 ) DrawWave( c );
		if ( _stage >= 3 )
		{
			c.Image( "integrity_screen_1/code_response", 372f, 262f, 256f, 128f, 0f, Main );
			for ( var i = 0; i < 14; i++ ) if ( _found[i] != default( char ) ) c.Text( _found[i].ToString(), 35f, 264f + i % 7 * 36f, 247f + i / 7 * 41f, CapSgcMonitor.Colour( 57, 153, 87 ), 1 );
		}
		var first = _stage == 1 ? "UNAUTHORIZED" : _stage == 2 ? "ANALYZING" : "SIGNAL";
		var second = _stage == 1 ? "ACTIVATION" : _stage == 2 ? "SIGNAL" : "ANALYZED";
		if ( _stage == 1 ) c.Alpha = MathF.Abs( MathF.Sin( Now * MathF.PI ) );
		if ( _stage > 0 )
		{
			c.Text( first, 29f, 373f, 330f, Second, 1 );
			c.Text( second, 29f, 373f, 355f, Second, 1 );
		}
		c.Alpha = 1f;

		var size = ((Now - _warnedAt) * 8f).Clamp( 0f, 1f );
		if ( !_warns ) size = 1f - size;
		if ( size <= 0f || _warning == 0 ) return;
		c.Push( 373f, 108f, size );
		c.Image( "integrity_screen_1/" + _warning switch { 1 => "warn_incomming", 2 => "warn_receive", 3 => "warn_accept", 4 => "warn_expired", _ => "warn_error" }, 0f, 0f, 512f, 256f, 0f, Color.White );
		if ( _warning is 3 or 4 ) c.Text( Server.CodeName, 29f, 0f, 20f, Color.Black, 1 );
		c.Pop( 373f, 108f, size );
	}

	/// <summary>The signal, 200 strokes as high as the code's digits, and the analysis running over it.</summary>
	void DrawWave( CapSgcCanvas c )
	{
		var since = Now - _stageAt;
		var wide = _stage == 1 ? MathF.Min( 1f, since * 3f ) : 1f;
		c.Clip( 240f, 217f, 240f + 265f * wide, 309f );
		var x = 0f;
		var y = 0f;
		for ( var i = 1; i < 200; i++ )
		{
			var next = MathF.Floor( 263f / 200f * (i + 1) );
			c.Line( 240f + x, 263f + y, 240f + next, 263f + _wave[i], 1f, _stage == 2 && since >= i / 100f ? CapSgcMonitor.Colour( 184, 100, 85 ) : CapSgcMonitor.Colour( 114, 99, 84 ) );
			x = next;
			y = _wave[i];
		}
		if ( _stage == 2 && since is >= 0f and < 2.14f ) Sweep( c, 243f + since * 129.5f, 216f, 10f, 94f, true );
		c.Unclip();
	}

	/// <summary>gui/center_gradient: a bar that is brightest in its middle.</summary>
	static void Sweep( CapSgcCanvas c, float x, float y, float w, float h, bool upright )
	{
		var bright = CapSgcMonitor.Colour( 100, 190, 120 );
		var none = bright.WithAlpha( 0f );
		if ( upright )
		{
			c.Fade( x, y, w * 0.5f, h, none, bright, true );
			c.Fade( x + w * 0.5f, y, w * 0.5f, h, bright, none, true );
			return;
		}
		c.Fade( x, y, w, h * 0.5f, none, bright );
		c.Fade( x, y + h * 0.5f, w, h * 0.5f, bright, none );
	}
}

// ---- 5 ---------------------------------------------------------------------------------------------

/// <summary>One picture of the starry sky behind the map.</summary>
public sealed class CapSgcSky
{
	public float X, Y, Width, Height, Alpha;
	public string Picture;
	public int Turn;
}

/// <summary>galaxy_map.lua</summary>
public sealed class CapSgcGalaxyMap : CapSgcScreen
{
	readonly List<CapSgcSky> _sky = new();
	/// <summary>How many gates are shown: they come up one by one.</summary>
	int _shown = -1;
	float _shownAt;
	Vector3 _view;

	public override void Start()
	{
		_shown = -1;
		_shownAt = Now;
		Moved = 10f;
		_view = View;
		_sky.Clear();
		const float w = 197.5f, h = 182f;
		for ( var i = 0; i < 9; i++ ) Sky( w * (i % 3 - 1), h * (i / 3 - 1), w + 80f, 228f, 0.41f );
		for ( var i = 0; i < 4; i++ ) Sky( w * (i % 2) - w * 0.5f, h * (i / 2) - h * 0.5f, w, 148f, 1f );
	}

	void Sky( float x, float y, float w, float h, float alpha ) =>
		_sky.Add( new CapSgcSky { X = x, Y = y, Width = w, Height = h, Alpha = alpha, Turn = Game.Random.Int( 1, 4 ), Picture = $"galaxy_map_1/stars{Game.Random.Int( 1, 20 )}" } );

	Vector3 View => new( M.MapX, M.MapY, M.MapZoom );

	public override void Think()
	{
		if ( View != _view ) Moved = 0;
		_view = View;
		var count = Connected ? Server.Addresses().Count - 1 : -1;
		if ( _shown == count || Now - _shownAt < 0.1f ) return;
		_shown += _shown < count ? 1 : -1;
		_shownAt = Now;
		M.Play( "galaxy_map_beep2", 0.8f );
	}

	public override void Draw( CapSgcCanvas c )
	{
		c.Image( "galaxy_map_1/mainframe", 256f, 192f, 512f, 512f, 0f, Main );
		var extra = M.MapZoom;
		var zoom = extra + 1f;
		var book = Server.Addresses();
		var last = Math.Min( _shown, book.Count - 1 );
		c.Clip( 11f, 12f, 402f, 372f );
		foreach ( var s in _sky )
		{
			var side = s.Turn % 2 == 1;
			c.Image( s.Picture, 207f + s.X * zoom - s.Width * M.MapX, 192f + s.Y * zoom - s.Height * M.MapY, (side ? 182f : 197.5f) * zoom, (side ? 197.5f : 182f) * zoom, s.Turn * 90f, CapSgcMonitor.Colour( 200, 200, 200, s.Alpha ) );
		}
		for ( var i = 0; i <= last; i++ )
		{
			var a = book[i];
			var mapX = (a.X - 0.5f) * zoom - M.MapX / 2f;
			var mapY = (a.Y - 0.5f) * zoom - M.MapY / 2f;
			var x = 225f + mapX * 375f;
			var y = 184f + mapY * 304f;
			var half = 16f * zoom;
			var outside = x < 9f - half || x > 404f + half || y < 10f - half - 8f || y > 374f + half;
			// An arrow to its own gate
			if ( i == 0 && outside ) c.Image( "galaxy_map_1/arrow", 227f + mapX.Clamp( -0.54f, 0.5f ) * 375f, 184f + mapY.Clamp( -0.51f, 0.57f ) * 304f, 32f, 32f, 180f + MathF.Atan2( mapX.Clamp( -0.54f, 0.5f ) - 0.02f, mapY.Clamp( -0.51f, 0.57f ) - 0.03f ).RadianToDegree(), CapSgcMonitor.Colour( 50, 200, 50 ) );
			if ( outside ) continue;
			var ink = a.Blocked ? Red : CapSgcMonitor.Colour( 50, 150, 50 );
			c.Image( "galaxy_map_1/gate", x, y, 32f + 20f * extra, 32f + 20f * extra, 0f, i == 0 ? CapSgcMonitor.Colour( 50, 200, 50 ) : a.Blocked ? Red : Second );
			c.Text( CapSgcCanvas.Cut( a.Name, 50f, 10f ), 10f, x, y + 20f + 10f * extra, ink, 1 );
			c.Text( a.Address, 10f, x, y + 28f + 10f * extra, ink, 1 );
		}
		c.Unclip();
		// Beside it, fourteen of them at a time
		var first = Math.Max( 0, (last - 1) / 14 ) * 14 + 1;
		for ( var i = first; i <= last; i++ )
		{
			var a = book[i];
			var y = (i - first) * 26f;
			var ink = a.Blocked ? Red : Second;
			c.Text( CapSgcCanvas.Cut( a.Name, 33f, 10f ), 10f, 414f, 16f + y, ink );
			c.Text( a.Group, 10f, 414f, 23f + y, ink );
			c.Text( a.Kind, 10f, 414f, 30f + y, ink );
			c.Text( a.Checksum.ToString( "X8" ), 10f, 472f, 23f + y, ink, 1 );
		}
	}
}

// ---- 6 ---------------------------------------------------------------------------------------------

/// <summary>chevron7.lua: a camera on the top chevron. Enter turns the ring.</summary>
public sealed class CapSgcSeventhChevron : CapSgcScreen
{
	public override void Draw( CapSgcCanvas c )
	{
		if ( Connected ) c.Picture( M.Film( Gate.WorldTransform.PointToWorld( Gate.LocalCenter + new Vector3( 26f, 0f, 120f ) ), Gate.WorldRotation * Rotation.From( 0f, 180f, 20f ), 70f ), 1f, 1f, 510f, 382f, Color.White );
		else c.Text( "OFFLINE", 61f, 247f, 190f, CapSgcMonitor.Colour( 200, 0, 0, MathF.Abs( MathF.Sin( Now * MathF.PI / 2f ) ) ), 1 );
		c.Image( "chevron7_screen/mainframe", 256f, 192f, 512f, 512f, 0f, Main.WithAlpha( 0.6f ) );
		if ( !Turning ) return;
		c.Text( "ROTATING", 40f, 38f, 344f, Color.Black );
		// A bar that turns the way the ring does
		var angle = Now * 360f * (Gate.Ring.Velocity > 0f ? -1f : 1f);
		var sin = MathF.Sin( angle.DegreeToRadian() ) * 12f;
		var cos = MathF.Cos( angle.DegreeToRadian() ) * 12f;
		c.Line( 228f - sin, 344f + cos, 228f + sin, 344f - cos, 4f, Color.Black );
	}
}

// ---- 7 ---------------------------------------------------------------------------------------------

/// <summary>gate_active.lua: the systems of the gate, and the self-destruct.</summary>
public sealed class CapSgcGateActive : CapSgcScreen
{
	readonly List<string> _left = new(), _right = new();
	readonly float[] _wave = new float[41];
	readonly CapSgcOpening _opening = new();
	string _row = "";
	float _digitsAt, _rowAt, _waveAt;
	/// <summary>When the self-destruct began: the gate comes from its place on the data screen.</summary>
	float _beganAt = -3f;
	bool _began;

	public override void Start()
	{
		_digitsAt = _rowAt = _waveAt = -10f;
		_opening.Start( Open );
		_beganAt = Now - (Server.Destructing && !_began ? 0f : 3f);
		_began = Server.Destructing;
	}

	public override void Think()
	{
		_opening.Watch( Open );
		if ( Server.Destructing && !_began ) _beganAt = Now;
		_began = Server.Destructing;
		if ( Now - _digitsAt > 0.25f )
		{
			_digitsAt = Now;
			Push( _left, Connected ? Digits( 7 ) : "", 9 );
			Push( _right, Connected ? Digits( 7 ) : "", 9 );
		}
		if ( Now - _rowAt > 0.1f )
		{
			_rowAt = Now;
			_row = (Connected ? Digits( 1 ) : " ") + (_row.Length > 21 ? _row.Substring( 0, 21 ) : _row);
		}
		if ( Now - _waveAt > 1f )
		{
			_waveAt = Now;
			var most = Rand( 3f, 13f );
			for ( var i = 1; i < 41; i++ )
			{
				if ( Chance( 0.7f ) ) most = Rand( 0f, 13f );
				_wave[i] = !Connected ? 0f : i % 2 > 0 ? Rand( -most / 3f, most ) : Rand( -most, most / 3f );
			}
		}
	}

	public override void Draw( CapSgcCanvas c )
	{
		var began = Now - _beganAt;
		var green = CapSgcMonitor.Colour( 0, 133, 44 );
		c.Image( "active_screen_1/mainframe", 256f, 192f, 512f, 512f, 0f, Main );
		c.Text( "SYSTEMS", 12f, 459f, 219f, Color.White, 1, 2 );
		for ( var i = 0; i < 4; i++ ) c.Image( "active_screen_1/circle", 437f + i * 15f, 153f, 13f, 13f, Now % 2f * 360f, Color.White );
		var roll = (Now - _digitsAt) * 4f - 1f;
		c.Clip( 18f, 56f, 50f, 120f );
		for ( var i = 0; i < _left.Count; i++ ) c.Text( _left[i], 10f, 20f, 56f + (i + roll) * 9f, Second );
		c.Clip( 463f, 56f, 495f, 120f );
		for ( var i = 0; i < _right.Count; i++ ) c.Text( _right[i], 10f, 465f, 56f + (i + roll) * 9f, Second );
		c.Clip( 185f, 327f, 327f, 341f );
		var slide = (Now - _rowAt) * 10f - 2f;
		for ( var i = 1; i <= _row.Length; i++ ) c.Text( _row.Substring( i - 1, 1 ), 15f, 328f - i * 7f - slide * 7f, 333f, Second, 2 );
		c.Clip( 23f, 153f, 23f + 56f * (Now - _waveAt), 308f );
		if ( Connected ) for ( var i = 0; i < 40; i++ ) c.Line( 23f + 1.4f * i, 167f + _wave[i], 23f + 1.4f * (i + 1), 167f + _wave[i + 1], 1f, green );
		c.Unclip();
		if ( Connected ) for ( var i = 0; i < 4; i++ ) c.Rect( 430f + i * 15f, 205f - 44f * (Now % 1f), 13f, 44f * (Now % 1f), green );
		c.Rect( 23f, 166.5f, 56f * ((Now - _waveAt) * 4f).Clamp( 0f, 1f ), 1f, green );

		DrawFoot( c );
		var light = 8 - ((int)(Now % 2f * 10f));
		if ( light is >= 0 and <= 8 )
		{
			c.Rect( 95f, 61f + light * 26.2f, 16f, 8f, CapSgcMonitor.Colour( 54, 66, 11 ) );
			c.Rect( 401f, 61f + light * 26.2f, 16f, 8f, CapSgcMonitor.Colour( 54, 66, 11 ) );
		}

		// The data screen gives way to this one
		if ( began < 1.5f )
		{
			c.Rect( 0f, 0f, 512f, 384f * (1f - ((began - 1f) * 2f).Clamp( 0f, 1f )), Color.Black );
			var aside = (began * 4f).Clamp( 0f, 1f );
			c.Image( "data_screen_1/main_left", 127f - aside * 256f, 192f, 256f, 512f, 0f, Main );
			c.Image( "data_screen_1/main_right", 380f, 303f + 256f * ((began - 0.25f) * 4f).Clamp( 0f, 1f ), 256f, 256f, 0f, Main );
			c.Image( "data_screen_1/gate_frame", 380f + aside * 262f, 105f, 256f, 256f, 0f, Main );
		}
		var way = ((began - 0.5f) * 2f).Clamp( 0f, 1f );
		var x = 381f - 125f * way;
		var y = 105f + 59f * way;
		c.Push( x, y, 1f + way * 0.25f );
		SmallGate( c, 0f, 0f, Connected && (Open || Server.Destructing), Open ? _opening.For : began, 1f - _opening.Apart );
		if ( Server.Destructing && began > 2f )
		{
			var time = Server.DestructTime;
			c.Text( (time / 60).ToString( "00" ), 45f, -2f, 0f, Color.White, 2 );
			c.Text( "." + (time % 60).ToString( "00" ), 45f, -5f, 0f, Color.White );
		}
		c.Pop( x, y, 1f + way * 0.25f );

		if ( M.AbortStage <= 1 ) return;
		c.Rect( 88f, 136f, 336f, 120f, Color.White );
		c.Rect( 93f, 141f, 326f, 110f, CapSgcMonitor.Colour( 220, 84, 45 ) );
		c.Text( "DESTRUCT", 50f, 256f, 165f, Color.Black, 1 );
		c.Text( "ABORTED", 50f, 256f, 208f, Color.Black, 1 );
	}

	void DrawFoot( CapSgcCanvas c )
	{
		var code = M.AbortCode;
		var bone = CapSgcMonitor.Colour( 200, 200, 182 );
		if ( code != "" )
		{
			c.Rect( 166f, 325f, 180f, 16f, Color.Black );
			c.Image( "active_screen_1/sd_entercode", 256f, 321f, 256f, 64f, 0f, Main );
			c.Text( "ENTER CODE", 29f, 256f, 345f, CapSgcMonitor.Colour( 100, 35, 15 ), 1, 0 );
		}
		else if ( Server.Destructing ) c.Text( "AUTODESTRUCT IN PROGRESS", 21f, 256f, 290f, CapSgcMonitor.Colour( 215, 75, 35 ), 1, 0 );
		else if ( Open ) c.Text( "DEVICE ACTIVE", 35f, 256f, 290f, Color.White, 1, 0 );
		else if ( !Connected ) c.Text( "OFFLINE", 35f, 256f, 290f, Red, 1, 0 );
		for ( var i = 0; i < code.Length; i++ ) c.Text( code.Substring( i, 1 ), 35f, 155f + i * 29f, 329f, bone, 1 );
		if ( M.AbortStage == 0 ) return;
		c.Rect( 139f, 310f, 29.2f * code.Length, 36f, CapSgcMonitor.Colour( 20, 200, 20, 0.59f ) );
		for ( var i = 0; i < M.AbortName.Length; i++ ) c.Text( M.AbortName.Substring( i, 1 ), 12f, 143f + i * 11f, 301f, bone );
	}
}

// ---- 8, 9, 10 --------------------------------------------------------------------------------------

/// <summary>
/// The jagged line of both energy screens: it is drawn from the left, stays, and goes away, three seconds in all. CAP
/// colours it through a stencil, by how far it is from the middle; here each stroke gets its colour.
/// </summary>
public sealed class CapSgcCurve
{
	public readonly float[] Points = new float[62];
	public float StartedAt;
	float _most = 0.5f;
	int _last;

	/// <summary>A new peak when the line gets to it.</summary>
	public void Grow( int count, float height, bool active )
	{
		var since = Time.Now - StartedAt;
		var end = since < 1f ? MathF.Min( since * 1.131f - 0.066f, 1f ) : 1f;
		var now = Math.Min( (int)MathF.Ceiling( count * (end + 0.08f) ), count );
		for ( ; _last < now; _last++ )
		{
			if ( !CapSgcScreen.Chance( 0.3f ) ) _most = CapSgcScreen.Rand( 0.5f, 1f );
			var i = _last + 1;
			Points[i] = active ? CapSgcScreen.Rand( 0.25f, 1f ) * _most * height * (i % 2 == 0 ? -1f : 1f) : 0f;
		}
	}

	public void Restart()
	{
		StartedAt = Time.Now;
		_last = 0;
	}

	/// <summary>Green in the middle, red at the top and at the bottom (energy_output_f/gradient).</summary>
	static Color Shade( float height )
	{
		var red = ((MathF.Abs( height ) - 0.42f) / 0.45f).Clamp( 0f, 1f );
		return new Color( MathF.Min( red * 1.4f, 1f ), MathF.Min( (1f - red) * 1.4f, 1f ), 0f ) * 0.85f;
	}

	public void Draw( CapSgcCanvas c, int count, float x, float y, float wide, float half )
	{
		for ( var i = 0; i < count; i++ )
		{
			var from = new Vector2( x + wide / count * i, y + Points[i] );
			var to = new Vector2( x + wide / count * (i + 1), y + Points[i + 1] );
			// In pieces, so that a stroke goes from one colour to the next
			var pieces = Math.Max( 1, (int)(MathF.Abs( to.y - from.y ) / 12f) );
			for ( var n = 0; n < pieces; n++ )
			{
				var a = Vector2.Lerp( from, to, n / (float)pieces );
				var b = Vector2.Lerp( from, to, (n + 1f) / pieces );
				c.Line( a.x, a.y, b.x, b.y, 2f, Shade( ((a.y + b.y) * 0.5f - y) / half ).WithAlpha( 1f ) );
			}
		}
	}
}

/// <summary>energy_output_f.lua</summary>
public sealed class CapSgcEnergyMovie : CapSgcScreen
{
	readonly List<string> _digits = new();
	readonly CapSgcCurve _curve = new();
	float _digitsAt;

	/// <summary>More for a wormhole, and more for one to another galaxy.</summary>
	public static float Power( CapSgcScreen s ) => (s.Open ? 1f : 0.8f) + (s.Gate.Local ? 0f : 0.25f);

	public override void Start()
	{
		_digitsAt = -10f;
		_curve.Restart();
	}

	public override void Think()
	{
		if ( Now - _digitsAt > 0.2f )
		{
			_digitsAt = Now;
			Push( _digits, Connected && Chance( 0.4f ) ? Digits( 15 ) : "", 25 );
		}
		if ( Now - _curve.StartedAt > 3f ) _curve.Restart();
		_curve.Grow( 60, Connected ? 119f * Power( this ) : 0f, Active );
	}

	public override void Draw( CapSgcCanvas c )
	{
		c.Image( "energy_output_f/mainframe", 256f, 192f, 512f, 512f, 0f, Main );
		c.Clip( 0f, 37f, 178f, 350f );
		var roll = (Now - _digitsAt) * 5f - 1f;
		for ( var i = 0; i < _digits.Count; i++ ) c.Text( _digits[i], 12f, 97f, 43f + (i + roll) * 13f, Main, 2 );
		var since = Now - _curve.StartedAt;
		c.Clip( 126f + 351f * MathF.Max( since - 2f, 0f ), 45f, 126f + 351f * MathF.Min( since, 1f ), 344f );
		var rest = new Color( 0f, 0.85f, 0f );
		c.Rect( 126f, 194f, 26f, 2f, rest );
		c.Rect( 447f, 194f, 26f, 2f, rest );
		_curve.Draw( c, 60, 151f, 195f, 297f, 150f );
		c.Unclip();
	}
}

/// <summary>energy_output_s.lua</summary>
public sealed class CapSgcEnergySeries : CapSgcScreen
{
	readonly CapSgcCurve _curve = new();
	readonly float[] _peaks = new float[20], _others = new float[20];
	string _name = "4572 FGO895";
	int _file;

	public override void Start() => Next();

	void Next()
	{
		_curve.Restart();
		if ( Connected )
		{
			if ( Active ) M.Play( "energy_big", 0.55f );
			for ( var i = 0; i < 20; i++ )
			{
				_peaks[i] = -Rand( 2f, 28f );
				_others[i] = -Rand( 5f, 23f );
			}
			_file = _file % 1000 + 1;
		}
		if ( Chance( 0.6f ) ) _name = $"{Digits( 4 )} FGO{Digits( 3 )}";
	}

	public override void Think()
	{
		if ( Now - _curve.StartedAt > 3f ) Next();
		_curve.Grow( 55, Connected ? 100f * CapSgcEnergyMovie.Power( this ) : 0f, Active );
	}

	public override void Draw( CapSgcCanvas c )
	{
		var ink = CapSgcMonitor.Colour( 141, 150, 110 );
		var sky = CapSgcMonitor.Colour( 138, 170, 222 );
		var since = Now - _curve.StartedAt;
		var from = MathF.Max( since - 2f, 0f );
		c.Image( "energy_output_s/mainframe", 256f, 192f, 512f, 512f, 0f, Main );
		c.Clip( 19f + 89f * from, 194f, 19f + 89f * (since - 1f).Clamp( 0f, 1f ), 227f );
		for ( var i = 0; i < 19; i++ ) c.Line( 19f + 4.68f * i, 224f + _peaks[i], 19f + 4.68f * (i + 1), 224f + _peaks[i + 1], 1f, ink );
		for ( var i = 0; i < 19; i++ ) c.Line( 19f + 4.68f * i, 224f + _others[i], 19f + 4.68f * (i + 1), 224f + _others[i + 1], 1f, CapSgcMonitor.Colour( 133, 60, 38 ) );
		var start = 136f + 367f * from;
		var end = 136f + 367f * MathF.Min( since, 1f );
		c.Clip( start, 347f, end, 371f );
		c.Fade( 134f, 345f, 371f, 29f, CapSgcMonitor.Colour( 75, 42, 47 ), CapSgcMonitor.Colour( 14, 26, 52 ), true );
		c.Unclip();

		c.Image( "energy_output_s/rw_circle", 25f, 237f, 16f, 16f, 90f, Color.White );
		c.Text( "STARGATE ENERGY OUTPUT", 29f, 134f, 35f, sky );
		c.Text( "SGO 463-TR 5029", 15f, 470f, 55f, sky, 2 );
		for ( var i = -100; i <= 100; i += 10 ) c.Text( (-i).ToString(), 16f, 161f, 202f + i * 1.18f, ink, 1 );
		if ( Open ) c.Text( "HIGH rad. alert.", 15f, 13f, 50f, ink );
		c.Text( _name, 15f, 13f, 65f, ink );
		c.Text( $"Start file:{_file}", 15f, 13f, 80f, ink );
		c.Text( "Resonance of", 15f, 13f, 105f, ink );
		c.Text( "Stargate:", 15f, 13f, 120f, ink );
		c.Text( Open ? "245 Khz" : Active ? "50 Khz" : Connected ? "20 Khz" : "unknown Khz", 15f, Connected ? 30f : 20f, 135f, ink );
		c.Text( "AMPLITUDE PEAK", 10f, 70f, 232f, ink, 1 );
		c.Text( "SGC-68477 345", 11f, 70f, 242f, ink, 1 );
		c.Text( "Stargate Energy", 15f, 13f, 290f, ink );
		c.Text( "Field Output", 15f, 13f, 305f, ink );
		c.Text( "locked in", 15f, 13f, 320f, ink );
		c.Text( "magnatomic flux", 15f, 13f, 335f, ink );

		c.Clip( 183f + 313f * from, 76f, 183f + 313f * MathF.Min( since, 1f ), 327f );
		var rest = new Color( 0f, 0.85f, 0f );
		c.Rect( 183f, 201f, 25f, 2f, rest );
		c.Rect( 471f, 201f, 25f, 2f, rest );
		_curve.Draw( c, 55, 207f, 202f, 265f, 126f );
		c.Unclip();
	}
}

/// <summary>energy_flux.lua</summary>
public sealed class CapSgcEnergyFlux : CapSgcScreen
{
	readonly List<string> _digits = new();
	readonly float[] _barStart = new float[30], _barTime = new float[30];
	float _digitsAt;

	public override void Start()
	{
		_digitsAt = -10f;
		for ( var i = 0; i < 30; i++ )
		{
			_barTime[i] = Rand( 0.8f, 1.2f );
			_barStart[i] = Now - _barTime[i] * Rand( 1f, 2f );
		}
	}

	public override void Think()
	{
		if ( Active )
			for ( var i = 0; i < 30; i++ )
			{
				if ( Now - _barStart[i] <= _barTime[i] ) continue;
				_barTime[i] = Rand( 0.8f, 1.2f );
				_barStart[i] = Now;
			}
		if ( Now - _digitsAt <= 0.2f ) return;
		_digitsAt = Now;
		Push( _digits, Connected && Chance( 0.4f ) ? Digits( 16 ) : "", 27 );
	}

	public override void Draw( CapSgcCanvas c )
	{
		c.Image( "energy_flux_1/mainframe", 256f, 192f, 512f, 512f, 0f, Main );
		for ( var i = 1; i <= 90; i++ )
		{
			var id = (i - 1) / 3;
			var state = (Now - _barStart[id]) / _barTime[id];
			if ( state > 1f ) continue;
			var size = state * (i % 3 == 0 ? 5f : i % 3 == 1 ? 3f : 1f) % 1f * 39f;
			var x = 182f + i % 3 * 14f + id % 5 * 60f + (id % 5 == 4 ? 13f : 0f);
			var y = 18f + id / 5 * 53f + (id >= 15 ? 25f : 0f);
			c.Slot( x, y, 11f, 39f, y + 39f - size, y + 39f, Main );
		}
		c.Clip( 54f, 14f, 178f, 351f );
		var roll = (Now - _digitsAt) * 5f - 1f;
		for ( var i = 0; i < _digits.Count; i++ ) c.Text( _digits[i], 12f, 150f, 20f + (i + roll) * 13f, Main, 2 );
		c.Unclip();
	}
}

// ---- 11 --------------------------------------------------------------------------------------------

/// <summary>malp.lua: what a MALP sees, through its gate too. Left and right for the next one.</summary>
public sealed class CapSgcMalpScreen : CapSgcScreen
{
	readonly bool[] _lamps = new bool[18];
	float _lampsAt, _boxAt;

	public override void Start()
	{
		_lampsAt = -10f;
		_boxAt = Now;
	}

	public override void Think()
	{
		if ( Now - _boxAt > 6f ) _boxAt = Now;
		if ( Now - _lampsAt < 3f ) return;
		_lampsAt = Now;
		Blink( _lamps, 0.6f );
	}

	public override void Draw( CapSgcCanvas c )
	{
		var malp = M.Malp;
		var linked = malp.IsValid() && !malp.SignalLost;
		if ( linked ) c.Picture( M.Film( malp.WorldTransform.PointToWorld( new Vector3( 32.5f, 15f, 35.5f ) ), malp.WorldRotation, 90f ), 1f, 1f, 510f, 382f, Color.White );
		else
			// Snow
			for ( var i = 0; i < 160; i++ )
			{
				var grey = Rand( 0f, 0.35f );
				c.Rect( Rand( 0f, 500f ), Rand( 0f, 382f ), Rand( 4f, 60f ), 2f, new Color( grey, grey, grey ) );
			}
		c.Image( "malp_screen/mainframe", 256f, 192f, 512f, 512f, 0f, Main.WithAlpha( 0.6f ) );
		var box = Now - _boxAt;
		c.Rect( 173f, 332f, 14f, 14f, Main.WithAlpha( (box < 0.5f ? box * 2f : box > 3f ? (3.5f - box) * 2f : 1f).Clamp( 0f, 1f ) ) );
		c.Text( "INPUT", 16f, 16f, 305f, Color.Black.WithAlpha( MathF.Abs( MathF.Sin( Now * MathF.PI / 1.1f ) ) ) );
		c.Text( "M.A.L.P.", 21f, 287f, 315f, Color.Black, 1 );
		c.Text( "SIGNAL", 21f, 287f, 335f, Color.Black, 1 );
		c.Text( linked ? "UPLINKED" : "LOST", 21f, 287f, 355f, Color.Black, 1 );
		for ( var i = 1; i <= 18; i++ ) if ( _lamps[i - 1] ) c.Rect( 101f + i % 3 * 7f + (i > 9 ? 38f : 0f), 330f + (i - 1) / 3 % 3 * 7f, 4f, 4f, Main );
	}
}
