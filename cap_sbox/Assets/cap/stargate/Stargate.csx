// Port of CAP's stargate_base and the gate variants (reference/cap_lua/lua/entities/stargate_base,
// stargate_sg1, stargate_movie, stargate_infinity, stargate_tollan, stargate_atlantis, stargate_universe,
// stargate_orlin, stargate_supergate). Original gate code (C) 2007 aVoN, AlexALX and the CAP team; see
// CREDITS in reference/cap_lua.
//
// What is ported: addressing and groups (local gates, Universe range rules, Atlantis override), slow (ring)
// and fast (DHD) dialling, chevron locking on both gates, dial failure (no target, busy, obstructed horizon:
// lib.lua IsBlocked), the opening delay and kawoosh, one-way travel, the iris and the goa'uld shield iris,
// iris codes (iris_computer), autoclose after travel and after autoclose_time, the inbound address display.
// Variants are one class with a CapGateType: timings and sizes come from each variant's .prefab, and the
// behaviours that differ are switched on the type (ring spin, Orlin burn-out, supergate network). An address can also be
// taken from the ring by hand, symbol by symbol (wire_lib.lua), and a blast can make a wormhole flutter, jump or break.
// Not ported: energy (CAP itself only asks for it with a resource mod), the gate spawner.

public enum CapGateState
{
	Idle,
	Dialling,
	Opening,
	Open,
	Closing,
}

/// <summary>The CAP gate classes. Each has a prefab with its timings and size.</summary>
public enum CapGateType
{
	Sg1,
	Movie,
	Infinity,
	Tollan,
	Atlantis,
	Universe,
	Orlin,
	Supergate,
}

/// <summary>Iris kind: the metal Tau'ri iris or the goa'uld energy shield (goauld_iris).</summary>
public enum CapIrisKind
{
	Metal,
	GoauldShield,
	/// <summary>The Atlantis gate's blue energy shield (stargate_iris with sga_shield.mdl).</summary>
	AtlantisShield,
}

/// <summary>Which symbol of the ring is the point of origin (CAP "Set Point of Origin").</summary>
public enum CapOriginKind
{
	[Title( "The one on its DHD" )] Dhd,
	[Title( "Earth" )] Earth,
	[Title( "Other worlds" )] Other,
}

/// <summary>How a gate is dialled.</summary>
public enum CapDialKind
{
	/// <summary>The ring turns to each symbol.</summary>
	Slow,
	/// <summary>All chevrons within a few seconds, as from a DHD.</summary>
	Fast,
	/// <summary>The chevrons are lit already.</summary>
	Encoded,
	/// <summary>At once and without a burst, as the Nox do.</summary>
	Quiet,
}

/// <summary>
/// A stargate. Holds its address and the dialling state machine. Only the host runs the sequence;
/// everything players see is driven from the synced state.
/// </summary>
[Title( "Stargate" ), Icon( "radio_button_unchecked" )]
public class CapStargate : Component, Component.IPressable
{
	// Use: CAP's dial menu (CapDialMenu), on the machine of whoever pressed.
	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) => MenuDisabled ? null : new IPressable.Tooltip( "Dial menu", "dialpad", null );
	bool IPressable.CanPress( IPressable.Event e ) => !MenuDisabled;
	bool IPressable.Press( IPressable.Event e ) { CapDialMenu.Open( this ); return true; }

	/// <summary>Use does nothing (CAP's "Disable Menu" input).</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, SignalInput, Group( "Stargate" ), Title( "Disable Menu" )]
	public bool MenuDisabled { get; set; }

	// ---- Identity (editable from the inspector / Pips) -------------------------------------------

	string _address = "";
	string _group = CapStargateAddress.DefaultGroup;

	/// <summary>Six distinct symbols, unique within the group. Invalid or taken values are ignored.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Group( "Stargate" )]
	public string Address
	{
		get => _address;
		set
		{
			var v = CapStargateAddress.Clean( value );
			if ( v == _address ) return;
			// A gate that is being loaded reads this before its group, and the other players get what the host has settled
			if ( _started && Networking.IsHost )
			{
				if ( !CapStargateAddress.IsValidAddress( v, _group ) ) return;
				if ( v != "" && FindAll( Scene ).Any( g => g != this && g.Address == v && g.Group == _group ) ) return;
			}
			_address = v;
		}
	}

	/// <summary>Two characters (Milky Way/Pegasus style) or three (Universe style).</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Group( "Stargate" )]
	public string Group
	{
		get => _group;
		set
		{
			var v = CapStargateAddress.Clean( value );
			// Universe gates take 3 characters, the others 2 (once the prefab has said which one this is)
			if ( _started && v.Length != (IsUniverse ? 3 : 2) ) return;
			if ( CapStargateAddress.IsValidGroup( v, _started && Networking.IsHost ? _address : "" ) ) _group = v;
		}
	}

	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Group( "Stargate" )]
	public string GateName { get; set; } = "";

	/// <summary>Private gates are hidden from DHD address lists, and their address isn't shown when they call.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Group( "Stargate" )]
	public bool Private { get; set; }

	/// <summary>Listed in red in address books and can't be picked there (CAP SetBlocked). It can still be typed in.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Group( "Stargate" )]
	public bool Blocked { get; set; }

	/// <summary>Only reachable, and only dials, with 7 chevrons (CAP SetLocale).</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Group( "Stargate" )]
	public bool Local { get; set; }

	/// <summary>Never close automatically after something went through (CAP "Disable Autoclose").</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, SignalInput, Group( "Stargate" ), Title( "Disable Autoclose" )]
	public bool DisableAutoClose { get; set; }

	/// <summary>The "Dial" input dials fast, as a DHD does (CAP's "Dial Mode" input).</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, SignalInput, Group( "Stargate" ), Title( "Dial Mode" )]
	public bool DialFast { get; set; }

	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Group( "Stargate" )]
	public CapIrisKind IrisKind { get; set; }

	/// <summary>The ring also turns when somebody else dials this gate, as at Stargate Command (CAP "SGC Type").</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, SignalInput, Group( "Stargate" ), Title( "SGC Type" )]
	public bool SgcType { get; set; }

	/// <summary>Which water its horizon is made of (CAP "Event Horizon Type").</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Group( "Stargate" ), Title( "Event Horizon" )]
	public CapHorizonKind Horizon { get; set; }

	/// <summary>The horizon's colour (CAP "Event Horizon Color"); white leaves it as it is.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Group( "Stargate" ), Title( "Horizon Colour" )]
	public Color HorizonColor { get; set; } = Color.White;

	public CapHorizonKind HorizonType => Horizon != CapHorizonKind.Gate ? Horizon
		: Type == CapGateType.Universe ? CapHorizonKind.Universe : Type == CapGateType.Infinity ? CapHorizonKind.Infinity : CapHorizonKind.Sg1;

	/// <summary>Which of the ring's two points of origin ends an address (CAP "Set Point of Origin").</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Group( "Stargate" ), Title( "Point Of Origin" )]
	public CapOriginKind PointOfOrigin { get; set; }

	/// <summary>It only dials, and is only reached, with 9 chevrons (CAP "9 Chevron Mode").</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, SignalInput, Group( "Stargate" ), Title( "9 Chevron Mode" )]
	public bool NineOnly { get; set; }

	/// <summary>How fast the ring turns: -1, 0, 1 (normal), 2 or 3 (CAP "Ring Speed Mode").</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, SignalInput, Group( "Stargate" ), Title( "Ring Speed Mode" ), Range( -1, 3 ), Step( 1 )]
	public float RingSpeed { get; set; } = 1f;

	/// <summary>Chevrons lit while the gate rests: 1 for the first, 2 for the second, 4 for the third... added up; 511 for all
	/// (CAP "Activate Chevrons").</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, SignalInput, Group( "Stargate" ), Title( "Activate Chevrons" ), Range( 0, 511 ), Step( 1 )]
	public float ChevronsByHand { get; set; }

	/// <summary>The ring's lights are on while the gate rests: Atlantis's symbols (CAP "Atlantis Type"), the Universe gate's
	/// (CAP "Activate All Symbols").</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, SignalInput, Group( "Stargate" ), Title( "Light The Ring" )]
	public bool RingLit { get; set; }

	/// <summary>Atlantis: a slow dial that doesn't take its time (CAP "Alternative Slow Dial").</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, SignalInput, Group( "Stargate" ), Title( "Alternative Slow Dial" )]
	public bool QuickSlowDial { get; set; }

	/// <summary>Universe: the symbols of an incoming call light up as well (CAP "Inbound Symbols").</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, SignalInput, Group( "Stargate" ), Title( "Inbound Symbols" )]
	public bool InboundSymbols { get; set; }

	/// <summary>Movie: the chevrons that close also light up (CAP "Chevron Light").</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, SignalInput, Group( "Stargate" ), Title( "Chevron Light" )]
	public bool ChevronLight { get; set; }

	/// <summary>Movie: it sounds, opens and lights up as the SG-1 gate does (CAP "Classic Mode").</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, SignalInput, Group( "Stargate" ), Title( "Classic Mode" )]
	public bool Classic { get; set; }

	/// <summary>It behaves as the gate of the film, not as the series' one.</summary>
	public bool ByTheFilm => Type == CapGateType.Movie && !Classic;

	/// <summary>Which CAP gate this is. Set by the prefab.</summary>
	[Property, Sync( SyncFlags.FromHost ), Group( "Stargate" )]
	public CapGateType Type { get; set; }

	public bool IsUniverse => Type == CapGateType.Universe;
	public bool IsSupergate => Type == CapGateType.Supergate;
	/// <summary>The symbol ring turns during a ring dial (CAP StargateRingRotate). The Universe gate always turns.</summary>
	public bool RingRotates => Type is CapGateType.Sg1 or CapGateType.Movie or CapGateType.Infinity or CapGateType.Universe;

	/// <summary>The address this gate's own signal input dials.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Group( "Stargate" )]
	public string DialAddress { get; set; } = "";

	// ---- Timings (CAP defaults from stargate_base/shared.lua and stargate_sg1) -------------------

	/// <summary>Seconds per chevron in a slow dial of a supergate; the other gates know their own (<see cref="ChevronDelay"/>).</summary>
	[Property, Group( "Timing" )] public float SlowChevronDelay { get; set; } = 3.2f;
	/// <summary>Total seconds for a DHD dial (CAP: DialFastTime).</summary>
	[Property, Group( "Timing" )] public float FastDialTime { get; set; } = 7f;
	/// <summary>Seconds from the last chevron to the horizon forming (CAP: OpeningDelay).</summary>
	[Property, Group( "Timing" )] public float OpeningDelay { get; set; } = 0.9f;
	/// <summary>Seconds from the horizon forming to the wormhole being safe to enter (event_horizon OpenTime).</summary>
	public float OpenTime => Quietly ? 0.9f : ByTheFilm ? 2.5f : IsSupergate ? 5.3f : 2.2f;
	/// <summary>Seconds of these during which the kawoosh kills what stands in front (KawooshDmg).</summary>
	public float KawooshTime => Quietly ? 0f : ByTheFilm ? 2f : IsSupergate ? 4.4f : 1.5f;

	/// <summary>A wormhole can't stay open longer than this (config autoclose_time; the Orlin gate burns out after a minute).</summary>
	public float MaxOpenSeconds => Type == CapGateType.Orlin || Target.IsValid() && Target.Type == CapGateType.Orlin ? OrlinOpenSeconds : CapStargateConfig.AutoCloseMinutes * 60;

	/// <summary>The Orlin gate (stargate_orlin) holds a wormhole for a minute, then both gates are jammed for another.</summary>
	const float OrlinOpenSeconds = 60, OrlinJamSeconds = 60;

	// ---- Synced state ----------------------------------------------------------------------------

	[Sync( SyncFlags.FromHost )] public CapGateState State { get; private set; }
	[Sync( SyncFlags.FromHost )] public int LockedChevrons { get; private set; }
	/// <summary>Chevrons this dial uses: 7, 8 or 9.</summary>
	[Sync( SyncFlags.FromHost )] public int DialChevrons { get; private set; } = 7;
	[Sync( SyncFlags.FromHost )] public bool Outbound { get; private set; }
	[Sync( SyncFlags.FromHost )] public CapStargate Target { get; private set; }
	[Sync( SyncFlags.FromHost )] public string DialledAddress { get; private set; } = "";
	/// <summary>The running dial is a DHD (fast) dial. At the other end: the call shows, in the last seconds of it.</summary>
	[Sync( SyncFlags.FromHost )] public bool FastDial { get; private set; }
	/// <summary>Its address was typed on a DHD, chevron by chevron: it opens at once.</summary>
	[Sync( SyncFlags.FromHost )] public bool KeyedIn { get; private set; }
	/// <summary>Atlantis: the symbols come from a DHD in its slow mode.</summary>
	[Sync( SyncFlags.FromHost )] public bool TypedSlowly { get; private set; }
	/// <summary>Can't dial, be dialled or close (after an Orlin connection, CAP JammingGates).</summary>
	[Sync( SyncFlags.FromHost )] public bool Jammed { get; private set; }
	[Sync( SyncFlags.FromHost ), Property, ClientEditable, Group( "Stargate" )] public bool IrisClosed { get; set; }

	/// <summary>What is typed on a DHD, before it dials: the chevrons light one by one.</summary>
	[Sync( SyncFlags.FromHost )] public string Encoding { get; private set; } = "";
	/// <summary>The angle the symbol ring is turning to (not wrapped); every machine turns its own (<see cref="CapRingMotion"/>).</summary>
	[Sync( SyncFlags.FromHost )] public float RingGoal { get; private set; }
	/// <summary>The top chevron is closing on a symbol (a slow dial with the ring).</summary>
	[Sync( SyncFlags.FromHost )] public bool TopEncoding { get; private set; }
	/// <summary>The symbol ring on this machine.</summary>
	public readonly CapRingMotion Ring = new();
	/// <summary>It takes the ring's first symbol for its point of origin, Earth's (IsConceptDHD).</summary>
	[Sync( SyncFlags.FromHost )] public bool EarthOrigin { get; private set; }
	/// <summary>The symbols are taken one by one from the ring, by hand (WireManualDial).</summary>
	[Sync( SyncFlags.FromHost )] public bool ByHand { get; private set; }
	/// <summary>Dialled as the Nox do: at once, without a burst.</summary>
	[Sync( SyncFlags.FromHost )] public bool Quietly { get; private set; }
	/// <summary>Seconds from the last chevron to the horizon: the slower one of the two gates decides (GetDelayNN).</summary>
	[Sync( SyncFlags.FromHost )] public float FormsAfter { get; private set; } = 0.9f;
	/// <summary>Chevrons that a blast tore off, a bit for each.</summary>
	[Sync( SyncFlags.FromHost )] public int BrokenChevrons { get; private set; }

	/// <summary>Atlantis: the light on its glyphs, on this machine.</summary>
	public readonly CapGlyphLight Glyphs = new();

	/// <summary>What moves that light just now.</summary>
	CapGlyphRun GlyphRun => Type != CapGateType.Atlantis ? CapGlyphRun.None
		: State == CapGateState.Idle ? (LockedChevrons >= Encoding.Length ? CapGlyphRun.None : TypedSlowly ? CapGlyphRun.TypedSlowly : CapGlyphRun.Typed)
		: !Outbound ? (CalledSlowly || KeyedIn && LockedChevrons == 0 ? CapGlyphRun.None : CapGlyphRun.Incoming)
		: State != CapGateState.Dialling || KeyedIn ? CapGlyphRun.None
		: DialRun;

	CapGlyphRun DialRun => FastDial ? CapGlyphRun.Fast : QuickSlowDial ? CapGlyphRun.Quick : CapGlyphRun.Slow;

	/// <summary>The top chevron closes on the last symbol of an address that leads nowhere: it doesn't light.</summary>
	[Sync( SyncFlags.FromHost )] public bool FindsNothing { get; private set; }

	/// <summary>The symbol under the top chevron on this machine, or a space.</summary>
	public char TopSymbol => RingRotates ? CapGateRing.SymbolAt( Ring.Angle, IsUniverse, EarthOrigin ) : ' ';
	float RingRate => CapGateRing.Speed( IsUniverse, RingSpeed );

	/// <summary>Seconds until the horizon bursts out, on this machine.</summary>
	public float FormsIn => FormsAfter - _openingFor;
	/// <summary>Seconds since it did.</summary>
	public float FormedFor => _openingFor - FormsAfter;
	/// <summary>The wormhole flutters, on this machine.</summary>
	public bool Destabilised => !_steady;
	TimeUntil _steady;

	/// <summary>A gate that is about to receive a slow call: nothing shows until the caller's last chevron locks.</summary>
	public bool CalledSlowly => State == CapGateState.Dialling && !Outbound && !FastDial && LockedChevrons == 0;

	/// <summary>Is that chevron lit? 1 to 6 clockwise from the top right, 7 at the top, 8 and 9 at the bottom.</summary>
	public bool Lit( int chevron )
	{
		var order = !Outbound && Type == CapGateType.Atlantis && State != CapGateState.Idle ? CapGlyphRing.IncomingOrder( chevron, DialChevrons )
			: CapStargateVisuals.ChevronOrder( chevron, DialChevrons );
		return order > 0 && order <= LockedChevrons;
	}

	/// <summary>True while a wormhole is formed (travel only works once it is <see cref="CapGateState.Open"/>).</summary>
	public bool IsActive => State is CapGateState.Opening or CapGateState.Open;

	/// <summary>The horizon is there on this machine: it bursts out <see cref="FormsAfter"/> after the last chevron.</summary>
	public bool HorizonFormed => State == CapGateState.Open || State == CapGateState.Opening && _openingFor > FormsAfter;

	// ---- Wire / signals (CAP's wire outputs: Active, Open, Inbound, Chevron) ----------------------

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool( Default = true ), Title( "Open" )]
	public SignalOutput OpenSignal { get; set; } = new();

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool, Title( "Inbound" )]
	public SignalOutput InboundSignal { get; set; } = new();

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog, Title( "Chevrons" )]
	public SignalOutput ChevronSignal { get; set; } = new();

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool, Title( "Active" )]
	public SignalOutput ActiveSignal { get; set; } = new();

	/// <summary>The address is complete and leads somewhere.</summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool, Title( "Chevron Locked" )]
	public SignalOutput LockedSignal { get; set; } = new();

	/// <summary>-1 at rest, 0 dialling slowly, 1 fast.</summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog, Title( "Dialing Mode" )]
	public SignalOutput ModeSignal { get; set; } = new();

	/// <summary>-1, 0 or 1: which way the symbol ring turns.</summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog, Title( "Ring Rotation" )]
	public SignalOutput RotationSignal { get; set; } = new();

	/// <summary>The character code of the symbol under the top chevron, 0 between two of them.</summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog, Title( "Ring Symbol" )]
	public SignalOutput SymbolSignal { get; set; } = new();

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool, Title( "Iris Active" )]
	public SignalOutput IrisSignal { get; set; } = new();

	/// <summary>Supergates: how many of the 72 segments are lit.</summary>
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog, Title( "Active Segment" )]
	public SignalOutput SegmentSignal { get; set; } = new();

	/// <summary>Set by <see cref="CapStargateVisuals"/> on every machine.</summary>
	public int LitSegments { get; set; }

	[SignalInput( Id = nameof( DialStored ), Default = true ), Title( "Dial" )]
	public void DialStored() => Dial( DialAddress, DialFast );

	[SignalInput( Id = nameof( CloseInput ) ), Title( "Close" )]
	public void CloseInput() => Close();

	[SignalInput( Id = nameof( ToggleIris ) ), Title( "Toggle Iris" )]
	public void ToggleIris() => SetIris( !IrisClosed );

	[SignalInput( Id = nameof( IrisInput ) ), Title( "Activate Iris" )]
	public void IrisInput( bool closed ) => SetIris( closed );

	[SignalInput( Id = nameof( HorizonInput ) ), Title( "Event Horizon Type" )]
	public void HorizonInput( float kind ) => Horizon = (CapHorizonKind)(int)Math.Clamp( kind, 0f, 3f );

	/// <summary>1 to 360 for a hue, 0 for its own colour.</summary>
	[SignalInput( Id = nameof( HorizonHueInput ) ), Title( "Event Horizon Hue" )]
	public void HorizonHueInput( float hue ) => HorizonColor = hue < 1f ? Color.White : (Color)new ColorHsv( hue % 360f, 0.8f, 1f );

	/// <summary>0 as its DHD, 1 Earth's, 2 the other one.</summary>
	[SignalInput( Id = nameof( OriginInput ) ), Title( "Set Point Of Origin" )]
	public void OriginInput( float kind ) => PointOfOrigin = (CapOriginKind)(int)Math.Clamp( kind, 0f, 2f );

	// ---- Geometry --------------------------------------------------------------------------------

	/// <summary>Ring radius in units. The gate stands on its local origin, facing +X.</summary>
	[Property, Group( "Shape" )] public float Radius { get; set; } = 90f;
	/// <summary>The opening of the drawn ring: 103 to 108 of 138, 103 of 127 for the Tollan gate, 2236 of 2600 for the Supergate.</summary>
	public float InnerRadius => Radius * Type switch { CapGateType.Supergate => 0.86f, CapGateType.Tollan => 0.81f, _ => 0.78f };
	public Vector3 LocalCenter => Vector3.Up * Radius;
	public Vector3 WorldCenter => WorldTransform.PointToWorld( LocalCenter );

	CapStargateVisuals _visuals;
	CapStargateSounds _sounds;
	int _sequence; // bumped to cancel a running dial/open sequence
	TimeSince _openedFor;
	TimeSince _lastTravel;
	bool _autoClosePending;
	TimeUntil _jamEnds;
	TimeSince _openingFor;
	bool _taking; // the top chevron is closing on a symbol by hand
	TimeUntil _encodingEnds;
	/// <summary>A half-typed address goes out after this (dhd_base DeactivateDHDTimer).</summary>
	const float EncodingSeconds = 20f, ByHandSeconds = 180f;
	bool _burst;
	bool _started;
	int _ringDirection = -1;

	public static IEnumerable<CapStargate> FindAll( Scene scene ) => scene.GetAllComponents<CapStargate>();

	protected override void OnStart()
	{
		_started = true;
		Ring.Angle = RingGoal;
		_burst = State == CapGateState.Open; // someone who joins now doesn't see it form
		_visuals = CapStargateVisuals.Build( this );
		if ( Type != CapGateType.Orlin ) CapHull.Add( GameObject, d => { if ( d.Tags.Contains( DamageTags.Explosion ) ) TakeBlast( d.Origin, d.Damage ); }, at => NearestOnRing( at ) );
		_sounds = new CapStargateSounds( this );
		if ( Networking.IsHost && (string.IsNullOrEmpty( Address ) || !CapStargateAddress.IsValidAddress( Address, Group )) ) Address = RandomFreeAddress();
	}

	/// <summary>Host: a copy has the address of the gate it was made from: it takes another.</summary>
	public void OwnAddress()
	{
		if ( Address != "" && FindAll( Scene ).Any( g => g != this && g.Address == Address && g.Group == Group ) ) Address = RandomFreeAddress();
	}

	protected override void OnUpdate()
	{
		if ( State != CapGateState.Opening ) _openingFor = 0;
		if ( RingRotates ) Ring.Step( RingGoal, RingRate, Time.Delta );
		else if ( Type == CapGateType.Atlantis ) Glyphs.Step( GlyphRun, State == CapGateState.Idle ? Encoding.Length : LockedChevrons + 1, DialChevrons, Time.Delta );
		_visuals?.Update( this );
		_sounds?.Update( this );
		if ( Overloading && !_unstable.IsValid() ) _unstable = CapUnstableGate.On( this );

		if ( !HorizonFormed ) _burst = false;
		else if ( !_burst )
		{
			_burst = true;
			if ( State == CapGateState.Opening && !Quietly && !IrisClosed && !IsObstructed() ) CapKawoosh.Burst( this );
		}
	}

	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost ) return;

		OpenSignal.Emit( this, State == CapGateState.Open );
		InboundSignal.Emit( this, IsActive && !Outbound );
		ChevronSignal.Emit( this, (float)LockedChevrons );
		var active = State != CapGateState.Idle && !CalledSlowly;
		ActiveSignal.Emit( this, active );
		LockedSignal.Emit( this, active && State != CapGateState.Closing && LockedChevrons >= DialChevrons );
		ModeSignal.Emit( this, !active || !Outbound ? -1f : FastDial ? 1f : 0f );
		RotationSignal.Emit( this, !Ring.Moving ? 0f : (float)MathF.Sign( Ring.Velocity ) );
		if ( RingRotates ) SymbolSignal.Emit( this, TopSymbol == ' ' ? 0f : (float)TopSymbol );
		IrisSignal.Emit( this, IrisClosed );
		if ( IsSupergate ) SegmentSignal.Emit( this, (float)LitSegments );
		if ( IrisClosed != _irisWas )
		{
			_irisWas = IrisClosed;
			_irisEnds = IrisKind != CapIrisKind.Metal ? 0.7f : IrisClosed ? 3.8f : 3.6f; // stargate_iris/modules SetBusy
			if ( IrisClosed ) CutOff();
		}

		if ( State == CapGateState.Open && Outbound )
		{
			if ( MaxOpenSeconds > 0 && _openedFor > MaxOpenSeconds ) Close();
			// CAP event_horizon: close 3 seconds after the last traveller, unless disabled
			else if ( _autoClosePending && _lastTravel > 3 && CapStargateConfig.AutoClose && !DisableAutoClose && !IsAttended() && !IsUnderWater() ) Close();
			// stargate_orlin: it never holds quite still, and less so when its minute is nearly over
			if ( Type == CapGateType.Orlin && _nextFlutter )
			{
				_nextFlutter = Game.Random.Float( 0.5f, 1.5f ) * (_openedFor > OrlinOpenSeconds - 10f ? 1f : 6f);
				Flicker( 0.3f );
			}
		}

		if ( Jammed && _jamEnds ) Jammed = false;
		if ( Overloading && _blowsUp ) { BlowUp(); return; }
		if ( Encoding != "" && _encodingEnds ) Encode( "" );
	}

	/// <summary>Is someone or something movable still at the horizon? The gate then stays open (event_horizon Think).</summary>
	bool IsAttended() => CapCombat.UnitsIn( Scene, WorldCenter, InnerRadius * 1.2f ).Any( go => go != GameObject.Root && !go.Tags.Has( "ragdoll" )
		&& (go.Components.Get<Player>() is { } p ? p.Health > 0 : go.Components.Get<Rigidbody>() is { MotionEnabled: true } && go.Components.Get<CapDhd>() is null) );

	/// <summary>Something went through this (outbound) gate: arms the autoclose.</summary>
	[Rpc.Host]
	public void NotifyTravel( bool bounced )
	{
		const string sounds = "stargate/teleport.mp3|stargate/teleport_2.mp3|stargate/teleport_3.mp3|stargate/teleport_4.mp3|stargate/teleport_5.mp3|stargate/teleport_6.mp3|stargate/teleport_7.mp3|stargate/teleport_8.mp3";
		CapFx.BroadcastSound( sounds, WorldCenter, 1f, Game.Random.Float( 0.9f, 1.1f ) );
		if ( bounced ) return; // came back out of the gate it went into
		if ( Target.IsValid() ) CapFx.BroadcastSound( sounds, Target.WorldCenter, 1f, Game.Random.Float( 0.9f, 1.1f ) );
		_lastTravel = 0;
		_autoClosePending = true;
	}

	protected override void OnDestroy()
	{
		_sounds?.Stop();
		if ( Networking.IsHost && Target.IsValid() && Target.Target == this ) Target.ResetGate();
	}

	// ---- Dialling (host) -------------------------------------------------------------------------

	/// <summary>Does <paramref name="dialled"/>, dialled from here, reach <paramref name="g"/>? (FindGate)</summary>
	public bool Reaches( string dialled, CapStargate g )
	{
		if ( g == this || !g.IsValid() || g.IsSupergate != IsSupergate ) return false;
		if ( (NineOnly || g.NineOnly) && dialled.Length != 9 ) return false;
		// Supergates form their own network and ignore groups: 6 symbols and the point of origin
		if ( IsSupergate ) return CapStargateAddress.Reaches( dialled, g.Group, g.Address, g.Group );
		return CapStargateAddress.Reaches( dialled, Group, g.Address, g.Group, Local || g.Local, IsUniverse,
			WorldPosition.Distance( g.WorldPosition ), CapStargateConfig.UniverseFindRange );
	}

	/// <summary>The string to dial from here to reach <paramref name="g"/>; check it with <see cref="Reaches(string, CapStargate)"/>.</summary>
	public string DialStringTo( CapStargate g ) => IsSupergate
		? g.Address + CapStargateAddress.Origin
		: CapStargateAddress.DialStringFor( Group, g.Address, g.Group, IsUniverse, WorldPosition.Distance( g.WorldPosition ), CapStargateConfig.UniverseFindRange );

	/// <summary>Finds the gate a dial string reaches from this one, or null (FindGate). Atlantis gates win ties. A gate that
	/// has lost a chevron the address needs neither reaches another nor is reached: address books still list it.</summary>
	public CapStargate FindTarget( string dialled )
	{
		if ( !Whole( dialled.Length ) ) return null;
		var gates = FindAll( Scene ).Where( g => g.Whole( dialled.Length ) && Reaches( dialled, g ) ).ToList();
		return (CapStargateConfig.AtlantisOverride ? gates.FirstOrDefault( g => g.Type == CapGateType.Atlantis ) : null) ?? gates.FirstOrDefault();
	}

	/// <summary>Are the chevrons of an address of that many symbols all there? The seven usual ones always count.</summary>
	public bool Whole( int symbols ) => (BrokenChevrons & ((1 << Math.Clamp( symbols, 7, 9 )) - 1)) == 0;

	/// <summary>Gates this one can dial that are listed in address books: not private, valid address (stargatemenus.lua).</summary>
	public IEnumerable<CapStargate> AddressBook() => FindAll( Scene )
		.Where( g => !g.Private && g.Address != "" && Reaches( DialStringTo( g ), g ) )
		.OrderBy( g => g.GateName );

	/// <summary>
	/// Dials <paramref name="dialled"/>: "ABCDEF#", 8 or 9 symbols for other groups. <paramref name="fast"/>
	/// is a DHD dial (all chevrons in <see cref="FastDialTime"/>), otherwise the ring turns for each chevron.
	/// </summary>
	public void Dial( string dialled, bool fast ) => StartDial( dialled, fast ? CapDialKind.Fast : CapDialKind.Slow );

	/// <summary>The DHD's big button: the chevrons are already lit, the gate opens at once (OnButtActivateStargate).</summary>
	public void DialEncoded( string dialled ) => StartDial( dialled, CapDialKind.Encoded );

	/// <summary>As the Nox do: no dialling and no burst, it is just there (NoxDialGate).</summary>
	public void DialQuietly( string dialled ) => StartDial( dialled, CapDialKind.Quiet );

	[Rpc.Host]
	void RequestDial( string dialled, CapDialKind kind ) => StartDial( dialled, kind );

	void StartDial( string dialled, CapDialKind kind )
	{
		if ( !Networking.IsHost ) { RequestDial( dialled, kind ); return; }

		dialled = CapStargateAddress.Complete( dialled );
		if ( dialled.Length is < 7 or > 9 ) return;

		// A slow dial-in may be overridden by dialling out (CAP: DialGate allow_override_dial)
		if ( Jammed ) return;
		if ( State == CapGateState.Dialling && !Outbound && Target.IsValid() && !FastDial ) Target.ResetGate();
		else if ( State != CapGateState.Idle ) return;

		// The Orlin gate has no ring: it always dials at once
		_ = RunDial( dialled, kind == CapDialKind.Slow && Type == CapGateType.Orlin ? CapDialKind.Fast : kind, ++_sequence );
	}

	/// <summary>
	/// The symbols typed on a DHD so far, lighting one chevron each (dhd_base, OnButtonChevron). Empty clears them.
	/// <paramref name="still"/>: a ring doesn't turn meanwhile, and Atlantis's light takes its time. Host.
	/// </summary>
	public void Encode( string entered, bool still = false )
	{
		if ( !Networking.IsHost || State != CapGateState.Idle || Jammed || entered == Encoding ) return;
		var typed = entered.Length > Encoding.Length;
		if ( entered == "" ) ByHand = _taking = false;
		Encoding = entered;
		_encodingEnds = ByHand ? ByHandSeconds : EncodingSeconds;
		DialChevrons = CapGateRing.ChevronsFor( entered );
		// The top chevron only takes the point of origin when the address leads somewhere
		var locked = entered.Length > 6 && entered.EndsWith( CapStargateAddress.Origin ) && !FindTarget( entered ).IsValid() ? entered.Length - 1 : entered.Length;
		if ( typed && Type == CapGateType.Atlantis )
		{
			// Its chevron waits for the light to get there
			TypedSlowly = still;
			LockedChevrons = entered.Length - 1;
			_ = LockTyped( entered, locked );
			return;
		}
		LockedChevrons = locked;
		if ( !RingRotates || ByHand ) return;
		if ( entered == "" || entered.EndsWith( CapStargateAddress.Origin ) ) StopRing();
		else if ( typed && !still ) SpinRing( 20f );
	}

	async Task LockTyped( string entered, int locked )
	{
		await Task.DelaySeconds( CapGlyphRing.Until( TypedSlowly ? CapGlyphRun.TypedSlowly : CapGlyphRun.Typed, entered.Length, DialChevrons ) );
		if ( State == CapGateState.Idle && Encoding == entered ) LockedChevrons = locked;
	}

	/// <summary>Turns the ring for a while: on in the same direction, or the other way if it was at rest.</summary>
	void SpinRing( float seconds )
	{
		if ( !Ring.Moving ) _ringDirection = -_ringDirection;
		RingGoal = Ring.Angle + _ringDirection * RingRate * seconds;
	}

	// ---- By hand (stargate_base/modules/wire_lib.lua, stargate_sg1 TriggerInput) --------------------

	/// <summary>Host: turns the ring by hand, or stops it (CAP "Rotate Ring").</summary>
	public void RotateRing( bool turn ) => TurnRing( turn ? 1f : 0f );

	/// <summary>Host: 0 stops the ring on the next symbol, 1 turns it, 2 clockwise and 3 the other way.</summary>
	[SignalInput( Id = nameof( RotateRing ) ), Title( "Rotate Ring" )]
	public void TurnRing( float mode )
	{
		if ( !Networking.IsHost || !RingRotates || State != CapGateState.Idle || _taking ) return;
		if ( mode < 0.5f )
		{
			if ( !Ring.Moving ) return;
			var step = IsUniverse ? 8f : 9f;
			var rest = CapGateRing.Coast( Ring.Angle, Ring.Velocity, RingRate ) / step;
			RingGoal = (Ring.Velocity >= 0f ? MathF.Ceiling( rest - 0.01f ) : MathF.Floor( rest + 0.01f )) * step;
			return;
		}
		var way = mode < 1.5f ? 0 : mode < 2.5f ? 1 : -1;
		if ( Ring.Moving && (way == 0 || way == MathF.Sign( Ring.Velocity )) ) return;
		SpinRing( 0f );
		if ( way != 0 ) _ringDirection = way;
		RingGoal = Ring.Angle + _ringDirection * RingRate * 3600f;
	}

	/// <summary>Host: turns the ring, the shorter way, until <paramref name="symbol"/> is at the top (CAP "Encode Symbol").</summary>
	public void TurnTo( char symbol )
	{
		if ( !Networking.IsHost || !RingRotates || State != CapGateState.Idle || _taking ) return;
		FindOrigin();
		var angle = CapGateRing.AngleOf( symbol, IsUniverse, EarthOrigin );
		if ( angle < 0f || TopSymbol == symbol && !Ring.Moving ) return;
		var one = CapGateRing.Next( Ring.Angle, angle, 1 );
		var other = CapGateRing.Next( Ring.Angle, angle, -1 );
		RingGoal = one - Ring.Angle < Ring.Angle - other ? one : other;
	}

	/// <summary>Host: the top chevron closes on the symbol under it (CAP "Chevron Encode"). The point of origin ends the
	/// address and opens the wormhole ("Chevron 7 Lock").</summary>
	[SignalInput( Id = nameof( EncodeTop ) ), Title( "Chevron Encode" )]
	public void EncodeTop()
	{
		if ( Networking.IsHost && RingRotates && State == CapGateState.Idle && !Jammed && !_taking ) _ = TakeSymbol( ++_sequence );
	}

	async Task TakeSymbol( int seq )
	{
		// Typed on a DHD so far: from here on by hand
		FindOrigin();
		StopRing();
		ByHand = _taking = true;
		var symbol = TopSymbol;
		var typed = Encoding;
		var secret = !Local && !IsUniverse && !IsSupergate && PointOfOrigin == CapOriginKind.Earth && CapStargateAddress.IsSecretSoFar( typed, symbol );
		var last = secret ? typed.Length == CapStargateAddress.Secret.Length - 1 : symbol == CapStargateAddress.Origin;
		_encodingEnds = ByHandSeconds;
		TopEncoding = !IsUniverse;
		await Task.DelaySeconds( IsUniverse ? 0.3f : CapGateRing.EncodeDelay );
		if ( seq != _sequence ) return;
		_taking = false;
		if ( State != CapGateState.Idle || typed != Encoding ) { TopEncoding = false; return; }

		var fits = secret || symbol is not (' ' or '?' or '*') && !typed.Contains( symbol ) && (last ? typed.Length >= 6 : typed.Length < (Local ? 6 : 8));
		if ( !fits )
		{
			TopEncoding = false;
			if ( typed != "" ) { Encode( "" ); return; }
			ByHand = false;
			CapFx.BroadcastSound( "stargate/dial_fail_nc.mp3", WorldCenter, 1f, Game.Random.Float( 0.9f, 0.92f ) );
			return;
		}
		if ( last && secret ) { _ = RunDial( CapStargateAddress.Secret, CapDialKind.Encoded, ++_sequence ); return; }
		if ( last ) { DialEncoded( typed + symbol ); return; }
		Encode( typed + symbol );
		await Task.DelaySeconds( CapGateRing.ReleaseDelay );
		if ( seq == _sequence ) TopEncoding = false;
	}

	/// <summary>The "By hand" tab of the dial menu: "left", "right", "stop", "encode", "clear" or a symbol to turn to.</summary>
	[Rpc.Host]
	public void RequestByHand( string what )
	{
		switch ( what )
		{
			case "left": TurnRing( 2f ); break;
			case "right": TurnRing( 3f ); break;
			case "stop": TurnRing( 0f ); break;
			case "encode": EncodeTop(); break;
			case "clear": if ( State == CapGateState.Idle ) Encode( "" ); break;
			default: if ( what?.Length == 1 ) TurnTo( what[0] ); break;
		}
	}

	/// <summary>Which point of origin the ring uses: the owner's choice, or the one on its DHD (Earth's without one).</summary>
	void FindOrigin()
	{
		if ( PointOfOrigin != CapOriginKind.Dhd ) { EarthOrigin = PointOfOrigin == CapOriginKind.Earth; return; }
		var dhds = Scene.GetAllComponents<CapDhd>().Where( d => d.Gate == this ).ToList();
		EarthOrigin = dhds.Count == 0 || dhds.Any( d => d.Type == CapDhdType.Concept );
	}

	void StopRing()
	{
		if ( RingRotates ) RingGoal = CapGateRing.Coast( Ring.Angle, Ring.Velocity, RingRate );
	}

	/// <summary>Host: how many dials have failed, and the last one: its address, was the gate there but busy or covered, was it
	/// a DHD dial. The SGC server says so on its screens.</summary>
	public int Failures { get; private set; }
	public string FailedAddress { get; private set; } = "";
	public bool FailedBusy { get; private set; }
	public bool FailedFast { get; private set; }

	/// <summary>When each chevron locks, in seconds from the start of a dial of <paramref name="total"/> seconds, where no ring
	/// has to turn for it (each stargate_*/modules/dialling.lua).</summary>
	List<float> ChevronTimes( float total, bool incoming )
	{
		var times = new List<float>();
		var n = DialChevrons;
		var time = 0f;
		if ( Type == CapGateType.Atlantis )
			for ( var i = 1; i <= n; i++ ) times.Add( time += CapGlyphRing.Until( incoming ? CapGlyphRun.Incoming : DialRun, i, n ) );
		else if ( Type == CapGateType.Orlin )
			for ( var i = 1; i <= n; i++ ) times.Add( total - 0.05f ); // all together, when it is ready
		else if ( !incoming && !FastDial )
			// stargate_tollan: the first one at once, the last one 16, 18 or 20 seconds later
			for ( var i = 1; i <= n; i++ ) times.Add( Type == CapGateType.Tollan ? 0.1f + 2f * (n + 1) * (i - 1) / (n - 1) : SlowChevronDelay * i );
		else if ( IsUniverse )
			for ( var i = 1; i <= n; i++ ) times.Add( total - 6.3f + 3.6f * (i - 1) / (n - 1) );
		else if ( IsSupergate )
			for ( var i = 1; i <= n; i++ ) times.Add( total * i / n ); // its segments light on times of their own
		else
		{
			// One after another, never at the same pace. At the end the ring stops first; and the last one of a call from
			// elsewhere, where the ring stays still, is just before the wormhole.
			var ring = RingRotates && (!incoming || SgcType);
			var last = total - (incoming && !ring ? 0.2f : 1.2f);
			var gaps = new List<float>();
			for ( var i = 1; i < n; i++ ) gaps.Add( i == n - 1 ? 1f : Game.Random.Float( 0.3f, 1f ) );
			time = incoming ? 0.1f : ring && n == 9 ? 1.6f : 1f;
			var more = (last - (ring ? 0.8f : 0f) - time - gaps.Sum()) / (n - 1);
			times.Add( time );
			for ( var i = 0; i < n - 2; i++ ) times.Add( time += MathF.Max( gaps[i] + more, 0.05f ) );
			times.Add( last );
		}
		return times;
	}

	/// <summary>Seconds of a whole dial like that, up to the wormhole opening (DialFastTime, DialSlowTime).</summary>
	float DialTime => Type == CapGateType.Atlantis ? CapGlyphRing.Total( DialRun, DialChevrons )
		: FastDial ? FastDialTime
		: Type == CapGateType.Tollan ? 3f + 2f * DialChevrons
		: SlowChevronDelay * DialChevrons;

	/// <summary>Seconds from the last chevron of a slow dial with the ring to the gate opening (DialSlowDelay).</summary>
	float RingRest => Type is CapGateType.Sg1 or CapGateType.Infinity or CapGateType.Movie ? 2f : 1f;

	async Task RunDial( string dialled, CapDialKind kind, int seq )
	{
		var encoded = kind is CapDialKind.Encoded or CapDialKind.Quiet;
		var fast = kind != CapDialKind.Slow;
		Quietly = kind == CapDialKind.Quiet;
		FindOrigin();
		ByHand = _taking = TopEncoding = false;
		Encoding = "";
		State = CapGateState.Dialling;
		Outbound = true;
		DialledAddress = dialled;
		DialChevrons = dialled.Length;
		FastDial = fast;
		KeyedIn = encoded;
		_autoClosePending = false;

		// CAP events.lua: fail if there's no gate, it's busy, or either horizon is obstructed (dial_blocked)
		// A gate with the Ancient virus finds nobody (v_virus.lua, stargate_base/modules/lib.lua)
		var target = CapGateVirus.IsInfected( this ) ? null : FindTarget( dialled );
		var nowhere = LeadsNowhere && !CapGateVirus.IsInfected( this ) && (CapStargateConfig.DialBlocked || !IsObstructed());
		var reachable = nowhere || target.IsValid() && target.State == CapGateState.Idle && !target.Jammed
			&& (CapStargateConfig.DialBlocked || !IsObstructed() && !target.IsObstructed());
		LockedChevrons = !encoded ? 0 : reachable ? DialChevrons : DialChevrons - 1;
		// Nobody knows how long a ring will turn: such a call only shows at the other end once the address is complete
		// (InstantOpen). Of the others it sees the last seconds.
		var turns = !fast && RingRotates;
		TimeSince begun = 0;
		var total = encoded || turns ? 0f : DialTime;
		if ( reachable && !nowhere )
		{
			Target = target;
			target.BeginIncoming( this );
			if ( total > 0f )
			{
				total = MathF.Max( total, target.FastDialTime );
				target.ShowIncoming( total );
			}
			else if ( encoded ) target.LockedChevrons = target.DialChevrons; // all at once (InstantOpen)
		}

		var times = total > 0f ? ChevronTimes( total, false ) : null;
		if ( IsUniverse && RingRotates && !encoded )
		{
			// Its chevrons light up first, and then it turns: always the same way at first
			await Task.DelaySeconds( fast ? MathF.Max( total - CapGateRing.UniverseRoll, 0f ) : CapGateRing.UniverseWait );
			if ( seq != _sequence ) return;
			_ringDirection = 1;
			if ( fast ) RingGoal = CapGateRing.Home( Ring.Angle, RingRate );
		}
		else if ( fast && !encoded && RingRotates ) SpinRing( total - 2f );
		for ( var i = encoded ? DialChevrons : 1; i <= DialChevrons; i++ )
		{
			if ( encoded ) await Task.DelaySeconds( Quietly ? 0.1f : 0.5f );
			else if ( turns && CapGateRing.AngleOf( dialled[i - 1], IsUniverse, EarthOrigin ) >= 0 )
			{
				// The ring turns until the symbol is at the top, the other way each time; then the top chevron takes it
				_ringDirection = -_ringDirection;
				var from = RingGoal;
				RingGoal = CapGateRing.Next( from, CapGateRing.AngleOf( dialled[i - 1], IsUniverse, EarthOrigin ), _ringDirection,
					IsUniverse ? CapGateRing.UniverseLeast : 1f );
				await Task.DelaySeconds( CapGateRing.Seconds( from, RingGoal, RingRate ) );
				// Longer if it was still turning from another dial
				while ( seq == _sequence && Ring.Moving ) await Task.DelaySeconds( 0.05f );
				if ( seq != _sequence ) return;
				await Task.DelaySeconds( IsUniverse ? CapGateRing.UniverseStopDelay : CapGateRing.StopDelay );
				if ( seq != _sequence ) return;
				if ( i < DialChevrons && !IsUniverse )
				{
					TopEncoding = true;
					await Task.DelaySeconds( CapGateRing.EncodeDelay );
				}
			}
			else if ( times is null ) await Task.DelaySeconds( SlowChevronDelay ); // a symbol its ring doesn't have
			else await Task.DelaySeconds( MathF.Max( times[i - 1] - begun, 0f ) );
			if ( seq != _sequence ) return;

			// The last chevron only locks if there is somewhere to go (CAP: DialFail on chevron 7)
			if ( i == DialChevrons && !reachable ) break;

			LockedChevrons = i;
			if ( i == DialChevrons && turns && Target.IsValid() ) Target.LockedChevrons = i;
			if ( !turns || i == DialChevrons ) continue;
			if ( IsUniverse )
			{
				await Task.DelaySeconds( CapGateRing.UniverseRestDelay );
				if ( seq != _sequence ) return;
				continue;
			}
			await Task.DelaySeconds( CapGateRing.ReleaseDelay );
			if ( seq != _sequence ) return;
			TopEncoding = false;
			await Task.DelaySeconds( CapGateRing.RestDelay );
			if ( seq != _sequence ) return;
		}

		// From the last chevron to the opening
		var rest = !reachable || encoded ? 0f : turns ? MathF.Max( RingRest, Target.IsValid() ? Target.RingRest : 0f ) : total - begun;
		if ( rest > 0f ) await Task.DelaySeconds( rest );
		if ( seq != _sequence ) return;

		if ( !reachable || !nowhere && (!Target.IsValid() || Target.Target != this) )
		{
			// The top chevron closes all the same, but there is nothing to lock on (Chevron7Animation)
			TopEncoding = FindsNothing = !reachable && !encoded && RingRotates && !IsUniverse && !ByTheFilm;
			await Task.DelaySeconds( TopEncoding ? 2f : Type == CapGateType.Atlantis ? 0.2f : 1f );
			if ( seq != _sequence ) return;
			FailedAddress = dialled;
			FailedBusy = target.IsValid();
			FailedFast = fast;
			Failures++;
			ResetGate();
			return;
		}

		await OpenWormhole( seq );
	}

	void BeginIncoming( CapStargate caller )
	{
		_sequence++;
		Encoding = "";
		TopEncoding = ByHand = _taking = false;
		Quietly = caller.Quietly;
		StopRing();
		State = CapGateState.Dialling;
		Outbound = false;
		Target = caller;
		DialChevrons = caller.DialChevrons;
		FastDial = caller.FastDial;
		KeyedIn = caller.KeyedIn;
		LockedChevrons = 0;
		// What the destination shows as dialled-in (CAP: stargate_show_inbound_address)
		DialledAddress = CapStargateAddress.InboundDisplay( CapStargateConfig.ShowInboundAddress, caller.Private, DialStringTo( caller ) );
	}

	/// <summary>Called by a dial of <paramref name="total"/> seconds: the chevrons lock one after another in the last ones
	/// (DialSlowTime, CalcDelayFast).</summary>
	// Not from the caller's RunDial itself: an async method that starts another one is dropped at its next await
	void ShowIncoming( float total ) => _ = RunIncoming( total, _sequence );

	async Task RunIncoming( float total, int seq )
	{
		FastDial = total <= FastDialTime;
		if ( !FastDial ) await Task.DelaySeconds( total - FastDialTime );
		if ( seq != _sequence ) return;
		FastDial = true;
		if ( SgcType && RingRotates ) SpinRing( FastDialTime - 2f );
		var times = ChevronTimes( FastDialTime, true );
		TimeSince begun = 0;
		if ( IsUniverse && RingRotates )
		{
			await Task.DelaySeconds( MathF.Max( FastDialTime - CapGateRing.UniverseRoll, 0f ) );
			if ( seq != _sequence || State != CapGateState.Dialling ) return;
			_ringDirection = 1;
			RingGoal = CapGateRing.Home( Ring.Angle, RingRate );
		}
		for ( var i = 1; i <= DialChevrons; i++ )
		{
			await Task.DelaySeconds( MathF.Max( times[i - 1] - begun, 0f ) );
			if ( seq != _sequence || State != CapGateState.Dialling ) return;
			LockedChevrons = i;
		}
	}

	async Task OpenWormhole( int seq )
	{
		var target = Target;
		var nowhere = LeadsNowhere;
		FormsAfter = Quietly ? 0.87f : target.IsValid() ? MathF.Max( OpeningDelay, target.OpeningDelay ) : OpeningDelay;
		State = CapGateState.Opening;
		if ( target.IsValid() )
		{
			target.LockedChevrons = target.DialChevrons;
			target.FormsAfter = FormsAfter;
			target.State = CapGateState.Opening;
		}

		await Task.DelaySeconds( FormsAfter );
		if ( !this.IsValid() || seq != _sequence ) return;

		var blocked = IsObstructed();
		var targetBlocked = target.IsValid() && target.IsObstructed();
		TimeSince opening = 0;
		while ( opening < OpenTime )
		{
			if ( opening < KawooshTime )
			{
				if ( !blocked ) BurnFront();
				if ( target.IsValid() && !targetBlocked ) target.BurnFront();
			}
			await Task.FixedUpdate();
			if ( !this.IsValid() || seq != _sequence ) return;
		}

		if ( !target.IsValid() && !nowhere ) { ResetGate(); return; }
		State = CapGateState.Open;
		_openedFor = 0;
		if ( !target.IsValid() ) return;
		target.State = CapGateState.Open;
		target._openedFor = 0;
	}

	/// <summary>It has dialled CAP's secret address: the wormhole has no other end (event_horizon SecretDial).</summary>
	public bool LeadsNowhere => Outbound && DialledAddress == CapStargateAddress.Secret;

	/// <summary>From the machine of the one who went in there (DoSecret).</summary>
	[Rpc.Host]
	public void TakeElsewhere( Player traveller )
	{
		if ( !traveller.IsValid() || traveller.Network.Owner != Rpc.Caller || !LeadsNowhere || State != CapGateState.Open ) return;
		NotifyTravel( true );
		if ( CapPlayerEffects.For( traveller ) is { } fx ) _ = fx.GoElsewhere( this );
	}

	/// <summary>Closes the wormhole (from either end) or aborts a dial.</summary>
	public void Close()
	{
		if ( !Networking.IsHost ) { RequestClose(); return; }
		if ( State == CapGateState.Idle || State == CapGateState.Closing || Jammed || !_heldOpen ) return;
		// CAP refuses to close while the horizon is still forming, and a gate being called can't hang up
		if ( State == CapGateState.Opening || State == CapGateState.Dialling && !Outbound ) return;

		var other = Target;
		var linked = other.IsValid() && other.Target == this;
		// The Orlin gate holds its wormhole for its whole minute (stargate_orlin JammingGates)
		if ( State == CapGateState.Open && (Type == CapGateType.Orlin || linked && other.Type == CapGateType.Orlin) && _openedFor < OrlinOpenSeconds ) return;
		// An Orlin connection jams both gates for a minute after it closes
		if ( State == CapGateState.Open && (Type == CapGateType.Orlin || linked && other.Type == CapGateType.Orlin) )
		{
			Jam();
			if ( linked ) other.Jam();
		}

		_ = RunClose( ++_sequence );
		if ( linked ) _ = other.RunClose( ++other._sequence );
	}

	// ---- Held open, overloaded, all at once (gate_overloader.lua, ancient_control_panel.lua) ---------

	/// <summary>The energy a gate can hold: STARGATE_DEFAULT_ENERGY_CAPACITY x energyMultiplier.</summary>
	public const float OverchargeLimit = 580000f * 5f;
	/// <summary>Energy that overloaders have pumped into it.</summary>
	[Sync( SyncFlags.FromHost )] public float ExcessPower { get; private set; }
	/// <summary>It holds too much: it blows up half a minute later.</summary>
	[Sync( SyncFlags.FromHost )] public bool Overloading { get; private set; }
	TimeUntil _blowsUp, _heldOpen;
	CapUnstableGate _unstable;

	/// <summary>Host: nothing closes the wormhole for a while (StarGate.JamRemoteGate).</summary>
	public void HoldOpen( float seconds ) => _heldOpen = seconds;

	/// <summary>Host: it doesn't close behind the last traveller while this is called (malp.lua DisAutoClose).</summary>
	public void StayOpen() => _lastTravel = 0;

	/// <summary>Host: an overloader pumps energy into it (HeatGate).</summary>
	public void Overcharge( float energy )
	{
		if ( !Networking.IsHost || Overloading ) return;
		ExcessPower = MathF.Min( ExcessPower + energy, OverchargeLimit );
		// From three quarters on, it shows (cap.lua DrawGateHeatEffects)
		if ( ExcessPower > OverchargeLimit * 0.75f && _nextFlutter )
		{
			_nextFlutter = Game.Random.Float( 0.4f, 2.5f );
			Flicker();
		}
		if ( ExcessPower < OverchargeLimit ) return;
		Overloading = true;
		_blowsUp = 30f;
	}

	/// <summary>Host: StarGate.DestroyStargate: it goes up like a naquadah bomb, with its DHDs.</summary>
	public void BlowUp()
	{
		if ( !Networking.IsHost ) return;
		foreach ( var dhd in Scene.GetAllComponents<CapDhd>().Where( d => d.Gate == this ).ToList() ) dhd.GameObject.Root.Destroy();
		CapNaquadahBlast.At( Scene, GameObject, WorldCenter, 100f );
		GameObject.Destroy();
	}

	bool _jumped;
	TimeUntil _nextFlutter;

	/// <summary>Host: the wormhole flutters for a moment at both ends (SubFlicker).</summary>
	public void Flicker( float seconds = 0.5f )
	{
		if ( !Networking.IsHost || State != CapGateState.Open ) return;
		Shake( seconds );
		if ( Target.IsValid() && Target.Target == this && !Target.IsSupergate && Target.State == CapGateState.Open ) Target.Shake( seconds );
	}

	[Rpc.Broadcast]
	void Shake( float seconds )
	{
		if ( !Destabilised ) CapFx.Sound( "stargate/orlin/gateflicker.wav", WorldCenter, 1f, Game.Random.Float( 0.97f, 1.03f ) );
		_steady = seconds;
	}

	/// <summary>Everybody sees the ripple of what goes through its horizon there (event_horizon EnterEffect).</summary>
	[Rpc.Broadcast]
	public void Splash( Vector3 at )
	{
		var local = WorldTransform.PointToLocal( at );
		_visuals?.Touch( WorldTransform.PointToWorld( local.WithX( 0f ) ) );
	}

	/// <summary>[stargate] wormholejump, and a chevron's health (stargate_base OnTakeDamage).</summary>
	const float JumpDamage = 3000f, ChevronHealth = 5000f, ChevronReach = 30f;
	float _jumpDamage;
	readonly float[] _chevronDamage = new float[9];

	/// <summary>Host: a blast next to the gate makes its wormhole flutter and, in the long run, jump or break; right at a
	/// chevron it tears that one off.</summary>
	void TakeBlast( Vector3 at, float damage )
	{
		for ( var i = 0; i < 9 && !IsSupergate && !IsUniverse; i++ )
		{
			if ( (BrokenChevrons & 1 << i) != 0 || ChevronSpot( i ).Distance( at ) > ChevronReach ) continue;
			_chevronDamage[i] += damage;
			if ( _chevronDamage[i] < ChevronHealth ) continue;
			BrokenChevrons |= 1 << i;
			CapCombat.Blast( ChevronSpot( i ), 60f, 10f, null, GameObject );
			if ( State != CapGateState.Idle ) Close();
		}
		if ( State != CapGateState.Open ) { _jumpDamage = 0f; return; }
		Flicker();
		if ( !Outbound || _jumped ) return;
		_jumpDamage += damage * Game.Random.Float( 0.5f, 1.1f );
		if ( _jumpDamage < JumpDamage ) return;
		_jumpDamage = 0f;
		if ( Game.Random.Int( 1, 4 ) == 4 ) Close();
		else WormholeJump();
	}

	Vector3 NearestOnRing( Vector3 at )
	{
		var flat = (WorldTransform.PointToLocal( at ) - LocalCenter).WithX( 0f );
		return WorldTransform.PointToWorld( LocalCenter + flat.Normal * MathF.Min( Radius, MathF.Max( flat.Length, Radius * 0.85f ) ) );
	}

	/// <summary>Where chevron <paramref name="index"/> (from 0) sits.</summary>
	public Vector3 ChevronSpot( int index ) => WorldTransform.PointToWorld( LocalCenter + CapStargateVisuals.ChevronDirection( index ) * Radius * 0.96f );

	/// <summary>Is the gate itself under water? It then doesn't close behind travellers ([stargate] water_noclose).</summary>
	bool IsUnderWater() => CapFind.InWater( Scene, WorldPosition );

	/// <summary>
	/// Host: WormHoleJump: an explosion near this gate makes its outgoing wormhole jump to the idle gate nearest to where it
	/// led. The second time, or with nowhere to go, it collapses.
	/// </summary>
	public void WormholeJump()
	{
		if ( !Networking.IsHost || State != CapGateState.Open || !Outbound || Type == CapGateType.Orlin || IsSupergate || !_heldOpen ) return;
		var old = Target;
		if ( !old.IsValid() || old.Jammed ) return;
		var next = _jumped ? null : FindAll( Scene )
			.Where( g => g != this && g != old && g.State == CapGateState.Idle && !g.Jammed && !g.IsSupergate && g.Type != CapGateType.Orlin && g.WorldCenter.Distance( old.WorldCenter ) < 32000f )
			.OrderBy( g => g.WorldCenter.DistanceSquared( old.WorldCenter ) ).FirstOrDefault();
		if ( next is not null ) Shake( 4f );
		_ = old.RunClose( ++old._sequence );
		if ( next is null ) { _ = RunClose( ++_sequence ); return; }
		_jumped = true;
		Target = next;
		next.BeginIncoming( this );
		next.LockedChevrons = DialChevrons;
		_ = next.OpenAfterJump( next._sequence );
	}

	/// <summary>The gate a wormhole jumped to: its horizon forms while the other gate's stays open.</summary>
	async Task OpenAfterJump( int seq )
	{
		FormsAfter = OpeningDelay;
		State = CapGateState.Opening;
		await Task.DelaySeconds( FormsAfter );
		if ( seq != _sequence ) return;
		TimeSince opening = 0;
		while ( opening < OpenTime )
		{
			if ( opening < KawooshTime && !IsObstructed() ) BurnFront();
			await Task.FixedUpdate();
			if ( seq != _sequence ) return;
		}
		if ( !Target.IsValid() || Target.Target != this ) { ResetGate(); return; }
		State = CapGateState.Open;
		_openedFor = 0;
	}

	/// <summary>Host: it dials and opens on nothing for a while, as every gate does when Dakara fires.</summary>
	public void OpenAlone( float seconds, bool outbound )
	{
		if ( !Networking.IsHost || Jammed || !_heldOpen ) return;
		var other = Target;
		if ( other.IsValid() && other.Target == this ) other.ResetGate();
		ResetGate();
		_ = RunAlone( seconds, outbound, ++_sequence );
	}

	async Task RunAlone( float seconds, bool outbound, int seq )
	{
		State = CapGateState.Dialling;
		Quietly = KeyedIn = false;
		Outbound = outbound;
		DialChevrons = 9;
		FastDial = true;
		for ( var i = 1; i <= 9; i++ )
		{
			await Task.DelaySeconds( 0.2f );
			if ( seq != _sequence ) return;
			LockedChevrons = i;
		}
		FormsAfter = OpeningDelay;
		State = CapGateState.Opening;
		await Task.DelaySeconds( FormsAfter );
		if ( seq != _sequence ) return;
		TimeSince opening = 0;
		while ( opening < OpenTime )
		{
			if ( opening < KawooshTime && !IsObstructed() ) BurnFront();
			await Task.FixedUpdate();
			if ( seq != _sequence ) return;
		}
		State = CapGateState.Open;
		_openedFor = 0;
		await Task.DelaySeconds( seconds );
		if ( seq == _sequence ) await RunClose( ++_sequence );
	}

	void Jam()
	{
		Jammed = true;
		_jamEnds = OrlinJamSeconds;
	}

	[Rpc.Host]
	void RequestClose() => Close();

	async Task RunClose( int seq )
	{
		var wasOpen = State == CapGateState.Open;
		TopEncoding = FindsNothing = false;
		if ( !wasOpen ) StopRing();
		State = CapGateState.Closing;
		await Task.DelaySeconds( wasOpen ? 1.5f : 0.5f );
		if ( seq == _sequence ) ResetGate();
	}

	void ResetGate()
	{
		_sequence++;
		State = CapGateState.Idle;
		Encoding = "";
		TopEncoding = FindsNothing = ByHand = _taking = KeyedIn = false;
		if ( IsUniverse ) RingGoal = MathF.Round( RingGoal / 360f ) * 360f; // StopAtStartPos
		else StopRing();
		LockedChevrons = 0;
		Outbound = false;
		Target = null;
		DialledAddress = "";
		_autoClosePending = false;
		_jumped = false;
	}

	/// <summary>The "Gate" tab of the dial menu: name, address and who may see it. From the gate's owner.</summary>
	[Rpc.Host]
	public void RequestSettings( string name, string address, string group, bool isPrivate, bool blocked, bool local )
	{
		if ( !CapFind.OwnedBy( GameObject, Rpc.Caller ) && !Rpc.Caller.IsHost ) return;
		GateName = name;
		// Both at once: the new address may have a letter of the old group, and the old address one of the new group
		var was = Address;
		var own = CapStargateAddress.Clean( address );
		var to = CapStargateAddress.Clean( group );
		if ( to != Group && CapStargateAddress.IsValidGroup( to, own ) ) Address = "";
		Group = group;
		Address = own;
		if ( own != "" && Address == "" ) Address = was; // that one is taken, or isn't one
		if ( own != "" && Address == "" ) Address = RandomFreeAddress();
		Private = isPrivate;
		Blocked = blocked;
		Local = local;
	}

	/// <summary>The "Looks" tab of the dial menu, one setting at a time. From the gate's owner.</summary>
	[Rpc.Host]
	public void RequestLook( string what, float value, Color colour )
	{
		if ( !CapFind.OwnedBy( GameObject, Rpc.Caller ) && !Rpc.Caller.IsHost ) return;
		var on = value > 0.5f;
		switch ( what )
		{
			case "Horizon": HorizonInput( value ); break;
			case "HorizonColor": HorizonColor = colour.WithAlpha( 1f ); break;
			case "PointOfOrigin": OriginInput( value ); break;
			case "RingSpeed": RingSpeed = Math.Clamp( value, -1f, 3f ); break;
			case "ChevronsByHand": ChevronsByHand = Math.Clamp( value, 0f, 511f ); break;
			case "RingLit": RingLit = on; break;
			case "QuickSlowDial": QuickSlowDial = on; break;
			case "InboundSymbols": InboundSymbols = on; break;
			case "ChevronLight": ChevronLight = on; break;
			case "Classic": Classic = on; break;
			case "SgcType": SgcType = on; break;
			case "NineOnly": NineOnly = on; break;
			case "DisableAutoClose": DisableAutoClose = on; break;
			case "BrokenChevrons":
				BrokenChevrons = 0;
				for ( var i = 0; i < 9; i++ ) _chevronDamage[i] = 0f;
				break;
		}
	}

	public void SetIris( bool closed )
	{
		if ( !Networking.IsHost ) { RequestIris( closed ); return; }
		if ( IrisMoving || IsSupergate ) return; // no iris is that big
		IrisClosed = closed;
	}

	bool _irisWas;
	TimeUntil _irisEnds;
	/// <summary>Host: the iris is on its way and doesn't answer.</summary>
	public bool IrisMoving => !_irisEnds;

	/// <summary>The living that stand in the iris as it closes are cut in two (stargate_iris Touch).</summary>
	void CutOff()
	{
		foreach ( var go in CapCombat.UnitsIn( Scene, WorldCenter, InnerRadius ).Where( go => CapTransport.IsPerson( go ) && go.Components.Get<CapFlightVehicle>() is null ).ToList() )
		{
			var at = WorldTransform.PointToLocal( go.WorldPosition + Vector3.Up * 36f ) - LocalCenter;
			if ( MathF.Abs( at.x - 3f ) > 18f || at.WithX( 0 ).Length > InnerRadius + 20f ) continue;
			Vaporize( go );
		}
	}

	/// <summary>Host: a shot hit the iris of a gate, if <paramref name="hit"/> is one.</summary>
	public static void IrisStruck( GameObject hit, Vector3 at, Vector3 normal )
	{
		if ( !hit.IsValid() || hit.Name != "iris" || hit.Components.Get<CapStargate>( FindMode.InAncestors ) is not { IrisClosed: true } gate ) return;
		gate.StrikeIris( at, normal, 10f );
	}

	/// <summary>Host: the iris rings where something hits it; an energy one ripples too.</summary>
	public void StrikeIris( Vector3 at, Vector3 normal, float strength )
	{
		CapFx.BroadcastSound( IrisKind == CapIrisKind.Metal ? CapStargateSounds.For( Type, "iris_hit" ) : "stargate/iris_atlantis_hit.mp3", at, 1f, Game.Random.Float( 0.98f, 1.03f ) );
		if ( IrisKind != CapIrisKind.Metal ) CapFx.BroadcastShieldHit( at, normal, IrisKind == CapIrisKind.GoauldShield ? new Color( 200 / 255f, 100 / 255f, 0f ) : new Color( 0.5f, 0.8f, 1f ), strength );
	}

	[Rpc.Host]
	void RequestIris( bool closed ) => SetIris( closed );

	/// <summary>
	/// Sends a GDO code through this open, outbound gate to the iris computer of the gate at the other end
	/// (weapon_gdo SendCode). Returns what <see cref="CapIrisComputer.ReceiveCode"/> answers, or -2 if there is none.
	/// </summary>
	public int SendIrisCode( string code )
	{
		if ( State != CapGateState.Open || !Outbound || !Target.IsValid() ) return -2;
		var computer = CapIrisComputer.FindFor( Target );
		return computer.IsValid() ? computer.ReceiveCode( code ) : -2;
	}

	// ---- Obstruction (host) ----------------------------------------------------------------------

	/// <summary>
	/// Is the horizon covered (CAP lib.lua IsBlocked)? Short traces forward from rings across the inner
	/// two thirds of the horizon; 70% hits means blocked. The map always counts; props only unless world_blocked.
	/// </summary>
	public bool IsObstructed()
	{
		var rings = (int)(InnerRadius * 2 / 3 / 10);
		if ( rings < 1 ) return false;
		var hits = 0;
		var needed = rings * 20 * 0.7f;
		for ( var r = 1; r <= rings; r++ )
		{
			for ( var i = 0; i < 20; i++ )
			{
				var a = MathF.PI * i / 10;
				var start = WorldTransform.PointToWorld( LocalCenter + new Vector3( 0, MathF.Cos( a ), MathF.Sin( a ) ) * (r * 10) );
				var tr = Scene.Trace.Ray( start, start + WorldRotation.Forward * 15 ).IgnoreGameObjectHierarchy( GameObject ).Run();
				if ( !tr.Hit ) continue;
				var isWorld = tr.GameObject is null || tr.GameObject.Root.Components.Get<Rigidbody>() is not { MotionEnabled: true }; // frozen = world
				if ( isWorld || !CapStargateConfig.WorldBlocked ) hits++;
				if ( hits >= needed ) return true;
			}
		}
		return false;
	}

	// ---- Kawoosh and iris (host) -----------------------------------------------------------------

	/// <summary>The unstable vortex destroys whatever is in front of the gate while it forms.</summary>
	void BurnFront()
	{
		if ( IrisClosed || !CapStargateConfig.Disintegrate ) return;
		var forward = WorldRotation.Forward;
		// KawooshDmg: three spheres in a row, of a part of the horizon's bounding radius
		var radius = InnerRadius * MathF.Sqrt( 2f ) * Type switch { CapGateType.Supergate => 0.6f, CapGateType.Orlin => 1f / 6f, _ => 1f / 3f };
		for ( var step = 1; step <= 5; step += 2 )
		{
			var sphere = new Sphere( WorldCenter + forward * (radius * step), radius );
			foreach ( var go in Scene.FindInPhysics( sphere ).Select( x => CapCombat.UnitOf( x ) ).Where( x => x.IsValid() ).Distinct().ToList() )
				Vaporize( go );
		}
	}

	/// <summary>Something arrived at a gate whose iris is closed, or was caught in a kawoosh.</summary>
	public void Vaporize( GameObject go )
	{
		if ( !Networking.IsHost ) { RequestVaporize( go ); return; }
		if ( !go.IsValid() || go.Components.Get<CapStargate>( FindMode.EverythingInSelfAndDescendants ) is not null ) return;
		if ( go.Components.Get<CapDhd>( FindMode.EverythingInSelfAndDescendants ) is not null ) return;
		// Only an iris turns travellers away while the wormhole is open (the kawoosh skips a closed iris).
		if ( IrisClosed && State == CapGateState.Open ) StrikeIris( WorldCenter, WorldRotation.Forward, 5f );

		if ( go.Components.Get<CapFlightVehicle>() is { } ship ) { ship.Bang( null ); return; } // its pilot goes with it

		var damageable = CapCombat.DamageablesIn( go );
		if ( damageable.Count > 0 )
		{
			var dmg = new DamageInfo( 999999, GameObject, null );
			foreach ( var d in damageable ) d.OnDamage( dmg );
			return;
		}

		// Loose physics props are dissolved (event_horizon Dissolve) or crushed on the iris; map geometry and static things are left alone.
		if ( go.Components.Get<Rigidbody>() is not { MotionEnabled: true } ) return;
		if ( IrisClosed ) { go.Destroy(); return; }
		foreach ( var part in go.Components.GetAll<Rigidbody>( FindMode.EnabledInSelfAndDescendants ).ToList() ) part.MotionEnabled = false;
		foreach ( var solid in go.Components.GetAll<Collider>( FindMode.EnabledInSelfAndDescendants ).ToList() ) solid.Enabled = false;
		CapDissolve.Broadcast( go );
	}

	[Rpc.Host]
	void RequestVaporize( GameObject go ) => Vaporize( go );

	// ---- Helpers ---------------------------------------------------------------------------------

	string RandomFreeAddress()
	{
		for ( var attempt = 0; attempt < 100; attempt++ )
		{
			var a = new string( CapStargateAddress.Symbols.Where( c => !Group.Contains( c ) ).OrderBy( _ => Game.Random.Next() ).Take( 6 ).ToArray() );
			if ( !FindAll( Scene ).Any( g => g != this && g.Address == a && g.Group == Group ) ) return a;
		}
		return "";
	}
}
