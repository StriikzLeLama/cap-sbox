// Port of CAP's atlantis_transporter and atlantis_transporter_doors
// (reference/cap_lua/lua/entities/atlantis_transporter/, atlantis_transporter_doors.lua).
// Ported: name / group / private (unique names per group), dial by name or nearest, both booths closing
// their doors, swapping what is inside (rotated with the booths), the target's doors opening again,
// Lock Doors, wire Teleport / Toggle Doors / Active / Doors Opened. The doors are part of the booth.
// Not ported: the destination menu (type it in the C menu, "Destination"), auto-close timers, console animation.

/// <summary>An Atlantis transporter booth. Step in, press the console wall, and you are in the booth named <see cref="Destination"/>.</summary>
[Title( "Atlantis Transporter" ), Icon( "meeting_room" )]
public class AtlantisTransporter : Component, Component.IPressable
{
	// Interior, in local space: the booth opens towards +X; its doors are at x = 0.
	static readonly Vector3 InteriorCentre = new( -36, 0, 60 );
	static readonly Vector3 InteriorHalf = new( 34, 44, 60 );

	string _name = "";

	/// <summary>The booth's name, unique within its group.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Group( "Transporter" ), Title( "Name" )]
	public string BoothName
	{
		get => _name;
		set
		{
			var v = (value ?? "").Trim();
			if ( v != "" && Scene is not null && FindAll( Scene ).Any( t => t != this && t.Group == Group && t.BoothName == v ) ) return;
			_name = v;
		}
	}

	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Group( "Transporter" )] public string Group { get; set; } = "";

	/// <summary>Local booths only reach (and are reached from) their own group.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Group( "Transporter" )] public bool Local { get; set; }

	/// <summary>Private booths are skipped by "nearest" dials.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Group( "Transporter" )] public bool Private { get; set; }

	/// <summary>Where pressing the console (or the Teleport signal) sends you. Empty: the nearest booth.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Group( "Transporter" )] public string Destination { get; set; } = "";

	[Property, Sync( SyncFlags.FromHost ), ClientEditable, SignalInput, Group( "Transporter" ), Title( "Lock Doors" )]
	public bool DoorsLocked { get; set; }

	[Sync( SyncFlags.FromHost )] public bool DoorsOpen { get; private set; } = true;
	[Sync( SyncFlags.FromHost )] public bool Busy { get; private set; }

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool, Title( "Active" )]
	public SignalOutput ActiveSignal { get; set; } = new();

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool( Default = true ), Title( "Doors Opened" )]
	public SignalOutput DoorsSignal { get; set; } = new();

	[SignalInput( Id = nameof( TeleportInput ), Default = true ), Title( "Teleport" )]
	public void TeleportInput() => Teleport( Destination );

	[SignalInput( Id = nameof( ToggleDoorsInput ) ), Title( "Toggle Doors" )]
	public void ToggleDoorsInput() => SetDoors( !DoorsOpen );

	public static IEnumerable<AtlantisTransporter> FindAll( Scene scene ) => scene.GetAllComponents<AtlantisTransporter>();

	/// <summary>The booth <paramref name="name"/> reaches (FindTransporter): the named one in our group, or the nearest public one.</summary>
	public AtlantisTransporter FindTarget( string name ) => FindAll( Scene )
		.Where( t => t != this && RingRules.TransporterReaches( name, Group, Local, t.BoothName, t.Group, t.Local, t.Private ) )
		.OrderBy( t => t.WorldPosition.DistanceSquared( WorldPosition ) )
		.FirstOrDefault();

	public void SetDoors( bool open )
	{
		if ( !Networking.IsHost ) { RequestDoors( open ); return; }
		if ( Busy || open && DoorsLocked ) return;
		DoorsOpen = open;
	}

	[Rpc.Host]
	void RequestDoors( bool open ) => SetDoors( open );

	/// <summary>Sends whatever is in this booth to <paramref name="name"/>'s, and brings back what is there.</summary>
	public void Teleport( string name )
	{
		if ( !Networking.IsHost ) { RequestTeleport( name ?? "" ); return; }
		if ( Busy ) return;
		var target = FindTarget( (name ?? "").Trim() );
		if ( !target.IsValid() || target.Busy ) return; // ponytail: CAP plays common/warning.wav

		_ = RunTeleport( target );
	}

	[Rpc.Host]
	void RequestTeleport( string name ) => Teleport( name );

	async Task RunTeleport( AtlantisTransporter target )
	{
		// Doors shut first; it takes longer if they have to close (CAP: dly 1.3 or 2.2)
		var delay = DoorsOpen || target.DoorsOpen ? 2.2f : 1.3f;
		DoorsOpen = target.DoorsOpen = false;
		Busy = target.Busy = true;
		_partner = this; target._partner = this;

		await Task.DelaySeconds( delay );
		if ( target.IsValid() ) BroadcastSwap( target );

		await Task.DelaySeconds( 1.6f );
		Busy = false;
		if ( target.IsValid() )
		{
			target.Busy = false;
			if ( !target.DoorsLocked ) target.DoorsOpen = true; // the traveller steps out at the other end
		}
	}

	AtlantisTransporter _partner; // host: the booth running the current teleport

	protected override void OnDestroy()
	{
		// The booth running the sequence is gone: free the other end.
		if ( !Networking.IsHost ) return;
		foreach ( var t in FindAll( Scene ).Where( t => t != this && t._partner == this ) ) { t.Busy = false; t._partner = null; }
	}

	[Rpc.Broadcast( NetFlags.HostOnly )]
	void BroadcastSwap( AtlantisTransporter other )
	{
		if ( !other.IsValid() ) return;
		// init.lua: transportcore at the booth's centre, 20 below (Atlantis size light)
		CapFx.TransportFlash( WorldTransform.PointToWorld( InteriorCentre ) - Vector3.Up * 20, 70f );
		CapFx.TransportFlash( other.WorldTransform.PointToWorld( InteriorCentre ) - Vector3.Up * 20, 70f );
		CapFx.Sound( "tech/atlantis_transport.wav", WorldPosition ); // init.lua ENT.Sound, both ends
		CapFx.Sound( "tech/atlantis_transport.wav", other.WorldPosition );
		Transport.Swap( Inside(), WorldTransform, other.Inside(), other.WorldTransform );
	}

	/// <summary>What stands inside the booth (CAP: FindInBox over the booth).</summary>
	public List<GameObject> Inside()
	{
		var centre = WorldTransform.PointToWorld( InteriorCentre );
		return Transport.Movables( Scene, new Sphere( centre, InteriorHalf.Length ) )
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
		BuildPlaceholder();
		if ( Networking.IsHost && BoothName == "" ) BoothName = $"Transporter {FindAll( Scene ).Count()}";
	}

	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost ) return;
		if ( DoorsLocked && DoorsOpen && !Busy ) DoorsOpen = false;
		ActiveSignal.Emit( this, Busy );
		DoorsSignal.Emit( this, DoorsOpen );
	}

	protected override void OnUpdate() => AnimateDoors();

	// Press inside: teleport to Destination. Press outside: open/close the doors.
	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e )
	{
		if ( Busy ) return null;
		if ( IsInside( e.Source.WorldPosition ) )
			return new IPressable.Tooltip( Destination == "" ? "Go to nearest transporter" : $"Go to {Destination}", "meeting_room", null );
		return new IPressable.Tooltip( DoorsOpen ? "Close doors" : "Open doors", "door_sliding", null );
	}

	bool IPressable.CanPress( IPressable.Event e ) => !Busy;

	bool IPressable.Press( IPressable.Event e )
	{
		if ( IsInside( e.Source.WorldPosition ) ) Teleport( Destination );
		else SetDoors( !DoorsOpen );
		return true;
	}

	// ---- Placeholder booth and doors (local) ----------------------------------------------------

	// ponytail: placeholder booth from dev boxes until the transporter model is converted.
	GameObject _doorLeft, _doorRight;
	float _doorOpen = 1;

	// atlantis_transporter_doors: two halves of atl_door2_part, turned 90° and 270°, playing "open" / "close".
	readonly List<SkinnedModelRenderer> _doors = new();
	bool? _doorsShownOpen;

	void BuildDoors()
	{
		foreach ( var yaw in new[] { 90f, 270f } )
		{
			var go = new GameObject( GameObject, true, "door" ) { NetworkMode = NetworkMode.Never };
			go.LocalPosition = new Vector3( -0.5f, 1f, -3f );
			go.LocalRotation = Rotation.FromYaw( yaw ) * DeviceParts.ModelToSource;
			var r = go.Components.Create<SkinnedModelRenderer>();
			r.UseAnimGraph = false;
			r.Model = Model.Load( "models/madman07/doors/atl_door2_part.vmdl" );
			_doors.Add( r );
		}
	}

	void BuildPlaceholder()
	{
		if ( DeviceParts.HasModel( this ) ) { BuildDoors(); return; }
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
			foreach ( var d in _doors )
			{
				d.Sequence.Looping = false;
				d.Sequence.Name = DoorsOpen ? "open" : "close";
			}
			if ( !first ) CapFx.Sound( DoorsOpen ? "door/atlantis_door_open.wav" : "door/atlantis_door_close.wav", WorldPosition );
			// ponytail: no door collider (a ModelCollider keeps the rest pose, not the animation): closed doors don't block.
		}
		if ( !_doorLeft.IsValid() ) return;
		_doorOpen = _doorOpen.Approach( DoorsOpen ? 1 : 0, Time.Delta / 0.8f ); // CAP door animation ~0.8 s
		var half = InteriorHalf.y / 2;
		var slide = half + _doorOpen * InteriorHalf.y;
		_doorLeft.LocalPosition = new Vector3( 1, slide, InteriorCentre.z );
		_doorRight.LocalPosition = new Vector3( 1, -slide, InteriorCentre.z );
	}

	public GameObject Part( string name, Vector3 pos, Vector3 size, Color tint )
	{
		var model = Model.Load( "models/dev/box.vmdl" );
		var go = new GameObject( GameObject, true, name ) { NetworkMode = NetworkMode.Never, LocalPosition = pos };
		var mr = go.Components.Create<ModelRenderer>();
		mr.Model = model;
		mr.Tint = tint;
		go.LocalScale = size / model.Bounds.Size;
		go.Components.Create<BoxCollider>().Scale = model.Bounds.Size;
		return go;
	}
}
