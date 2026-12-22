// Port of CAP's stargate_base and the gate variants (reference/cap_lua/lua/entities/stargate_base,
// stargate_sg1, stargate_movie, stargate_infinity, stargate_tollan, stargate_atlantis, stargate_universe,
// stargate_orlin, stargate_supergate). Original gate code (C) 2007 aVoN, AlexALX and the CAP team; see
// CREDITS in reference/cap_lua.
//
// What is ported: addressing and groups (local gates, Universe range rules, Atlantis override), slow (ring)
// and fast (DHD) dialling, chevron locking on both gates, dial failure (no target, busy, obstructed horizon:
// lib.lua IsBlocked), the opening delay and kawoosh, one-way travel, the iris and the goa'uld shield iris,
// iris codes (iris_computer), autoclose after travel and after autoclose_time, the inbound address display.
// Variants are one class with a GateType: timings and sizes come from each variant's .prefab, and the
// behaviours that differ are switched on the type (ring spin, Orlin burn-out, supergate network).
// Not yet: energy (ZPM/naquadah), wormhole jumps, viruses, destroyed chevrons, gate spawner, sounds, real models.

public enum GateState
{
	Idle,
	Dialling,
	Opening,
	Open,
	Closing,
}

/// <summary>The CAP gate classes. Each has a prefab with its timings and size.</summary>
public enum GateType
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
public enum IrisKind
{
	Metal,
	GoauldShield,
	/// <summary>The Atlantis gate's blue energy shield (stargate_iris with sga_shield.mdl).</summary>
	AtlantisShield,
}

/// <summary>
/// A stargate. Holds its address and the dialling state machine. Only the host runs the sequence;
/// everything players see is driven from the synced state.
/// </summary>
[Title( "Stargate" ), Icon( "radio_button_unchecked" )]
public class Stargate : Component, Component.IPressable
{
	// Use: CAP's dial menu (DialMenu), on the machine of whoever pressed.
	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) => new IPressable.Tooltip( "Dial menu", "dialpad", null );
	bool IPressable.Press( IPressable.Event e ) { DialMenu.Open( this ); return true; }

	// ---- Identity (editable from the inspector / Pips) -------------------------------------------

	string _address = "";
	string _group = StargateAddress.DefaultGroup;

	/// <summary>Six distinct symbols, unique within the group. Invalid or taken values are ignored.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Group( "Stargate" )]
	public string Address
	{
		get => _address;
		set
		{
			var v = StargateAddress.Clean( value );
			if ( v == _address ) return;
			if ( !StargateAddress.IsValidAddress( v, _group ) ) return;
			if ( v != "" && Scene is not null && FindAll( Scene ).Any( g => g != this && g.Address == v && g.Group == _group ) ) return;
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
			var v = StargateAddress.Clean( value );
			if ( StargateAddress.IsValidGroup( v, _address ) ) _group = v;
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
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Group( "Stargate" )]
	public bool DisableAutoClose { get; set; }

	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Group( "Stargate" )]
	public IrisKind IrisKind { get; set; }

	/// <summary>Which CAP gate this is. Set by the prefab.</summary>
	[Property, Sync( SyncFlags.FromHost ), Group( "Stargate" )]
	public GateType Type { get; set; }

	public bool IsUniverse => Type == GateType.Universe;
	public bool IsSupergate => Type == GateType.Supergate;
	/// <summary>The symbol ring turns during a ring dial (CAP StargateRingRotate). The Universe gate always turns.</summary>
	public bool RingRotates => Type is GateType.Sg1 or GateType.Movie or GateType.Infinity or GateType.Universe;

	/// <summary>The address this gate's own signal input dials.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Group( "Stargate" )]
	public string DialAddress { get; set; } = "";

	// ---- Timings (CAP defaults from stargate_base/shared.lua and stargate_sg1) -------------------

	/// <summary>Seconds per chevron when dialling with the ring (no DHD).</summary>
	[Property, Group( "Timing" )] public float SlowChevronDelay { get; set; } = 3.2f;
	/// <summary>Total seconds for a DHD dial (CAP: DialFastTime).</summary>
	[Property, Group( "Timing" )] public float FastDialTime { get; set; } = 7f;
	/// <summary>Seconds from the last chevron to the horizon forming (CAP: OpeningDelay).</summary>
	[Property, Group( "Timing" )] public float OpeningDelay { get; set; } = 0.9f;
	/// <summary>Seconds the kawoosh lasts, killing what stands in front (CAP: OpenTime - OpeningDelay).</summary>
	[Property, Group( "Timing" )] public float KawooshTime { get; set; } = 1.3f;

	/// <summary>A wormhole can't stay open longer than this (config autoclose_time; the Orlin gate burns out after a minute).</summary>
	public float MaxOpenSeconds => Type == GateType.Orlin || Target.IsValid() && Target.Type == GateType.Orlin ? OrlinOpenSeconds : StargateConfig.AutoCloseMinutes * 60;

	/// <summary>The Orlin gate (stargate_orlin) holds a wormhole for a minute, then both gates are jammed for another.</summary>
	const float OrlinOpenSeconds = 60, OrlinJamSeconds = 60;

	// ---- Synced state ----------------------------------------------------------------------------

	[Sync( SyncFlags.FromHost )] public GateState State { get; private set; }
	[Sync( SyncFlags.FromHost )] public int LockedChevrons { get; private set; }
	/// <summary>Chevrons this dial uses: 7, 8 or 9.</summary>
	[Sync( SyncFlags.FromHost )] public int DialChevrons { get; private set; } = 7;
	[Sync( SyncFlags.FromHost )] public bool Outbound { get; private set; }
	[Sync( SyncFlags.FromHost )] public Stargate Target { get; private set; }
	[Sync( SyncFlags.FromHost )] public string DialledAddress { get; private set; } = "";
	/// <summary>The running dial is a DHD (fast) dial.</summary>
	[Sync( SyncFlags.FromHost )] public bool FastDial { get; private set; }
	/// <summary>Can't dial, be dialled or close (after an Orlin connection, CAP JammingGates).</summary>
	[Sync( SyncFlags.FromHost )] public bool Jammed { get; private set; }
	[Sync( SyncFlags.FromHost ), Property, ClientEditable, Group( "Stargate" )] public bool IrisClosed { get; set; }

	/// <summary>True while a wormhole is formed (travel only works once it is <see cref="GateState.Open"/>).</summary>
	public bool IsActive => State is GateState.Opening or GateState.Open;

	// ---- Wire / signals (CAP's wire outputs: Active, Open, Inbound, Chevron) ----------------------

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool( Default = true ), Title( "Open" )]
	public SignalOutput OpenSignal { get; set; } = new();

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool, Title( "Inbound" )]
	public SignalOutput InboundSignal { get; set; } = new();

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog, Title( "Chevrons" )]
	public SignalOutput ChevronSignal { get; set; } = new();

	[SignalInput( Id = nameof( DialStored ), Default = true ), Title( "Dial" )]
	public void DialStored() => Dial( DialAddress, fast: false );

	[SignalInput( Id = nameof( CloseInput ) ), Title( "Close" )]
	public void CloseInput() => Close();

	[SignalInput( Id = nameof( ToggleIris ) ), Title( "Toggle Iris" )]
	public void ToggleIris() => SetIris( !IrisClosed );

	// ---- Geometry --------------------------------------------------------------------------------

	/// <summary>Ring radius in units. The gate stands on its local origin, facing +X.</summary>
	[Property, Group( "Shape" )] public float Radius { get; set; } = 90f;
	public float InnerRadius => Radius * 0.78f;
	public Vector3 LocalCenter => Vector3.Up * Radius;
	public Vector3 WorldCenter => WorldTransform.PointToWorld( LocalCenter );

	StargateVisuals _visuals;
	StargateSounds _sounds;
	int _sequence; // bumped to cancel a running dial/open sequence
	TimeSince _openedFor;
	TimeSince _lastTravel;
	bool _autoClosePending;
	TimeUntil _jamEnds;

	public static IEnumerable<Stargate> FindAll( Scene scene ) => scene.GetAllComponents<Stargate>();

	protected override void OnStart()
	{
		_visuals = StargateVisuals.Build( this );
		_sounds = new StargateSounds( this );
		if ( Networking.IsHost && string.IsNullOrEmpty( Address ) ) Address = RandomFreeAddress();
	}

	protected override void OnUpdate()
	{
		_visuals?.Update( this );
		_sounds?.Update( this );
	}


	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost ) return;

		OpenSignal.Emit( this, State == GateState.Open );
		InboundSignal.Emit( this, IsActive && !Outbound );
		ChevronSignal.Emit( this, (float)LockedChevrons );

		if ( State == GateState.Open && Outbound )
		{
			if ( MaxOpenSeconds > 0 && _openedFor > MaxOpenSeconds ) Close();
			// CAP event_horizon: close 3 seconds after the last traveller, unless disabled
			else if ( _autoClosePending && _lastTravel > 3 && StargateConfig.AutoClose && !DisableAutoClose ) Close();
		}

		if ( Jammed && _jamEnds ) Jammed = false;
	}

	/// <summary>Something went through this (outbound) gate: arms the autoclose.</summary>
	[Rpc.Host]
	public void NotifyTravel()
	{
		CapFx.BroadcastSound( StargateSounds.For( Type, "travel" ), WorldCenter, 1f, 1f );
		if ( Target.IsValid() ) CapFx.BroadcastSound( StargateSounds.For( Target.Type, "travel" ), Target.WorldCenter, 1f, 1f );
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
	public bool Reaches( string dialled, Stargate g )
	{
		if ( g == this || !g.IsValid() || g.IsSupergate != IsSupergate ) return false;
		// Supergates form their own network and ignore groups: 6 symbols and the point of origin
		if ( IsSupergate ) return StargateAddress.Reaches( dialled, g.Group, g.Address, g.Group );
		return StargateAddress.Reaches( dialled, Group, g.Address, g.Group, Local || g.Local, IsUniverse,
			WorldPosition.Distance( g.WorldPosition ), StargateConfig.UniverseFindRange );
	}

	/// <summary>The string to dial from here to reach <paramref name="g"/>; check it with <see cref="Reaches(string, Stargate)"/>.</summary>
	public string DialStringTo( Stargate g ) => IsSupergate
		? g.Address + StargateAddress.Origin
		: StargateAddress.DialStringFor( Group, g.Address, g.Group, IsUniverse, WorldPosition.Distance( g.WorldPosition ), StargateConfig.UniverseFindRange );

	/// <summary>Finds the gate a dial string reaches from this one, or null (FindGate). Atlantis gates win ties.</summary>
	public Stargate FindTarget( string dialled )
	{
		var gates = FindAll( Scene ).Where( g => Reaches( dialled, g ) ).ToList();
		return (StargateConfig.AtlantisOverride ? gates.FirstOrDefault( g => g.Type == GateType.Atlantis ) : null) ?? gates.FirstOrDefault();
	}

	/// <summary>Gates this one can dial that are listed in address books: not private, valid address (stargatemenus.lua).</summary>
	public IEnumerable<Stargate> AddressBook() => FindAll( Scene )
		.Where( g => !g.Private && g.Address != "" && Reaches( DialStringTo( g ), g ) )
		.OrderBy( g => g.GateName );

	/// <summary>
	/// Dials <paramref name="dialled"/>: "ABCDEF#", 8 or 9 symbols for other groups. <paramref name="fast"/>
	/// is a DHD dial (all chevrons in <see cref="FastDialTime"/>), otherwise the ring turns for each chevron.
	/// </summary>
	public void Dial( string dialled, bool fast )
	{
		if ( !Networking.IsHost ) { RequestDial( dialled, fast ); return; }

		dialled = StargateAddress.Clean( dialled );
		if ( dialled.Length is < 7 or > 9 ) return;

		// A slow dial-in may be overridden by dialling out (CAP: DialGate allow_override_dial)
		if ( Jammed ) return;
		if ( State == GateState.Dialling && !Outbound && Target.IsValid() ) Target.ResetGate();
		else if ( State != GateState.Idle ) return;

		_ = RunDial( dialled, fast, ++_sequence );
	}

	[Rpc.Host]
	void RequestDial( string dialled, bool fast ) => Dial( dialled, fast );

	async Task RunDial( string dialled, bool fast, int seq )
	{
		State = GateState.Dialling;
		Outbound = true;
		DialledAddress = dialled;
		DialChevrons = dialled.Length;
		LockedChevrons = 0;
		FastDial = fast;
		_autoClosePending = false;

		// CAP events.lua: fail if there's no gate, it's busy, or either horizon is obstructed (dial_blocked)
		var target = FindTarget( dialled );
		var reachable = target.IsValid() && target.State == GateState.Idle && !target.Jammed
			&& (StargateConfig.DialBlocked || !IsObstructed() && !target.IsObstructed());
		if ( reachable )
		{
			Target = target;
			target.BeginIncoming( this );
		}

		var delay = fast ? FastDialTime / DialChevrons : SlowChevronDelay;
		for ( var i = 1; i <= DialChevrons; i++ )
		{
			await Task.DelaySeconds( delay );
			if ( seq != _sequence ) return;

			// The last chevron only locks if there is somewhere to go (CAP: DialFail on chevron 7)
			if ( i == DialChevrons && !reachable ) break;

			LockedChevrons = i;
			if ( reachable && Target.IsValid() ) Target.LockedChevrons = i;
		}

		if ( !reachable || !Target.IsValid() || Target.Target != this )
		{
			await Task.DelaySeconds( 1f ); // chevrons flash, then release
			if ( seq == _sequence ) ResetGate();
			return;
		}

		await OpenWormhole( seq );
	}

	void BeginIncoming( Stargate caller )
	{
		_sequence++;
		State = GateState.Dialling;
		Outbound = false;
		Target = caller;
		DialChevrons = caller.DialChevrons;
		FastDial = caller.FastDial;
		LockedChevrons = 0;
		// What the destination shows as dialled-in (CAP: stargate_show_inbound_address)
		DialledAddress = StargateAddress.InboundDisplay( StargateConfig.ShowInboundAddress, caller.Private, DialStringTo( caller ) );
	}

	async Task OpenWormhole( int seq )
	{
		var target = Target;
		target.State = State = GateState.Opening;

		await Task.DelaySeconds( OpeningDelay );
		if ( seq != _sequence ) return;

		for ( TimeSince t = 0; t < KawooshTime; )
		{
			Kawoosh();
			if ( target.IsValid() ) target.Kawoosh();
			await Task.FixedUpdate();
			if ( seq != _sequence ) return;
		}

		if ( !target.IsValid() ) { ResetGate(); return; }
		State = target.State = GateState.Open;
		_openedFor = 0;
	}

	/// <summary>Closes the wormhole (from either end) or aborts a dial.</summary>
	public void Close()
	{
		if ( !Networking.IsHost ) { RequestClose(); return; }
		if ( State == GateState.Idle || State == GateState.Closing || Jammed ) return;
		// CAP refuses to close while the horizon is still forming
		if ( State == GateState.Opening ) return;

		var other = Target;
		var linked = other.IsValid() && other.Target == this;
		// An Orlin connection jams both gates for a minute after it closes
		if ( State == GateState.Open && (Type == GateType.Orlin || linked && other.Type == GateType.Orlin) )
		{
			Jam();
			if ( linked ) other.Jam();
		}

		_ = RunClose( ++_sequence );
		if ( linked ) _ = other.RunClose( ++other._sequence );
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
		var wasOpen = State == GateState.Open;
		State = GateState.Closing;
		await Task.DelaySeconds( wasOpen ? 1.5f : 0.5f );
		if ( seq == _sequence ) ResetGate();
	}

	void ResetGate()
	{
		_sequence++;
		State = GateState.Idle;
		LockedChevrons = 0;
		Outbound = false;
		Target = null;
		DialledAddress = "";
		_autoClosePending = false;
	}

	public void SetIris( bool closed )
	{
		if ( !Networking.IsHost ) { RequestIris( closed ); return; }
		IrisClosed = closed;
	}

	[Rpc.Host]
	void RequestIris( bool closed ) => SetIris( closed );

	/// <summary>
	/// Sends a GDO code through this open, outbound gate to the iris computer of the gate at the other end
	/// (weapon_gdo SendCode). Returns what <see cref="IrisComputer.ReceiveCode"/> answers, or -2 if there is none.
	/// </summary>
	public int SendIrisCode( string code )
	{
		if ( State != GateState.Open || !Outbound || !Target.IsValid() ) return -2;
		var computer = IrisComputer.FindFor( Target );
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
				if ( isWorld || !StargateConfig.WorldBlocked ) hits++;
				if ( hits >= needed ) return true;
			}
		}
		return false;
	}

	// ---- Kawoosh and iris (host) -----------------------------------------------------------------

	/// <summary>The unstable vortex destroys whatever is in front of the gate while it forms.</summary>
	void Kawoosh()
	{
		if ( IrisClosed || !StargateConfig.Disintegrate ) return;
		var forward = WorldRotation.Forward;
		for ( var step = 1; step <= 3; step++ )
		{
			var sphere = new Sphere( WorldCenter + forward * (Radius * 0.55f * step), Radius * 0.5f );
			foreach ( var go in Scene.FindInPhysics( sphere ).Select( x => CapCombat.UnitOf( x ) ).Where( x => x.IsValid() ).Distinct().ToList() )
				Vaporize( go );
		}
	}

	/// <summary>Something arrived at a gate whose iris is closed, or was caught in a kawoosh.</summary>
	public void Vaporize( GameObject go )
	{
		if ( !Networking.IsHost ) { RequestVaporize( go ); return; }
		if ( !go.IsValid() || go.Components.Get<Stargate>( FindMode.EverythingInSelfAndDescendants ) is not null ) return;
		if ( go.Components.Get<Dhd>( FindMode.EverythingInSelfAndDescendants ) is not null ) return;
		// Only an iris turns travellers away while the wormhole is open (the kawoosh skips a closed iris).
		if ( IrisClosed && State == GateState.Open ) CapFx.BroadcastSound( StargateSounds.For( Type, "iris_hit" ), WorldCenter, 1f, 1f );

		var damageable = go.Components.GetAll<IDamageable>( FindMode.EnabledInSelfAndDescendants ).ToList();
		if ( damageable.Count > 0 )
		{
			var dmg = new DamageInfo( 999999, GameObject, null );
			foreach ( var d in damageable ) d.OnDamage( dmg );
			return;
		}

		// Loose physics props are dissolved; map geometry and static things are left alone.
		if ( go.Components.Get<Rigidbody>() is { MotionEnabled: true } ) go.Destroy();
	}

	[Rpc.Host]
	void RequestVaporize( GameObject go ) => Vaporize( go );

	// ---- Helpers ---------------------------------------------------------------------------------

	string RandomFreeAddress()
	{
		for ( var attempt = 0; attempt < 100; attempt++ )
		{
			var a = new string( StargateAddress.Symbols.Where( c => !Group.Contains( c ) ).OrderBy( _ => Game.Random.Next() ).Take( 6 ).ToArray() );
			if ( !FindAll( Scene ).Any( g => g != this && g.Address == a && g.Group == Group ) ) return a;
		}
		return "";
	}
}
