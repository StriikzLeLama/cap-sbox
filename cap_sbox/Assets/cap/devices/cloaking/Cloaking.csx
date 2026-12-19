// Port of CAP's cloaking_generator.lua + cloaking.lua (aVoN) and jamming_device.lua.
//
// Cloak ported: Use / Activate signal, a spherical field (CAP Size, max 1024) that hides everything inside it
// from viewers outside it; things entering the field get cloaked, things leaving reappear; Active output.
// Sounds: CAP used HL2's strider alert / turret death, which s&box lacks; the Jumper's cloak sounds stand in,
// with a violet flash over the field. Not ported: energy cost (300/s), the refraction shimmer, hiding target IDs.
//
// Jamming ported: Activate / Set Radius signals, Use toggle, Activated output, and a shared check other
// systems call (CAP: e.Jamming / stargateIsInJamming): rings and transporters must refuse to beam into or
// out of a jammed area. Not ported: player immunity list (it was commented out in CAP too).

/// <summary>
/// Cloaking generator: hides itself and what is in its field from anyone looking from outside.
/// Rendering is switched off per machine from that machine's camera, so nothing extra is networked.
/// </summary>
[Title( "Cloaking Generator" ), Icon( "visibility_off" ), Pip( PipCategory.Device )]
public class CapCloak : Component, Component.IPressable
{
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Range( 1, 1024 )]
	public float Size { get; set; } = 300f;

	[Property, Sync( SyncFlags.FromHost ), ClientEditable]
	public bool DisableUse { get; set; }

	[Sync( SyncFlags.FromHost )] public bool Active { get; private set; }

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool( Default = true ), Title( "Active" )]
	public SignalOutput ActiveSignal { get; set; } = new();

	[SignalInput( Id = nameof( ActivateInput ), Default = true ), Title( "Activate" )]
	public void ActivateInput( bool on ) => SetActive( on );

	[SignalInput( Id = nameof( DisableUseInput ) ), Title( "Disable Use" )]
	public void DisableUseInput( bool off ) { if ( Networking.IsHost ) DisableUse = off; }

	readonly HashSet<GameObject> _cloaked = new();

	public bool InField( Vector3 p ) => p.Distance( WorldPosition ) < Size;

	protected override void OnStart()
	{
		if ( !DeviceParts.HasModel( this ) )
		{
			DeviceParts.Part( GameObject, "base", DeviceParts.Box, new Vector3( 0, 0, 6 ), new Vector3( 20, 20, 12 ), new Color( 0.25f, 0.25f, 0.28f ) );
			DeviceParts.Part( GameObject, "core", DeviceParts.Sphere, new Vector3( 0, 0, 15 ), new Vector3( 8, 8, 8 ), new Color( 0.6f, 0.3f, 0.9f ), false );
		}
	}

	public void SetActive( bool on )
	{
		if ( !Networking.IsHost ) { RequestActive( on ); return; }
		if ( Active == on ) return;
		Active = on;
		CapFx.BroadcastSound( on ? "jumper/puddlejumpercloak2.wav" : "jumper/jumperuncloak.mp3", WorldPosition, 1f, Game.Random.Float( 0.8f, 1f ) );
		CapFx.BroadcastGlow( WorldPosition, new Color( 0.6f, 0.3f, 0.9f ), Size, 0.6f );
	}

	[Rpc.Host]
	void RequestActive( bool on ) => SetActive( on );

	protected override void OnFixedUpdate()
	{
		if ( Networking.IsHost ) ActiveSignal.Emit( this, Active );
	}

	protected override void OnPreRender()
	{
		if ( !Active ) { Uncloak(); return; }

		// What is in the field now (CAP StartTouch/EndTouch), plus the generator itself
		var now = Scene.FindInPhysics( new Sphere( WorldPosition, Size ) ).Select( x => x.Root ).Where( go => InField( go.WorldPosition ) ).ToHashSet();
		now.Add( GameObject.Root );
		foreach ( var go in _cloaked.Where( go => !now.Contains( go ) ).ToList() ) { Show( go, true ); _cloaked.Remove( go ); }
		foreach ( var go in now ) _cloaked.Add( go );

		var viewerInside = Scene.Camera.IsValid() && InField( Scene.Camera.WorldPosition );
		foreach ( var go in _cloaked ) Show( go, viewerInside );
	}

	protected override void OnDisabled() => Uncloak();

	void Uncloak()
	{
		foreach ( var go in _cloaked ) Show( go, true );
		_cloaked.Clear();
	}

	static void Show( GameObject go, bool visible )
	{
		if ( !go.IsValid() ) return;
		foreach ( var r in go.Components.GetAll<ModelRenderer>( FindMode.EnabledInSelfAndDescendants ) )
			if ( r.SceneObject.IsValid() ) r.SceneObject.RenderingEnabled = visible;
	}

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) => DisableUse ? null : new IPressable.Tooltip( Active ? "Decloak" : "Cloak", "visibility_off", null );
	bool IPressable.CanPress( IPressable.Event e ) => !DisableUse;
	bool IPressable.Press( IPressable.Event e ) { SetActive( !Active ); return true; }
}

/// <summary>
/// Jamming device: blocks rings, transporters and beaming inside its radius (see <see cref="IsJammed"/>).
/// </summary>
[Title( "Jamming Device" ), Icon( "wifi_off" ), Pip( PipCategory.Device )]
public class JammingDevice : Component, Component.IPressable
{
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Range( 1, 1024 )]
	public float Size { get; set; } = 100f;

	[Sync( SyncFlags.FromHost )] public bool Active { get; private set; }

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool( Default = true ), Title( "Activated" )]
	public SignalOutput ActiveSignal { get; set; } = new();

	[SignalInput( Id = nameof( ActivateInput ), Default = true ), Title( "Activate" )]
	public void ActivateInput( bool on ) { if ( Networking.IsHost ) Active = on; }

	[SignalInput( Id = nameof( RadiusInput ) ), Title( "Set Radius" )]
	public void RadiusInput( float r ) { if ( Networking.IsHost ) Size = r.Clamp( 1, 1024 ); }

	/// <summary>Is <paramref name="point"/> inside an active jamming field? Transport systems must refuse it.</summary>
	public static bool IsJammed( Scene scene, Vector3 point ) =>
		scene.GetAllComponents<JammingDevice>().Any( j => j.Active && j.WorldPosition.Distance( point ) < j.Size );

	ModelRenderer _light;

	protected override void OnStart()
	{
		if ( DeviceParts.HasModel( this ) ) return;
		DeviceParts.Part( GameObject, "body", DeviceParts.Box, new Vector3( 0, 0, 8 ), new Vector3( 16, 16, 16 ), new Color( 0.3f, 0.3f, 0.3f ) );
		_light = DeviceParts.Part( GameObject, "light", DeviceParts.Sphere, new Vector3( 0, 0, 18 ), new Vector3( 4, 4, 4 ), Color.Red, false ).Components.Get<ModelRenderer>();
	}

	protected override void OnUpdate()
	{
		if ( _light.IsValid() ) _light.Tint = Active ? new Color( 1f, 0.5f, 0f ) : new Color( 0.2f, 0.05f, 0.05f );
	}

	protected override void OnFixedUpdate()
	{
		if ( Networking.IsHost ) ActiveSignal.Emit( this, Active );
	}

	[Rpc.Host]
	void Toggle() => Active = !Active;

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) => new IPressable.Tooltip( Active ? "Stop jamming" : "Start jamming", "wifi_off", null );
	bool IPressable.CanPress( IPressable.Event e ) => true;
	bool IPressable.Press( IPressable.Event e ) { Toggle(); return true; }
}
