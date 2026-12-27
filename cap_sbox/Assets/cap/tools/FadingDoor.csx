// CAP's shield_door.lua and janus_door.lua (after Conna's and Lexi's fading doors): anything becomes a door.
//   Janus door: it looks the same, but lets everyone through while it is open.
//   Shield door: a force field of the prop's own shape; gone while it is open.
// Its key is its maker's (or its driver's); it holds the door or, with Toggle, switches it. Removing this object, which
// sits under the prop, makes the prop what it was.

/// <summary>Turns the prop it is under into a door.</summary>
[Title( "Fading Door" ), Icon( "door_sliding" ), Pip( PipCategory.Device )]
public sealed class CapFadingDoor : Component, IPlayerControllable
{
	[Property, Sync( SyncFlags.FromHost ), ClientEditable] public ClientInput Key { get; set; }
	/// <summary>The key switches it, instead of holding it.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable] public bool Toggle { get; set; }
	/// <summary>It starts open, and the key closes it.</summary>
	[Property, Sync( SyncFlags.FromHost )] public bool Reversed { get; set; }
	[Property, Sync( SyncFlags.FromHost )] public bool Shield { get; set; }
	[Property, Sync( SyncFlags.FromHost ), ClientEditable] public Color Tint { get; set; } = Color.White;

	[Sync( SyncFlags.FromHost )] public bool Open { get; private set; }

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool( Default = true ), Title( "Fade Active" )]
	public SignalOutput ActiveSignal { get; set; } = new();

	[SignalInput( Id = nameof( FadeInput ), Default = true ), Title( "Fade" )]
	public void FadeInput( bool on )
	{
		if ( !Networking.IsHost || on == _wired ) return;
		_wired = on;
		if ( on || !Toggle ) Flip();
	}

	public bool HasCreatorInput => Key.UsesCreator;
	bool IPlayerControllable.CanControl( Player player ) => true;

	void IPlayerControllable.OnControl()
	{
		if ( !Networking.IsHost ) return;
		if ( Key.Pressed() ) Flip();
		else if ( !Toggle && Key.Released() ) Flip();
	}

	bool _wired;
	bool? _shown;
	bool _free;
	float _seen;
	readonly List<Component> _off = new();
	readonly List<ModelRenderer> _field = new();

	GameObject Prop => GameObject.Parent;

	public void Flip() => Switch( !Open );

	public void Switch( bool open )
	{
		if ( !Networking.IsHost || open == Open ) return;
		Open = open;
		var body = Prop.Components.Get<Rigidbody>( FindMode.EverythingInSelfAndAncestors );
		if ( !body.IsValid() ) return;
		if ( open ) { _free = body.MotionEnabled; body.MotionEnabled = false; }
		else body.MotionEnabled = _free;
	}

	protected override void OnUpdate()
	{
		if ( _shown != Open ) Show();
		if ( Networking.IsHost ) ActiveSignal.Emit( this, Open );
		if ( _field.Count == 0 ) return;
		// const_shield.lua: half a second to come and to go
		_seen = _seen.Approach( Open ? 0f : 1f, Time.Delta * 2f );
		var alpha = MathF.Min( MathF.Sin( _seen * MathF.PI * 0.5f ) * 1.3f, 1f );
		foreach ( var r in _field )
		{
			r.Enabled = _seen > 0f;
			r.Tint = Tint.WithAlpha( alpha );
		}
	}

	/// <summary>Every machine: solid or not, seen or not.</summary>
	void Show()
	{
		_shown = Open;
		if ( !Prop.IsValid() || Prop == Scene ) return;
		if ( Shield && _field.Count == 0 )
			foreach ( var r in Prop.Components.GetAll<ModelRenderer>( FindMode.EnabledInSelfAndDescendants ).ToList() )
			{
				if ( r.Model is null ) continue;
				foreach ( var coat in new[] { "materials/effects/shielda.vmat", "materials/effects/shieldb.vmat" } )
				{
					var go = new GameObject( GameObject, true, "field" ) { NetworkMode = NetworkMode.Never, Flags = GameObjectFlags.NotSaved };
					go.WorldTransform = r.WorldTransform;
					var field = go.Components.Create<ModelRenderer>();
					field.Model = r.Model;
					field.MaterialOverride = Material.Load( coat );
					field.RenderType = ModelRenderer.ShadowRenderType.Off;
					field.Tint = Tint.WithAlpha( 0f );
					_field.Add( field );
				}
				r.Enabled = false;
				_off.Add( r );
			}
		foreach ( var c in Prop.Components.GetAll<Collider>( FindMode.EverythingInSelfAndDescendants ).ToList() )
		{
			if ( Open && c.Enabled ) { c.Enabled = false; _off.Add( c ); }
			else if ( !Open && _off.Remove( c ) ) c.Enabled = true;
		}
	}

	protected override void OnDestroy()
	{
		foreach ( var c in _off ) if ( c.IsValid() ) c.Enabled = true;
		_off.Clear();
		if ( Open && Networking.IsHost && Prop.IsValid() && Prop.Components.Get<Rigidbody>( FindMode.EverythingInSelfAndAncestors ) is { } body ) body.MotionEnabled = _free;
	}
}

/// <summary>stargate_iris.lua: the keys of a gate's iris. It sits under the gate; without it the iris is gone.</summary>
[Title( "Iris Keys" ), Icon( "camera" )]
public sealed class CapIrisKeys : Component, IPlayerControllable
{
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Title( "Open or close" )] public ClientInput ToggleKey { get; set; }
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Title( "Close" )] public ClientInput CloseKey { get; set; }
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Title( "Open" )] public ClientInput OpenKey { get; set; }

	public CapStargate Gate => GameObject.Parent?.Components.Get<CapStargate>();

	public bool HasCreatorInput => ToggleKey.UsesCreator || CloseKey.UsesCreator || OpenKey.UsesCreator;
	bool IPlayerControllable.CanControl( Player player ) => true;

	void IPlayerControllable.OnControl()
	{
		if ( !Networking.IsHost || Gate is not { } gate ) return;
		if ( ToggleKey.Pressed() ) gate.ToggleIris();
		else if ( CloseKey.Pressed() ) gate.SetIris( true );
		else if ( OpenKey.Pressed() ) gate.SetIris( false );
	}

	protected override void OnDestroy()
	{
		if ( Networking.IsHost && Gate is { } gate && gate.IsValid() ) gate.SetIris( false );
	}
}
