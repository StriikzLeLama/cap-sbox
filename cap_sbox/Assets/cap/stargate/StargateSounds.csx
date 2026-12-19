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
	SoundHandle _loop;
	SoundHandle _irisHum;

	public StargateSounds( Stargate gate )
	{
		_state = gate.State;
		_chevrons = gate.LockedChevrons;
		_outbound = gate.Outbound;
		_iris = gate.IrisClosed;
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
				case "iris_open": return "stargate/iris_atlantis_open.mp3";
				case "iris_close": return "stargate/iris_atlantis_close.mp3";
				case "iris_hit": return "stargate/iris_atlantis_hit.mp3";
			}
		}
		if ( type is GateType.Universe or GateType.Orlin )
		{
			switch ( what )
			{
				case "open": return "stargate/universe/gate_open.mp3";
				case "close": return "stargate/universe/gate_close.mp3";
				case "chevron": return type == GateType.Universe ? "stargate/universe/chevlocked.wav" : "stargate/universe/chevron.mp3|stargate/universe/chevron2.mp3";
				case "dhd": case "inbound": case "lockdhd": return "stargate/universe/chevron.mp3";
				case "lock": case "lockinbound": return "stargate/universe/chevron_lock.mp3";
				case "fail": return type == GateType.Universe ? "stargate/universe/fail3.wav" : "stargate/dial_fail.mp3";
			}
		}
		if ( type is GateType.Tollan or GateType.Supergate )
		{
			switch ( what )
			{
				case "fail": return "stargate/dial_fail.mp3";
				case "dhd": if ( type == GateType.Tollan ) return "stargate/dhd_sg1.mp3"; break;
			}
		}
		switch ( what )
		{
			case "open": return "stargate/sg1/open.mp3";
			case "close": return "stargate/gate_close.mp3";
			case "travel": return "stargate/gate_travel.mp3";
			case "chevron": return "stargate/chevron.mp3|stargate/chevron2.mp3";
			case "dhd": return "stargate/chevron_dhd.mp3";
			case "inbound": return "stargate/chevron_incoming.mp3";
			case "lock": case "lockinbound": return "stargate/chevron_lock.mp3";
			case "lockdhd": return "stargate/chevron_lock_dhd.mp3";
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

		if ( gate.LockedChevrons > _chevrons && gate.State == GateState.Dialling )
		{
			var last = gate.LockedChevrons >= gate.DialChevrons;
			var what = !gate.Outbound ? (last ? "lockinbound" : "inbound")
				: gate.FastDial ? (last ? "lockdhd" : "dhd")
				: (last ? "lock" : "chevron");
			CapFx.Sound( For( type, what ), pos, 1f, Game.Random.Float( 0.97f, 1.04f ) );
		}

		if ( gate.State != _state )
		{
			// A dial that ends before the wormhole opens failed (CAP: DialFail).
			if ( _state == GateState.Dialling && gate.State == GateState.Idle && _outbound ) CapFx.Sound( For( type, "fail" ), pos );
			if ( gate.State == GateState.Opening ) CapFx.Sound( For( type, "open" ), pos );
			if ( gate.State == GateState.Closing && _state == GateState.Open ) CapFx.Sound( For( type, "close" ), pos );
		}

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
		var hum = gate.IrisClosed && gate.IrisKind == IrisKind.GoauldShield;
		if ( hum && (!_irisHum.IsValid() || !_irisHum.IsPlaying) ) _irisHum = PlayAt( "stargate/iris_atlantis_loop.vsnd", pos, 0.4f );
		else if ( !hum && _irisHum.IsValid() && _irisHum.IsPlaying ) _irisHum.Stop( 0.3f );

		_state = gate.State;
		_chevrons = gate.LockedChevrons;
		_outbound = gate.Outbound;
		_iris = gate.IrisClosed;
	}

	static SoundHandle PlayAt( string file, Vector3 pos, float volume )
	{
		var handle = Sound.PlayFile( SoundFile.Load( "sounds/" + file ), volume, 1f );
		handle.Position = pos;
		return handle;
	}

	public void Stop()
	{
		if ( _loop.IsValid() ) _loop.Stop( 0f );
		if ( _irisHum.IsValid() ) _irisHum.Stop( 0f );
	}
}
