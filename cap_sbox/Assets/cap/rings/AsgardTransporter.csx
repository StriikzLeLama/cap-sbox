// Port of CAP's transporter, the Asgard transporter console (reference/cap_lua/lua/entities/transporter.lua).
// Ported: beam everything within 130 units of Origin to Destination (Send) or back (Retrieve), players only
// unless "Teleport Everything", the energy cost (distance / 5 per object, the first device on cap/power),
// the 5 s busy time, jammers at either end, the window that picks who or where at both ends, the 0.8 s dissolve,
// wire inputs Send / Retrieve and outputs Teleport Distance / Targets.
// CAP's third list held Wire's GPS receivers, which Sandbox doesn't have: gates, rings, booths and consoles instead.
// Not ported: util.IsInWorld checks.

/// <summary>Asgard transporter console: Use opens the window that picks who goes where. The Send and Retrieve signals do
/// the last beaming again, or go by Origin and Destination when these are set.</summary>
[Title( "Asgard Transporter" ), Icon( "settings_input_antenna" )]
public class CapAsgardTransporter : Component, Component.IPressable
{
	const float BeamRadius = 130f;

	/// <summary>Where the Send signal takes from, in world space. Zero: the last target picked, else in front of the console.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Group( "Transporter" )] public Vector3 Origin { get; set; }

	/// <summary>Where the Send signal puts things, in world space. Zero: the last destination picked.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Group( "Transporter" )] public Vector3 Destination { get; set; }

	/// <summary>Beam props too, not only players and NPCs.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Group( "Transporter" )] public bool TeleportEverything { get; set; }

	/// <summary>Wired energy source; without one, sources within 1000 units are used (see cap/power/README.md).</summary>
	[Property, SignalInput, Title( "Power" )] public CapEnergySource Power { get; set; }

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

	/// <summary>What was last picked in the window, for the signals.</summary>
	[Sync( SyncFlags.FromHost )] public GameObject LastTarget { get; private set; }
	[Sync( SyncFlags.FromHost )] public GameObject LastGoal { get; private set; }

	/// <summary>The spot in front of the console.</summary>
	Vector3 Pad => WorldPosition + WorldRotation.Forward * 80;
	Vector3 From => Origin != Vector3.Zero ? Origin : LastTarget.IsValid() ? Spot( LastTarget ) : Pad;
	/// <summary>Zero for nowhere.</summary>
	Vector3 To => Destination != Vector3.Zero ? Destination : LastGoal.IsValid() ? Spot( LastGoal ) : Vector3.Zero;

	TimeSince _sinceBeam = 999;

	public void Beam( bool retrieve )
	{
		if ( !Networking.IsHost ) { RequestBeam( retrieve ); return; }
		if ( To == Vector3.Zero ) return;
		if ( retrieve ) Beam( To, From, null, null );
		else Beam( From, To, null, null );
	}

	/// <summary>Host: beams what is around one point to another, and tells <paramref name="who"/> how it went.</summary>
	void Beam( Vector3 from, Vector3 to, GameObject beacon, Connection who )
	{
		if ( _sinceBeam < BusyTime ) { Tell( who, "The Asgard transporter is busy", false ); return; }
		if ( CapJammingDevice.IsJammed( Scene, from ) || CapJammingDevice.IsJammed( Scene, to ) ) { Tell( who, "A jamming device blocks the transporter", false ); return; }
		var targets = Targets( from );
		if ( beacon.IsValid() ) targets.Remove( beacon.Root ); // a place stays where it is
		if ( targets.Count == 0 ) { Tell( who, "There is nothing to beam there", false ); return; }
		if ( !CapEnergy.TryDraw( this, CapEnergyRules.AsgardBeamCost( from.Distance( to ), targets.Count ) ) ) { Tell( who, "Not enough energy", false ); return; }

		_sinceBeam = 0;
		Tell( who, "Transport done", true );
		BroadcastBeam( from, to, targets );
	}

	static void Tell( Connection who, string text, bool good )
	{
		if ( who is not null ) Sandbox.UI.Notices.SendNotice( who, good ? "check" : "error", good ? Color.Green : Color.Red, text, 4f );
	}

	/// <summary>From the window: beam what is around <paramref name="target"/> to <paramref name="goal"/>.</summary>
	[Rpc.Host]
	public void RequestBeam( GameObject target, GameObject goal, bool everything, bool retrieve )
	{
		if ( !target.IsValid() || !goal.IsValid() ) return;
		TeleportEverything = everything;
		LastTarget = target;
		LastGoal = goal;
		if ( retrieve ) Beam( Spot( goal ), Spot( target ), IsPlace( goal ) ? goal : null, Rpc.Caller );
		else Beam( Spot( target ), Spot( goal ), IsPlace( target ) ? target : null, Rpc.Caller );
	}

	[Rpc.Host]
	void RequestBeam( bool retrieve ) => Beam( retrieve );

	[Rpc.Broadcast( NetFlags.HostOnly )]
	void BroadcastBeam( Vector3 from, Vector3 to, List<GameObject> targets )
	{
		// transporter.lua: asgard_teleport/asgard_beamup at both ends, and teleport_effect on each thing
		var sound = Game.Random.Int( 0, 1 ) == 0 ? "tech/asgard_teleport.mp3" : "tech/asgard_beamup.mp3";
		CapFx.Sound( sound, from );
		CapFx.Sound( sound, to );
		foreach ( var go in targets ) if ( go.IsValid() ) CapAsgardBeam.Take( go, to - from );
	}

	List<GameObject> Targets( Vector3 at ) => CapTransport.Movables( Scene, new Sphere( at, BeamRadius ) )
		.Where( go => go != GameObject.Root && (TeleportEverything || CapTransport.IsPerson( go ) && go.Components.Get<CapFlightVehicle>() is null) )
		.ToList();

	// ---- The window (transporter.lua CAP.AsgardTransporter) -----------------------------------------

	static bool IsPlace( GameObject go ) => go.Components.Get<PlayerController>( FindMode.EverythingInSelfAndDescendants ) is null && CapTransport.Npc( go ) is null;

	/// <summary>Where beaming to or from <paramref name="go"/> happens: in front of a gate or a console, else on it.</summary>
	static Vector3 Spot( GameObject go )
	{
		if ( go.Components.Get<CapAsgardTransporter>() is { } console ) return console.Pad;
		if ( go.Components.Get<CapStargate>() is { } gate ) return gate.WorldPosition + gate.WorldRotation.Forward * (gate.Radius * 0.5f + 60f);
		if ( go.Components.Get<CapAtlantisTransporter>() is { } booth ) return booth.WorldTransform.PointToWorld( new Vector3( -36, 0, 4 ) );
		return go.WorldPosition;
	}

	static string NameOf( Player p ) => p.Network.Owner?.DisplayName ?? "Player";

	static readonly List<string> Kinds = new() { "Players", "NPCs", "Places" };

	/// <summary>Everyone or everywhere of a kind, the nearest first, with their names.</summary>
	List<GameObject> Find( int kind, List<string> names )
	{
		var found = new List<GameObject>();
		void Add( GameObject go, string name )
		{
			found.Add( go );
			names.Add( name );
		}
		string Far( GameObject go ) => $"{go.WorldPosition.Distance( WorldPosition ):0} units away";
		if ( kind == 0 )
			foreach ( var p in Scene.GetAllComponents<Player>().OrderBy( p => NameOf( p ) ) ) Add( p.GameObject, NameOf( p ) );
		else if ( kind == 1 )
			foreach ( var n in Scene.GetAllComponents<Sandbox.Npcs.BaseNpc>().OrderBy( n => n.WorldPosition.DistanceSquared( WorldPosition ) ) ) Add( n.GameObject, $"{n.GameObject.Root.Name}, {Far( n.GameObject )}" );
		if ( kind != 2 ) return found;

		Add( GameObject, "In front of this console" );
		foreach ( var g in CapStargate.FindAll( Scene ).Where( g => !g.Private ).OrderBy( g => g.WorldPosition.DistanceSquared( WorldPosition ) ) ) Add( g.GameObject, $"Stargate {(g.GateName != "" ? g.GateName : g.Address)}, {Far( g.GameObject )}" );
		foreach ( var r in CapRingTransporter.FindAll( Scene ).OrderBy( r => r.WorldPosition.DistanceSquared( WorldPosition ) ) ) Add( r.GameObject, $"Rings {r.Address}, {Far( r.GameObject )}" );
		foreach ( var b in CapAtlantisTransporter.FindAll( Scene ).Where( b => !b.Private ).OrderBy( b => b.WorldPosition.DistanceSquared( WorldPosition ) ) ) Add( b.GameObject, $"{b.BoothName}, {Far( b.GameObject )}" );
		foreach ( var t in Scene.GetAllComponents<CapAsgardTransporter>().Where( t => t != this ).OrderBy( t => t.WorldPosition.DistanceSquared( WorldPosition ) ) ) Add( t.GameObject, $"Asgard console, {Far( t.GameObject )}" );
		return found;
	}

	/// <summary>The kinds shown on this machine last time (CAP's ent.SaveTable).</summary>
	readonly int[] _kinds = { 0, 2 };

	void OpenWindow()
	{
		var found = new List<GameObject>[] { new(), new() };
		var picked = new GameObject[2];
		var everything = TeleportEverything;
		var window = CapWindow.Open( "Asgard Transporter", GameObject );
		window.Choice( "Target", Kinds, _kinds[0], v => { _kinds[0] = v; } );
		window.Choice( "Destination", Kinds, _kinds[1], v => { _kinds[1] = v; } );
		window.Lists( new List<string> { "Target", "Destination" }, list =>
		{
			var names = new List<string>();
			found[list] = Find( _kinds[list], names );
			return names;
		}, ( list, line ) => { picked[list] = found[list][line]; } );
		window.Check( "Everything around, not only people", everything, v => { everything = v; } );
		window.Live( () => !IsValid ? "" : _busyHere ? "Transporting..." : picked[0].IsValid() && picked[1].IsValid()
			? $"{Spot( picked[0] ).Distance( Spot( picked[1] ) ):0} units" : "Pick a target and a destination" );
		void Go( bool retrieve )
		{
			if ( !picked[0].IsValid() || !picked[1].IsValid() ) return;
			_beamedHere = 0;
			RequestBeam( picked[0], picked[1], everything, retrieve );
		}
		window.AddCommand( "Retrieve", () => { Go( true ); }, true );
		window.AddCommand( "Send", () => { Go( false ); }, true );
	}

	TimeSince _beamedHere = 999;
	bool _busyHere => _beamedHere < BusyTime;

	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost ) return;
		if ( _counted < 0.5f ) return;
		_counted = 0;
		var to = To;
		DistanceSignal.Emit( this, to == Vector3.Zero ? 0 : From.Distance( to ) );
		OriginCountSignal.Emit( this, (float)Targets( From ).Count );
		DestinationCountSignal.Emit( this, to == Vector3.Zero ? 0 : (float)Targets( to ).Count );
	}

	TimeSince _counted;

	[SignalInput( Id = nameof( DisableUseInput ) ), Title( "Disable Use" )]
	public void DisableUseInput( bool off ) { if ( Networking.IsHost ) DisableUse = off; }
	[SignalInput( Id = nameof( EverythingInput ) ), Title( "Teleport Everything" )]
	public void EverythingInput( bool on ) { if ( Networking.IsHost ) TeleportEverything = on; }
	[Sync( SyncFlags.FromHost )] public bool DisableUse { get; private set; }

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) => DisableUse ? null : new IPressable.Tooltip( "Asgard Transporter", "settings_input_antenna", null );

	bool IPressable.CanPress( IPressable.Event e ) => !DisableUse;

	bool IPressable.Press( IPressable.Event e )
	{
		OpenWindow();
		return true;
	}

	// ponytail: placeholder console from a dev box until the Asgard console model is converted.
	protected override void OnStart()
	{
		if ( CapDeviceParts.HasModel( this ) ) return;
		var model = Model.Load( "models/dev/box.vmdl" );
		var go = new GameObject( GameObject, true, "console" ) { NetworkMode = NetworkMode.Never, Flags = GameObjectFlags.NotSaved, LocalPosition = new Vector3( 0, 0, 20 ) };
		var mr = go.Components.Create<ModelRenderer>();
		mr.Model = model;
		mr.Tint = new Color( 0.75f, 0.8f, 0.85f );
		go.LocalScale = new Vector3( 20, 30, 40 ) / model.Bounds.Size;
		go.Components.Create<BoxCollider>().Scale = model.Bounds.Size;
	}
}

/// <summary>
/// teleport_effect.lua on one thing: in 0.8 s its image, drawn out to four times its height, narrows to nothing while it
/// rises, and another comes down and fills out where it will be, both in a column of white beams; then it is moved there.
/// Every machine runs it; its owner moves it. Local.
/// </summary>
[Hide]
public sealed class CapAsgardBeam : Component
{
	const float LifeTime = 0.8f, Rise = 150f;
	public GameObject Go { get; set; }
	public Vector3 Way { get; set; }

	TimeSince _age;
	TimeSince _streak;
	GameObject _leaving, _coming;
	bool _dazzled;

	public static void Take( GameObject go, Vector3 way )
	{
		var fx = new GameObject( true, "cap_fx_asgard" ) { NetworkMode = NetworkMode.Never, Flags = GameObjectFlags.NotSaved, WorldPosition = go.WorldPosition };
		var beam = fx.Components.Create<CapAsgardBeam>();
		beam.Go = go;
		beam.Way = way;
	}

	protected override void OnStart()
	{
		_age = 0;
		_streak = 1;
		if ( !Go.IsValid() ) return;
		_leaving = Image();
		_coming = Image();
		foreach ( var at in new[] { Go.WorldPosition, Go.WorldPosition + Way } )
		{
			CapFx.Beam( at, at + Vector3.Up * Rise, Color.White, 3.5f, LifeTime );
			var lamp = new GameObject( GameObject, true, "light" ) { WorldPosition = at + Vector3.Up * 60f };
			var light = lamp.Components.Create<PointLight>();
			light.LightColor = Color.White * 1.5f;
			light.Radius = 200f;
		}
	}

	/// <summary>A likeness of it to draw out and move.</summary>
	GameObject Image()
	{
		var root = new GameObject( GameObject, true, "image" ) { WorldTransform = Go.WorldTransform };
		var bodies = new Dictionary<SkinnedModelRenderer, SkinnedModelRenderer>();
		foreach ( var r in Go.Components.GetAll<ModelRenderer>( FindMode.EnabledInSelfAndDescendants ).ToList() )
		{
			if ( r.Model is null || r.Tags.Has( "viewmodel" ) ) continue;
			var part = new GameObject( root, true, "part" ) { WorldTransform = r.WorldTransform };
			if ( r.Tags.Has( "viewer" ) ) part.Tags.Add( "viewer" ); // the traveller's own body: not before their eyes
			var skinned = r as SkinnedModelRenderer;
			var copy = skinned.IsValid() ? part.Components.Create<SkinnedModelRenderer>() : part.Components.Create<ModelRenderer>();
			copy.CopyFrom( r );
			copy.RenderType = ModelRenderer.ShadowRenderType.Off;
			if ( skinned.IsValid() ) bodies[skinned] = copy as SkinnedModelRenderer;
		}
		// Clothes go with the body they were on
		foreach ( var (was, now) in bodies )
			now.BoneMergeTarget = was.BoneMergeTarget.IsValid() && bodies.TryGetValue( was.BoneMergeTarget, out var body ) ? body : null;
		return root;
	}

	void Draw( GameObject image, Vector3 foot, float wide, float high, float up )
	{
		if ( !image.IsValid() ) return;
		image.WorldPosition = foot + Vector3.Up * up;
		image.WorldScale = Go.WorldScale * new Vector3( MathF.Max( wide, 0.01f ), MathF.Max( wide, 0.01f ), high );
		foreach ( var r in image.Components.GetAll<ModelRenderer>( FindMode.EverythingInSelfAndDescendants ) ) r.Tint = r.Tint.WithAlpha( MathF.Max( wide * wide * wide, 0.01f ) );
	}

	protected override void OnUpdate()
	{
		if ( !Go.IsValid() ) { GameObject.Destroy(); return; }
		if ( _age >= LifeTime )
		{
			Show( true );
			CapTransport.Move( Go, new Transform( Go.WorldPosition ), new Transform( Go.WorldPosition + Way ) );
			GameObject.Destroy();
			return;
		}
		Show( false );
		float t = _age / LifeTime;
		Draw( _leaving, Go.WorldPosition, 1f - t, 4f - 3f * t, Rise * t );
		Draw( _coming, Go.WorldPosition + Way, t, 4f - 3f * t, Rise * (1f - t) );
		if ( !_dazzled && t > 0.3f )
		{
			_dazzled = true;
			if ( Go.Components.Get<PlayerController>() is { IsProxy: false } ) CapScreenFlash.Swell( LifeTime * 0.7f, 0.6f );
		}
		if ( _streak < 0.05f ) return;
		_streak = 0;
		var pale = new Color( 1f, 1f, 200 / 255f );
		for ( var i = 0; i < 4; i++ )
		{
			var foot = Go.WorldPosition + Vector3.Random * 20f;
			CapFx.Beam( foot, Go.WorldPosition + (Vector3.Up * Rise + Vector3.Random * 20f) * t, pale, 1.3f, 0.06f );
			foot = Go.WorldPosition + Way + Vector3.Up * Rise + Vector3.Random * 20f;
			CapFx.Beam( foot, foot + (Vector3.Down * Rise + Vector3.Random * 20f) * t, pale, 1.3f, 0.06f );
		}
	}

	protected override void OnDestroy() => Show( true );

	/// <summary>The thing itself is out of sight while its image travels.</summary>
	void Show( bool seen )
	{
		if ( !Go.IsValid() ) return;
		foreach ( var r in Go.Components.GetAll<ModelRenderer>( FindMode.EnabledInSelfAndDescendants ) )
			if ( r.SceneObject.IsValid() ) r.SceneObject.RenderingEnabled = seen;
	}
}
