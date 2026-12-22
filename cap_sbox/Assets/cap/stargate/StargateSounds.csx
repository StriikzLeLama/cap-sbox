// The gate's sounds, from each stargate_*/init.lua ENT.Sounds table (CC BY-NC-SA 4.0 / GPL, see LICENSE.md).
// Every machine plays them from the synced state, like StargateVisuals. Travel and iris hits are played by the
// host (Stargate.NotifyTravel, Stargate.Vaporize).

/// <summary>Plays a gate's chevron, open, close, fail, iris and wormhole sounds as its synced state changes.</summary>
public sealed class StargateSounds
{
	GateState _state;
	int _chevrons;
	bool _outbound;
	bool _iris;
	bool _topEncoding;
	bool _formed;
	string _encoding;
	SoundHandle _loop;
	SoundHandle _irisHum;
	SoundHandle _roll;
	SoundHandle _dialling;

	public StargateSounds( Stargate gate )
	{
		_state = gate.State;
		_chevrons = gate.LockedChevrons;
		_outbound = gate.Outbound;
		_iris = gate.IrisClosed;
		_topEncoding = gate.TopEncoding;
		_encoding = gate.Encoding;
	}

	/// <summary>CAP's sound for <paramref name="what"/> on a gate of <paramref name="type"/>; '|' separates random picks.</summary>
	public static string For( GateType type, string what )
	{
		if ( type == GateType.Atlantis )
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
		if ( type is GateType.Universe or GateType.Orlin )
		{
			var orlin = type == GateType.Orlin;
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
		if ( type is GateType.Tollan or GateType.Supergate )
		{
			switch ( what )
			{
				case "fail": return "stargate/dial_fail.mp3";
				case "dhd": case "typed": if ( type == GateType.Tollan ) return "stargate/dhd_sg1.mp3"; break;
				case "chevron": case "lock": if ( type == GateType.Tollan ) return "stargate/chevron_incoming.mp3"; break;
				case "begin": return type == GateType.Supergate ? "stargate/supergate/supergate.wav" : null;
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

	public void Update( Stargate gate )
	{
		var pos = gate.WorldCenter;
		var type = gate.Type;

		// Typed on a DHD: each symbol's chevron, and the top one for the point of origin
		if ( gate.Encoding.Length > _encoding.Length ) CapFx.Sound( For( type, gate.Encoding.EndsWith( StargateAddress.Origin ) ? "lock" : "typed" ), pos, 1f, Game.Random.Float( 0.97f, 1.04f ) );
		else if ( gate.Encoding == "" && _encoding != "" && gate.State == GateState.Idle ) CapFx.Sound( For( type, "fail" ), pos ); // gone cold

		if ( gate.TopEncoding && !_topEncoding ) CapFx.Sound( For( type, "chevron" ), pos, 1f, Game.Random.Float( 0.97f, 1.04f ) );

		if ( gate.LockedChevrons > _chevrons && gate.State == GateState.Dialling && !(gate.TopEncoding || _topEncoding) )
		{
			var last = gate.LockedChevrons >= gate.DialChevrons;
			var what = !gate.Outbound ? (last ? "lockinbound" : "inbound")
				: gate.FastDial ? (last ? "lockdhd" : "dhd")
				: (last ? "lock" : "chevron");
			// The last symbol typed on a DHD already closed the top chevron (DialEncoded)
			if ( !(last && _encoding.EndsWith( StargateAddress.Origin )) ) CapFx.Sound( For( type, what ), pos, 1f, Game.Random.Float( 0.97f, 1.04f ) );
		}

		if ( gate.State != _state )
		{
			// A dial that ends before the wormhole opens failed or was given up (CAP: DialFail).
			if ( _state == GateState.Dialling && gate.State is not GateState.Opening && _outbound ) CapFx.Sound( For( type, "fail" ), pos );
			if ( gate.State == GateState.Dialling && gate.Outbound )
			{
				if ( For( type, "begin" ) is { } begin ) _dialling = PlayAt( begin, pos, 1f );
				if ( gate.DialChevrons == 9 && gate.RingRotates && !gate.IsUniverse ) CapFx.Sound( "stargate/universe/fail3.wav", pos, 1f, 1.08f );
			}
			else if ( _dialling.IsValid() ) _dialling.Stop( 0.5f );
			if ( gate.State == GateState.Closing && _state == GateState.Open ) CapFx.Sound( For( type, "close" ), pos );
		}

		if ( gate.HorizonFormed && !_formed && gate.State == GateState.Opening ) CapFx.Sound( For( type, "open" ), pos );
		_formed = gate.HorizonFormed;

		// The ring rumbles while it turns
		if ( gate.Ring.Moving && gate.RingRotates )
		{
			if ( !_roll.IsValid() || !_roll.IsPlaying ) _roll = PlayAt( For( type, "roll" ), pos, 0.8f );
		}
		else if ( _roll.IsValid() && _roll.IsPlaying ) _roll.Stop( 0.3f );

		// The open wormhole hums; restarted when it ends rather than looped, since the file has no loop points.
		if ( gate.State == GateState.Open )
		{
			if ( !_loop.IsValid() || !_loop.IsPlaying ) _loop = PlayAt( "stargate/wormhole_loop.vsnd", pos, 0.5f );
		}
		else if ( _loop.IsValid() && _loop.IsPlaying ) _loop.Stop( 0.3f );

		if ( gate.IrisClosed != _iris )
			CapFx.Sound( gate.IrisKind == IrisKind.Metal ? For( type, gate.IrisClosed ? "iris_close" : "iris_open" )
				: gate.IrisClosed ? "stargate/iris_atlantis_close.mp3" : "stargate/iris_atlantis_open.mp3", pos );

		// goauld_iris: the energy shield hums while it is up
		var hum = gate.IrisClosed && gate.IrisKind != IrisKind.Metal;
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
