// Port of CAP's simple props and devices (reference/cap_lua/lua/entities/):
//  lights: atlantis_light (On, Brightness, Size, R/G/B, Disable Use), brazier (Disable Fire);
//  doors: cap_doors_frame + cap_doors (Toggle, Lockdown, Open output), cap_doors_contr (Press), dakara_door;
//  consoles: cap_console (lit while somebody is near, or a switch), control_panel (a keypad for the wire);
//  telchak (heals players around it; overheal past 190 makes them sick and drains them back; the NPCs around it make
//  peace with its owner while it is on).

/// <summary>Atlantis light / brazier: a switchable point light.</summary>
[Title( "CAP Light" ), Icon( "light" ), Pip( PipCategory.Device )]
public class CapLight : CapDevice, Component.IPressable
{
	[Property, Sync( SyncFlags.FromHost ), ClientEditable] public bool On { get; set; } = true;
	[Property, Sync( SyncFlags.FromHost ), ClientEditable] public Color LightColor { get; set; } = Color.White;
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Range( 0, 10 )] public float Brightness { get; set; } = 5f;
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Range( 16, 2048 )] public float Size { get; set; } = 500f;
	[Property, Sync( SyncFlags.FromHost ), ClientEditable] public bool DisableUse { get; set; }
	/// <summary>A brazier: a fire bowl instead of a wall lamp.</summary>
	[Property] public bool Brazier { get; set; }
	/// <summary>The brazier's flames (CAP: an env_fire on top of the model).</summary>
	[Property] public GameObject FirePrefab { get; set; }
	/// <summary>Which of CAP's three wall lamps, or of its six braziers, it is.</summary>
	[Property, Sync( SyncFlags.FromHost )] public int Look { get; set; }
	GameObject _fire;
	int _look;

	static readonly string[] Lamps = { "madman07/wall_decoration/decoration1", "madman07/wall_decoration/decoration2", "madman07/wall_decoration/decoration3" };
	static readonly string[] Braziers = { "boba_fett/props/brazier", "boba_fett/props/brazier2", "boba_fett/props/goauld_brazier", "boba_fett/props/jaffa_brazier", "boba_fett/props/ori_brazier", "boba_fett/props/ori_brazier2" };
	public static string ModelOf( bool brazier, int look ) => $"models/{(brazier ? Braziers : Lamps)[look.Clamp( 0, brazier ? 5 : 2 )]}.vmdl";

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
		if ( !CapDeviceParts.HasModel( this ) )
		{
			if ( Brazier ) CapDeviceParts.Part( GameObject, "bowl", CapDeviceParts.Box, new Vector3( 0, 0, 20 ), new Vector3( 24, 24, 40 ), new Color( 0.35f, 0.3f, 0.25f ) );
			else CapDeviceParts.Part( GameObject, "lamp", CapDeviceParts.Box, new Vector3( 0, 0, 30 ), new Vector3( 8, 16, 60 ), new Color( 0.7f, 0.7f, 0.65f ) );
		}
		_look = Look;
		var part = Look == 0 ? null : CapDeviceParts.Wear( this, ModelOf( Brazier, Look ) );
		var lamp = CapDeviceParts.Part( GameObject, "glow", CapDeviceParts.Sphere, new Vector3( Brazier ? 0 : 5, 0, Brazier ? 44 : 40 ), new Vector3( 10, 10, 10 ), LightColor, false );
		_glow = lamp.Components.Get<ModelRenderer>();
		_glow.Enabled = !CapDeviceParts.HasModel( this ); // CAP's model has its own lamp/fire
		_light = lamp.Components.Create<PointLight>();
		if ( Brazier && FirePrefab.IsValid() )
		{
			_fire = FirePrefab.Clone( new CloneConfig { Parent = GameObject, StartEnabled = true } );
			_fire.NetworkMode = NetworkMode.Never;
			_fire.Flags |= GameObjectFlags.NotSaved;
			_fire.LocalScale = 0.6f;
			SetFire();
		}
	}

	/// <summary>brazier.lua: on top of the model, or in the bowl of the Ori ones.</summary>
	void SetFire()
	{
		var model = GameObject.Children.FirstOrDefault( c => c.Name == "model" )?.Components.Get<ModelRenderer>()?.Model;
		var top = (model is null ? 40f : model.Bounds.Maxs.z) - (Look >= 4 ? 25f : 0f);
		_fire.LocalPosition = new Vector3( 0, 0, top - 4 );
		_light.GameObject.LocalPosition = new Vector3( 0, 0, top + 10 );
	}

	protected override void OnUpdate()
	{
		if ( !_light.IsValid() ) return;
		if ( _look != Look )
		{
			_look = Look;
			CapDeviceParts.Wear( this, ModelOf( Brazier, Look ) );
			if ( _fire.IsValid() ) SetFire();
		}
		var flicker = Brazier ? 0.85f + 0.15f * MathF.Sin( Time.Now * 17 ) * MathF.Sin( Time.Now * 7 ) : 1f;
		_light.Enabled = On;
		if ( _fire.IsValid() && _fire.Enabled != On ) _fire.Enabled = On;
		_light.LightColor = LightColor * Brightness * flicker;
		_light.Radius = Size;
		_glow.Tint = On ? LightColor : Color.Gray * 0.3f;
	}

	[Rpc.Host]
	void Toggle() => On = !On;

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) => DisableUse ? null : new IPressable.Tooltip( On ? "Turn off" : "Turn on", "light", Hint );
	bool IPressable.CanPress( IPressable.Event e ) => !DisableUse;
	bool IPressable.Press( IPressable.Event e )
	{
		if ( !Asked( Brazier ? "Brazier" : "Light" ) ) Toggle();
		return true;
	}

	public override void Settings( CapSettings s )
	{
		s.Pick( "Model", Brazier ? new List<string> { "Bronze", "Bronze, dark", "Goa'uld", "Jaffa", "Ori", "Ori, gold" } : new List<string> { "Decoration 1", "Decoration 2", "Decoration 3" }, Look, v => { Look = v; } );
		s.Colour( "Colour", LightColor, v => { LightColor = v; } );
		s.Number( "Brightness", Brightness, 0f, 10f, v => { Brightness = v; }, 0.1f );
		s.Number( "Size", Size, 16f, 2048f, v => { Size = v; } );
	}
}

public enum CapDoorModel
{
	Destiny,
	[Title( "Destiny, bridge" )] Bridge,
	[Title( "Atlantis 1" )] Atlantis1,
	[Title( "Atlantis 2" )] Atlantis2,
	[Title( "Atlantis 3" )] Atlantis3,
	[Title( "Atlantis 3, short frame" )] Atlantis3Short,
}

/// <summary>A CAP sliding door (cap_doors_frame + cap_doors, dakara_door). Press or Toggle to open/close.</summary>
[Title( "CAP Door" ), Icon( "door_sliding" ), Pip( PipCategory.Device )]
public class CapDoor : CapDevice, Component.IPressable, IPlayerControllable
{
	/// <summary>One of CAP's five doors, not a door of its own kind like Dakara's.</summary>
	[Property] public bool Changeable { get; set; }
	[Property, Sync( SyncFlags.FromHost )] public CapDoorModel Look { get; set; }
	/// <summary>capdoors.lua "red texture", on the frame of the first two Atlantis doors.</summary>
	[Property, Sync( SyncFlags.FromHost )] public bool RedFrame { get; set; }
	/// <summary>Opens and closes it from anywhere.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable] public ClientInput Key { get; set; }

	public bool HasCreatorInput => Key.UsesCreator;
	bool IPlayerControllable.CanControl( Player player ) => true;
	void IPlayerControllable.OnControl() { if ( Networking.IsHost && Key.Pressed() ) Switch(); }

	// frame | door
	static readonly string[] Looks =
	{
		"madman07/doors/dest_frame|madman07/doors/dest_door",
		"cryptalchemy_models/destiny/bridge_door/bridge_door_frame|cryptalchemy_models/destiny/bridge_door/bridge_door",
		"madman07/doors/atl_frame|madman07/doors/atl_door1",
		"madman07/doors/atl_frame|madman07/doors/atl_door2",
		"gmod4phun/props/atlantis_door_frame_2|madman07/doors/atl_door3",
		"gmod4phun/atl_frame3|madman07/doors/atl_door3",
	};
	/// <summary>The frame (0) or the door itself (1).</summary>
	public static string ModelOf( CapDoorModel look, int part ) => $"models/{Looks[(int)look].Split( '|' )[part]}.vmdl";

	[Property] public Vector3 Size { get; set; } = new( 8, 100, 110 );
	[Property] public Color Color { get; set; } = new( 0.5f, 0.5f, 0.55f );
	/// <summary>Opens upward instead of sideways.</summary>
	[Property] public bool SlideUp { get; set; }
	[Property] public float OpenTime { get; set; } = 1f;
	/// <summary>cap_doors_frame Sounds (the Destiny door by default).</summary>
	[Property, Group( "Sound" )] public string OpenSound { get; set; } = "door/dest_door_open.wav";
	[Property, Group( "Sound" )] public string CloseSound { get; set; } = "door/dest_door_close.wav";
	/// <summary>The ground shakes while it moves (Dakara's stone door).</summary>
	[Property, Group( "Sound" )] public bool Shakes { get; set; }

	[Sync( SyncFlags.FromHost )] public bool Open { get; set; }
	[Property, Sync( SyncFlags.FromHost ), ClientEditable] public bool Lockdown { get; set; }
	/// <summary>CAP "Disable Buttons Mode": controllers and Use can't operate it, only the Toggle signal.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable] public bool DisableButtons { get; set; }

	[SignalInput( Id = nameof( ToggleInput ), Default = true ), Title( "Toggle" )]
	public void ToggleInput() => Switch();

	/// <summary>Host: opens or closes it, unless it is locked down (<paramref name="forced"/>: all the same) or still moving.</summary>
	void Switch( bool forced = false )
	{
		if ( !Networking.IsHost ) return;
		if ( Lockdown && !forced )
		{
			if ( HasLocks ) CapFx.BroadcastSound( "gmod4phun/dest_door_lock_new.wav", WorldPosition, 1f, Game.Random.Float( 0.9f, 1.1f ) );
			return;
		}
		if ( Moving ) return;
		Open = !Open;
		_moved = 0;
	}

	/// <summary>cap_doors.lua Delay: nothing moves it again before that.</summary>
	bool Moving => Changeable && _moved < (Look == CapDoorModel.Bridge ? 6.5f : 2.5f);
	TimeSince _moved = 10f;
	bool _locking, _locked, _closing;

	/// <summary>Destiny's, with a lock on each side: the ones a Lucian door opener goes on.</summary>
	public bool HasLocks => Changeable && Look == CapDoorModel.Destiny;
	/// <summary>Host: a Lucian door opener works it. On Destiny's it has the locks themselves: lockdown doesn't stop it, and
	/// the door stays open (lucian_door_opener.lua calls the door, where lockdown is its frame's affair).</summary>
	public void Pick() => Switch( HasLocks );
	/// <summary>Where a lock of a Destiny door is on this machine, facing away from the door.</summary>
	public bool LockAt( bool left, out Transform at )
	{
		at = default;
		return HasLocks && _door.IsValid() && _door.TryGetBoneTransform( left ? "LeftLock" : "RightLock", out at );
	}
	[SignalInput( Id = nameof( LockdownInput ) ), Title( "Lockdown" )]
	public void LockdownInput( bool on ) { if ( Networking.IsHost ) Lockdown = on; }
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

	CapDoorModel _look;
	bool _red;

	/// <summary>Every machine: puts on the frame and the door chosen.</summary>
	void Remake()
	{
		if ( Changeable )
		{
			_look = Look;
			_red = RedFrame;
			if ( CapDeviceParts.Wear( this, ModelOf( Look, 0 ) )?.Components.Get<ModelRenderer>() is { } frame )
				frame.MaterialOverride = RedFrame && Look is CapDoorModel.Atlantis1 or CapDoorModel.Atlantis2 ? Material.Load( "materials/madman07/doors/atlwall_red.vmat" ) : null;
			_door.Model = Model.Load( ModelOf( Look, 1 ) );
			OpenSound = Look == CapDoorModel.Destiny ? "door/dest_door_open.wav" : Look == CapDoorModel.Bridge ? "cryptalchemy_sounds/destiny/bridge_door/bridge_door_open.wav" : "door/atlantis_door_open.wav";
			CloseSound = OpenSound.Replace( "_open", "_close" );
			_door.Sequence.Name = _shown ? "open" : "idle";
		}
		var b = _door.Model.Bounds;
		_block.Center = b.Center;
		_block.Scale = b.Size;
	}

	protected override void OnStart()
	{
		_moved = 10f;
		if ( CapDeviceParts.HasModel( this ) )
		{
			_door = Components.Get<SkinnedModelRenderer>( FindMode.EverythingInDescendants );
			if ( _door is null ) return;
			_block = _door.GameObject.Components.Create<BoxCollider>();
			_block.Flags |= ComponentFlags.NotSaved;
			Remake();
			return;
		}
		var frame = new Color( 0.3f, 0.3f, 0.32f );
		CapDeviceParts.Part( GameObject, "post_l", CapDeviceParts.Box, new Vector3( 0, Size.y * 0.5f + 6, Size.z * 0.5f ), new Vector3( Size.x + 4, 12, Size.z ), frame );
		CapDeviceParts.Part( GameObject, "post_r", CapDeviceParts.Box, new Vector3( 0, -Size.y * 0.5f - 6, Size.z * 0.5f ), new Vector3( Size.x + 4, 12, Size.z ), frame );
		CapDeviceParts.Part( GameObject, "lintel", CapDeviceParts.Box, new Vector3( 0, 0, Size.z + 6 ), new Vector3( Size.x + 4, Size.y + 24, 12 ), frame );
		_panel = CapDeviceParts.Part( GameObject, "panel", CapDeviceParts.Box, new Vector3( 0, 0, Size.z * 0.5f ), Size, Color );
	}

	protected override void OnUpdate()
	{
		if ( Changeable && _door.IsValid() && (_look != Look || _red != RedFrame) ) Remake();
		if ( _door.IsValid() && Open != _shown )
		{
			_shown = Open;
			_door.Sequence.Looping = false;
			_door.Sequence.Name = Open ? "open" : "close";
			_block.Enabled = !Open;
			CapFx.Sound( Open ? OpenSound : CloseSound, WorldPosition, 1f, Game.Random.Float( 0.9f, 1.1f ) );
			if ( Shakes ) CapFx.Shake( WorldPosition, 2f, 4f, 400f );
		}
		if ( !_panel.IsValid() ) return;
		_t = _t.Approach( Open ? 1 : 0, Time.Delta / MathF.Max( OpenTime, 0.05f ) );
		var offset = SlideUp ? new Vector3( 0, 0, Size.z * 0.95f * _t ) : new Vector3( 0, Size.y * 0.95f * _t, 0 );
		_panel.LocalPosition = new Vector3( 0, 0, Size.z * 0.5f ) + offset;
	}

	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost ) return;
		// Lockdown shuts it once, when it begins, from a wire or the menu
		if ( Lockdown != _locked )
		{
			_locked = Lockdown;
			_closing = Lockdown;
		}
		if ( _closing && !Moving )
		{
			_closing = false;
			if ( Open )
			{
				Open = false;
				_moved = 0;
				_locking = Changeable;
			}
		}
		if ( _locking && _moved > 2.5f )
		{
			_locking = false;
			if ( Lockdown ) CapFx.BroadcastSound( "gmod4phun/dest_door_lock_new.wav", WorldPosition, 1f, 1f );
		}
		OpenSignal.Emit( this, Open );
	}

	/// <summary>Host: a button works the door. Refused in lockdown, and in "buttons disabled" mode unless the button is
	/// its owner's.</summary>
	public void Work( GameObject button )
	{
		if ( DisableButtons && !CapFind.OwnedBy( button, CapDeviceParts.OwnerOf( GameObject ) ) ) return;
		Switch();
	}

	/// <summary>A player opens or closes it by hand.</summary>
	[Rpc.Host]
	void RequestToggle()
	{
		if ( !DisableButtons ) Switch();
	}

	public override void Settings( CapSettings s )
	{
		if ( Changeable )
		{
			s.Pick( "Model", new List<string> { "Destiny", "Destiny, bridge", "Atlantis 1", "Atlantis 2", "Atlantis 3", "Atlantis 3, short frame" }, (int)Look, v => { Look = (CapDoorModel)v; } );
			s.Flag( "Red frame (Atlantis 1 and 2)", RedFrame, v => { RedFrame = v; } );
		}
		s.Flag( HasLocks ? "Lockdown: only a Lucian opener opens it" : "Lockdown: nothing opens it", Lockdown, v => { Lockdown = v; } );
		s.Flag( "Only its own buttons and the wire work it", DisableButtons, v => { DisableButtons = v; } );
	}

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) =>
		Lockdown ? new IPressable.Tooltip( "Locked down", "lock", Hint ) : DisableButtons ? null : new IPressable.Tooltip( Open ? "Close" : "Open", "door_sliding", Hint );
	bool IPressable.CanPress( IPressable.Event e ) => !Lockdown && !DisableButtons;
	bool IPressable.Press( IPressable.Event e )
	{
		if ( !Asked( "Door" ) ) RequestToggle();
		return true;
	}
}

/// <summary>
/// A console or button. Press it (or the Pressed signal) to send a Pressed pulse and flip the Toggled output.
/// When <see cref="DoorRange"/> is set it also works the nearest <see cref="CapDoor"/> (cap_doors_contr), lit and
/// chiming for a second as its make does: Destiny's, Atlantis's, the Goa'uld's or the Ancients'.
/// </summary>
[Title( "CAP Console" ), Icon( "smart_button" ), Pip( PipCategory.Control )]
public class CapConsole : CapDevice, Component.IPressable
{
	[Property] public float DoorRange { get; set; }
	[Property] public Vector3 Size { get; set; } = new( 20, 30, 40 );
	[Property] public Color Color { get; set; } = new( 0.6f, 0.6f, 0.55f );
	[Property, Sync( SyncFlags.FromHost ), ClientEditable] public bool DisableUse { get; set; }
	/// <summary>cap_console: it lights up while a player is this close; 0 for a console that only answers Use.</summary>
	[Property] public float LightRange { get; set; }
	/// <summary>Off: Use switches it, instead of the people around it.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable] public bool AutoLight { get; set; } = true;
	/// <summary>cappanel.lua: CAP's other Atlantis console.</summary>
	[Property, Sync( SyncFlags.FromHost )] public bool Other { get; set; }
	bool _other;
	public static string ModelOf( bool other ) => other ? "models/zsdaniel/atlantis_console/console.vmdl" : "models/markjaw/atlantis_console/console.vmdl";

	[Sync( SyncFlags.FromHost )] public bool Toggled { get; private set; }
	/// <summary>The skin it shows for a second after a press.</summary>
	[Sync( SyncFlags.FromHost )] public int Lit { get; private set; }

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput( Default = true ), Title( "Pressed" )]
	public SignalOutput PressedSignal { get; set; } = new();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool, Title( "Toggled" )]
	public SignalOutput ToggledSignal { get; set; } = new();

	[SignalInput( Id = nameof( PressInput ), Default = true ), Title( "Press" )]
	public void PressInput() => DoPress();
	[SignalInput( Id = nameof( DisableUseInput ) ), Title( "Disable Use" )]
	public void DisableUseInput( bool v ) { if ( Networking.IsHost ) DisableUse = v; }

	ModelRenderer _button;
	ModelRenderer _model;
	TimeSince _pressed;
	TimeSince _looked;
	bool _near;

	/// <summary>The door it works.</summary>
	CapDoor Door() => DoorRange <= 0 ? null : Scene.GetAllComponents<CapDoor>().Where( d => d.WorldPosition.Distance( WorldPosition ) <= DoorRange )
		.OrderBy( d => d.WorldPosition.DistanceSquared( WorldPosition ) ).FirstOrDefault();

	protected override void OnStart()
	{
		if ( CapDeviceParts.HasModel( this ) )
		{
			_model = Components.Get<ModelRenderer>( FindMode.EverythingInDescendants );
			return;
		}
		CapDeviceParts.Part( GameObject, "body", CapDeviceParts.Box, new Vector3( 0, 0, Size.z * 0.5f ), Size, Color );
		_button = CapDeviceParts.Part( GameObject, "button", CapDeviceParts.Sphere, new Vector3( Size.x * 0.5f, 0, Size.z * 0.75f ), new Vector3( 4, 8, 8 ), Color.Cyan, false ).Components.Get<ModelRenderer>();
	}

	protected override void OnUpdate()
	{
		if ( _button.IsValid() ) _button.Tint = Toggled ? new Color( 0.3f, 1f, 0.5f ) : new Color( 0.2f, 0.6f, 1f );
		if ( !_model.IsValid() ) return;
		if ( _other != Other )
		{
			_other = Other;
			CapDeviceParts.Wear( this, ModelOf( Other ) );
		}
		if ( LightRange > 0f && AutoLight && _looked > 0.5f )
		{
			_looked = 0;
			_near = Scene.GetAllComponents<PlayerController>().Any( p => p.WorldPosition.Distance( WorldPosition ) < LightRange );
		}
		var skin = Lit > 0 ? $"skin{Lit}" : LightRange > 0f && (AutoLight ? _near : Toggled) ? "skin1" : "default";
		if ( _model.MaterialGroup != skin ) _model.MaterialGroup = skin;
	}

	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost ) return;
		if ( Lit > 0 && _pressed > 1f ) Lit = 0;
		ToggledSignal.Emit( this, Toggled );
	}

	[Rpc.Host]
	void DoPress()
	{
		if ( DoorRange > 0f && Lit > 0 ) return; // a second between two presses
		Toggled = !Toggled;
		PressedSignal.Emit( this );
		if ( DoorRange <= 0f ) return;

		var door = Door();
		var make = _model.IsValid() ? _model.Model?.ResourcePath ?? "" : "";
		var destiny = make.Contains( "destinybutton" );
		var locked = destiny && door.IsValid() && door.Lockdown;
		Lit = !destiny ? 1 : !door.IsValid() ? 0 : locked ? 3 : door.Open ? 2 : 1;
		_pressed = 0;
		var sound = destiny ? locked ? "gmod4phun/dest_door_lock_new.wav" : "door/dest_door_button.wav"
			: make.Contains( "atlantis_button" ) ? "door/atlantis_door_chime.wav"
			: make.Contains( "goauld_panel" ) ? Game.Random.Int( 0, 1 ) == 0 ? "button/ring_button1.mp3" : "button/ring_button2.mp3"
			: Game.Random.Int( 0, 1 ) == 0 ? "button/ancient_button1.wav" : "button/ancient_button2.wav";
		CapFx.BroadcastSound( sound, WorldPosition, 1f, Game.Random.Float( 0.9f, 1.1f ) );
		if ( door.IsValid() ) door.Work( GameObject );
	}

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) => DisableUse ? null : new IPressable.Tooltip( "Press", "smart_button", Hint );
	bool IPressable.CanPress( IPressable.Event e ) => !DisableUse;
	bool IPressable.Press( IPressable.Event e )
	{
		if ( !Asked( "Console" ) ) DoPress();
		return true;
	}

	public override void Settings( CapSettings s )
	{
		if ( LightRange <= 0f ) return;
		s.Pick( "Model", new List<string> { "Atlantis 1", "Atlantis 2" }, Other ? 1 : 0, v => { Other = v == 1; } );
		s.Flag( "Lights up when someone is near", AutoLight, v => { AutoLight = v; } );
	}
}

/// <summary>Goa'uld Tel'chak healing device: heals the players near it while active.</summary>
[Title( "Tel'chak" ), Icon( "healing" ), Pip( PipCategory.Device )]
public class CapTelchak : CapDevice, Component.IPressable
{
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Range( 50, 1000 )] public float Range { get; set; } = 300f;
	/// <summary>CAP makes whoever stays too long sick: they lose what they gained, and more.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable] public bool Overheals { get; set; } = true;

	public override void Settings( CapSettings s )
	{
		s.Number( "Range", Range, 50f, 1000f, v => { Range = v; }, 10f );
		s.Flag( "Staying too long makes you sick", Overheals, v => { Overheals = v; } );
	}

	[Sync( SyncFlags.FromHost )] public bool Active { get; set; }

	[SignalInput( Id = nameof( ActivateInput ), Default = true ), Title( "Activate" )]
	public void ActivateInput( bool on ) { if ( Networking.IsHost ) Active = on; }

	readonly HashSet<Player> _sick = new();
	/// <summary>The NPCs it has calmed, and towards whom.</summary>
	readonly Dictionary<Sandbox.Npcs.BaseNpc, GameObject> _calm = new();

	/// <summary>Host: AddEntityRelationship: the NPCs around it leave its owner alone, until it goes off.</summary>
	void CalmNpcs()
	{
		var owner = CapDeviceParts.OwnerOf( GameObject )?.Id;
		var mine = Active && owner is not null ? Scene.GetAllComponents<Player>().FirstOrDefault( p => p.Network.Owner?.Id == owner )?.GameObject : null;
		foreach ( var (npc, whom) in _calm.ToList() )
		{
			if ( npc.IsValid() && whom == mine && whom.IsValid() ) continue;
			_calm.Remove( npc );
			if ( npc.IsValid() && whom.IsValid() ) npc.ClearRelationship( whom );
		}
		if ( !mine.IsValid() ) return;
		foreach ( var npc in Scene.GetAllComponents<Sandbox.Npcs.BaseNpc>() )
		{
			if ( _calm.ContainsKey( npc ) || npc.WorldPosition.Distance( WorldPosition ) > Range ) continue;
			npc.SetRelationship( mine, Sandbox.Npcs.Disposition.Friendly, 999 );
			_calm[npc] = mine;
		}
	}

	TimeSince _tick;
	TimeSince _heal;
	ModelRenderer _glow;
	PointLight _light;
	SoundHandle _loop;

	protected override void OnStart()
	{
		var lamp = new GameObject( GameObject, true, "light" ) { NetworkMode = NetworkMode.Never, Flags = GameObjectFlags.NotSaved, LocalPosition = Vector3.Up * 14f };
		_light = lamp.Components.Create<PointLight>();
		_light.LightColor = Color.White * 2f;
		_light.Radius = 120f;
		_light.Enabled = false;
		if ( CapDeviceParts.HasModel( this ) ) return;
		CapDeviceParts.Part( GameObject, "box", CapDeviceParts.Box, new Vector3( 0, 0, 8 ), new Vector3( 24, 16, 16 ), new Color( 0.7f, 0.55f, 0.2f ) );
		_glow = CapDeviceParts.Part( GameObject, "glow", CapDeviceParts.Sphere, new Vector3( 0, 0, 18 ), new Vector3( 8, 8, 4 ), Color.Gray, false ).Components.Get<ModelRenderer>();
	}

	protected override void OnUpdate()
	{
		if ( _glow.IsValid() ) _glow.Tint = Active ? new Color( 1f, 0.9f, 0.4f ) : Color.Gray;
		CapGadgetSkin.Set( GameObject, Active );
		if ( _light.IsValid() ) _light.Enabled = Active;
		if ( Active && (!_loop.IsValid() || !_loop.IsPlaying) ) _loop = CapFx.Play( "tech/telchak_loop", WorldPosition, 0.8f, 1f );
		else if ( !Active && _loop.IsValid() && _loop.IsPlaying ) _loop.Stop( 2f );
		if ( _loop.IsValid() ) _loop.Position = WorldPosition;
	}

	protected override void OnDestroy()
	{
		if ( _loop.IsValid() ) _loop.Stop( 0.2f );
		foreach ( var (npc, whom) in _calm )
			if ( npc.IsValid() && whom.IsValid() ) npc.ClearRelationship( whom );
	}

	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost || _tick < 0.1f ) return;
		_tick = 0;

		// Overhealed players slowly lose it again (CAP SickPlayers: -2 every 0.05 s down to 20..60)
		foreach ( var p in _sick.ToList() )
		{
			if ( !p.IsValid() || p.Health < 40 ) { _sick.Remove( p ); continue; }
			p.Health -= 4f;
		}

		if ( _heal < 0.5f ) return;
		_heal = 0;
		CalmNpcs();
		if ( !Active ) return;
		foreach ( var p in Scene.GetAllComponents<Player>() )
		{
			var dist = p.WorldPosition.Distance( WorldPosition );
			if ( dist >= Range || _sick.Contains( p ) || CapCombat.IsUntouchable( p ) ) continue;
			if ( Overheals && p.Health > 190 ) { _sick.Add( p ); continue; }
			if ( !Overheals && p.Health >= p.MaxHealth ) continue;
			p.Health = MathF.Min( Overheals ? 200 : p.MaxHealth, p.Health + (Range - dist) / 200f );
		}
	}

	[Rpc.Host]
	void Toggle() => Active = !Active;

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) => new IPressable.Tooltip( Active ? "Switch off" : "Switch on", "healing", Hint );
	bool IPressable.CanPress( IPressable.Event e ) => true;
	bool IPressable.Press( IPressable.Event e )
	{
		if ( !Asked( "Tel'chak" ) ) Toggle();
		return true;
	}
}
