// Small CAP devices. Ports of reference/cap_lua/lua/entities/ (CC BY-NC-SA 4.0 / GPL, see LICENSE.md):
//   anti_prior.lua               Use toggles it; nobody but its owner may noclip within 800 units (skin 1 while on)
//   arthur_mantle/               Use toggles Merlin's cloak on you: hidden from whoever isn't under it;
//                                the cloaked can read what stands on it, and answer (CapMantleRiddle)
//   call_forwarding_device.lua   Use toggles it; players and NPCs dialling into the gate nearest it (within 1000) bounce back
//   lantean_holo.lua             someone standing at it lights a star map and its hum
//   destiny_timer.lua            Use opens its window: a countdown that can follow its gate and close it at zero
//   molecular_construction_device/  Use opens the list of what it builds, which slowly materialises above it
// Not ported: the Ancient digits of the timer (their font has no licence to ship), the MCD's shield settings (Alt + Use on the finished device has them).

/// <summary>Skin helper shared by these devices: CAP's SetSkin(1) is the converted model's "skin1" material group.</summary>
public static class CapGadgetSkin
{
	public static void Set( GameObject go, bool on )
	{
		foreach ( var mr in go.GetComponentsInChildren<ModelRenderer>() )
		{
			var want = on ? "skin1" : "default";
			if ( mr.MaterialGroup != want ) mr.MaterialGroup = want;
		}
	}
}

/// <summary>Whom a device spares (CAP's "Immunity Mode").</summary>
public enum CapDeviceImmunity { OwnerAndFriends, OnlyOwner, NoOne }

/// <summary>Anti-Prior device: stops noclip around it.</summary>
[Title( "Anti-Prior Device" ), Icon( "block" ), Pip( PipCategory.Device )]
public sealed class CapAntiPrior : CapDevice, Component.IPressable
{
	[Property] public float Radius { get; set; } = 800f;
	[Property, Sync( SyncFlags.FromHost ), ClientEditable] public CapDeviceImmunity ImmunityMode { get; set; }
	[Sync( SyncFlags.FromHost )] public bool Active { get; set; }

	[SignalInput( Id = nameof( ActivateInput ), Default = true ), Title( "Activate" )]
	public void ActivateInput( bool on ) { if ( Networking.IsHost ) Active = on; }

	[SignalInput( Id = nameof( ImmunityInput ) ), Title( "Immunity Mode" )]
	public void ImmunityInput( float mode ) { if ( Networking.IsHost ) ImmunityMode = mode < 0f ? CapDeviceImmunity.NoOne : mode >= 1f ? CapDeviceImmunity.OnlyOwner : CapDeviceImmunity.OwnerAndFriends; }

	/// <summary>Does the device's setting spare the local player? The owner is whoever spawned it.</summary>
	public static bool SparesMe( GameObject device, CapDeviceImmunity mode )
	{
		if ( mode == CapDeviceImmunity.NoOne ) return false;
		var owner = CapDeviceParts.OwnerOf( device );
		if ( owner is null ) return false;
		return owner.Id == Connection.Local?.Id || mode == CapDeviceImmunity.OwnerAndFriends && new Friend( owner.SteamId ).IsFriend;
	}

	protected override void OnUpdate()
	{
		CapGadgetSkin.Set( GameObject, Active );
		if ( !Active ) return;

		// Each machine stops its own player's noclip: the move mode lives on the owner's machine.
		var me = Scene.GetAllComponents<Player>().FirstOrDefault( p => !p.IsProxy );
		if ( !me.IsValid() || me.WorldPosition.Distance( WorldPosition ) > Radius || CapCombat.IsUntouchable( me ) || SparesMe( GameObject, ImmunityMode ) ) return;
		var noclip = me.GameObject.Components.GetAll().OfType<NoclipMoveMode>().FirstOrDefault( c => c.Enabled );
		if ( noclip is not null ) noclip.Enabled = false;
	}

	[Rpc.Host]
	void Toggle() => Active = !Active;

	public override void Settings( CapSettings s )
	{
		s.Pick( "Immunity", new List<string> { "You and your friends", "Only you", "Nobody" }, (int)ImmunityMode, v => { ImmunityMode = (CapDeviceImmunity)v; } );
	}

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) => new IPressable.Tooltip( Active ? "Switch off" : "Block noclip around it", "block", Hint );
	bool IPressable.Press( IPressable.Event e )
	{
		if ( !Asked( "Anti-Prior Device" ) ) Toggle();
		return true;
	}
}

/// <summary>Arthur's mantle: Use cloaks or uncloaks you. The cloaked see what stands on it, and Alt + Use answers it.</summary>
[Title( "Arthur's Mantle" ), Icon( "visibility_off" ), Pip( PipCategory.Device )]
public sealed class CapArthurMantle : Component, Component.IPressable
{
	readonly CapMantleRiddle _riddle = new();
	[Sync( SyncFlags.FromHost )] public int Step { get; private set; }
	[Sync( SyncFlags.FromHost )] public string Phase { get; private set; } = "";
	CapMantleText _text;

	/// <summary>Is the local player cloaked?</summary>
	bool SeesIt()
	{
		var me = Scene.GetAllComponents<Player>().FirstOrDefault( p => !p.IsProxy );
		return me.IsValid() && CapPlayerEffects.Find( me ) is { Mantled: true };
	}

	protected override void OnUpdate()
	{
		// cl_init: the device looks dormant (skin 0) to someone cloaked, lit to everyone else.
		var sees = SeesIt();
		CapGadgetSkin.Set( GameObject, !sees );
		if ( sees && !_text.IsValid() )
		{
			var go = new GameObject( GameObject, true, "text" ) { NetworkMode = NetworkMode.Never, Flags = GameObjectFlags.NotSaved, LocalPosition = Vector3.Up * 30f };
			_text = go.Components.Create<CapMantleText>();
		}
		else if ( !sees && _text.IsValid() ) _text.DestroyGameObject();
		if ( _text.IsValid() ) _text.Show( Step, Phase );
	}

	[Rpc.Host]
	void Say( string words )
	{
		if ( words is null || words.Length > 100 ) return;
		_riddle.Say( words, Game.Random );
		Step = _riddle.Step;
		Phase = _riddle.Phase;
	}

	void Ask()
	{
		var words = "";
		var window = CapWindow.Open( "Arthur's Mantle", GameObject );
		window.Info( "Merlin's device listens. What it answers stands on it, for the cloaked." );
		window.Text( "Say", words, v => { words = v; }, null, () => { Say( words ); } );
		window.AddCommand( "Say it", () => { Say( words ); }, true );
	}

	[Rpc.Host]
	void Toggle()
	{
		var player = Scene.GetAllComponents<Player>().FirstOrDefault( p => p.Network.Owner == Rpc.Caller );
		if ( !player.IsValid() ) return;
		var fx = CapPlayerEffects.For( player );
		fx.Mantled = !fx.Mantled;
		CapFx.BroadcastSound( "tech/mantle_exit_enter.wav", WorldPosition, 1f, Game.Random.Float( 0.97f, 1.03f ) );
		CapFx.BroadcastWhiteVeil( player.GameObject );
		CapFx.BroadcastWhiteVeil( GameObject );
	}

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) => new IPressable.Tooltip( "Cloak / uncloak yourself", "visibility_off", SeesIt() ? "Alt + Use: answer it" : null );
	bool IPressable.Press( IPressable.Event e )
	{
		if ( Input.Down( "walk" ) && SeesIt() ) Ask();
		else Toggle();
		return true;
	}
}

/// <summary>Call forwarding device: travellers into the gate it sits by bounce back out of the gate they came from.</summary>
[Title( "Call Forwarding Device" ), Icon( "call_missed" ), Pip( PipCategory.Device )]
public sealed class CapCallForwardingDevice : CapDevice, Component.IPressable
{
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Range( 100, 5000 )] public float Range { get; set; } = 1000f;

	public override void Settings( CapSettings s ) => s.Number( "Range to its gate", Range, 100f, 5000f, v => { Range = v; }, 50f );

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool( Default = true ), Title( "Active" )]
	public SignalOutput ActiveSignal { get; set; } = new();

	protected override void OnFixedUpdate() { if ( Networking.IsHost ) ActiveSignal.Emit( this, Active ); }

	[Sync( SyncFlags.FromHost )] public bool Active { get; set; }

	[SignalInput( Id = nameof( ActivateInput ), Default = true ), Title( "Activate" )]
	public void ActivateInput( bool on ) { if ( Networking.IsHost ) Active = on; }

	/// <summary>Host: does an active CFD turn living travellers away from <paramref name="gate"/>? (BlockedCFD)</summary>
	public static bool Blocks( Scene scene, CapStargate gate ) =>
		scene.GetAllComponents<CapCallForwardingDevice>().Any( c => c.Active
			&& c.WorldPosition.Distance( gate.WorldCenter ) <= c.Range
			&& CapFind.Gate( scene, c.WorldPosition, c.Range ) == gate );

	[Rpc.Host]
	void Toggle() => Active = !Active;

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) =>
		new IPressable.Tooltip( Active ? "Online: people can't come through the gate" : "Offline", "call_missed", Hint );
	bool IPressable.Press( IPressable.Event e )
	{
		if ( !Asked( "Call Forwarding Device" ) ) Toggle();
		return true;
	}
}

/// <summary>Lantean hologram: a star map lights up while someone stands at it.</summary>
[Title( "Lantean Hologram" ), Icon( "public" ), Pip( PipCategory.Device )]
public sealed class CapLanteanHolo : Component
{
	[Property] public float Reach { get; set; } = 70f;

	readonly List<GameObject> _stars = new();
	readonly List<Vector3> _orbit = new(); // radius, height, angle
	SoundHandle _hum;
	PointLight _light;
	float _show;
	TimeSince _left;

	protected override void OnStart() => _left = 10f; // nobody has just left

	protected override void OnUpdate()
	{
		var near = Scene.GetAllComponents<PlayerController>().Any( p => p.WorldPosition.Distance( WorldPosition ) < Reach );
		if ( near ) _left = 0;
		var on = near || _left < 1f; // turns off a second after the last player leaves
		_show = _show.Approach( on ? 1 : 0, Time.Delta * 2f );

		if ( _show > 0 && _stars.Count == 0 ) Build();
		if ( on && (!_hum.IsValid() || !_hum.IsPlaying) )
		{
			_hum = Sound.PlayFile( SoundFile.Load( "sounds/tech/asgard_holo.vsnd" ), 0.6f, 1f );
			_hum.Position = WorldPosition;
		}
		else if ( !on && _hum.IsValid() && _hum.IsPlaying ) _hum.Stop( 1f );

		for ( var i = 0; i < _stars.Count; i++ )
		{
			var o = _orbit[i];
			o.z += 5f * Time.Delta; // 5 deg/s
			_orbit[i] = o;
			var a = MathX.DegreeToRadian( o.z );
			_stars[i].WorldPosition = WorldPosition + new Vector3( MathF.Cos( a ) * o.x, MathF.Sin( a ) * o.x, o.y );
			_stars[i].Enabled = _show > 0.01f;
			if ( _stars[i].Components.Get<SpriteRenderer>() is { } sr ) sr.Color = sr.Color.WithAlpha( _show );
		}
		if ( _light.IsValid() ) _light.LightColor = Color.White * 2f * _show;
	}

	void Build()
	{
		// cl_init: 200 stars; ponytail: 80 sprites, the look holds and it stays cheap.
		for ( var i = 0; i < 80; i++ )
		{
			var go = new GameObject( GameObject, true, "star" ) { NetworkMode = NetworkMode.Never, Flags = GameObjectFlags.NotSaved };
			var sr = go.Components.Create<SpriteRenderer>();
			sr.Sprite = CapFx.GlowSprite();
			var red = Game.Random.Int( 0, 1 ) == 0;
			sr.Color = red ? new Color( Game.Random.Float( 0.6f, 0.8f ), 0.05f, 0.05f ) * 2f : new Color( 0.1f, 0.3f, 1f ) * 2f;
			sr.Size = Game.Random.Float( 5, 20 );
			sr.Additive = true;
			sr.Lighting = false;
			_stars.Add( go );
			_orbit.Add( new Vector3( Game.Random.Float( 20, 150 ), Game.Random.Float( 100, 150 ), Game.Random.Float( 0, 360 ) ) );
		}
		var lg = new GameObject( GameObject, true, "light" ) { NetworkMode = NetworkMode.Never, Flags = GameObjectFlags.NotSaved, LocalPosition = new Vector3( 0, 0, 30 ) };
		_light = lg.Components.Create<PointLight>();
		_light.Radius = 150;
	}

	protected override void OnDestroy()
	{
		if ( _hum.IsValid() ) _hum.Stop( 0f );
	}
}

/// <summary>Destiny's countdown timer, tied to the nearest stargate.</summary>
[Title( "Destiny Timer" ), Icon( "timer" ), Pip( PipCategory.Device )]
public sealed class CapDestinyTimer : Component, Component.IPressable
{
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Range( 0, 59 )] public int Minutes { get; set; }
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Range( 0, 59 )] public int Seconds { get; set; }
	[Property, Sync( SyncFlags.FromHost ), ClientEditable] public bool AutoStart { get; set; }
	[Property, Sync( SyncFlags.FromHost ), ClientEditable] public bool AutoReset { get; set; }
	[Property, Sync( SyncFlags.FromHost ), ClientEditable] public bool AutoClose { get; set; }
	[Property, Sync( SyncFlags.FromHost ), ClientEditable] public bool CountUp { get; set; }
	[Property, Sync( SyncFlags.FromHost ), ClientEditable] public bool DisableUse { get; set; }

	/// <summary>Seconds shown.</summary>
	[Sync( SyncFlags.FromHost )] public int Shown { get; private set; }
	[Sync( SyncFlags.FromHost )] public bool Running { get; private set; }

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool( Default = true ), Title( "End" )]
	public SignalOutput EndSignal { get; set; } = new();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput, Title( "Close Stargate" )]
	public SignalOutput CloseSignal { get; set; } = new();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog, Title( "Minutes" )]
	public SignalOutput MinutesSignal { get; set; } = new();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog, Title( "Seconds" )]
	public SignalOutput SecondsSignal { get; set; } = new();

	[SignalInput( Id = nameof( CountInput ), Default = true ), Title( "Count" )]
	public void CountInput() { if ( Networking.IsHost ) Start(); }
	[SignalInput( Id = nameof( PauseInput ) ), Title( "Pause" )]
	public void PauseInput( bool on ) { if ( Networking.IsHost ) { if ( on ) Stop(); else Start(); } }
	[SignalInput( Id = nameof( ResetInput ) ), Title( "Reset" )]
	public void ResetInput() { if ( Networking.IsHost ) Reset(); }
	[SignalInput( Id = nameof( MinutesInput ) ), Title( "Minutes" )]
	public void MinutesInput( float v ) { if ( Networking.IsHost ) Minutes = (int)v.Clamp( 0, 59 ); }
	[SignalInput( Id = nameof( SecondsInput ) ), Title( "Seconds" )]
	public void SecondsInput( float v ) { if ( Networking.IsHost ) Seconds = (int)v.Clamp( 0, 59 ); }
	[SignalInput( Id = nameof( DisableUseInput ) ), Title( "Disable Use" )]
	public void DisableUseInput( bool v ) { if ( Networking.IsHost ) DisableUse = v; }

	int Total => Minutes * 60 + Seconds;

	/// <summary>Tenths counted before the last pause, and the time since it started again.</summary>
	int _counted;
	TimeSince _since;
	bool _ended;
	bool _gateWasOpen;
	int _total = -1;
	bool _up;
	TextRenderer _text;

	protected override void OnStart()
	{
		// It lies on the top face, the way somebody in front of it reads it (CAP's cam.Start3D2D)
		var go = new GameObject( GameObject, true, "display" ) { NetworkMode = NetworkMode.Never, Flags = GameObjectFlags.NotSaved, LocalPosition = new Vector3( 0.3f, 0, 2.6f ), LocalRotation = Rotation.LookAt( Vector3.Down, Vector3.Backward ) };
		_text = go.Components.Create<TextRenderer>();
		_text.Scale = 0.07f;
	}

	CapStargate Gate() => CapStargate.FindAll( Scene ).Where( g => g.Type != CapGateType.Supergate && g.WorldPosition.Distance( WorldPosition ) <= 1024f )
		.OrderBy( g => g.WorldPosition.DistanceSquared( WorldPosition ) ).FirstOrDefault();

	void Reset()
	{
		Running = false;
		_counted = 0;
		_ended = false;
		Show( 0 );
		EndSignal.Emit( this, false );
	}

	void Start()
	{
		if ( Running || _ended ) return;
		Running = true;
		_since = 0;
		CapFx.BroadcastSound( "destiny/timer_start.wav", WorldPosition, 1f, Game.Random.Float( 0.9f, 1.1f ) );
	}

	void Stop()
	{
		if ( !Running ) return;
		_counted += (int)(_since * 10f);
		Running = false;
	}

	/// <summary>Shows the time after this many tenths, rounded so that zero comes last.</summary>
	void Show( int tenths )
	{
		var seconds = CountUp ? tenths / 10 : (Total * 10 - tenths + 9) / 10;
		Shown = seconds.Clamp( 0, Total );
		MinutesSignal.Emit( this, (float)(Shown / 60) );
		SecondsSignal.Emit( this, (float)(Shown % 60) );
	}

	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost ) return;
		if ( Total != _total || CountUp != _up ) { _total = Total; _up = CountUp; Reset(); }

		var gate = Gate();
		var open = gate.IsValid() && gate.State == CapGateState.Open;
		if ( open && !_gateWasOpen && AutoStart ) Start();
		if ( !open && _gateWasOpen && AutoReset ) Reset();
		_gateWasOpen = open;

		if ( !Running ) return;
		var tenths = _counted + (int)(_since * 10f);
		Show( tenths );
		if ( tenths < Total * 10 ) return;

		Running = false;
		_ended = true;
		CapFx.BroadcastSound( "destiny/timer_stop.wav", WorldPosition, 1f, Game.Random.Float( 0.9f, 1.1f ) );
		EndSignal.Emit( this, true );
		CloseSignal.Emit( this );
		if ( AutoClose && gate.IsValid() ) gate.Close();
	}

	protected override void OnUpdate()
	{
		if ( !_text.IsValid() ) return;
		var left = CountUp ? Total - Shown : Shown;
		var color = left < 11 ? new Color( 0.88f, 0.2f, 0.2f ) : new Color( 0.78f, 0.9f, 1f );
		_text.TextScope = new TextRendering.Scope( $"{Shown / 60:00}:{Shown % 60:00}", color * 1.5f, 70, "Consolas" );
	}

	/// <summary>The window's buttons: 1 start, 2 stop, 3 reset, 4 close the gate.</summary>
	[Rpc.Host]
	void Order( int what )
	{
		if ( DisableUse ) return;
		if ( what == 1 ) Start();
		else if ( what == 2 ) Stop();
		else if ( what == 3 ) Reset();
		else if ( what == 4 && Gate() is { } gate ) gate.Close();
	}

	[Rpc.Host]
	void Set( int minutes, int seconds, bool start, bool reset, bool close, bool up )
	{
		if ( DisableUse ) return;
		Minutes = minutes.Clamp( 0, 59 );
		Seconds = seconds.Clamp( 0, 59 );
		AutoStart = start; AutoReset = reset; AutoClose = close; CountUp = up;
	}

	void OpenWindow()
	{
		var minutes = Minutes; var seconds = Seconds;
		var start = AutoStart; var reset = AutoReset; var close = AutoClose; var up = CountUp;
		var error = "";
		Action send = () => { Set( minutes, seconds, start, reset, close, up ); };
		CapWindow.Open( "Destiny Timer", GameObject )
			.Slider( "Minutes", 0, 59, minutes, 1, v => { minutes = (int)v; send(); } )
			.Slider( "Seconds", 0, 59, seconds, 1, v => { seconds = (int)v; send(); } )
			.Check( "Auto-start (when the stargate opens)", start, v => { start = v; send(); } )
			.Check( "Auto-reset (when the stargate closes)", reset, v => { reset = v; send(); } )
			.Check( "Auto-close the stargate when the time is up", close, v => { close = v; send(); } )
			.Check( "Count up", up, v => { up = v; send(); } )
			.Live( () => error != "" ? error : $"{Shown / 60:00}:{Shown % 60:00}{(Running ? "" : "  (stopped)")}" )
			.AddCommand( "Start counter", () =>
			{
				var gate = Gate();
				error = reset && gate.IsValid() && gate.State != CapGateState.Open ? "Can't start counter when stargate is closed with auto-reset option!" : "";
				if ( error == "" ) Order( 1 );
			}, true )
			.AddCommand( "Stop", () => { error = ""; Order( 2 ); }, true )
			.AddCommand( "Reset", () => { error = ""; Order( 3 ); }, true )
			.AddCommand( "Close stargate", () => { Order( 4 ); }, true );
	}

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) => DisableUse ? null : new IPressable.Tooltip( "Destiny Timer", "timer", "Set and start the countdown" );
	bool IPressable.CanPress( IPressable.Event e ) => !DisableUse;
	bool IPressable.Press( IPressable.Event e ) { OpenWindow(); return true; }
}

/// <summary>Molecular construction device: builds the picked item, which materialises over a few seconds.</summary>
[Title( "Molecular Construction Device" ), Icon( "precision_manufacturing" ), Pip( PipCategory.Device )]
public sealed class CapMolecularConstructionDevice : Component, Component.IPressable
{
	/// <summary>What it can build, and what its window calls them.</summary>
	[Property] public List<GameObject> Items { get; set; } = new();
	[Property] public List<string> Names { get; set; } = new();
	[Property, Sync( SyncFlags.FromHost ), ClientEditable] public Color EffectColor { get; set; } = new( 0.97f, 0.2f, 0.05f );
	[Property] public float BuildTime { get; set; } = 8f;

	[Sync( SyncFlags.FromHost )] public bool Busy { get; private set; }
	/// <summary>What is being built. Every machine tints it and keeps it from colliding until it's done.</summary>
	[Sync( SyncFlags.FromHost )] public GameObject Building { get; private set; }

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool( Default = true ), Title( "Active" )]
	public SignalOutput ActiveSignal { get; set; } = new();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog, Title( "Percent Completed" )]
	public SignalOutput PercentSignal { get; set; } = new();

	/// <summary>Builds the item of that number, from 1.</summary>
	[SignalInput( Id = nameof( CreateInput ), Default = true ), Title( "Create" )]
	public void CreateInput( float number ) { if ( Networking.IsHost && number >= 1f ) Create( (int)number - 1, CapDeviceParts.OwnerOf( GameObject ) ); }

	TimeSince _since;
	readonly List<Rigidbody> _bodies = new();
	SoundHandle _idle;
	// each machine's own
	GameObject _shown;
	TimeSince _forming;
	readonly List<Collider> _colliders = new();
	readonly List<ModelRenderer> _models = new();
	readonly List<Color> _tints = new();
	PointLight _light;

	string NameOf( int i ) => i < Names.Count ? Names[i] : Items[i]?.Name ?? "?";

	[Rpc.Host]
	void Request( int item, Color color )
	{
		if ( Busy ) return;
		EffectColor = color.WithAlpha( 1f );
		Create( item, Rpc.Caller );
	}

	void Create( int item, Connection who )
	{
		if ( Busy || item < 0 || item >= Items.Count || !Items[item].IsValid() ) return;
		Busy = true;
		_since = 0;
		Building = Items[item].Clone( new Transform( WorldPosition + WorldRotation.Up * 57, WorldRotation ) );
		_bodies.Clear();
		foreach ( var rb in Building.GetComponentsInChildren<Rigidbody>() ) { if ( rb.MotionEnabled ) _bodies.Add( rb ); rb.MotionEnabled = false; }
		CapDeviceParts.SpawnFor( Building, who );
		CapFx.BroadcastSound( "tech/mcd_spawn.wav", WorldPosition, 1f, 0.77f );
		ActiveSignal.Emit( this, true );
	}

	/// <summary>0 to 1.</summary>
	float Progress => Busy ? (_forming / BuildTime).Clamp( 0f, 1f ) : 0f;

	protected override void OnUpdate()
	{
		CapGadgetSkin.Set( GameObject, Busy );
		if ( Busy && (!_idle.IsValid() || !_idle.IsPlaying) ) { _idle = Sound.PlayFile( SoundFile.Load( "sounds/tech/mcd_idle.vsnd" ), 0.5f, 0.97f ); _idle.Position = WorldPosition; }
		else if ( !Busy && _idle.IsValid() && _idle.IsPlaying ) _idle.Stop( 0.5f );

		if ( Building != _shown ) { Finish(); Begin(); }
		if ( !_light.IsValid() )
		{
			var lamp = new GameObject( GameObject, true, "glow" ) { NetworkMode = NetworkMode.Never, Flags = GameObjectFlags.NotSaved, LocalPosition = Vector3.Up * 45f };
			_light = lamp.Components.Create<PointLight>();
			_light.Radius = 200f;
		}
		_light.Enabled = _shown.IsValid();
		if ( !_shown.IsValid() ) return;

		_light.LightColor = EffectColor * 3f * (0.8f + 0.2f * MathF.Sin( Time.Now * 9f ));
		var t = Progress;
		for ( var i = 0; i < _models.Count; i++ )
			if ( _models[i].IsValid() ) _models[i].Tint = Color.Lerp( EffectColor.WithAlpha( 0.05f ), _tints[i], MathF.Max( 0f, t * 1.4f - 0.1f ).Clamp( 0f, 1f ) );
		// coloured sparks fly into it
		if ( t < 0.94f && Game.Random.Float() < Time.Delta * 60f )
		{
			var from = Vector3.Random * 60f;
			var colour = new Color( Game.Random.Float(), Game.Random.Float(), Game.Random.Float() );
			CapFx.Spark( _shown.WorldPosition + from, -from * 1.2f, colour * 2f, 6f, 1f, 1f );
		}
	}

	void Begin()
	{
		_shown = Building;
		if ( !_shown.IsValid() ) return;
		_forming = 0;
		foreach ( var c in _shown.GetComponentsInChildren<Collider>() ) if ( c.Enabled ) { _colliders.Add( c ); c.Enabled = false; }
		foreach ( var m in _shown.GetComponentsInChildren<ModelRenderer>() ) { _models.Add( m ); _tints.Add( m.Tint ); }
	}

	/// <summary>Gives the finished item its colours and its collisions back.</summary>
	void Finish()
	{
		for ( var i = 0; i < _models.Count; i++ ) if ( _models[i].IsValid() ) _models[i].Tint = _tints[i];
		foreach ( var c in _colliders ) if ( c.IsValid() ) c.Enabled = true;
		_models.Clear(); _tints.Clear(); _colliders.Clear();
		_shown = null;
	}

	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost || !Busy ) return;
		if ( !Building.IsValid() ) { Building = null; Busy = false; ActiveSignal.Emit( this, false ); return; }

		// Spin while it forms, then lower onto the device (CAP: progress to 240, then down to "stop").
		var t = _since / BuildTime;
		var drop = MathF.Max( 0f, (t - 0.94f) / 0.06f );
		Building.WorldPosition = WorldPosition + WorldRotation.Up * MathX.Lerp( 57f, 34f, drop.Clamp( 0f, 1f ) );
		Building.WorldRotation = WorldRotation * Rotation.FromYaw( _since * 30f );
		PercentSignal.Emit( this, MathF.Floor( t.Clamp( 0f, 1f ) * 100f ) );
		if ( t < 1f ) return;

		foreach ( var rb in _bodies ) if ( rb.IsValid() ) rb.MotionEnabled = true;
		CapFx.BroadcastSound( "tech/asgard_teleport.mp3", WorldPosition, 1f, 0.75f );
		CapFx.BroadcastGlow( Building.WorldPosition, new Color( 244 / 255f, 247 / 255f, 172 / 255f ), 100f, 0.9f );
		Building = null;
		Busy = false;
		ActiveSignal.Emit( this, false );
	}

	protected override void OnDestroy()
	{
		if ( _idle.IsValid() ) _idle.Stop( 0f );
		if ( Networking.IsHost && Building.IsValid() ) Building.Destroy();
	}

	void OpenWindow()
	{
		var item = 0;
		var color = EffectColor;
		var names = Enumerable.Range( 0, Items.Count ).Select( i => NameOf( i ) ).ToList();
		CapWindow.Open( "Molecular Construction Device - Creation menu", GameObject )
			.Pick( names, v => { item = v; } )
			.Live( () => $"Create: {names[item]}" )
			.Tint( "Effect color", color, v => { color = v; } )
			.AddCommand( "Create", () => { Request( item, color ); } )
			.AddCommand( "Close", null );
	}

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) =>
		Busy ? new IPressable.Tooltip( "MCD", "precision_manufacturing", $"Progress: {(int)(Progress * 100f)}%" )
		: new IPressable.Tooltip( "MCD", "precision_manufacturing", "Build something" );
	bool IPressable.CanPress( IPressable.Event e ) => !Busy && Items.Count > 0;
	bool IPressable.Press( IPressable.Event e ) { OpenWindow(); return true; }
}
