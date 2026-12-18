// Port of CAP's stargate_base + stargate_sg1 (reference/cap_lua/lua/entities/stargate_base,
// stargate_sg1). Original gate code (C) 2007 aVoN, AlexALX and the CAP team; see CREDITS in reference/cap_lua.
//
// What is ported: addressing and groups, slow (ring) and fast (DHD) dialling, chevron locking on both
// gates, dial failure, the opening delay and kawoosh, one-way travel, the iris, auto shutdown.
// Not yet: energy (ZPM/naquadah), wormhole jumps, viruses, gate spawner protection, sounds and real models.

public enum GateState
{
	Idle,
	Dialling,
	Opening,
	Open,
	Closing,
}

/// <summary>
/// A stargate. Holds its address and the dialling state machine. Only the host runs the sequence;
/// everything players see is driven from the synced state.
/// </summary>
[Title( "Stargate" ), Icon( "radio_button_unchecked" )]
public class Stargate : Component
{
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

	/// <summary>Private gates are hidden from DHD address lists.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Group( "Stargate" )]
	public bool Private { get; set; }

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
	/// <summary>A wormhole can't stay open longer than this (38 minutes in the show).</summary>
	[Property, Group( "Timing" )] public float MaxOpenSeconds { get; set; } = 38 * 60;

	// ---- Synced state ----------------------------------------------------------------------------

	[Sync( SyncFlags.FromHost )] public GateState State { get; private set; }
	[Sync( SyncFlags.FromHost )] public int LockedChevrons { get; private set; }
	/// <summary>Chevrons this dial uses: 7, 8 or 9.</summary>
	[Sync( SyncFlags.FromHost )] public int DialChevrons { get; private set; } = 7;
	[Sync( SyncFlags.FromHost )] public bool Outbound { get; private set; }
	[Sync( SyncFlags.FromHost )] public Stargate Target { get; private set; }
	[Sync( SyncFlags.FromHost )] public string DialledAddress { get; private set; } = "";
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
	int _sequence; // bumped to cancel a running dial/open sequence
	TimeSince _openedFor;

	public static IEnumerable<Stargate> FindAll( Scene scene ) => scene.GetAllComponents<Stargate>();

	protected override void OnStart()
	{
		_visuals = StargateVisuals.Build( this );
		if ( Networking.IsHost && string.IsNullOrEmpty( Address ) ) Address = RandomFreeAddress();
	}

	protected override void OnUpdate() => _visuals?.Update( this );

	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost ) return;

		OpenSignal.Emit( this, State == GateState.Open );
		InboundSignal.Emit( this, IsActive && !Outbound );
		ChevronSignal.Emit( this, (float)LockedChevrons );

		if ( State == GateState.Open && Outbound && _openedFor > MaxOpenSeconds ) Close();
	}

	protected override void OnDestroy()
	{
		if ( Networking.IsHost && Target.IsValid() && Target.Target == this ) Target.ResetGate();
	}

	// ---- Dialling (host) -------------------------------------------------------------------------

	/// <summary>Finds the gate a dial string reaches from this one, or null (FindGate).</summary>
	public Stargate FindTarget( string dialled ) =>
		FindAll( Scene ).FirstOrDefault( g => g != this && StargateAddress.Reaches( dialled, Group, g.Address, g.Group ) );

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

		var target = FindTarget( dialled );
		var reachable = target.IsValid() && target.State == GateState.Idle && target != this;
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
		LockedChevrons = 0;
		// What the destination shows as dialled-in (CAP: stargate_show_inbound_address)
		DialledAddress = caller.Private ? "" : StargateAddress.DialStringFor( Group, caller.Address, caller.Group );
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
		if ( State == GateState.Idle || State == GateState.Closing ) return;
		// CAP refuses to close while the horizon is still forming
		if ( State == GateState.Opening ) return;

		var other = Target;
		_ = RunClose( ++_sequence );
		if ( other.IsValid() && other.Target == this ) _ = other.RunClose( ++other._sequence );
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
	}

	public void SetIris( bool closed )
	{
		if ( !Networking.IsHost ) { RequestIris( closed ); return; }
		IrisClosed = closed;
	}

	[Rpc.Host]
	void RequestIris( bool closed ) => SetIris( closed );

	// ---- Kawoosh and iris (host) -----------------------------------------------------------------

	/// <summary>The unstable vortex destroys whatever is in front of the gate while it forms.</summary>
	void Kawoosh()
	{
		if ( IrisClosed ) return;
		var forward = WorldRotation.Forward;
		for ( var step = 1; step <= 3; step++ )
		{
			var sphere = new Sphere( WorldCenter + forward * (Radius * 0.55f * step), Radius * 0.5f );
			foreach ( var go in Scene.FindInPhysics( sphere ).Select( x => x.Root ).Distinct().ToList() )
				Vaporize( go );
		}
	}

	/// <summary>Something arrived at a gate whose iris is closed, or was caught in a kawoosh.</summary>
	public void Vaporize( GameObject go )
	{
		if ( !Networking.IsHost ) { RequestVaporize( go ); return; }
		if ( !go.IsValid() || go.Components.Get<Stargate>( FindMode.EverythingInSelfAndDescendants ) is not null ) return;
		if ( go.Components.Get<Dhd>( FindMode.EverythingInSelfAndDescendants ) is not null ) return;

		var damageable = go.Components.GetAll<IDamageable>( FindMode.EnabledInSelfAndDescendants ).ToList();
		if ( damageable.Count > 0 )
		{
			var dmg = new DamageInfo( 999999, GameObject, null );
			foreach ( var d in damageable ) d.OnDamage( in dmg );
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
