// Where CAP's secret address leads (reference/cap_lua/lua/entities/event_horizon/: DoSecret in init.lua, the SecretStart
// and SecretOut messages in cl_init.lua). The riddle of Arthur's mantle gives the address away. Whoever goes in spends
// seven seconds in the wormhole and steps back out of the same gate, in a world that looks different: one of ten
// "dimensions", until they go through again or die. CAP's looks are Garry's Mod's post effects; these are their like.

/// <summary>The trip itself, on the screen of the one who makes it: a camera of its own in a tunnel of light. Local.</summary>
[Hide]
public sealed class CapElsewhereTrip : Component
{
	public const float Seconds = 7f;

	TimeSince _age;
	ModelRenderer _tunnel;
	SoundHandle _sound;

	public static void Begin( Scene scene )
	{
		End( scene );
		// Far from everything: the tunnel is all there is to see
		var go = new GameObject( true, "cap_elsewhere" ) { NetworkMode = NetworkMode.Never, Flags = GameObjectFlags.NotSaved, WorldPosition = new Vector3( 0f, 0f, -60000f ) };
		go.Components.Create<CapElsewhereTrip>();
	}

	public static void End( Scene scene )
	{
		foreach ( var trip in scene.GetAllComponents<CapElsewhereTrip>().ToList() ) trip.DestroyGameObject();
	}

	protected override void OnStart()
	{
		_age = 0;
		var camera = Components.Create<CameraComponent>();
		camera.IsMainCamera = false;
		camera.Priority = 50;
		camera.FieldOfView = 90f;
		camera.BackgroundColor = Color.Black;
		var wall = new GameObject( GameObject, true, "tunnel" ) { NetworkMode = NetworkMode.Never, Flags = GameObjectFlags.NotSaved, LocalPosition = Vector3.Forward * 20f, LocalScale = 10f };
		wall.LocalRotation = Rotation.LookAt( Vector3.Down, Vector3.Backward );
		_tunnel = wall.Components.Create<ModelRenderer>();
		_tunnel.Model = Model.Load( "models/dev/plane.vmdl" );
		_tunnel.MaterialOverride = Material.Load( "materials/cap/wormhole.vmat" );
		_sound = CapFx.Play( "stargate/travel", WorldPosition, 1f, 1f );
		if ( _sound.IsValid() ) { _sound.ListenLocal = true; _sound.Position = Vector3.Zero; } // in the traveller's own head
	}

	protected override void OnUpdate()
	{
		if ( _tunnel.IsValid() ) _tunnel.Attributes.Set( "Age", (float)_age );
		if ( _age > Seconds + 2f ) DestroyGameObject(); // nobody called us back
	}

	protected override void OnDestroy()
	{
		if ( _sound.IsValid() ) _sound.Stop( 0.3f );
	}
}

/// <summary>What the world looks like from there: one of ten ways to see it, over the local player's screen.</summary>
[Hide]
public sealed class CapElsewhereLook : PanelComponent
{
	/// <summary>Which of CAP's ten: 0 to 9.</summary>
	public int Kind { get; set; }

	/// <summary>Into one of the dimensions, or back home from it.</summary>
	public static void Toggle( Scene scene )
	{
		if ( scene.GetAllComponents<CapElsewhereLook>().FirstOrDefault() is { } there ) { there.DestroyGameObject(); return; }
		var go = new GameObject( true, "cap_dimension" ) { NetworkMode = NetworkMode.Never, Flags = GameObjectFlags.NotSaved };
		go.Components.Create<ScreenPanel>().ZIndex = -20;
		go.Components.Create<CapElsewhereLook>().Kind = Game.Random.Int( 0, 9 );
	}

	protected override void OnTreeFirstBuilt()
	{
		base.OnTreeFirstBuilt();
		Panel.StyleSheet.Parse( ".dimension { position: absolute; left: 0; top: 0; right: 0; bottom: 0; pointer-events: none; }" );
		Panel.AddClass( "dimension" );
	}

	protected override void OnUpdate()
	{
		// Death brings you home
		if ( !Scene.GetAllComponents<Player>().Any( p => !p.IsProxy && p.Health > 0 ) ) { DestroyGameObject(); return; }
		if ( Panel is null ) return;
		var turning = Time.Now * 45f % 360f; // the rainbow
		var wave = 0.5f + 0.5f * MathF.Sin( Time.Now * 2.2f );
		switch ( Kind )
		{
			case 0: See( contrast: 2.2f, saturate: 1.5f ); break;
			case 1: See( contrast: 1.7f, saturate: 3f, hue: turning ); break;
			case 2: See( contrast: 3f, saturate: 0f, bright: 0.6f ); Tint( new Color( 0.35f, 0f, 0.5f, 0.45f ) ); break;
			case 3: See( contrast: 2f, saturate: 1.3f, blur: 1f + 4f * wave ); break;
			case 4: See( contrast: 3.5f, saturate: 3f, hue: turning, invert: 1f ); break;
			case 5: See( contrast: 1.2f, saturate: 2.5f, hue: turning, blur: 1f + 3f * wave ); break;
			case 6: See( contrast: 2.2f, sepia: 1f, hue: turning ); break;
			case 7: See( saturate: 4f, hue: turning, blur: 3f, bright: 1.2f ); break;
			case 8: See( contrast: 1.8f, sepia: 1f, blur: 2.5f ); break;
			default: See( contrast: 4f, saturate: 0f, invert: 1f ); break;
		}
	}

	void See( float contrast = 1f, float saturate = 1f, float hue = 0f, float invert = 0f, float sepia = 0f, float blur = 0f, float bright = 1f )
	{
		var style = Panel.Style;
		style.BackdropFilterContrast = contrast;
		style.BackdropFilterSaturate = saturate;
		style.BackdropFilterHueRotate = hue;
		style.BackdropFilterInvert = invert;
		style.BackdropFilterSepia = sepia;
		style.BackdropFilterBlur = Sandbox.UI.Length.Pixels( blur );
		style.BackdropFilterBrightness = bright;
	}

	void Tint( Color over ) => Panel.Style.BackgroundColor = over;
}
