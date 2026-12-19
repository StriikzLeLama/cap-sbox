// Port of CAP's simple props and devices (reference/cap_lua/lua/entities/):
//  ramps: ramp, ramp_2, future_ramp, goauld_ramp, icarus_ramp, sgc_ramp, sgu_ramp (static props; the alarm,
//    smoke and lightning effects of the SGC/Icarus ramps are not ported);
//  lights: atlantis_light (On, Brightness, Size, R/G/B, Disable Use), brazier (Disable Fire);
//  doors: cap_doors_frame + cap_doors (Toggle, Lockdown, Open output), cap_doors_contr (Press), dakara_door;
//  consoles: cap_console, control_panel, ancient_control_panel (a press button with Pressed outputs);
//  obelisks: ancient_obelisk, sodan_obelisk (send players around them to another obelisk on the same frequency);
//  telchak (heals players around it; overheal past 190 makes them sick and drains them back).
// Not ported: door models/variants and sounds, the Sodan cloak and code menu, the Ancient obelisk's automatic
// 60 s teleport and gate pairing, Tel'chak reviving the dead and calming NPCs.

/// <summary>A ramp or other static CAP prop, shown as a placeholder slope until its model is converted.</summary>
[Title( "CAP Ramp" ), Icon( "stairs" )]
public class CapRamp : Component, Global.ISpawnEvents
{
	[Property] public Vector3 Size { get; set; } = new( 200, 120, 60 );
	[Property] public Color Color { get; set; } = new( 0.5f, 0.5f, 0.52f );

	// StarGate.RampOffset (stargate/shared/init.lua): where a gate / DHD spawned onto this ramp goes, in the ramp's frame.
	[Property] public bool HasGateSlot { get; set; }
	[Property] public Vector3 GateOffset { get; set; }
	[Property] public Angles GateAngles { get; set; }
	[Property] public bool HasDhdSlot { get; set; }
	[Property] public Vector3 DhdOffset { get; set; }
	[Property] public Angles DhdAngles { get; set; }

	void Global.ISpawnEvents.OnSpawn( Global.ISpawnEvents.SpawnData e ) { }

	/// <summary>CartersRamps: a gate (or DHD) spawned while looking at this ramp snaps into its slot.</summary>
	void Global.ISpawnEvents.OnPostSpawn( Global.ISpawnEvents.PostSpawnData e )
	{
		if ( !Networking.IsHost || e.Objects is null ) return;
		var box = GameObject.GetBounds();
		if ( !new BBox( box.Mins - 8, box.Maxs + 8 ).Contains( e.Transform.Position ) ) return;
		foreach ( var go in e.Objects )
		{
			if ( !go.IsValid() ) continue;
			if ( HasGateSlot && go.Components.Get<Stargate>() is { } gate && gate.Type != GateType.Supergate && gate.Type != GateType.Orlin )
				Place( go, GateOffset, GateAngles, gate.LocalCenter ); // CAP's gate origin is its centre, ours its bottom
			else if ( HasDhdSlot && go.Components.Get<Dhd>() is not null )
				Place( go, DhdOffset, DhdAngles, Vector3.Zero );
		}
	}

	void Place( GameObject go, Vector3 offset, Angles angles, Vector3 centre )
	{
		var rot = WorldRotation * angles.ToRotation();
		var pos = WorldTransform.PointToWorld( offset ) - rot * centre;
		// one per slot ("Check, if there is already a gate snapped to it")
		if ( Scene.GetAllComponents<Stargate>().Any( g => g.GameObject != go && g.WorldPosition.Distance( pos ) < 40 ) ) return;
		go.WorldPosition = pos;
		go.WorldRotation = rot;
		go.Transform.ClearInterpolation();
		// ponytail: not welded; move the ramp and the gate stays (CAP welds them).
	}

	protected override void OnStart()
	{
		if ( DeviceParts.HasModel( this ) ) return;
		// ponytail: a tilted slab, not the real ramp shape; collision follows it
		var slope = MathF.Atan2( Size.z, Size.x ).RadianToDegree();
		var length = MathF.Sqrt( Size.x * Size.x + Size.z * Size.z );
		DeviceParts.Part( GameObject, "slope", DeviceParts.Box, new Vector3( 0, 0, Size.z * 0.5f ), new Vector3( length, Size.y, 6 ), Color, true, Rotation.FromPitch( -slope ) );
		DeviceParts.Part( GameObject, "deck", DeviceParts.Box, new Vector3( Size.x * 0.5f + 40, 0, Size.z - 3 ), new Vector3( 80, Size.y, 6 ), Color );
	}
}

/// <summary>Atlantis light / brazier: a switchable point light.</summary>
[Title( "CAP Light" ), Icon( "light" ), Pip( PipCategory.Device )]
public class CapLight : Component, Component.IPressable
{
	[Property, Sync( SyncFlags.FromHost ), ClientEditable] public bool On { get; set; } = true;
	[Property, Sync( SyncFlags.FromHost ), ClientEditable] public Color LightColor { get; set; } = new( 0.7f, 0.85f, 1f );
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Range( 0, 10 )] public float Brightness { get; set; } = 1.5f;
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Range( 16, 2048 )] public float Size { get; set; } = 400f;
	[Property, Sync( SyncFlags.FromHost ), ClientEditable] public bool DisableUse { get; set; }
	/// <summary>A brazier: a fire bowl instead of a wall lamp.</summary>
	[Property] public bool Brazier { get; set; }
	/// <summary>The brazier's flames (CAP: an env_fire on top of the model).</summary>
	[Property] public GameObject FirePrefab { get; set; }
	GameObject _fire;

	[SignalInput( Id = nameof( OnInput ), Default = true ), Title( "On" )]
	public void OnInput( bool on ) { if ( Networking.IsHost ) On = Brazier ? !on : on; } // brazier input is "Disable Fire"
	[SignalInput( Id = nameof( BrightnessInput ) ), Title( "Brightness" )]
	public void BrightnessInput( float v ) { if ( Networking.IsHost ) Brightness = v.Clamp( 0, 10 ); }
	[SignalInput( Id = nameof( SizeInput ) ), Title( "Size" )]
	public void SizeInput( float v ) { if ( Networking.IsHost ) Size = v.Clamp( 16, 2048 ); }
	[SignalInput( Id = nameof( RInput ) ), Title( "R" )]
	public void RInput( float v ) { if ( Networking.IsHost ) LightColor = LightColor.WithRed( v / 255f ); }
	[SignalInput( Id = nameof( GInput ) ), Title( "G" )]
	public void GInput( float v ) { if ( Networking.IsHost ) LightColor = LightColor.WithGreen( v / 255f ); }
	[SignalInput( Id = nameof( BInput ) ), Title( "B" )]
	public void BInput( float v ) { if ( Networking.IsHost ) LightColor = LightColor.WithBlue( v / 255f ); }
	[SignalInput( Id = nameof( DisableUseInput ) ), Title( "Disable Use" )]
	public void DisableUseInput( bool v ) { if ( Networking.IsHost ) DisableUse = v; }

	PointLight _light;
	ModelRenderer _glow;

	protected override void OnStart()
	{
		if ( !DeviceParts.HasModel( this ) )
		{
			if ( Brazier ) DeviceParts.Part( GameObject, "bowl", DeviceParts.Box, new Vector3( 0, 0, 20 ), new Vector3( 24, 24, 40 ), new Color( 0.35f, 0.3f, 0.25f ) );
			else DeviceParts.Part( GameObject, "lamp", DeviceParts.Box, new Vector3( 0, 0, 30 ), new Vector3( 8, 16, 60 ), new Color( 0.7f, 0.7f, 0.65f ) );
		}
		var lamp = DeviceParts.Part( GameObject, "glow", DeviceParts.Sphere, new Vector3( Brazier ? 0 : 5, 0, Brazier ? 44 : 40 ), new Vector3( 10, 10, 10 ), LightColor, false );
		_glow = lamp.Components.Get<ModelRenderer>();
		_glow.Enabled = !DeviceParts.HasModel( this ); // CAP's model has its own lamp/fire
		_light = lamp.Components.Create<PointLight>();
		if ( Brazier && FirePrefab.IsValid() )
		{
			var top = GameObject.GetBounds().Maxs.z - WorldPosition.z;
			_fire = FirePrefab.Clone( new CloneConfig { Parent = GameObject, Transform = new Transform( new Vector3( 0, 0, top - 4 ) ), StartEnabled = true } );
			_fire.NetworkMode = NetworkMode.Never;
			_fire.LocalScale = 0.6f;
			lamp.LocalPosition = new Vector3( 0, 0, top + 10 );
		}
	}

	protected override void OnUpdate()
	{
		if ( !_light.IsValid() ) return;
		var flicker = Brazier ? 0.85f + 0.15f * MathF.Sin( Time.Now * 17 ) * MathF.Sin( Time.Now * 7 ) : 1f;
		_light.Enabled = On;
		if ( _fire.IsValid() && _fire.Enabled != On ) _fire.Enabled = On;
		_light.LightColor = LightColor * Brightness * flicker;
		_light.Radius = Size;
		_glow.Tint = On ? LightColor : Color.Gray * 0.3f;
	}

	[Rpc.Host]
	void Toggle() => On = !On;

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) => DisableUse ? null : new IPressable.Tooltip( On ? "Turn off" : "Turn on", "light", null );
	bool IPressable.CanPress( IPressable.Event e ) => !DisableUse;
	bool IPressable.Press( IPressable.Event e ) { Toggle(); return true; }
}

/// <summary>A CAP sliding door (cap_doors_frame + cap_doors, dakara_door). Press or Toggle to open/close.</summary>
[Title( "CAP Door" ), Icon( "door_sliding" ), Pip( PipCategory.Device )]
public class CapDoor : Component, Component.IPressable
{
	[Property] public Vector3 Size { get; set; } = new( 8, 100, 110 );
	[Property] public Color Color { get; set; } = new( 0.5f, 0.5f, 0.55f );
	/// <summary>Opens upward instead of sideways.</summary>
	[Property] public bool SlideUp { get; set; }
	[Property] public float OpenTime { get; set; } = 1f;
	/// <summary>cap_doors_frame Sounds (the Destiny door by default).</summary>
	[Property, Group( "Sound" )] public string OpenSound { get; set; } = "door/dest_door_open.wav";
	[Property, Group( "Sound" )] public string CloseSound { get; set; } = "door/dest_door_close.wav";

	[Sync( SyncFlags.FromHost )] public bool Open { get; set; }
	[Property, Sync( SyncFlags.FromHost ), ClientEditable] public bool Lockdown { get; set; }
	/// <summary>CAP "Disable Buttons Mode": controllers and Use can't operate it, only the Toggle signal.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable] public bool DisableButtons { get; set; }

	[SignalInput( Id = nameof( ToggleInput ), Default = true ), Title( "Toggle" )]
	public void ToggleInput() { if ( Networking.IsHost && !Lockdown ) Open = !Open; }

	/// <summary>Lucian door opener (weapons/).</summary>
	public void Toggle() => ToggleInput();
	[SignalInput( Id = nameof( LockdownInput ) ), Title( "Lockdown" )]
	public void LockdownInput( bool on ) { if ( Networking.IsHost ) { Lockdown = on; if ( on ) Open = false; } }
	[SignalInput( Id = nameof( DisableButtonsInput ) ), Title( "Disable Buttons Mode" )]
	public void DisableButtonsInput( bool on ) { if ( Networking.IsHost ) DisableButtons = on; }

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool( Default = true ), Title( "Open" )]
	public SignalOutput OpenSignal { get; set; } = new();

	GameObject _panel;
	float _t;
	// With CAP's model: the door plays its open/close sequences (cap_doors.lua) and a box on it blocks while closed.
	SkinnedModelRenderer _door;
	BoxCollider _block;
	bool _shown;

	protected override void OnStart()
	{
		if ( DeviceParts.HasModel( this ) )
		{
			_door = Components.Get<SkinnedModelRenderer>( FindMode.EverythingInDescendants );
			if ( _door is null ) return;
			var b = _door.Model.Bounds;
			_block = _door.GameObject.Components.Create<BoxCollider>();
			_block.Center = b.Center;
			_block.Scale = b.Size;
			return;
		}
		var frame = new Color( 0.3f, 0.3f, 0.32f );
		DeviceParts.Part( GameObject, "post_l", DeviceParts.Box, new Vector3( 0, Size.y * 0.5f + 6, Size.z * 0.5f ), new Vector3( Size.x + 4, 12, Size.z ), frame );
		DeviceParts.Part( GameObject, "post_r", DeviceParts.Box, new Vector3( 0, -Size.y * 0.5f - 6, Size.z * 0.5f ), new Vector3( Size.x + 4, 12, Size.z ), frame );
		DeviceParts.Part( GameObject, "lintel", DeviceParts.Box, new Vector3( 0, 0, Size.z + 6 ), new Vector3( Size.x + 4, Size.y + 24, 12 ), frame );
		_panel = DeviceParts.Part( GameObject, "panel", DeviceParts.Box, new Vector3( 0, 0, Size.z * 0.5f ), Size, Color );
	}

	protected override void OnUpdate()
	{
		if ( _door.IsValid() && Open != _shown )
		{
			_shown = Open;
			_door.Sequence.Looping = false;
			_door.Sequence.Name = Open ? "open" : "close";
			_block.Enabled = !Open;
			CapFx.Sound( Open ? OpenSound : CloseSound, WorldPosition, 1f, Game.Random.Float( 0.9f, 1.1f ) );
		}
		if ( !_panel.IsValid() ) return;
		_t = _t.Approach( Open ? 1 : 0, Time.Delta / MathF.Max( OpenTime, 0.05f ) );
		var offset = SlideUp ? new Vector3( 0, 0, Size.z * 0.95f * _t ) : new Vector3( 0, Size.y * 0.95f * _t, 0 );
		_panel.LocalPosition = new Vector3( 0, 0, Size.z * 0.5f ) + offset;
	}

	protected override void OnFixedUpdate()
	{
		if ( Networking.IsHost ) OpenSignal.Emit( this, Open );
	}

	/// <summary>A controller or a player asks to toggle the door. Refused in lockdown or buttons-disabled mode.</summary>
	public void RequestToggle()
	{
		if ( !Networking.IsHost ) { RequestToggleRpc(); return; }
		if ( !Lockdown && !DisableButtons ) Open = !Open;
	}

	[Rpc.Host]
	void RequestToggleRpc() => RequestToggle();

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) =>
		Lockdown ? new( "Locked down", "lock", null ) : DisableButtons ? null : new( Open ? "Close" : "Open", "door_sliding", null );
	bool IPressable.CanPress( IPressable.Event e ) => !Lockdown && !DisableButtons;
	bool IPressable.Press( IPressable.Event e ) { RequestToggle(); return true; }
}

/// <summary>
/// A console or button. Press it (or the Pressed signal) to send a Pressed pulse and flip the Toggled output.
/// When <see cref="DoorRange"/> is set it also works the nearest <see cref="CapDoor"/> (cap_doors_contr).
/// </summary>
[Title( "CAP Console" ), Icon( "smart_button" ), Pip( PipCategory.Control )]
public class CapConsole : Component, Component.IPressable
{
	[Property] public float DoorRange { get; set; }
	[Property] public Vector3 Size { get; set; } = new( 20, 30, 40 );
	[Property] public Color Color { get; set; } = new( 0.6f, 0.6f, 0.55f );
	[Property, Sync( SyncFlags.FromHost ), ClientEditable] public bool DisableUse { get; set; }

	[Sync( SyncFlags.FromHost )] public bool Toggled { get; private set; }

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput( Default = true ), Title( "Pressed" )]
	public SignalOutput PressedSignal { get; set; } = new();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool, Title( "Toggled" )]
	public SignalOutput ToggledSignal { get; set; } = new();

	[SignalInput( Id = nameof( PressInput ), Default = true ), Title( "Press" )]
	public void PressInput() => DoPress();
	[SignalInput( Id = nameof( DisableUseInput ) ), Title( "Disable Use" )]
	public void DisableUseInput( bool v ) { if ( Networking.IsHost ) DisableUse = v; }

	ModelRenderer _button;

	protected override void OnStart()
	{
		if ( DeviceParts.HasModel( this ) ) return;
		DeviceParts.Part( GameObject, "body", DeviceParts.Box, new Vector3( 0, 0, Size.z * 0.5f ), Size, Color );
		_button = DeviceParts.Part( GameObject, "button", DeviceParts.Sphere, new Vector3( Size.x * 0.5f, 0, Size.z * 0.75f ), new Vector3( 4, 8, 8 ), Color.Cyan, false ).Components.Get<ModelRenderer>();
	}

	protected override void OnUpdate()
	{
		if ( _button.IsValid() ) _button.Tint = Toggled ? new Color( 0.3f, 1f, 0.5f ) : new Color( 0.2f, 0.6f, 1f );
	}

	protected override void OnFixedUpdate()
	{
		if ( Networking.IsHost ) ToggledSignal.Emit( this, Toggled );
	}

	[Rpc.Host]
	void DoPress()
	{
		Toggled = !Toggled;
		PressedSignal.Emit( this );
		if ( DoorRange > 0 )
			Scene.GetAllComponents<CapDoor>().Where( d => d.WorldPosition.Distance( WorldPosition ) <= DoorRange )
				.OrderBy( d => d.WorldPosition.DistanceSquared( WorldPosition ) ).FirstOrDefault()?.RequestToggle();
	}

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) => DisableUse ? null : new IPressable.Tooltip( "Press", "smart_button", null );
	bool IPressable.CanPress( IPressable.Event e ) => !DisableUse;
	bool IPressable.Press( IPressable.Event e ) { DoPress(); return true; }
}

/// <summary>
/// Ancient / Sodan obelisk. Press it: after a short charge, the players around it are sent to the next obelisk on
/// the same frequency, keeping their place relative to the obelisk.
/// </summary>
[Title( "CAP Obelisk" ), Icon( "change_history" ), Pip( PipCategory.Device )]
public class CapObelisk : Component, Component.IPressable
{
	[Property, Sync( SyncFlags.FromHost ), ClientEditable] public int Frequency { get; set; }
	[Property] public float Range { get; set; } = 150f;
	[Property] public float ChargeTime { get; set; } = 3f;

	[Sync( SyncFlags.FromHost )] public bool Charging { get; private set; }

	[SignalInput( Id = nameof( TeleportInput ), Default = true ), Title( "Teleport" )]
	public void TeleportInput() => Activate();

	TimeSince _charge;
	ModelRenderer _crystal;

	protected override void OnStart()
	{
		if ( DeviceParts.HasModel( this ) ) return;
		DeviceParts.Part( GameObject, "pillar", DeviceParts.Box, new Vector3( 0, 0, 80 ), new Vector3( 30, 30, 160 ), new Color( 0.45f, 0.45f, 0.5f ) );
		_crystal = DeviceParts.Part( GameObject, "crystal", DeviceParts.Sphere, new Vector3( 16, 0, 120 ), new Vector3( 4, 10, 10 ), Color.Cyan, false ).Components.Get<ModelRenderer>();
	}

	protected override void OnUpdate()
	{
		if ( _crystal.IsValid() ) _crystal.Tint = Charging ? Color.White : new Color( 0.2f, 0.6f, 0.9f );
	}

	public void Activate()
	{
		if ( !Networking.IsHost ) { RequestActivate(); return; }
		if ( Charging ) return;
		Charging = true;
		_charge = 0;
	}

	[Rpc.Host]
	void RequestActivate() => Activate();

	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost || !Charging || _charge < ChargeTime ) return;
		Charging = false;

		var all = Scene.GetAllComponents<CapObelisk>().Where( o => o.Frequency == Frequency ).OrderBy( o => o.GameObject.Id ).ToList();
		if ( all.Count < 2 ) return;
		var target = all[(all.IndexOf( this ) + 1) % all.Count];
		if ( JammingDevice.IsJammed( Scene, WorldPosition ) || JammingDevice.IsJammed( Scene, target.WorldPosition ) ) return;

		var turn = Rotation.FromYaw( target.WorldRotation.Yaw() - WorldRotation.Yaw() );
		foreach ( var p in Scene.GetAllComponents<PlayerController>().Where( p => p.WorldPosition.Distance( WorldPosition ) < Range ).ToList() )
		{
			var local = WorldTransform.PointToLocal( p.WorldPosition );
			MovePlayer( p.GameObject, target.WorldTransform.PointToWorld( local ) + Vector3.Up * 5, turn );
		}
	}

	[Rpc.Broadcast( NetFlags.HostOnly )]
	static void MovePlayer( GameObject go, Vector3 pos, Rotation turn )
	{
		if ( !go.IsValid() || go.IsProxy ) return;
		go.WorldPosition = pos;
		if ( go.Components.Get<PlayerController>() is { } pc ) pc.EyeAngles = (turn * pc.EyeAngles.ToRotation()).Angles().WithRoll( 0 );
		go.Transform.ClearInterpolation();
	}

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) => Charging ? null : new IPressable.Tooltip( "Activate obelisk", "change_history", null );
	bool IPressable.CanPress( IPressable.Event e ) => !Charging;
	bool IPressable.Press( IPressable.Event e ) { Activate(); return true; }
}

/// <summary>Goa'uld Tel'chak healing device: heals the players near it while active.</summary>
[Title( "Tel'chak" ), Icon( "healing" ), Pip( PipCategory.Device )]
public class Telchak : Component, Component.IPressable
{
	[Property] public float Range { get; set; } = 300f;
	[Sync( SyncFlags.FromHost )] public bool Active { get; set; }

	[SignalInput( Id = nameof( ActivateInput ), Default = true ), Title( "Activate" )]
	public void ActivateInput( bool on ) { if ( Networking.IsHost ) Active = on; }

	readonly HashSet<Player> _sick = new();
	TimeSince _tick;
	ModelRenderer _glow;

	protected override void OnStart()
	{
		if ( DeviceParts.HasModel( this ) ) return;
		DeviceParts.Part( GameObject, "box", DeviceParts.Box, new Vector3( 0, 0, 8 ), new Vector3( 24, 16, 16 ), new Color( 0.7f, 0.55f, 0.2f ) );
		_glow = DeviceParts.Part( GameObject, "glow", DeviceParts.Sphere, new Vector3( 0, 0, 18 ), new Vector3( 8, 8, 4 ), Color.Gray, false ).Components.Get<ModelRenderer>();
	}

	protected override void OnUpdate()
	{
		if ( _glow.IsValid() ) _glow.Tint = Active ? new Color( 1f, 0.9f, 0.4f ) : Color.Gray;
	}

	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost || _tick < 0.1f ) return;
		_tick = 0;

		// Overhealed players slowly lose it again (CAP SickPlayers: -2 every 0.05 s down to 20..60)
		foreach ( var p in _sick.ToList() )
		{
			if ( !p.IsValid() || p.Health < 40 ) { _sick.Remove( p ); continue; }
			p.Health -= 4;
		}

		if ( !Active ) return;
		foreach ( var p in Scene.GetAllComponents<Player>() )
		{
			var dist = p.WorldPosition.Distance( WorldPosition );
			if ( dist >= Range || _sick.Contains( p ) ) continue;
			if ( p.Health > 190 ) { _sick.Add( p ); continue; }
			p.Health = MathF.Min( 200, p.Health + (Range - dist) / 200f );
		}
	}

	[Rpc.Host]
	void Toggle() => Active = !Active;

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) => new IPressable.Tooltip( Active ? "Switch off" : "Switch on", "healing", null );
	bool IPressable.CanPress( IPressable.Event e ) => true;
	bool IPressable.Press( IPressable.Event e ) { Toggle(); return true; }
}
