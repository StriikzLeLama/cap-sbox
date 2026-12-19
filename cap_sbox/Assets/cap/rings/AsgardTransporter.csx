// Port of CAP's transporter, the Asgard transporter console (reference/cap_lua/lua/entities/transporter.lua).
// Ported: beam everything within 130 units of Origin to Destination (Send) or back (Retrieve), players only
// unless "Teleport Everything", the energy cost (distance / 5 per object, the first device on cap/power),
// the 5 s busy time, wire inputs Send / Retrieve and outputs Teleport Distance / Targets.
// Not ported: the player/GPS picking menu, jammers, util.IsInWorld checks. (The beam sound, column and flashes are ported.)

/// <summary>Asgard transporter console. Set Origin and Destination (C menu), then Send or Retrieve.</summary>
[Title( "Asgard Transporter" ), Icon( "settings_input_antenna" )]
public class AsgardTransporter : Component, Component.IPressable
{
	const float BeamRadius = 130f;

	/// <summary>Where Send takes from, in world space. Zero: in front of the console.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Group( "Transporter" )] public Vector3 Origin { get; set; }

	/// <summary>Where Send puts things, in world space.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Group( "Transporter" )] public Vector3 Destination { get; set; }

	/// <summary>Beam props too, not only players and NPCs.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Group( "Transporter" )] public bool TeleportEverything { get; set; }

	/// <summary>Wired energy source; without one, sources within 1000 units are used (see cap/power/README.md).</summary>
	[Property, SignalInput, Title( "Power" )] public EnergySource Power { get; set; }

	[Property, Group( "Transporter" )] public float BusyTime { get; set; } = 5f;

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog, Title( "Teleport Distance" )]
	public SignalOutput DistanceSignal { get; set; } = new();

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog, Title( "Targets at Origin" )]
	public SignalOutput OriginCountSignal { get; set; } = new();

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog, Title( "Targets at Destination" )]
	public SignalOutput DestinationCountSignal { get; set; } = new();

	[SignalInput( Id = nameof( Send ), Default = true ), Title( "Send" )]
	public void Send() => Beam( retrieve: false );

	[SignalInput( Id = nameof( Retrieve ) ), Title( "Retrieve" )]
	public void Retrieve() => Beam( retrieve: true );

	Vector3 From => Origin == Vector3.Zero ? WorldPosition + WorldRotation.Forward * 80 : Origin;

	TimeSince _sinceBeam = 999;

	public void Beam( bool retrieve )
	{
		if ( !Networking.IsHost ) { RequestBeam( retrieve ); return; }
		if ( _sinceBeam < BusyTime || Destination == Vector3.Zero ) return;

		var from = retrieve ? Destination : From;
		var to = retrieve ? From : Destination;
		var count = Targets( from ).Count;
		if ( count == 0 ) return;
		if ( !Energy.TryDraw( this, EnergyRules.AsgardBeamCost( from.Distance( to ), count ) ) ) return; // ponytail: CAP notifies "not enough energy"

		_sinceBeam = 0;
		BroadcastBeam( from, to );
	}

	[Rpc.Host]
	void RequestBeam( bool retrieve ) => Beam( retrieve );

	[Rpc.Broadcast( NetFlags.HostOnly )]
	void BroadcastBeam( Vector3 from, Vector3 to )
	{
		// transporter.lua: asgard_teleport/asgard_beamup at both ends; teleport_effect's white column and light.
		var sound = Game.Random.Int( 0, 1 ) == 0 ? "tech/asgard_teleport.mp3" : "tech/asgard_beamup.mp3";
		foreach ( var at in new[] { from, to } )
		{
			CapFx.Sound( sound, at );
			CapFx.Beam( at - Vector3.Up * 20, at + Vector3.Up * 140, new Color( 1f, 1f, 0.85f ), 40f, 0.8f );
			CapFx.TransportFlash( at + Vector3.Up * 40, 100f );
		}
		foreach ( var go in Targets( from ) ) Transport.Move( go, new Transform( from ), new Transform( to ) );
	}

	List<GameObject> Targets( Vector3 at ) => Transport.Movables( Scene, new Sphere( at, BeamRadius ) )
		.Where( go => go != GameObject && (TeleportEverything || go.Components.Get<PlayerController>( FindMode.EverythingInSelfAndDescendants ) is not null) )
		.ToList();

	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost ) return;
		DistanceSignal.Emit( this, Destination == Vector3.Zero ? 0 : From.Distance( Destination ) );
		OriginCountSignal.Emit( this, (float)Targets( From ).Count );
		DestinationCountSignal.Emit( this, Destination == Vector3.Zero ? 0 : (float)Targets( Destination ).Count );
	}

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) =>
		Destination == Vector3.Zero ? new IPressable.Tooltip( "Set a destination (C menu)", "settings_input_antenna", null )
		: new IPressable.Tooltip( "Beam to destination", "settings_input_antenna", null );

	bool IPressable.CanPress( IPressable.Event e ) => Destination != Vector3.Zero;

	bool IPressable.Press( IPressable.Event e )
	{
		Send();
		return true;
	}

	// ponytail: placeholder console from a dev box until the Asgard console model is converted.
	protected override void OnStart()
	{
		if ( DeviceParts.HasModel( this ) ) return;
		var model = Model.Load( "models/dev/box.vmdl" );
		var go = new GameObject( GameObject, true, "console" ) { NetworkMode = NetworkMode.Never, LocalPosition = new Vector3( 0, 0, 20 ) };
		var mr = go.Components.Create<ModelRenderer>();
		mr.Model = model;
		mr.Tint = new Color( 0.75f, 0.8f, 0.85f );
		go.LocalScale = new Vector3( 20, 30, 40 ) / model.Bounds.Size;
		go.Components.Create<BoxCollider>().Scale = model.Bounds.Size;
	}
}
