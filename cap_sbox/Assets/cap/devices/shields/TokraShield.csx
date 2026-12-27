// Port of CAP's tokra_emmiter.lua, tokra_key.lua and tokra_shield/init.lua.
// A key raises the wall between the two nearest emitters of its owner, and lowers it. The wall is solid: it stops players, props and bullets.
// It can't be seen: only the pale blue flash where somebody or something runs into it and is thrown back (Reflect).
// Not ported: dupe link storage.

/// <summary>A Tok'ra shield emitter. Pairs with the nearest free one of the same owner; the wall spans between the two.</summary>
[Title( "Tok'ra Shield Emitter" ), Icon( "fence" ), Pip( PipCategory.Device )]
public class CapTokraEmitter : Component
{
	[Property] public float LinkRange { get; set; } = 600f;
	[Property] public float WallHeight { get; set; } = 130f;

	[Sync( SyncFlags.FromHost )] public CapTokraEmitter Link { get; set; }
	[Sync( SyncFlags.FromHost )] public bool On { get; set; }

	GameObject _wall;

	protected override void OnStart()
	{
		if ( !CapDeviceParts.HasModel( this ) )
			CapDeviceParts.Part( GameObject, "post", CapDeviceParts.Box, new Vector3( 0, 0, 6 ), new Vector3( 10, 10, 12 ), new Color( 0.7f, 0.6f, 0.35f ) );
	}

	readonly Dictionary<GameObject, TimeSince> _hitDelay = new();

	protected override void OnFixedUpdate()
	{
		if ( _wall.IsValid() ) Reflect();
		if ( Networking.IsHost && !Link.IsValid() )
		{
			var other = Scene.GetAllComponents<CapTokraEmitter>()
				.Where( t => t != this && !t.Link.IsValid() && CapDeviceParts.OwnerOf( t.GameObject )?.Id == CapDeviceParts.OwnerOf( GameObject )?.Id && t.WorldPosition.Distance( WorldPosition ) <= LinkRange )
				.OrderBy( t => t.WorldPosition.DistanceSquared( WorldPosition ) ).FirstOrDefault();
			if ( other is not null ) { Link = other; other.Link = this; }
		}
	}

	protected override void OnUpdate()
	{
		CapGadgetSkin.Set( GameObject, On && Link.IsValid() );
		// The emitter with the lower id draws the wall, so a pair only has one.
		var show = On && Link.IsValid() && Link.On && GameObject.Id.CompareTo( Link.GameObject.Id ) < 0;
		if ( !show ) { _wall?.Destroy(); _wall = null; return; }

		var a = WorldPosition;
		var b = Link.WorldPosition;
		var length = (b - a).WithZ( 0 ).Length;
		if ( length < 1f ) length = 1f;
		if ( !_wall.IsValid() )
		{
			// Not parented: the emitters may move
			_wall = new GameObject( true, "tokra_wall" ) { NetworkMode = NetworkMode.Never, Flags = GameObjectFlags.NotSaved };
			_wall.Components.Create<BoxCollider>().Scale = CapDeviceParts.Box.Bounds.Size;
		}
		_wall.WorldPosition = (a + b) * 0.5f + Vector3.Up * WallHeight * 0.5f;
		_wall.WorldRotation = Rotation.LookAt( (b - a).WithZ( 0 ).Normal, Vector3.Up );
		_wall.WorldScale = new Vector3( length, 2, WallHeight ) / CapDeviceParts.Box.Bounds.Size;
	}

	// tokra_shield/init.lua StartTouch + Reflect: whoever or whatever moves into the wall is thrown back out along its
	// normal, half as fast again, at most every 0.1 s; strength (mass·speed/10000, 5 for people) sizes the flash. Every
	// machine does it for its own player.
	void Reflect()
	{
		var normal = _wall.WorldRotation.Left; // the wall's local +y
		var half = _wall.WorldScale * CapDeviceParts.Box.Bounds.Size * 0.5f;
		var box = BBox.FromPositionAndSize( _wall.WorldPosition, new Vector3( half.x * 2 + 60, half.x * 2 + 60, half.z * 2 + 60 ) );
		foreach ( var go in Scene.FindInPhysics( box ).Select( x => CapCombat.UnitOf( x ) ).Where( x => x.IsValid() ).Distinct().ToList() )
		{
			if ( go == _wall || go.IsProxy ) continue;
			var player = go.Components.Get<PlayerController>();
			var npc = go.Components.Get<Sandbox.Npcs.BaseNpc>();
			var body = player.IsValid() ? player.Body : go.Components.Get<Rigidbody>();
			if ( !body.IsValid() || !body.MotionEnabled && !npc.IsValid() ) continue;
			var local = _wall.WorldTransform.PointToLocal( go.WorldPosition ) * _wall.WorldScale; // units from the wall's centre
			if ( MathF.Abs( local.x ) > half.x || MathF.Abs( local.z ) > half.z + 20 || MathF.Abs( local.y ) > 30 ) continue;
			var side = local.y >= 0 ? 1f : -1f;
			var walk = npc.IsValid() ? npc.Components.Get<NavMeshAgent>( FindMode.EverythingInSelfAndDescendants ) : null;
			var velocity = walk.IsValid() ? walk.Velocity : body.Velocity;
			var into = -Vector3.Dot( velocity, normal * side );
			if ( into < 30f ) continue;
			if ( _hitDelay.TryGetValue( go, out var since ) && since < 0.1f ) continue;
			_hitDelay[go] = 0;
			var living = player.IsValid() || npc.IsValid();
			var hit = go.WorldPosition - normal * local.y + (living ? Vector3.Up * 40f : Vector3.Zero);
			var back = normal * side * MathF.Max( velocity.Length, 200f ) * 1.5f;
			if ( npc.IsValid() ) npc.Launch( back );
			else body.Velocity = back;
			ShowHit( hit, normal * side, living ? 5f : MathF.Ceiling( body.Mass * velocity.Length / 10000f ) );
		}
	}

	[Rpc.Broadcast]
	void ShowHit( Vector3 at, Vector3 normal, float strength ) => CapFx.ShieldHit( at, normal, new Color( 170 / 255f, 185 / 255f, 1f ), strength );

	protected override void OnDestroy()
	{
		_wall?.Destroy();
		if ( Networking.IsHost && Link.IsValid() && Link.Link == this ) { Link.Link = null; Link.On = false; }
	}
}

/// <summary>The Tok'ra shield key: switches the nearest pair of emitters of its owner.</summary>
[Title( "Tok'ra Shield Key" ), Icon( "key" ), Pip( PipCategory.Control )]
public class CapTokraKey : Component, Component.IPressable
{
	/// <summary>CAP's FindGen searches 1000 units.</summary>
	[Property] public float Range { get; set; } = 1000f;

	[Sync( SyncFlags.FromHost )] public bool Pressed { get; private set; }

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool( Default = true ), Title( "Pressed" )]
	public SignalOutput PressedSignal { get; set; } = new();

	[SignalInput( Id = nameof( PressInput ), Default = true ), Title( "Press Button" )]
	public void PressInput() => Toggle();

	protected override void OnStart()
	{
		if ( !CapDeviceParts.HasModel( this ) )
			CapDeviceParts.Part( GameObject, "key", CapDeviceParts.Box, new Vector3( 0, 0, 3 ), new Vector3( 8, 4, 6 ), new Color( 0.8f, 0.65f, 0.3f ) );
	}

	protected override void OnUpdate() => CapGadgetSkin.Set( GameObject, Pressed );

	CapTokraEmitter _pair;

	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost ) return;
		if ( Pressed && (!_pair.IsValid() || !_pair.Link.IsValid()) ) Pressed = false; // one of them is gone
		PressedSignal.Emit( this, Pressed );
	}

	[Rpc.Host]
	void Toggle()
	{
		CapFx.BroadcastSound( "tech/tokra_button.wav", WorldPosition, 1f, Game.Random.Float( 0.95f, 1.05f ) );
		if ( !_pair.IsValid() || !_pair.Link.IsValid() )
			_pair = Scene.GetAllComponents<CapTokraEmitter>()
				.Where( t => t.Link.IsValid() && t.WorldPosition.Distance( WorldPosition ) <= Range && CapDeviceParts.OwnerOf( t.GameObject )?.Id == CapDeviceParts.OwnerOf( GameObject )?.Id )
				.OrderBy( t => t.WorldPosition.DistanceSquared( WorldPosition ) ).FirstOrDefault();
		if ( !_pair.IsValid() ) { Pressed = false; return; }
		Pressed = !_pair.On;
		_pair.On = Pressed;
		_pair.Link.On = Pressed;
	}

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) => new IPressable.Tooltip( Pressed ? "Lower Tok'ra shield" : "Raise Tok'ra shield", "key", null );
	bool IPressable.CanPress( IPressable.Event e ) => true;
	bool IPressable.Press( IPressable.Event e ) { Toggle(); return true; }
}
