// Port of CAP's ring_base, ring_base_goauld/ancient/ori and ring_ring
// (reference/cap_lua/lua/entities/ring_base/, ring_base_*.lua, ring_ring.lua).
// Ported: numeric addresses (unique), dial by address or "nearest", both bases raising five rings on
// CAP's timings, swapping everything inside the ring volume between the two, the rings dropping back,
// the Busy/"UnUsable" state, wire Dial Closest / Dial Address / Set Range / Usable / Active. Ori rings sit higher and
// glow as they transport. Rings on a ceiling come down to the floor below. The rings are solid, and a moving one kills
// whoever stands still in its way. CAP's secret laser too (code 3571, dialled on a panel).

public enum CapRingStyle { Goauld, Ancient, Ori }

public enum CapRingPhase { Idle, Rising, Returning }

/// <summary>A ring transporter base. Dial another one to swap what stands inside the two rings.</summary>
[Title( "Ring Transporter" ), Icon( "adjust" )]
public class CapRingTransporter : Component, Component.IPressable
{
	[Property] public CapRingStyle Style { get; set; }

	string _address = "";

	/// <summary>Digits only, unique among rings. Empty: only reachable by "dial nearest".</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Group( "Rings" )]
	public string Address
	{
		get => _address;
		set
		{
			var v = CapRingRules.CleanAddress( value );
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

	[Sync( SyncFlags.FromHost )] public CapRingPhase Phase { get; private set; }

	public bool Busy => Phase != CapRingPhase.Idle || Unusable || Lasering;
	/// <summary>Firing CAP's secret laser.</summary>
	[Sync( SyncFlags.FromHost )] public bool Lasering { get; private set; }
	public bool Ori => Style == CapRingStyle.Ori;

	/// <summary>Centre of the transported volume, in world space.</summary>
	public Vector3 TransportCentre => WorldTransform.PointToWorld( Vector3.Up * CapRingRules.CentreHeight( Ori, Drop ) );

	/// <summary>On a ceiling: how far below the floor is, for the running transport. 0 for rings on the ground.</summary>
	[Sync( SyncFlags.FromHost )] public float Drop { get; private set; }

	/// <summary>How far rings on a ceiling look for the floor.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Group( "Rings" ), Range( 110, 4096 )] public float DropRange { get; set; } = 1024f;

	[SignalInput( Id = nameof( RangeInput ) ), Title( "Set Range" )]
	public void RangeInput( float range ) { if ( Networking.IsHost && range > 0f ) DropRange = range.Clamp( 110f, 4096f ); }

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool( Default = true ), Title( "Usable" )]
	public SignalOutput UsableSignal { get; set; } = new();

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool, Title( "Active" )]
	public SignalOutput ActiveSignal { get; set; } = new();

	[SignalInput( Id = nameof( DialClosestInput ), Default = true ), Title( "Dial Closest" )]
	public void DialClosestInput() => Dial( "" );

	[SignalInput( Id = nameof( DialAddressInput ) ), Title( "Dial Address" )]
	public void DialAddressInput() => Dial( DialAddress );

	public static IEnumerable<CapRingTransporter> FindAll( Scene scene ) => scene.GetAllComponents<CapRingTransporter>();

	// ---- Dialling (host) -------------------------------------------------------------------------

	/// <summary>The ring a dial reaches: the nearest free one for "", else the free one with that address.</summary>
	public CapRingTransporter FindTarget( string address )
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
		var clean = CapRingRules.CleanAddress( address );
		if ( clean == CapRingRules.LaserCode && !Ori )
		{
			if ( FindTarget( "" ) is { } armed && armed.Style == Style ) armed.StartLaser();
			return;
		}
		var other = address != "" && clean == "" ? null : FindTarget( clean ); // CAP: StartSequence(" ") fails
		if ( !other.IsValid() )
		{
			CapFx.BroadcastSound( "button/ancient_button2.wav", WorldPosition, 0.8f, 0.6f ); // CAP: HL2's warning.wav
			return;
		}

		other.StartRun( this, false );
		StartRun( other, true );
	}

	const float LaserSeconds = 30f;

	/// <summary>Host. ring_base StartLaser ("Easter Egg ;]"): the energy_laser with O'Neill's beam, straight up for 30 s.</summary>
	public void StartLaser()
	{
		if ( Busy ) return;
		Lasering = true;
		CapEnergyBeam.Fire( GameObject, GameObject, WorldPosition + WorldRotation.Up * 20f, WorldRotation.Up, LaserSeconds, 90f, new Color( 0.2f, 0.35f, 1f ), 30000f, 1f, true, hums: true );
		_ = EndLaser();
	}

	async Task EndLaser()
	{
		await Task.DelaySeconds( LaserSeconds );
		Lasering = false;
	}

	[Rpc.Host]
	public void RequestDial( string address ) => Dial( address );

	int _sequence;

	// Public, both: the script runtime refuses a non-public call whose argument is a subclass (docs/CONVENTIONS.md).
	public void StartRun( CapRingTransporter partner, bool master )
	{
		Drop = FindFloor();
		_touched.Clear();
		_ = RingSequence( partner, master, ++_sequence );
	}

	/// <summary>Facing down (more than 45 degrees): how far below the floor is, starting under what is in the way (DoRings).</summary>
	float FindFloor()
	{
		var up = WorldRotation.Up;
		if ( Vector3.Dot( up, Vector3.Down ) <= 1f / MathF.Sqrt( 2f ) ) return 0f;
		var tr = Scene.Trace.Ray( WorldPosition + up * 110f, WorldPosition + up * MathF.Max( DropRange, 111f ) )
			.IgnoreGameObjectHierarchy( GameObject.Root ).WithoutTags( "player", "trigger" ).Run();
		return tr.Hit ? 110f + tr.Distance : 0f;
	}

	readonly HashSet<GameObject> _touched = new();

	/// <summary>Host: a ring on the move that touches someone who stands still kills them (ring_ring StartTouch).</summary>
	void Crush()
	{
		for ( var k = 0; k < CapRingRules.RingCount; k++ )
		{
			if ( !CapRingRules.Moving( k, _phaseTime, Phase == CapRingPhase.Returning ) ) continue;
			var height = CapRingRules.Height( k, _phaseTime, Phase == CapRingPhase.Returning, Ori, Drop );
			foreach ( var p in Scene.GetAllComponents<PlayerController>() )
			{
				var go = p.GameObject.Root;
				var feet = WorldTransform.PointToLocal( p.WorldPosition );
				var head = WorldTransform.PointToLocal( p.WorldPosition + Vector3.Up * 70f );
				var away = feet.WithZ( 0 ).Length;
				if ( away < CapRingRules.InnerRadius - 14f || away > CapRingRules.OuterRadius + 14f ) continue;
				// felt just before the ring's own collision throws them, which would count as moving
				var margin = CapRingRules.HalfHeight + 6f;
				if ( height < MathF.Min( feet.z, head.z ) - margin || height > MathF.Max( feet.z, head.z ) + margin || !_touched.Add( go ) ) continue;
				if ( p.Velocity.Length < 1f ) CapCombat.Hurt( go, 1000f, GameObject, GameObject, p.WorldPosition, WorldPosition );
			}
		}
	}

	public async Task RingSequence( CapRingTransporter partner, bool master, int seq )
	{
		Phase = CapRingPhase.Rising;
		await Task.DelaySeconds( CapRingRules.TeleportAt );
		if ( seq != _sequence ) return;

		// The partner may have been removed meanwhile: then the rings just go home (ReadyChecks).
		if ( master && partner.IsValid() && partner.Phase == CapRingPhase.Rising ) BroadcastSwap( partner );

		await Task.DelaySeconds( 0.1f );
		if ( seq != _sequence ) return;
		Phase = CapRingPhase.Returning;
		await Task.DelaySeconds( CapRingRules.ReturnTime );
		if ( seq == _sequence ) Phase = CapRingPhase.Idle;
	}

	[Rpc.Broadcast( NetFlags.HostOnly )]
	public void BroadcastSwap( CapRingTransporter other )
	{
		if ( !other.IsValid() ) return;
		// CAP keeps world offsets (no rotation) between the two ring centres.
		var a = new Transform( TransportCentre );
		var b = new Transform( other.TransportCentre );
		CapFx.TransportFlash( a.Position );
		CapFx.TransportFlash( b.Position );
		Glow();
		other.Glow();
		// What the rings are built on stays: a ship and all, or a build they are welded to
		var mounts = new LinkedGameObjectBuilder();
		mounts.AddConnected( GameObject.Root );
		mounts.AddConnected( other.GameObject.Root );
		CapTransport.Swap( CapTransport.Movables( Scene, new Sphere( a.Position, CapRingRules.TransportRadius ) ).Where( go => !mounts.Objects.Contains( go ) ).ToList(), a,
			CapTransport.Movables( Scene, new Sphere( b.Position, CapRingRules.TransportRadius ) ).Where( go => !mounts.Objects.Contains( go ) ).ToList(), b );
	}

	// ---- Ring caller (weapon_ringcaller) --------------------------------------------------------

	/// <summary>
	/// weapon_ringcaller's FindRing: the free ring nearest to where the player aims (within 500), else the ring
	/// nearest to the player (within 500). Null when none.
	/// </summary>
	public static CapRingTransporter FindForCaller( Scene scene, Vector3 aimPoint, Vector3 callerPosition )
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
		BuildRings();
		if ( Networking.IsHost && Address == "" ) Address = RandomFreeAddress();
	}

	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost ) return;
		UsableSignal.Emit( this, !Busy );
		ActiveSignal.Emit( this, Phase != CapRingPhase.Idle || Lasering );
		if ( Phase != CapRingPhase.Idle && _shownPhase == Phase ) Crush();
	}

	/// <summary>Ori rings: how long they still glow (ring_ring ChangeMaterial).</summary>
	TimeUntil _glows;
	/// <summary>Public: scripts can't reach a private member of another object whose class derives from theirs.</summary>
	public void Glow() => _glows = 1f;

	protected override void OnUpdate() => AnimateRings();

	/// <summary>The rings' dial window (ring_panel.lua RingTransporterShowWindowCap), and this base's own address.</summary>
	public void OpenWindow( GameObject from )
	{
		var address = "";
		var others = FindAll( Scene ).Where( r => r != this && r.Address != "" ).OrderBy( r => r.WorldPosition.DistanceSquared( WorldPosition ) ).ToList();
		var window = CapWindow.Open( "Ring Transporter", from );
		window.Live( () => !IsValid ? "" : Unusable ? "Unusable" : Busy ? "In use" : $"These rings: {(Address == "" ? "no address" : Address)}" );
		if ( others.Count > 0 ) window.Pick( others.Select( r => $"{r.Address}    {r.WorldPosition.Distance( WorldPosition ):0} units away" ).ToList(), i => { address = others[i].IsValid() ? others[i].Address : ""; } );
		window.Text( "Dial", "", v => { address = v; }, () => address, () => { Dial( address ); } );
		if ( CapFind.OwnedBy( GameObject, Connection.Local ) ) window.Text( "Own address", Address, v => { RequestAddress( v ); } );
		window.AddCommand( "Dial", () => { Dial( address ); } );
		window.AddCommand( "Dial nearest", () => { Dial( "" ); } );
	}

	[Rpc.Host]
	public void RequestAddress( string address )
	{
		if ( CapFind.OwnedBy( GameObject, Rpc.Caller ) ) Address = address;
	}

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) =>
		Busy ? null : new IPressable.Tooltip( Address == "" ? "Rings" : $"Rings {Address}", "adjust", null );

	bool IPressable.CanPress( IPressable.Event e ) => !Busy;

	bool IPressable.Press( IPressable.Event e )
	{
		OpenWindow( GameObject );
		return true;
	}

	string RandomFreeAddress()
	{
		for ( var attempt = 0; attempt < 300; attempt++ )
		{
			var a = CapRingRules.RandomAddress( Game.Random );
			if ( !FindAll( Scene ).Any( r => r != this && r.Address == a ) ) return a;
		}
		return "";
	}

	// ---- Ring models and animation (local, NetworkMode.Never) ----------------------------
	readonly List<GameObject> _rings = new();
	CapRingPhase _shownPhase;
	TimeSince _phaseTime;
	bool _lit;

	// CAP's models (ring_base_*.lua RingModel / BaseModel): the Goa'uld base is a ring lying in the floor.
	public static string ModelPath( CapRingStyle style, bool cover ) => style switch
	{
		CapRingStyle.Ancient => cover ? "models/madman07/ancient_rings/cover.vmdl" : "models/madman07/ancient_rings/ring.vmdl",
		CapRingStyle.Ori => cover ? "models/boba_fett/rings/ori_base.vmdl" : "models/boba_fett/rings/ori_ring.vmdl",
		_ => "models/madman07/ancient_rings/ring.vmdl",
	};

	SkinnedModelRenderer _cover;

	void BuildRings()
	{
		if ( CapDeviceParts.HasModel( this ) ) return;
		var cover = CapDeviceParts.CapModel( GameObject, "cover", ModelPath( Style, true ), Vector3.Zero );
		if ( cover.Model.AnimationCount > 0 )
		{
			// ring_base Anim: the Ancient and the Ori ones sink while the rings are out
			_cover = cover.GameObject.Components.Create<SkinnedModelRenderer>();
			_cover.UseAnimGraph = false;
			_cover.Model = cover.Model;
			cover.Destroy();
		}
		for ( var k = 0; k < CapRingRules.RingCount; k++ )
		{
			var ring = Child( GameObject, $"ring{k + 1}", Vector3.Zero );
			CapDeviceParts.CapModel( ring, "model", ModelPath( Style, false ), Vector3.Zero, true );
			ring.Enabled = false;
			_rings.Add( ring );
		}
	}

	void AnimateRings()
	{
		if ( _shownPhase != Phase )
		{
			// ring_base DoRings / ReturnRings
			if ( Phase != CapRingPhase.Idle ) CapFx.Sound( Phase == CapRingPhase.Rising ? "tech/ring_transporter2.wav" : "tech/ring_transporter3.wav", WorldPosition );
			var isOut = Phase != CapRingPhase.Idle;
			if ( _cover.IsValid() && isOut != (_shownPhase != CapRingPhase.Idle) )
			{
				_cover.Sequence.Looping = false;
				_cover.Sequence.Name = isOut ? "down" : "up";
				_cover.Sequence.Time = 0;
			}
			_shownPhase = Phase;
			_phaseTime = 0;
		}
		for ( var k = 0; k < _rings.Count; k++ )
		{
			var h = Phase == CapRingPhase.Idle ? 0 : CapRingRules.Height( k, _phaseTime, Phase == CapRingPhase.Returning, Ori, Drop );
			_rings[k].Enabled = h > 2;
			_rings[k].LocalPosition = Vector3.Up * h;
		}
		var lit = Ori && !_glows;
		if ( lit == _lit ) return;
		_lit = lit;
		foreach ( var ring in _rings )
			foreach ( var r in ring.Components.GetAll<ModelRenderer>( FindMode.EverythingInSelfAndDescendants ) )
				r.MaterialOverride = lit ? Material.Load( "materials/boba_fett/rings/ori_ring_on.vmat" ) : null;
	}

	public static GameObject Child( GameObject parent, string name, Vector3 localPos )
	{
		var go = new GameObject( parent, true, name ) { NetworkMode = NetworkMode.Never, Flags = GameObjectFlags.NotSaved };
		go.LocalPosition = localPos;
		return go;
	}
}

[Title( "Rings (Goa'uld)" ), Icon( "adjust" )]
public class CapRingTransporterGoauld : CapRingTransporter { public CapRingTransporterGoauld() { Style = CapRingStyle.Goauld; } }

[Title( "Rings (Ancient)" ), Icon( "adjust" )]
public class CapRingTransporterAncient : CapRingTransporter { public CapRingTransporterAncient() { Style = CapRingStyle.Ancient; } }

[Title( "Rings (Ori)" ), Icon( "adjust" )]
public class CapRingTransporterOri : CapRingTransporter { public CapRingTransporterOri() { Style = CapRingStyle.Ori; } }
