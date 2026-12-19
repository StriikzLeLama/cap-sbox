// Port of CAP's tokra_emmiter.lua, tokra_key.lua and tokra_shield/init.lua.
// Two emitters link together (CAP: by touching; here: the nearest free emitter within LinkRange), and
// a key switches the wall between them on and off. The wall is solid: it stops players, props and bullets.
// Not ported: the wall's hit ripple effect and reflecting props (they just collide), dupe link storage.

/// <summary>A Tok'ra shield emitter. Pairs with another emitter; the wall spans between the two.</summary>
[Title( "Tok'ra Shield Emitter" ), Icon( "fence" ), Pip( PipCategory.Device )]
public class TokraEmitter : Component
{
	[Property] public float LinkRange { get; set; } = 600f;
	[Property] public float WallHeight { get; set; } = 110f;

	[Sync( SyncFlags.FromHost )] public TokraEmitter Link { get; set; }
	[Sync( SyncFlags.FromHost )] public bool On { get; set; }

	GameObject _wall;

	protected override void OnStart()
	{
		if ( !DeviceParts.HasModel( this ) )
			DeviceParts.Part( GameObject, "post", DeviceParts.Box, new Vector3( 0, 0, 6 ), new Vector3( 10, 10, 12 ), new Color( 0.7f, 0.6f, 0.35f ) );
	}

	protected override void OnFixedUpdate()
	{
		if ( Networking.IsHost && !Link.IsValid() )
		{
			var other = Scene.GetAllComponents<TokraEmitter>()
				.Where( t => t != this && !t.Link.IsValid() && t.WorldPosition.Distance( WorldPosition ) <= LinkRange )
				.OrderBy( t => t.WorldPosition.DistanceSquared( WorldPosition ) ).FirstOrDefault();
			if ( other is not null ) { Link = other; other.Link = this; }
		}
	}

	protected override void OnUpdate()
	{
		// The emitter with the lower id draws the wall, so a pair only has one.
		var show = On && Link.IsValid() && Link.On && GameObject.Id.CompareTo( Link.GameObject.Id ) < 0;
		if ( !show ) { _wall?.Destroy(); _wall = null; return; }

		var a = WorldPosition;
		var b = Link.WorldPosition;
		var length = a.Distance( b );
		if ( !_wall.IsValid() )
		{
			// ponytail: a flat translucent box; it is not parented, so it is rebuilt when the emitters move
			_wall = new GameObject( true, "tokra_wall" ) { NetworkMode = NetworkMode.Never };
			var mr = _wall.Components.Create<ModelRenderer>();
			mr.Model = DeviceParts.Box;
			mr.Tint = new Color( 1f, 0.75f, 0.3f, 0.35f );
			_wall.Components.Create<BoxCollider>().Scale = DeviceParts.Box.Bounds.Size;
		}
		_wall.WorldPosition = (a + b) * 0.5f + Vector3.Up * WallHeight * 0.5f;
		_wall.WorldRotation = Rotation.LookAt( (b - a).WithZ( 0 ).Normal, Vector3.Up );
		_wall.WorldScale = new Vector3( length, 2, WallHeight ) / DeviceParts.Box.Bounds.Size;
	}

	protected override void OnDestroy()
	{
		_wall?.Destroy();
		if ( Networking.IsHost && Link.IsValid() && Link.Link == this ) { Link.Link = null; Link.On = false; }
	}
}

/// <summary>The Tok'ra shield key: switches every emitter pair within range.</summary>
[Title( "Tok'ra Shield Key" ), Icon( "key" ), Pip( PipCategory.Control )]
public class TokraKey : Component, Component.IPressable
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
		if ( !DeviceParts.HasModel( this ) )
			DeviceParts.Part( GameObject, "key", DeviceParts.Box, new Vector3( 0, 0, 3 ), new Vector3( 8, 4, 6 ), new Color( 0.8f, 0.65f, 0.3f ) );
	}

	protected override void OnFixedUpdate()
	{
		if ( Networking.IsHost ) PressedSignal.Emit( this, Pressed );
	}

	[Rpc.Host]
	void Toggle()
	{
		Pressed = !Pressed;
		foreach ( var t in Scene.GetAllComponents<TokraEmitter>().Where( t => t.WorldPosition.Distance( WorldPosition ) <= Range ) )
			t.On = Pressed;
	}

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) => new IPressable.Tooltip( Pressed ? "Lower Tok'ra shield" : "Raise Tok'ra shield", "key", null );
	bool IPressable.CanPress( IPressable.Event e ) => true;
	bool IPressable.Press( IPressable.Event e ) { Toggle(); return true; }
}
