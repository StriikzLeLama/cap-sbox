// Port of CAP's ring_base, ring_base_goauld/ancient/ori and ring_ring
// (reference/cap_lua/lua/entities/ring_base/, ring_base_*.lua, ring_ring.lua).
// Ported: numeric addresses (unique), dial by address or "nearest", both bases raising five rings on
// CAP's timings, swapping everything inside the ring volume between the two, the rings dropping back,
// the Busy/"UnUsable" state, wire Dial Closest / Dial Address / Usable / Active. Ori rings sit higher.
// Not ported: rings on a ceiling (dropping down to the floor), the "Set Range" input, the laser easter
// egg (code 3571), crushing players standing still, sounds and the transport flash; real models.

public enum RingStyle { Goauld, Ancient, Ori }

public enum RingPhase { Idle, Rising, Returning }

/// <summary>A ring transporter base. Dial another one to swap what stands inside the two rings.</summary>
[Title( "Ring Transporter" ), Icon( "adjust" )]
public class RingTransporter : Component, Component.IPressable, ICapRingTransporter
{
	[Property] public RingStyle Style { get; set; }

	string _address = "";

	/// <summary>Digits only, unique among rings. Empty: only reachable by "dial nearest".</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Group( "Rings" )]
	public string Address
	{
		get => _address;
		set
		{
			var v = RingRules.CleanAddress( value );
			if ( v != "" && Scene is not null && FindAll( Scene ).Any( r => r != this && r.Address == v ) ) return;
			_address = v;
		}
	}

	/// <summary>The address the "Dial Address" input dials; empty dials the nearest ring.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Group( "Rings" )]
	public string DialAddress { get; set; } = "";

	/// <summary>CAP's "UnUsable": nobody can dial to or from this ring.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, SignalInput, Group( "Rings" ), Title( "Unusable" )]
	public bool Unusable { get; set; }

	[Sync( SyncFlags.FromHost )] public RingPhase Phase { get; private set; }

	public bool Busy => Phase != RingPhase.Idle || Unusable;
	public bool Ori => Style == RingStyle.Ori;

	/// <summary>Centre of the transported volume, in world space.</summary>
	public Vector3 TransportCentre => WorldTransform.PointToWorld( Vector3.Up * RingRules.CentreHeight( Ori ) );

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool( Default = true ), Title( "Usable" )]
	public SignalOutput UsableSignal { get; set; } = new();

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool, Title( "Active" )]
	public SignalOutput ActiveSignal { get; set; } = new();

	[SignalInput( Id = nameof( DialClosestInput ), Default = true ), Title( "Dial Closest" )]
	public void DialClosestInput() => Dial( "" );

	[SignalInput( Id = nameof( DialAddressInput ) ), Title( "Dial Address" )]
	public void DialAddressInput() => Dial( DialAddress );

	public static IEnumerable<RingTransporter> FindAll( Scene scene ) => scene.GetAllComponents<RingTransporter>();

	// ---- Dialling (host) -------------------------------------------------------------------------

	/// <summary>The ring a dial reaches: the nearest free one for "", else the free one with that address.</summary>
	public RingTransporter FindTarget( string address )
	{
		var free = FindAll( Scene ).Where( r => r != this && !r.Busy );
		if ( address == "" ) return free.OrderBy( r => r.WorldPosition.DistanceSquared( WorldPosition ) ).FirstOrDefault();
		return free.FirstOrDefault( r => r.Address == address );
	}

	/// <summary>Dials <paramref name="address"/> (digits), or the nearest ring when it is empty. Any machine.</summary>
	public void Dial( string address )
	{
		if ( !Networking.IsHost ) { RequestDial( address ?? "" ); return; }
		if ( Busy ) return;

		address ??= "";
		var clean = RingRules.CleanAddress( address );
		if ( address != "" && clean == "" ) return; // CAP: StartSequence(" ") fails
		var other = FindTarget( clean );
		if ( !other.IsValid() ) return; // ponytail: CAP plays common/warning.wav here

		other.Run( this, master: false );
		Run( other, master: true );
	}

	[Rpc.Host]
	void RequestDial( string address ) => Dial( address );

	int _sequence;

	void Run( RingTransporter partner, bool master ) => _ = RunAsync( partner, master, ++_sequence );

	async Task RunAsync( RingTransporter partner, bool master, int seq )
	{
		Phase = RingPhase.Rising;
		await Task.DelaySeconds( RingRules.TeleportAt );
		if ( seq != _sequence ) return;

		// The partner may have been removed meanwhile: then the rings just go home (ReadyChecks).
		if ( master && partner.IsValid() && partner.Phase == RingPhase.Rising ) BroadcastSwap( partner );

		await Task.DelaySeconds( 0.1f );
		if ( seq != _sequence ) return;
		Phase = RingPhase.Returning;
		await Task.DelaySeconds( RingRules.ReturnTime );
		if ( seq == _sequence ) Phase = RingPhase.Idle;
	}

	[Rpc.Broadcast( NetFlags.HostOnly )]
	void BroadcastSwap( RingTransporter other )
	{
		if ( !other.IsValid() ) return;
		// CAP keeps world offsets (no rotation) between the two ring centres.
		var a = new Transform( TransportCentre );
		var b = new Transform( other.TransportCentre );
		Transport.Swap( Transport.Movables( Scene, new Sphere( a.Position, RingRules.TransportRadius ) ), a,
			Transport.Movables( Scene, new Sphere( b.Position, RingRules.TransportRadius ) ), b );
	}

	// ---- Ring caller (weapon_ringcaller) --------------------------------------------------------

	/// <summary>
	/// weapon_ringcaller's FindRing: the free ring nearest to where the player aims (within 500), else the ring
	/// nearest to the player (within 500). Null when none.
	/// </summary>
	public static RingTransporter FindForCaller( Scene scene, Vector3 aimPoint, Vector3 callerPosition )
	{
		var rings = FindAll( scene ).ToList();
		return rings.Where( r => !r.Busy && r.WorldPosition.Distance( aimPoint ) < 500 ).OrderBy( r => r.WorldPosition.DistanceSquared( aimPoint ) ).FirstOrDefault()
			?? rings.Where( r => r.WorldPosition.Distance( callerPosition ) < 500 ).OrderBy( r => r.WorldPosition.DistanceSquared( callerPosition ) ).FirstOrDefault();
	}

	/// <summary>
	/// The ring caller's primary fire: call the ring found by <see cref="FindForCaller"/> to the nearest other ring
	/// (or to <paramref name="address"/>, the secondary fire's dial menu). Returns false if no ring was in reach.
	/// </summary>
	public static bool Call( Scene scene, Vector3 aimPoint, Vector3 callerPosition, string address = "" )
	{
		var ring = FindForCaller( scene, aimPoint, callerPosition );
		if ( !ring.IsValid() || ring.Busy ) return false;
		ring.Dial( address );
		return true;
	}

	// ---- Updates ---------------------------------------------------------------------------------

	protected override void OnStart()
	{
		BuildPlaceholder();
		if ( Networking.IsHost && Address == "" ) Address = RandomFreeAddress();
	}

	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost ) return;
		UsableSignal.Emit( this, !Busy );
		ActiveSignal.Emit( this, Phase != RingPhase.Idle );
	}

	protected override void OnUpdate() => AnimateRings();

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) =>
		Busy ? null : new IPressable.Tooltip( Address == "" ? "Dial nearest rings" : $"Rings {Address}: dial nearest", "adjust", null );

	bool IPressable.CanPress( IPressable.Event e ) => !Busy;

	bool IPressable.Press( IPressable.Event e )
	{
		Dial( "" );
		return true;
	}

	string RandomFreeAddress()
	{
		for ( var attempt = 0; attempt < 100; attempt++ )
		{
			var a = Game.Random.Next( 100, 1000 ).ToString();
			if ( !FindAll( Scene ).Any( r => r != this && r.Address == a ) ) return a;
		}
		return "";
	}

	// ---- Placeholder geometry and animation (local, NetworkMode.Never) ----------------------------

	// ponytail: placeholder rings from dev boxes until the CAP ring models are converted.
	const float RingRadius = 60f;
	readonly List<GameObject> _rings = new();
	RingPhase _shownPhase;
	TimeSince _phaseTime;

	Color Tint => Style switch
	{
		RingStyle.Ancient => new Color( 0.75f, 0.75f, 0.8f ),
		RingStyle.Ori => new Color( 0.55f, 0.5f, 0.45f ),
		_ => new Color( 0.8f, 0.65f, 0.3f ),
	};

	void BuildPlaceholder()
	{
		if ( Components.Get<ModelRenderer>() is not null ) return;
		var box = Model.Load( "models/dev/box.vmdl" );

		var plate = Child( GameObject, "base", new Vector3( 0, 0, 2 ) );
		Render( plate, box, new Vector3( RingRadius * 2.4f, RingRadius * 2.4f, 4 ), Tint * 0.7f );
		plate.Components.Create<BoxCollider>().Scale = box.Bounds.Size;

		for ( var k = 0; k < RingRules.RingCount; k++ )
		{
			var ring = Child( GameObject, $"ring{k + 1}", Vector3.Zero );
			const int segments = 20;
			for ( var i = 0; i < segments; i++ )
			{
				var angle = 360f / segments * i;
				var seg = Child( ring, "seg", Rotation.FromYaw( angle ) * Vector3.Forward * RingRadius );
				seg.LocalRotation = Rotation.FromYaw( angle );
				Render( seg, box, new Vector3( 8, 2 * MathF.PI * RingRadius / segments * 1.05f, 8 ), Tint );
			}
			ring.Enabled = false;
			_rings.Add( ring );
		}
	}

	void AnimateRings()
	{
		if ( _shownPhase != Phase ) { _shownPhase = Phase; _phaseTime = 0; }
		for ( var k = 0; k < _rings.Count; k++ )
		{
			var h = Phase == RingPhase.Idle ? 0 : RingRules.Height( k, _phaseTime, Phase == RingPhase.Returning, Ori );
			_rings[k].Enabled = h > 2;
			_rings[k].LocalPosition = Vector3.Up * h;
		}
	}

	static GameObject Child( GameObject parent, string name, Vector3 localPos )
	{
		var go = new GameObject( parent, true, name ) { NetworkMode = NetworkMode.Never };
		go.LocalPosition = localPos;
		return go;
	}

	static void Render( GameObject go, Model model, Vector3 size, Color tint )
	{
		var mr = go.Components.Create<ModelRenderer>();
		mr.Model = model;
		mr.Tint = tint;
		go.LocalScale = size / model.Bounds.Size;
	}
}

[Title( "Rings (Goa'uld)" ), Icon( "adjust" )]
public class RingTransporterGoauld : RingTransporter { public RingTransporterGoauld() { Style = RingStyle.Goauld; } }

[Title( "Rings (Ancient)" ), Icon( "adjust" )]
public class RingTransporterAncient : RingTransporter { public RingTransporterAncient() { Style = RingStyle.Ancient; } }

[Title( "Rings (Ori)" ), Icon( "adjust" )]
public class RingTransporterOri : RingTransporter { public RingTransporterOri() { Style = RingStyle.Ori; } }
