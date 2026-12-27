// Port of CAP's atlantis_transporter and atlantis_transporter_doors
// (reference/cap_lua/lua/entities/atlantis_transporter/, atlantis_transporter_doors.lua).
// Ported: name / group / private / local (unique names per group), the console's list of booths and the window that
// names the booth, dial by name or nearest, both booths closing their doors, swapping what is inside (rotated with the
// booths), the doors opening where somebody arrived and closing 3 s after they left, solid doors, the console folding
// out for whoever stands inside, Lock Doors and Lock Console, all of CAP's wire but the string outputs.
// The doors are part of the booth. Improvement: Use on the doors moves them (CAP needed a button or a wire).

/// <summary>An Atlantis transporter booth. Step in, press the console and pick another booth. Use outside names it.</summary>
[Title( "Atlantis Transporter" ), Icon( "meeting_room" )]
public class CapAtlantisTransporter : CapDevice, Component.IPressable
{
	// Interior, in local space: the booth opens towards +X; its doors are at x = 0.
	static readonly Vector3 InteriorCentre = new( -36, 0, 60 );
	static readonly Vector3 InteriorHalf = new( 34, 44, 60 );

	string _name = "";
	bool _started;

	/// <summary>The booth's name, unique within its group.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Group( "Transporter" ), Title( "Name" )]
	public string BoothName
	{
		get => _name;
		set
		{
			var v = (value ?? "").Trim();
			// A booth that is being loaded reads this before its group, and the other players get what the host has settled
			if ( _started && Networking.IsHost && v != "" && FindAll( Scene ).Any( t => t != this && t.Group == Group && t.BoothName == v ) ) return;
			_name = v;
		}
	}

	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Group( "Transporter" )] public string Group { get; set; } = "";

	/// <summary>Local booths only reach (and are reached from) their own group.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Group( "Transporter" )] public bool Local { get; set; }

	/// <summary>Private booths are skipped by "nearest" dials.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Group( "Transporter" )] public bool Private { get; set; }

	/// <summary>Where the Teleport signal sends to, and the last place picked at the console. Empty: the nearest booth.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Group( "Transporter" )] public string Destination { get; set; } = "";

	[Property, Sync( SyncFlags.FromHost ), ClientEditable, SignalInput, Group( "Transporter" ), Title( "Lock Doors" )]
	public bool DoorsLocked { get; set; }

	[Property, Sync( SyncFlags.FromHost ), ClientEditable, SignalInput, Group( "Transporter" ), Title( "Lock Console" )]
	public bool ConsoleLocked { get; set; }

	/// <summary>The console only works with the doors shut.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, SignalInput, Group( "Transporter" ), Title( "Should be closed" )]
	public bool OnlyClosed { get; set; }

	/// <summary>The doors stay shut after a transport.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, SignalInput, Group( "Transporter" ), Title( "Disable auto-open" )]
	public bool NoAutoOpen { get; set; }

	/// <summary>The doors stay open once the travellers have left.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, SignalInput, Group( "Transporter" ), Title( "Disable auto-close" )]
	public bool NoAutoClose { get; set; }

	[Sync( SyncFlags.FromHost )] public bool DoorsOpen { get; private set; } = true;
	[Sync( SyncFlags.FromHost )] public bool Busy { get; private set; }

	/// <summary>Host: the doors take 2 s and don't answer meanwhile (atlantis_transporter_doors Delay).</summary>
	TimeSince _moved = 10;
	/// <summary>Host: since nobody is inside, and whether the doors then close by themselves.</summary>
	TimeSince _empty;
	bool _closesAfter;
	bool DoorsMoving => _moved < 2f;

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool, Title( "Active" )]
	public SignalOutput ActiveSignal { get; set; } = new();

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool( Default = true ), Title( "Doors Opened" )]
	public SignalOutput DoorsSignal { get; set; } = new();

	[SignalInput( Id = nameof( TeleportInput ), Default = true ), Title( "Teleport" )]
	public void TeleportInput() => Teleport( Destination );

	[SignalInput( Id = nameof( ToggleDoorsInput ) ), Title( "Toggle Doors" )]
	public void ToggleDoorsInput() => SetDoors( !DoorsOpen );

	public static IEnumerable<CapAtlantisTransporter> FindAll( Scene scene ) => scene.GetAllComponents<CapAtlantisTransporter>();

	/// <summary>The booth <paramref name="name"/> reaches (FindTransporter): the named one in our group, or the nearest public one.</summary>
	public CapAtlantisTransporter FindTarget( string name ) => FindAll( Scene )
		.Where( t => t != this && CapRingRules.TransporterReaches( name, Group, Local, t.BoothName, t.Group, t.Local, t.Private ) )
		.OrderBy( t => t.WorldPosition.DistanceSquared( WorldPosition ) )
		.FirstOrDefault();

	public void SetDoors( bool open )
	{
		if ( !Networking.IsHost ) { RequestDoors( open ); return; }
		if ( Busy || DoorsMoving || open && DoorsLocked ) return;
		MoveDoors( open );
	}

	void MoveDoors( bool open )
	{
		if ( DoorsOpen != open ) _moved = 0;
		DoorsOpen = open;
		_closesAfter = false;
	}

	[Rpc.Host]
	void RequestDoors( bool open ) => SetDoors( open );

	/// <summary>Sends whatever is in this booth to <paramref name="name"/>'s, and brings back what is there.</summary>
	public void Teleport( string name )
	{
		if ( !Networking.IsHost ) { RequestTeleport( name ?? "" ); return; }
		if ( Busy || DoorsMoving || OnlyClosed && DoorsOpen ) return;
		var target = FindTarget( (name ?? "").Trim() );
		if ( !target.IsValid() || target.Busy || target.DoorsMoving )
		{
			CapFx.BroadcastSound( "button/ancient_button2.wav", WorldPosition, 0.8f, 0.6f ); // CAP: HL2's warning.wav
			return;
		}

		_ = RunTeleport( target );
	}

	/// <summary>From the console: it only answers those who are in the booth.</summary>
	[Rpc.Host]
	public void RequestPick( string name )
	{
		if ( ConsoleLocked || CapCombat.PlayerOfCaller( Scene ) is not { } p || !IsInside( p.WorldPosition ) ) return;
		Destination = name ?? "";
		Teleport( Destination );
	}

	[Rpc.Host]
	void RequestTeleport( string name ) => Teleport( name );

	async Task RunTeleport( CapAtlantisTransporter target )
	{
		// Doors shut first; it takes longer if they have to close (CAP: dly 1.3 or 2.2)
		var delay = DoorsOpen || target.DoorsOpen ? 2.2f : 1.3f;
		MoveDoors( false );
		target.MoveDoors( false );
		Busy = target.Busy = true;
		_partner = this; target._partner = this;

		await Task.DelaySeconds( delay );
		var sent = Inside();
		var received = target.IsValid() ? target.Inside() : new List<GameObject>();
		if ( target.IsValid() ) BroadcastSwap( target, sent, received );

		await Task.DelaySeconds( 1.6f );
		Busy = false;
		if ( !target.IsValid() ) { Welcome(); return; }
		target.Busy = false;
		// The travellers step out where they arrived (init.lua Fail: the doors stay shut if nobody came)
		if ( sent.Count > 0 ) target.Welcome();
		if ( received.Count > 0 ) Welcome();
	}

	/// <summary>Host: opens for whoever has just arrived, until they have left.</summary>
	void Welcome()
	{
		if ( DoorsLocked || NoAutoOpen ) return;
		MoveDoors( true );
		_closesAfter = !NoAutoClose;
		_empty = 0;
	}

	CapAtlantisTransporter _partner; // host: the booth running the current teleport

	protected override void OnDestroy()
	{
		// The booth running the sequence is gone: free the other end.
		if ( !Networking.IsHost ) return;
		foreach ( var t in FindAll( Scene ).Where( t => t != this && t._partner == this ) ) { t.Busy = false; t._partner = null; }
	}

	[Rpc.Broadcast( NetFlags.HostOnly )]
	void BroadcastSwap( CapAtlantisTransporter other, List<GameObject> sent, List<GameObject> received )
	{
		if ( !other.IsValid() ) return;
		// init.lua: transportcore at the booth's centre, 20 below (Atlantis size light)
		CapFx.TransportFlash( WorldTransform.PointToWorld( InteriorCentre ) - Vector3.Up * 20, 70f );
		CapFx.TransportFlash( other.WorldTransform.PointToWorld( InteriorCentre ) - Vector3.Up * 20, 70f );
		CapFx.Sound( "tech/atlantis_transport.wav", WorldPosition ); // init.lua ENT.Sound, both ends
		CapFx.Sound( "tech/atlantis_transport.wav", other.WorldPosition );
		CapTransport.Swap( sent, WorldTransform, received, other.WorldTransform );
	}

	/// <summary>What stands inside the booth (CAP: FindInBox over the booth).</summary>
	public List<GameObject> Inside()
	{
		var centre = WorldTransform.PointToWorld( InteriorCentre );
		return CapTransport.Movables( Scene, new Sphere( centre, InteriorHalf.Length ) )
			.Where( go => IsInside( go.WorldPosition ) )
			.ToList();
	}

	public bool IsInside( Vector3 worldPos )
	{
		var d = WorldTransform.PointToLocal( worldPos ) - InteriorCentre;
		return MathF.Abs( d.x ) <= InteriorHalf.x && MathF.Abs( d.y ) <= InteriorHalf.y && MathF.Abs( d.z ) <= InteriorHalf.z;
	}

	protected override void OnStart()
	{
		_started = true;
		_moved = 10;
		BuildPlaceholder();
		BuildBarrier();
		_console = Components.GetAll<SkinnedModelRenderer>( FindMode.EverythingInChildren ).FirstOrDefault( r => r.GameObject.Name == "model" );
		if ( Networking.IsHost && BoothName == "" ) Number();
	}

	void Number()
	{
		BoothName = "";
		for ( var n = 1; BoothName == ""; n++ ) BoothName = $"Transporter {n}"; // a taken name is refused
	}

	/// <summary>Host: a copy has the name of the booth it was made from: it takes another.</summary>
	public void OwnName()
	{
		if ( BoothName != "" && FindAll( Scene ).Any( t => t != this && t.Group == Group && t.BoothName == BoothName ) ) Number();
	}

	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost ) return;
		if ( DoorsLocked && DoorsOpen && !Busy && !DoorsMoving ) MoveDoors( false );
		if ( _looked > 0.2f )
		{
			_looked = 0;
			var here = Inside();
			if ( here.Count > 0 ) _empty = 0;
			Occupied = here.Any( go => CapTransport.IsPerson( go ) );
			if ( _closesAfter && _empty > 3f && DoorsOpen && !Busy ) MoveDoors( false );
		}
		ActiveSignal.Emit( this, Busy );
		DoorsSignal.Emit( this, DoorsOpen );
	}

	TimeSince _looked;
	/// <summary>Somebody is inside: the console folds out.</summary>
	[Sync( SyncFlags.FromHost )] public bool Occupied { get; private set; }

	SkinnedModelRenderer _console;
	bool _consoleOut;
	TimeSince _consoleMoved = 10;

	protected override void OnUpdate()
	{
		AnimateDoors();
		var ready = Occupied && !Busy && !ConsoleLocked && !(OnlyClosed && DoorsOpen);
		if ( !_console.IsValid() || ready == _consoleOut || _consoleMoved < 1f ) return;
		_consoleOut = ready;
		_consoleMoved = 0;
		_console.Sequence.Looping = false;
		_console.Sequence.Name = ready ? "open" : "close";
		_console.Sequence.Time = 0;
	}

	// ---- Use (init.lua Use, cl_init.lua) ------------------------------------------------------------

	// Inside: the console's list of booths. Outside: its name and options for the owner, the doors for the others.
	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e )
	{
		if ( Busy ) return null;
		if ( IsInside( e.Source.WorldPosition ) )
			return ConsoleLocked ? new IPressable.Tooltip( "Console locked", "lock", null )
				: OnlyClosed && DoorsOpen ? new IPressable.Tooltip( "Close the doors first", "door_sliding", null )
				: new IPressable.Tooltip( "Choose a destination", "meeting_room", null );
		return CapFind.OwnedBy( GameObject, Connection.Local ) ? new IPressable.Tooltip( BoothName, "meeting_room", "Name, group and doors" ) : DoorsTip();
	}

	public IPressable.Tooltip DoorsTip() => new IPressable.Tooltip( DoorsLocked ? "Doors locked" : DoorsOpen ? "Close doors" : "Open doors", "door_sliding", null );

	bool IPressable.CanPress( IPressable.Event e ) => !Busy;

	bool IPressable.Press( IPressable.Event e )
	{
		if ( IsInside( e.Source.WorldPosition ) )
		{
			if ( !ConsoleLocked && !(OnlyClosed && DoorsOpen) ) OpenConsole();
		}
		else if ( OpenSettings( "Atlantis Transporter" ) is { } window && window.IsValid() ) window.AddCommand( DoorsOpen ? "Close the doors" : "Open the doors", () => { SetDoors( !DoorsOpen ); } );
		else SetDoors( !DoorsOpen );
		return true;
	}

	public override void Settings( CapSettings s )
	{
		s.Word( "Name", BoothName, v => { BoothName = v; } );
		s.Word( "Group", Group, v => { Group = v.Trim(); } );
		s.Flag( "Private: not in the lists of the other booths", Private, v => { Private = v; } );
		s.Flag( "Local: only for its own group", Local, v => { Local = v; } );
		s.Flag( "Lock the doors", DoorsLocked, v => { DoorsLocked = v; } );
		s.Flag( "Lock the console", ConsoleLocked, v => { ConsoleLocked = v; } );
		s.Flag( "The console needs the doors closed", OnlyClosed, v => { OnlyClosed = v; } );
		s.Flag( "Doors stay shut after a transport", NoAutoOpen, v => { NoAutoOpen = v; } );
		s.Flag( "Doors stay open behind the travellers", NoAutoClose, v => { NoAutoClose = v; } );
	}

	/// <summary>The booths the console lists: public ones that it reaches (cl_init.lua UpdateList).</summary>
	public List<CapAtlantisTransporter> Listed() => FindAll( Scene )
		.Where( t => t != this && t.BoothName != "" && !t.Private && CapRingRules.TransporterReaches( t.BoothName, Group, Local, t.BoothName, t.Group, t.Local, false ) )
		.OrderBy( t => t.BoothName ).ToList();

	void OpenConsole()
	{
		var booths = new List<CapAtlantisTransporter>();
		var name = "";
		var window = CapWindow.Open( "Choose a destination", GameObject );
		window.Lists( new List<string> { $"From {BoothName}" }, _ =>
		{
			if ( !IsValid ) return new List<string>();
			booths = Listed();
			return booths.Select( t => $"{t.BoothName}{(t.Group == "" ? "" : $"  [{t.Group}]")}   {t.WorldPosition.Distance( WorldPosition ):0} units" ).ToList();
		}, ( _, line ) => { if ( booths[line].IsValid() ) name = booths[line].BoothName; } );
		window.Text( "Destination", "", v => { name = v; }, () => name, () => { RequestPick( name ); } );
		window.AddCommand( "Nearest", () => { RequestPick( "" ); } );
		window.AddCommand( "Teleport", () => { if ( name != "" ) RequestPick( name ); } );
	}

	GameObject _barrier;

	/// <summary>The shut doors are solid (SetNotSolid), and Use on them opens them.</summary>
	void BuildBarrier()
	{
		_barrier = new GameObject( GameObject, true, "barrier" ) { NetworkMode = NetworkMode.Never, Flags = GameObjectFlags.NotSaved, LocalPosition = new Vector3( 0, 0, 66 ) };
		_barrier.Components.Create<BoxCollider>().Scale = new Vector3( 7, 100, 132 );
		_barrier.Components.Create<CapBoothDoors>().Booth = this;
		_barrier.Enabled = !DoorsOpen;
	}

	// ---- Placeholder booth and doors (local) ----------------------------------------------------

	// ponytail: placeholder booth from dev boxes until the transporter model is converted.
	GameObject _doorLeft, _doorRight;
	float _doorOpen = 1;

	// atlantis_transporter_doors: two halves of atl_door2_part, turned 90° and 270°. CAP plays the model's "open" and clips
	// off what sticks out of the booth; here each half slides into its wall and is squeezed there.
	readonly List<ModelRenderer> _doors = new();
	const float DoorWidth = 50f, WallEnd = 62f;
	bool? _doorsShownOpen;

	void BuildDoors()
	{
		foreach ( var yaw in new[] { 90f, 270f } )
		{
			var go = new GameObject( GameObject, true, "door" ) { NetworkMode = NetworkMode.Never, Flags = GameObjectFlags.NotSaved };
			go.LocalPosition = new Vector3( -0.5f, 1f, -3f );
			go.LocalRotation = Rotation.FromYaw( yaw ) * CapDeviceParts.ModelToSource;
			var r = go.Components.Create<ModelRenderer>();
			r.Model = Model.Load( "models/madman07/doors/atl_door2_part.vmdl" );
			_doors.Add( r );
		}
	}

	void BuildPlaceholder()
	{
		if ( CapDeviceParts.HasModel( this ) ) { BuildDoors(); return; }
		var wall = new Color( 0.55f, 0.6f, 0.65f );
		var c = InteriorCentre;
		var h = InteriorHalf;
		Part( "floor", new Vector3( c.x, 0, 1 ), new Vector3( h.x * 2, h.y * 2 + 8, 2 ), wall );
		Part( "roof", new Vector3( c.x, 0, h.z * 2 + 1 ), new Vector3( h.x * 2, h.y * 2 + 8, 2 ), wall );
		Part( "back", new Vector3( c.x - h.x - 2, 0, c.z ), new Vector3( 4, h.y * 2 + 8, h.z * 2 ), new Color( 0.3f, 0.5f, 0.7f ) );
		Part( "left", new Vector3( c.x, h.y + 2, c.z ), new Vector3( h.x * 2, 4, h.z * 2 ), wall );
		Part( "right", new Vector3( c.x, -h.y - 2, c.z ), new Vector3( h.x * 2, 4, h.z * 2 ), wall );
		_doorLeft = Part( "door_left", Vector3.Zero, new Vector3( 3, h.y, h.z * 2 ), new Color( 0.7f, 0.65f, 0.5f ) );
		_doorRight = Part( "door_right", Vector3.Zero, new Vector3( 3, h.y, h.z * 2 ), new Color( 0.7f, 0.65f, 0.5f ) );
		AnimateDoors();
	}

	void AnimateDoors()
	{
		if ( _doors.Count > 0 && _doorsShownOpen != DoorsOpen )
		{
			var first = _doorsShownOpen is null;
			_doorsShownOpen = DoorsOpen;
			if ( !first ) CapFx.Sound( DoorsOpen ? "door/atlantis_door_open.wav" : "door/atlantis_door_close.wav", WorldPosition );
		}
		if ( _barrier.IsValid() ) _barrier.Enabled = !DoorsOpen;
		_doorOpen = _doorOpen.Approach( DoorsOpen ? 1 : 0, Time.Delta / 0.8f ); // CAP door animation ~0.8 s
		foreach ( var d in _doors )
		{
			var from = _doorOpen * DoorWidth;
			d.GameObject.Enabled = _doorOpen < 1f;
			d.LocalPosition = new Vector3( -0.5f, 1f, -3f ) + d.LocalRotation * Vector3.Left * from;
			d.LocalScale = new Vector3( 1f, (MathF.Min( from + DoorWidth, WallEnd ) - from) / DoorWidth, 1f );
		}
		if ( !_doorLeft.IsValid() ) return;
		var half = InteriorHalf.y / 2;
		var slide = half + _doorOpen * InteriorHalf.y;
		_doorLeft.LocalPosition = new Vector3( 1, slide, InteriorCentre.z );
		_doorRight.LocalPosition = new Vector3( 1, -slide, InteriorCentre.z );
	}

	public GameObject Part( string name, Vector3 pos, Vector3 size, Color tint )
	{
		var model = Model.Load( "models/dev/box.vmdl" );
		var go = new GameObject( GameObject, true, name ) { NetworkMode = NetworkMode.Never, Flags = GameObjectFlags.NotSaved, LocalPosition = pos };
		var mr = go.Components.Create<ModelRenderer>();
		mr.Model = model;
		mr.Tint = tint;
		go.LocalScale = size / model.Bounds.Size;
		go.Components.Create<BoxCollider>().Scale = model.Bounds.Size;
		return go;
	}
}

/// <summary>The shut doors of a booth: Use opens them, from either side. Local.</summary>
[Hide]
public sealed class CapBoothDoors : Component, Component.IPressable
{
	public CapAtlantisTransporter Booth { get; set; }

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) => !Booth.IsValid() || Booth.Busy ? null : Booth.DoorsTip();
	bool IPressable.CanPress( IPressable.Event e ) => Booth.IsValid() && !Booth.Busy && !Booth.DoorsLocked;
	bool IPressable.Press( IPressable.Event e )
	{
		Booth.SetDoors( !Booth.DoorsOpen );
		return true;
	}
}
