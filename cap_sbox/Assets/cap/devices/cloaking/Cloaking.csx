// Port of CAP's cloaking_generator.lua + cloaking.lua (aVoN) and jamming_device.lua.
//
// Cloak ported: Use / Activate signal; it hides what is welded to it (Cloak Attached) and everything in its field
// (CAP Size, max 1024; at 1 there is no field) from viewers outside, over two seconds; the field shimmers when
// something crosses it; Visible for Owner; Phase Shifting (what it hides only collides with the map); Active output.
// The cloaks of the Jumper and the Tel'tak (CAP: this same entity) go through HideAll too: CapFlightVehicle.ShowCloak.
// Added: NPCs outside don't see the people it hides (in CAP only the Jumper's own cloak did that).
// Sounds: CAP used HL2's strider alert / turret death, which s&box lacks; the Jumper's cloak sounds stand in.
// The shimmer is the ripples of the shields, for CAP's refraction. Not ported: energy cost (300/s), hiding target IDs.
//
// Jamming ported: Activate / Set Radius signals, Use toggle, Activated output, and a shared check other
// systems call (CAP: e.Jamming / stargateIsInJamming): rings and transporters must refuse to beam into or
// out of a jammed area. Not ported: player immunity list (it was commented out in CAP too).

/// <summary>What one machine does with one hidden thing: fades it out, keeps it unseen, brings it back.</summary>
public sealed class CapCloakedThing
{
	public GameObject Go { get; set; }
	/// <summary>1 seen, 0 hidden.</summary>
	public float Seen { get; set; } = 1f;
	/// <summary>Until when it shimmers though hidden (the field has been crossed).</summary>
	public float ShimmerUntil { get; set; }

	readonly Dictionary<ModelRenderer, Material> _materials = new();
	readonly Dictionary<ModelRenderer, Color> _tints = new();
	readonly HashSet<Light> _lights = new();

	/// <summary>Before each frame: shows it as it must be seen now.</summary>
	public void Apply( bool hide )
	{
		if ( !Go.IsValid() ) return;
		Seen = Seen.Approach( hide ? 0f : 1f, Time.Delta / 2f );
		var ripple = hide && Seen <= 0f && Time.Now < ShimmerUntil;
		var fades = Seen > 0f && Seen < 1f || ripple;
		var strength = ripple ? 0.25f : 0.6f * MathF.Sin( Seen * MathF.PI * 0.5f );
		foreach ( var r in Go.Components.GetAll<ModelRenderer>( FindMode.EnabledInSelfAndDescendants ) )
		{
			if ( fades )
			{
				if ( !_materials.ContainsKey( r ) )
				{
					_materials[r] = r.MaterialOverride;
					_tints[r] = r.Tint;
					r.MaterialOverride = Material.Load( "materials/effects/shielda.vmat" );
				}
				r.Tint = new Color( 0.6f, 0.75f, 1f, strength );
			}
			if ( r.SceneObject.IsValid() ) r.SceneObject.RenderingEnabled = Seen > 0f || ripple;
		}
		if ( !fades && _materials.Count > 0 ) Unmask();

		// sprites, texts, lines and particles
		foreach ( var r in Go.Components.GetAll<Renderer>( FindMode.EnabledInSelfAndDescendants ) )
			if ( r is not ModelRenderer ) r.RenderOptions.Game = Seen > 0.5f;
		foreach ( var light in Go.Components.GetAll<Light>( FindMode.EnabledInSelfAndDescendants ) )
		{
			if ( Seen > 0.5f ) break;
			_lights.Add( light );
			light.Enabled = false;
		}
		if ( Seen <= 0.5f || _lights.Count == 0 ) return;
		foreach ( var light in _lights ) if ( light.IsValid() ) light.Enabled = true;
		_lights.Clear();
	}

	void Unmask()
	{
		foreach ( var r in _materials.Keys )
		{
			if ( !r.IsValid() ) continue;
			r.MaterialOverride = _materials[r];
			r.Tint = _tints[r];
		}
		_materials.Clear();
		_tints.Clear();
	}

	/// <summary>Back to normal at once.</summary>
	public void Restore()
	{
		Seen = 1f;
		Apply( false );
	}
}

/// <summary>
/// Cloaking generator: hides itself and what is in its field from anyone looking from outside.
/// Rendering is switched off per machine from that machine's camera, so nothing extra is networked.
/// </summary>
[Title( "Cloaking Generator" ), Icon( "visibility_off" ), Pip( PipCategory.Device )]
public class CapCloak : CapDevice, Component.IPressable
{
	/// <summary>Radius of the field; 1 for no field, only what is attached.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Range( 1, 1024 )]
	public float Size { get; set; } = 300f;

	/// <summary>Hides everything welded to the generator, however far it reaches.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable]
	public bool CloakAttached { get; set; } = true;

	/// <summary>Its owner goes on seeing what it hides.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable]
	public bool VisibleForOwner { get; set; }

	/// <summary>People and things go through what it hides.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable]
	public bool PhaseShifting { get; set; }

	[Property, Sync( SyncFlags.FromHost ), ClientEditable]
	public bool DisableUse { get; set; }

	[Sync( SyncFlags.FromHost )] public bool Active { get; private set; }

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool( Default = true ), Title( "Active" )]
	public SignalOutput ActiveSignal { get; set; } = new();

	[SignalInput( Id = nameof( ActivateInput ), Default = true ), Title( "Activate" )]
	public void ActivateInput( bool on ) => SetActive( on );

	[SignalInput( Id = nameof( DisableUseInput ) ), Title( "Disable Use" )]
	public void DisableUseInput( bool off ) { if ( Networking.IsHost ) DisableUse = off; }

	/// <summary>What it covers now, and what is welded to it.</summary>
	readonly HashSet<GameObject> _covered = new();
	readonly HashSet<GameObject> _attached = new();
	/// <summary>Host: the things it made go through everything.</summary>
	readonly HashSet<GameObject> _shifted = new();
	TimeSince _looked = 10f, _coveredAt = 10f;
	TimeSince _on;

	/// <summary>Everything hidden or fading on this machine, whichever generators hide it; and when it was last brought up to date.</summary>
	static readonly Dictionary<GameObject, CapCloakedThing> Things = new();
	static readonly float[] Done = { -1f };

	public bool InField( Vector3 p ) => Size > 1f && p.Distance( WorldPosition ) < Size;

	protected override void OnStart()
	{
		if ( !CapDeviceParts.HasModel( this ) )
		{
			CapDeviceParts.Part( GameObject, "base", CapDeviceParts.Box, new Vector3( 0, 0, 6 ), new Vector3( 20, 20, 12 ), new Color( 0.25f, 0.25f, 0.28f ) );
			CapDeviceParts.Part( GameObject, "core", CapDeviceParts.Sphere, new Vector3( 0, 0, 15 ), new Vector3( 8, 8, 8 ), new Color( 0.6f, 0.3f, 0.9f ), false );
		}
	}

	public void SetActive( bool on )
	{
		if ( !Networking.IsHost ) { RequestActive( on ); return; }
		if ( Active == on ) return;
		Active = on;
		CapFx.BroadcastSound( on ? "jumper/puddlejumpercloak2.wav" : "jumper/jumperuncloak.mp3", WorldPosition, 1f, Game.Random.Float( 0.8f, 1f ) );
	}

	[Rpc.Host]
	void RequestActive( bool on ) => SetActive( on );

	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost ) return;
		ActiveSignal.Emit( this, Active );

		// Phase shifting: "debris" only collides with the map. People keep their own collisions.
		foreach ( var go in _shifted.Where( g => !g.IsValid() || !Active || !PhaseShifting || !_covered.Contains( g ) ).ToList() )
		{
			_shifted.Remove( go );
			if ( go.IsValid() ) go.Tags.Remove( "debris" );
		}
		if ( !Active ) return;
		if ( _coveredAt > 0.3f ) Cover(); // a dedicated server draws nothing, so OnPreRender doesn't do it
		foreach ( var player in Scene.GetAllComponents<Player>() )
			if ( _covered.Contains( player.GameObject ) || _covered.Contains( player.GameObject.Root ) ) CapPlayerEffects.Hide( player, this );
		if ( !PhaseShifting ) return;
		foreach ( var go in _covered )
			if ( go.IsValid() && !go.Tags.Has( "debris" ) && go.Components.Get<PlayerController>() is null ) { go.Tags.Add( "debris" ); _shifted.Add( go ); }
	}

	/// <summary>Is it something spawned, a person, or a loose thing? The map itself never vanishes.</summary>
	public static bool Coverable( GameObject go ) =>
		go.Components.Get<PlayerController>() is not null || go.Components.Get<Ownable>() is not null || go.Components.Get<Rigidbody>() is not null;

	/// <summary>Brings the list of what it covers up to date (CAP StartTouch/EndTouch).</summary>
	void Cover()
	{
		_coveredAt = 0;
		if ( !Active ) { _covered.Clear(); _on = 0; return; }
		if ( _looked > 0.5f )
		{
			_looked = 0;
			_attached.Clear();
			_attached.Add( GameObject.Root );
			if ( CloakAttached )
				foreach ( var b in CapFind.Connected( GameObject ) ) if ( b.IsValid() ) _attached.Add( b.GameObject.Root );
		}
		var now = new HashSet<GameObject>( _attached );
		if ( Size > 1f )
			foreach ( var go in CapCombat.UnitsIn( Scene, WorldPosition, Size ) )
				if ( InField( go.WorldPosition ) && Coverable( go ) ) now.Add( go );

		// Somebody has gone through the field: all it hides shows for a moment
		if ( _on > 2f && !now.SetEquals( _covered ) )
			foreach ( var go in _covered )
				if ( go.IsValid() && Things.TryGetValue( go, out var thing ) ) thing.ShimmerUntil = Time.Now + 0.7f;
		_covered.Clear();
		foreach ( var go in now ) _covered.Add( go );
	}

	/// <summary>Does the local player see what it hides?</summary>
	bool Reveals()
	{
		var camera = Scene.Camera;
		return camera.IsValid() && InField( camera.WorldPosition ) || VisibleForOwner && CapDeviceParts.OwnerOf( GameObject )?.Id == Connection.Local?.Id;
	}

	protected override void OnPreRender() => HideAll( Scene );

	/// <summary>Is this machine hiding it, or fading it out or back in?</summary>
	public static bool Veils( GameObject go ) => Things.ContainsKey( go );

	/// <summary>Before each frame: hides what generators and cloaked ships cover from this machine's player. The first of
	/// them this frame does it for all: a thing in two fields is hidden by either.</summary>
	public static void HideAll( Scene scene )
	{
		if ( Done[0] == Time.Now ) return;
		Done[0] = Time.Now;
		var hidden = new HashSet<GameObject>();
		foreach ( var cloak in scene.GetAllComponents<CapCloak>() )
		{
			cloak.Cover();
			if ( cloak.Active && !cloak.Reveals() ) foreach ( var go in cloak._covered ) hidden.Add( go );
		}
		foreach ( var ship in scene.GetAllComponents<CapFlightVehicle>() ) ship.ShowCloak( hidden );
		foreach ( var go in hidden ) if ( go.IsValid() && !Things.ContainsKey( go ) ) Things[go] = new CapCloakedThing { Go = go };
		foreach ( var go in Things.Keys.ToList() )
		{
			var thing = Things[go];
			var hide = hidden.Contains( go );
			thing.Apply( hide );
			if ( !go.IsValid() || !hide && thing.Seen >= 1f ) Things.Remove( go );
		}
	}

	protected override void OnDisabled()
	{
		foreach ( var go in _shifted ) if ( Networking.IsHost && go.IsValid() ) go.Tags.Remove( "debris" );
		_shifted.Clear();
		_covered.Clear();
		Leave( this );
	}

	/// <summary>A generator or a ship goes: the last one leaves nobody to bring things back.</summary>
	public static void Leave( Component one )
	{
		if ( one.Scene.GetAllComponents<CapCloak>().Any( c => c != one ) || one.Scene.GetAllComponents<CapFlightVehicle>().Any( c => c != one ) ) return;
		foreach ( var thing in Things.Values ) thing.Restore();
		Things.Clear();
	}

	public override void Settings( CapSettings s )
	{
		s.Number( "Size", Size, 1f, 1024f, v => { Size = v; } );
		s.Flag( "Cloak what is attached", CloakAttached, v => { CloakAttached = v; } );
		s.Flag( "Visible for its owner", VisibleForOwner, v => { VisibleForOwner = v; } );
		s.Flag( "Phase shifting: nothing touches what it hides", PhaseShifting, v => { PhaseShifting = v; } );
	}

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) => DisableUse ? null : new IPressable.Tooltip( Active ? "Decloak" : "Cloak", "visibility_off", Hint );
	bool IPressable.CanPress( IPressable.Event e ) => !DisableUse;
	bool IPressable.Press( IPressable.Event e )
	{
		if ( !Asked( "Cloaking Generator" ) ) SetActive( !Active );
		return true;
	}
}

/// <summary>
/// Jamming device: blocks rings, transporters and beaming inside its radius (see <see cref="IsJammed"/>).
/// </summary>
[Title( "Jamming Device" ), Icon( "wifi_off" ), Pip( PipCategory.Device )]
public class CapJammingDevice : CapDevice, Component.IPressable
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
		scene.GetAllComponents<CapJammingDevice>().Any( j => j.Active && j.WorldPosition.Distance( point ) < j.Size );

	ModelRenderer _light;

	protected override void OnStart()
	{
		if ( CapDeviceParts.HasModel( this ) ) return;
		CapDeviceParts.Part( GameObject, "body", CapDeviceParts.Box, new Vector3( 0, 0, 8 ), new Vector3( 16, 16, 16 ), new Color( 0.3f, 0.3f, 0.3f ) );
		_light = CapDeviceParts.Part( GameObject, "light", CapDeviceParts.Sphere, new Vector3( 0, 0, 18 ), new Vector3( 4, 4, 4 ), Color.Red, false ).Components.Get<ModelRenderer>();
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

	public override void Settings( CapSettings s )
	{
		s.Number( "Size", Size, 1f, 1024f, v => { Size = v; } );
	}

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) => new IPressable.Tooltip( Active ? "Stop jamming" : "Start jamming", "wifi_off", Hint );
	bool IPressable.CanPress( IPressable.Event e ) => true;
	bool IPressable.Press( IPressable.Event e )
	{
		if ( !Asked( "Jamming Device" ) ) Toggle();
		return true;
	}
}
