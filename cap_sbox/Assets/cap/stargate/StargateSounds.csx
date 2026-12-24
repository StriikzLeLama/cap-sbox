// The gate's sounds, from each stargate_*/init.lua ENT.Sounds table (CC BY-NC-SA 4.0 / GPL, see LICENSE.md).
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
	bool _opened;
	int _byHand;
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
	}

	/// <summary>CAP's sound for <paramref name="what"/> on a gate of <paramref name="type"/>; '|' separates random picks.</summary>
	public static string For( CapGateType type, string what )
	{
		if ( type == CapGateType.Atlantis )
		{
			switch ( what )
			{
				case "open": return "stargate/atlantis/open.mp3";
				case "chevron": case "dhd": return "stargate/chevron_atlantis.mp3";
				case "inbound": return "stargate/chevron_atlantis_incoming.mp3";
				case "lock": case "lockdhd": return "stargate/chevron_lock_atlantis.mp3";
				case "lockinbound": return "stargate/chevron_lock_atlantis_incoming.mp3";
				case "fail": return "stargate/dial_fail_atlantis.mp3";
				case "typed": return "stargate/chevron_atlantis.mp3";
				case "begin": return "stargate/gate_roll_atlantis.mp3"; // the glyphs run around the ring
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
				// The Universe gate has one sound for every chevron (ChevronSound)
				case "chevron": return orlin ? "stargate/universe/chevron.mp3|stargate/universe/chevron2.mp3" : "stargate/universe/chevlocked.wav";
				case "lock": case "lockinbound": return orlin ? "stargate/universe/chevron_lock.mp3" : "stargate/universe/chevlocked.wav";
				case "dhd": case "typed": case "inbound": case "lockdhd": return orlin ? "stargate/universe/chevron.mp3" : "stargate/universe/chevlocked.wav";
				case "roll": return "stargate/universe/long_gate_roll.wav";
				case "begin": return orlin ? null : "stargate/universe/stargate begin roll.mp3";
				case "fail": return orlin ? "stargate/dial_fail.mp3" : "stargate/universe/fail3.wav";
			}
		}
		if ( type == CapGateType.Movie )
		{
			switch ( what )
			{
				case "open": return "alexalx/stargate/movie/open.mp3";
				case "close": return "alexalx/stargate/movie/close.mp3";
				case "chevron": case "dhd": case "typed": return "alexalx/stargate/movie/locked.mp3";
				case "release": return "alexalx/stargate/movie/unlocked.mp3";
				case "lock": return "alexalx/stargate/movie/lock.mp3";
				case "lockdhd": return "alexalx/stargate/movie/locked.mp3";
				case "fail": return "stargate/dial_fail_nc.mp3";
			}
		}
		if ( type is CapGateType.Tollan or CapGateType.Supergate )
		{
			switch ( what )
			{
				case "fail": return "stargate/dial_fail.mp3";
				case "dhd": case "typed": if ( type == CapGateType.Tollan ) return "stargate/dhd_sg1.mp3"; break;
				case "chevron": case "lock": if ( type == CapGateType.Tollan ) return "stargate/chevron_incoming.mp3"; break;
				case "begin": return type == CapGateType.Supergate ? "stargate/supergate/supergate.wav" : null;
			}
		}
		switch ( what )
		{
			case "open": return "stargate/sg1/open.mp3";
			case "close": return "stargate/gate_close.mp3";
			case "chevron": return "stargate/chevron.mp3|stargate/chevron2.mp3";
			case "dhd": return "stargate/chevron_dhd.mp3";
			case "inbound": case "lockinbound": return "stargate/chevron_incoming.mp3";
			case "lock": case "lockdhd": return "stargate/chevron_lock.mp3";
			// ButtChevSounds: a symbol typed on a DHD
			case "typed": return "stargate/chevron/chev_usual_1.wav|stargate/chevron/chev_usual_2.wav|stargate/chevron/chev_usual_3.wav|stargate/chevron/chev_usual_4.wav|stargate/chevron/chev_usual_5.wav|stargate/chevron/chev_usual_6.wav|stargate/chevron/chev_usual_7.wav";
			case "roll": return "alexalx/stargate/gate_roll_long.wav";
			case "fail": return "stargate/dial_fail_sg1.mp3";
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
		var type = gate.Type == CapGateType.Movie && gate.Classic ? CapGateType.Sg1 : gate.Type;
		if ( gate.SgcType && type is CapGateType.Sg1 or CapGateType.Infinity )
		{
			if ( what == "chevron" ) return "stargate/sgc_chevron.mp3|stargate/sgc_chevron2.mp3";
			if ( what is "lock" or "lockdhd" ) return "stargate/sg1/lock.mp3|stargate/sg1/lock_2.mp3|stargate/sg1/lock_3.mp3";
			if ( what is "inbound" or "lockinbound" ) return For( type, "typed" );
		}
		return For( type, what );
	}

	public void Update( CapStargate gate )
	{
		var pos = gate.WorldCenter;

		// Typed on a DHD: each symbol's chevron, and the top one for the point of origin
		if ( gate.Encoding.Length > _encoding.Length && !_topEncoding ) CapFx.Sound( For( gate, gate.Encoding.EndsWith( CapStargateAddress.Origin ) ? "lock" : "typed" ), pos, 1f, Game.Random.Float( 0.97f, 1.04f ) );
		else if ( gate.Encoding == "" && _encoding != "" && gate.State == CapGateState.Idle ) CapFx.Sound( For( gate, "fail" ), pos ); // gone cold

		if ( gate.TopEncoding && !_topEncoding && !gate.ByTheFilm ) CapFx.Sound( For( gate, "chevron" ), pos, 1f, Game.Random.Float( 0.97f, 1.04f ) );

		if ( gate.LockedChevrons > _chevrons && gate.State == CapGateState.Dialling && (gate.ByTheFilm || !(gate.TopEncoding || _topEncoding)) )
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
			if ( _state == CapGateState.Dialling && gate.State is not CapGateState.Opening && _outbound ) CapFx.Sound( For( gate, "fail" ), pos );
			if ( gate.State == CapGateState.Dialling && gate.Outbound )
			{
				if ( !gate.Quietly && For( gate, "begin" ) is { } begin ) _dialling = PlayAt( begin, pos, 1f );
				if ( gate.DialChevrons == 9 && gate.RingRotates && !gate.IsUniverse ) CapFx.Sound( "stargate/universe/fail3.wav", pos, 1f, 1.08f );
			}
			else if ( _dialling.IsValid() ) _dialling.Stop( 0.5f );
			if ( gate.State == CapGateState.Closing && _state == CapGateState.Open ) CapFx.Sound( For( gate, "close" ), pos );
		}

		// The burst is some way into the sound: as long as the gate takes from its last chevron (event_horizon Open)
		var opened = gate.IsActive && gate.FormsIn <= (gate.Quietly ? gate.FormsAfter : gate.OpeningDelay);
		if ( opened && !_opened && gate.State == CapGateState.Opening ) CapFx.Sound( gate.Quietly ? "stargate/hand_gateopen_device.wav" : For( gate, "open" ), pos );
		_opened = opened;

		// The ring rumbles while it turns
		if ( gate.Ring.Moving && gate.RingRotates )
		{
			if ( !_roll.IsValid() || !_roll.IsPlaying ) _roll = PlayAt( For( gate, "roll" ), pos, 0.8f );
			_roll.Pitch = gate.RingSpeed switch { < -0.5f => 0.95f, < 0.5f => 0.97f, < 1.5f => 1f, < 2.5f => 1.05f, _ => 1.09f };
		}
		else if ( _roll.IsValid() && _roll.IsPlaying ) _roll.Stop( 0.3f );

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
