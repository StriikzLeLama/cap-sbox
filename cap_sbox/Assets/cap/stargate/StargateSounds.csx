// The gate's sounds, from each stargate_*/init.lua: the ENT.Sounds table and which of them ChevronSound, GateSound and
// DialFailSound play when, and modules/dialling.lua (CC BY-NC-SA 4.0 / GPL, see LICENSE.md).
// Every machine plays them from the synced state, like CapStargateVisuals. Travel and iris hits are played by the
// host (Stargate.NotifyTravel, Stargate.Vaporize).

/// <summary>Plays a gate's chevron, open, close, fail, iris and wormhole sounds as its synced state changes.</summary>
public sealed class CapStargateSounds
{
	CapGateState _state;
	int _chevrons;
	bool _outbound;
	bool _iris;
	bool _topEncoding;
	bool _awake;
	bool _typedDue; // Atlantis: a symbol was typed, and the light is on its way to its chevron
	bool _jammed;
	bool _opened;
	int _byHand;
	bool _turned;
	string _encoding;
	SoundHandle _loop;
	SoundHandle _irisHum;
	SoundHandle _roll;
	SoundHandle _dialling;

	public CapStargateSounds( CapStargate gate )
	{
		_state = gate.State;
		_chevrons = gate.LockedChevrons;
		_outbound = gate.Outbound;
		_iris = gate.IrisClosed;
		_topEncoding = gate.TopEncoding;
		_encoding = gate.Encoding;
		_byHand = (int)gate.ChevronsByHand;
		_awake = Awake( gate );
		_jammed = gate.Jammed;
	}

	/// <summary>CAP's sound for <paramref name="what"/> on a gate of <paramref name="type"/>; '|' separates random picks.</summary>
	public static string For( CapGateType type, string what )
	{
		if ( type == CapGateType.Atlantis )
		{
			switch ( what )
			{
				case "open": return "stargate/atlantis/open.mp3";
				case "chevron": case "typed": case "typedlock": return "stargate/atlantis/chevron.mp3";
				case "dhd": return "stargate/chevron_atlantis.mp3";
				case "inbound": return "stargate/chevron_atlantis_incoming.mp3";
				case "lock": case "lockdhd": return "stargate/chevron_lock_atlantis.mp3";
				case "lockinbound": return "stargate/chevron_lock_atlantis_incoming.mp3";
				case "fail": return "stargate/dial_fail_atlantis.mp3";
				case "begin": return "stargate/gate_roll_atlantis.mp3"; // a fast dial's light
				case "roll": return "stargate/atlantis/roll.wav"; // a slow one's
				case "iris_open": return "stargate/iris_atlantis_open.mp3";
				case "iris_close": return "stargate/iris_atlantis_close.mp3";
				case "iris_hit": return "stargate/iris_atlantis_hit.mp3";
			}
		}
		if ( type is CapGateType.Universe or CapGateType.Orlin )
		{
			var orlin = type == CapGateType.Orlin;
			switch ( what )
			{
				case "open": return "stargate/universe/gate_open.mp3";
				case "close": return "stargate/universe/gate_close.mp3";
				// The Universe gate has one sound for every chevron, and none for a symbol typed on a DHD. Orlin's chevrons are
				// silent: the gate itself sounds through the whole dial (GateSound).
				case "chevron": case "lock": case "dhd": case "lockdhd": case "inbound": case "lockinbound": return orlin ? null : "stargate/universe/chevlocked.wav";
				case "typed": case "typedlock": return null;
				case "roll": return "stargate/universe/long_gate_roll.wav";
				case "rest": return orlin ? null : "stargate/universe/chevron2.mp3";
				case "begin": return orlin ? "stargate orlin.wav" : "stargate/universe/stargate begin roll.mp3";
				case "fail": return orlin ? "stargate/dial_fail.mp3" : "stargate/universe/fail3.wav";
			}
		}
		if ( type == CapGateType.Movie )
		{
			switch ( what )
			{
				case "open": return "alexalx/stargate/movie/open.mp3";
				case "close": return "alexalx/stargate/movie/close.mp3";
				// Each symbol of a slow dial has the long one; all that close for good clank (ActivateChevron)
				case "chevron": return "alexalx/stargate/movie/lock.mp3";
				case "lock": case "dhd": case "lockdhd": case "inbound": case "lockinbound": case "typed": case "typedlock": return "alexalx/stargate/movie/locked.mp3";
				case "release": return "alexalx/stargate/movie/unlocked.mp3";
				case "fail": return "stargate/dial_fail_nc.mp3";
			}
		}
		if ( type == CapGateType.Tollan )
		{
			switch ( what )
			{
				case "fail": return "stargate/dial_fail.mp3";
				case "dhd": case "lockdhd": return "stargate/dhd_sg1.mp3";
				case "chevron": case "lock": return "stargate/chevron_incoming.mp3";
				case "typed": case "typedlock": return null; // "Who said that there must be sound? NO!"
			}
		}
		if ( type == CapGateType.Supergate )
		{
			// Its segments have no chevrons' sounds, only the one of the whole dial (GateSound)
			switch ( what )
			{
				case "open": case "close": break;
				case "fail": return "stargate/dial_fail.mp3";
				case "begin": return "stargate/supergate/supergate.wav";
				default: return null;
			}
		}
		switch ( what )
		{
			case "open": return "stargate/sg1/open.mp3";
			case "close": return "stargate/gate_close.mp3";
			case "chevron": return "stargate/chevron.mp3|stargate/chevron2.mp3";
			case "dhd": return "stargate/chevron_dhd.mp3";
			case "inbound": case "lockinbound": return "stargate/chevron_incoming.mp3";
			case "lock": case "lockdhd": case "typedlock": return "stargate/chevron_lock.mp3";
			// ButtChevSounds: a symbol typed on a DHD
			case "typed": return "stargate/chevron/chev_usual_1.wav|stargate/chevron/chev_usual_2.wav|stargate/chevron/chev_usual_3.wav|stargate/chevron/chev_usual_4.wav|stargate/chevron/chev_usual_5.wav|stargate/chevron/chev_usual_6.wav|stargate/chevron/chev_usual_7.wav";
			case "roll": return "alexalx/stargate/gate_roll_long.wav";
			case "fail": return "stargate/dial_fail_sg1.mp3";
			case "fail0": return "stargate/dial_fail_nc.mp3"; // no chevron had locked yet
			case "iris_open": return "stargate/iris_open.mp3";
			case "iris_close": return "stargate/iris_close.mp3";
			case "iris_hit": return "stargate/iris_hit.mp3";
			case "loop": return "stargate/wormhole_loop.wav";
		}
		return null;
	}

	/// <summary>The same for a gate as it is set up: the film's gate can sound like the series' one, and a gate at Stargate
	/// Command has the machinery of Stargate Command around it (SGCChevron, SGCLock).</summary>
	static string For( CapStargate gate, string what )
	{
		var film = gate.Type == CapGateType.Movie && gate.Classic;
		var type = film ? CapGateType.Sg1 : gate.Type;
		if ( gate.SgcType && type is CapGateType.Sg1 or CapGateType.Infinity )
		{
			if ( what == "chevron" ) return film ? "alexalx/stargate/movie/sgc_chevron.mp3|alexalx/stargate/movie/sgc_chevron2.mp3" : "stargate/sgc_chevron.mp3|stargate/sgc_chevron2.mp3";
			// A call that shows at once, when its address is complete, has only the chevrons' sound
			if ( what is "lock" or "lockdhd" or "typedlock" || what == "lockinbound" && gate.FastDial && !gate.KeyedIn ) return "stargate/sg1/lock.mp3|stargate/sg1/lock_2.mp3|stargate/sg1/lock_3.mp3";
			if ( what is "inbound" or "lockinbound" ) return For( type, "typed" );
		}
		if ( film && what == "chevron" ) return For( type, "lock" ); // it has one sound for all of them
		// The symbols of a call from elsewhere, and their sounds, are off by default (InboundSymbols)
		if ( gate.IsUniverse && what is "inbound" or "lockinbound" && !gate.InboundSymbols ) return null;
		if ( what == "fail0" && type is not (CapGateType.Sg1 or CapGateType.Infinity) ) return null;
		return For( type, what );
	}

	/// <summary>It has begun to dial, or it shows that it is called. The supergate rumbles from the start of a call.</summary>
	static bool Awake( CapStargate gate ) => gate.State == CapGateState.Dialling && (gate.IsSupergate || !gate.CalledSlowly);

	/// <summary>DialFailSound: another one when no chevron had locked yet; <paramref name="cold"/> when a half-typed address
	/// goes out, which always has the same.</summary>
	static void Fail( CapStargate gate, Vector3 pos, int chevrons, bool cold )
	{
		var early = cold || chevrons > 0 ? null : For( gate, "fail0" );
		var pitch = gate.Type == CapGateType.Orlin ? Game.Random.Float( 1.3f, 1.5f )
			: early is not null ? Game.Random.Float( 0.9f, 0.92f )
			: gate.ByTheFilm && !cold ? 0.875f
			: Game.Random.Float( 0.95f, 1.05f );
		CapFx.Sound( early ?? For( gate, "fail" ), pos, 1f, pitch );
	}

	public void Update( CapStargate gate )
	{
		var pos = gate.WorldCenter;

		// Typed on a DHD: each symbol's chevron, and the top one for the point of origin
		var typed = gate.Encoding.Length > _encoding.Length && !_topEncoding;
		if ( gate.Type == CapGateType.Atlantis )
		{
			// There it waits for the light (or for the next symbol, if that one is quicker)
			if ( gate.Encoding == "" ) _typedDue = false;
			if ( _typedDue && (typed || gate.Glyphs.Place == 0) )
			{
				_typedDue = false;
				CapFx.Sound( For( gate, "typed" ), pos, 1f, Game.Random.Float( 0.98f, 1.03f ) );
			}
			if ( typed ) _typedDue = true;
		}
		else if ( typed )
		{
			if ( _encoding == "" && gate.IsUniverse ) CapFx.Sound( For( gate, "begin" ), pos, 1f, Game.Random.Float( 0.95f, 1f ) );
			CapFx.Sound( For( gate, gate.Encoding.EndsWith( CapStargateAddress.Origin ) ? "typedlock" : "typed" ), pos, 1f, Game.Random.Float( 0.97f, 1.04f ) );
		}
		if ( gate.Encoding == "" && _encoding != "" && gate.State == CapGateState.Idle ) Fail( gate, pos, _encoding.Length, true ); // gone cold

		if ( gate.TopEncoding && !_topEncoding && !gate.ByTheFilm ) CapFx.Sound( For( gate, gate.FindsNothing ? "lock" : "chevron" ), pos, 1f, Game.Random.Float( 0.97f, 1.04f ) );

		if ( gate.LockedChevrons > _chevrons && !gate.Quietly && (gate.State == CapGateState.Dialling || gate.State == CapGateState.Opening && _state == CapGateState.Dialling) && (gate.ByTheFilm || !(gate.TopEncoding || _topEncoding)) )
		{
			var last = gate.LockedChevrons >= gate.DialChevrons;
			var what = !gate.Outbound ? (last ? "lockinbound" : "inbound")
				: gate.FastDial ? (last ? "lockdhd" : "dhd")
				: (last ? "lock" : "chevron");
			// The last symbol typed on a DHD already closed the top chevron (DialEncoded)
			if ( !(last && _encoding.EndsWith( CapStargateAddress.Origin )) ) CapFx.Sound( For( gate, what ), pos, 1f, Game.Random.Float( 0.97f, 1.04f ) );
		}
		// The film's chevrons open again with a clank of their own
		if ( gate.ByTheFilm && gate.LockedChevrons == 0 && _chevrons > 0 && _outbound ) CapFx.Sound( For( gate, "release" ), pos );
		// Lit by hand
		if ( gate.State == CapGateState.Idle && ((int)gate.ChevronsByHand & ~_byHand) != 0 ) CapFx.Sound( For( gate, "typed" ), pos );
		_byHand = (int)gate.ChevronsByHand;

		if ( gate.State != _state )
		{
			// A dial that ends before the wormhole opens failed or was given up (CAP: DialFail).
			if ( _state == CapGateState.Dialling && gate.State is not CapGateState.Opening && _outbound ) Fail( gate, pos, _chevrons, false );
			if ( gate.State == CapGateState.Dialling && gate.Outbound && gate.DialChevrons == 9 && gate.RingRotates && !gate.IsUniverse && !gate.KeyedIn )
				CapFx.Sound( "stargate/universe/fail3.wav", pos, 1f, 1.08f );
			if ( gate.State is CapGateState.Closing or CapGateState.Idle && _dialling.IsValid() ) _dialling.Stop( 0.5f );
			if ( gate.State == CapGateState.Closing && _state == CapGateState.Open ) CapFx.Sound( For( gate, "close" ), pos );
		}

		// Waking up: the light sets off, the machinery starts. Not with an address typed on a DHD: that one opens at once
		var awake = Awake( gate );
		if ( awake && !_awake && !gate.Quietly && (!gate.KeyedIn || gate.IsUniverse && !gate.Outbound)
			&& (gate.Type != CapGateType.Atlantis || gate.FastDial) && For( gate, "begin" ) is { } begin ) _dialling = PlayAt( begin, pos, 1f );
		_awake = awake;

		// stargate_orlin LowThink: the overheated gate groans, and is good again a minute later
		if ( gate.Jammed != _jammed && gate.Type == CapGateType.Orlin )
		{
			if ( gate.Jammed ) Fail( gate, pos, 1, false );
			else CapFx.Sound( "pulse_weapon/staff_engage.mp3", pos, 1f, Game.Random.Float( 2.3f, 2.5f ) );
		}
		_jammed = gate.Jammed;

		// The burst is some way into the sound: as long as the gate takes from its last chevron (event_horizon Open)
		var opened = gate.IsActive && gate.FormsIn <= (gate.Quietly ? gate.FormsAfter : gate.OpeningDelay);
		if ( opened && !_opened && gate.State == CapGateState.Opening ) CapFx.Sound( gate.Quietly ? "stargate/hand_gateopen_device.wav" : For( gate, "open" ), pos );
		_opened = opened;

		// The ring rumbles while it turns, or while Atlantis's light goes round slowly
		var turns = gate.RingRotates ? gate.Ring.Moving
			: gate.Glyphs.Run == CapGlyphRun.Quick ? gate.LockedChevrons < gate.DialChevrons // it doesn't rest at a chevron
			: gate.Glyphs.Place > 0 && gate.Glyphs.Run is CapGlyphRun.Slow or CapGlyphRun.TypedSlowly;
		if ( turns )
		{
			if ( !_roll.IsValid() || !_roll.IsPlaying ) _roll = PlayAt( For( gate, "roll" ), pos, 0.8f );
			_roll.Pitch = !gate.RingRotates ? 0.97f : gate.RingSpeed switch { < -0.5f => 0.95f, < 0.5f => 0.97f, < 1.5f => 1f, < 2.5f => 1.05f, _ => 1.09f };
		}
		else if ( _roll.IsValid() && _roll.IsPlaying ) _roll.Stop( gate.RingRotates ? 0.3f : 0.05f );
		if ( _turned && !turns ) CapFx.Sound( For( gate, "rest" ), pos, 0.8f, 1.07f ); // the Universe gate settles (StopRollSound)
		_turned = turns;

		// The open wormhole hums; restarted when it ends rather than looped, since the file has no loop points.
		if ( gate.State == CapGateState.Open )
		{
			if ( !_loop.IsValid() || !_loop.IsPlaying ) _loop = PlayAt( "stargate/wormhole_loop.vsnd", pos, 0.5f );
		}
		else if ( _loop.IsValid() && _loop.IsPlaying ) _loop.Stop( 0.3f );

		if ( gate.IrisClosed != _iris )
			CapFx.Sound( gate.IrisKind == CapIrisKind.Metal ? For( gate, gate.IrisClosed ? "iris_close" : "iris_open" )
				: gate.IrisClosed ? "stargate/iris_atlantis_close.mp3" : "stargate/iris_atlantis_open.mp3", pos );

		// goauld_iris: the energy shield hums while it is up
		var hum = gate.IrisClosed && gate.IrisKind != CapIrisKind.Metal;
		if ( hum && (!_irisHum.IsValid() || !_irisHum.IsPlaying) ) _irisHum = PlayAt( "stargate/iris_atlantis_loop.vsnd", pos, 0.4f );
		else if ( !hum && _irisHum.IsValid() && _irisHum.IsPlaying ) _irisHum.Stop( 0.3f );

		_state = gate.State;
		_chevrons = gate.LockedChevrons;
		_outbound = gate.Outbound;
		_iris = gate.IrisClosed;
		_topEncoding = gate.TopEncoding;
		_encoding = gate.Encoding;
	}

	static SoundHandle PlayAt( string file, Vector3 pos, float volume )
	{
		var dot = file.LastIndexOf( '.' );
		var handle = Sound.PlayFile( SoundFile.Load( "sounds/" + file.Substring( 0, dot ) + ".vsnd" ), volume, 1f );
		handle.Position = pos;
		return handle;
	}

	public void Stop()
	{
		if ( _loop.IsValid() ) _loop.Stop( 0f );
		if ( _roll.IsValid() ) _roll.Stop( 0f );
		if ( _dialling.IsValid() ) _dialling.Stop( 0f );
		if ( _irisHum.IsValid() ) _irisHum.Stop( 0f );
	}
}
