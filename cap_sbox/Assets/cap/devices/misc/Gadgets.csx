// Small CAP devices. Ports of reference/cap_lua/lua/entities/ (CC BY-NC-SA 4.0 / GPL, see LICENSE.md):
//   anti_prior.lua               Use toggles it; nobody but its owner may noclip within 800 units (skin 1 while on)
//   arthur_mantle/               Use toggles Merlin's cloak on you (shares the Sodan cloak: hidden from the uncloaked)
//   call_forwarding_device.lua   Use toggles it; players and NPCs dialling into the gate nearest it (within 1000) bounce back
//   lantean_holo.lua             someone standing at it lights a star map and its hum
//   destiny_timer.lua            Use starts / stops a countdown; starts when its gate opens, closes the gate at zero
//   molecular_construction_device/  Use builds the item picked in the C menu, which slowly materialises above it
// Not ported: wire I/O, the mantle's secret-code pages, the MCD's shield settings and SWEP items, the timer's menu
// (its minutes, seconds and options are C-menu properties).

/// <summary>Skin helper shared by these devices: CAP's SetSkin(1) is the converted model's "skin1" material group.</summary>
public static class GadgetSkin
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

/// <summary>Anti-Prior device: stops noclip around it.</summary>
[Title( "Anti-Prior Device" ), Icon( "block" ), Pip( PipCategory.Device )]
public sealed class AntiPrior : Component, Component.IPressable
{
	[Property] public float Radius { get; set; } = 800f;
	/// <summary>CAP's Immunity -1: the owner isn't exempt either.</summary>
	[Property, ClientEditable] public bool OwnerAffected { get; set; }
	[Sync( SyncFlags.FromHost )] public bool Active { get; set; }
	[Sync( SyncFlags.FromHost )] public Guid OwnerId { get; set; }

	[SignalInput( Id = nameof( ActivateInput ), Default = true ), Title( "Activate" )]
	public void ActivateInput( bool on ) { if ( Networking.IsHost ) Active = on; }

	protected override void OnUpdate()
	{
		GadgetSkin.Set( GameObject, Active );
		if ( !Active ) return;

		// Each machine stops its own player's noclip: the move mode lives on the owner's machine.
		var me = Scene.GetAllComponents<PlayerController>().FirstOrDefault( p => !p.IsProxy );
		if ( !me.IsValid() || me.WorldPosition.Distance( WorldPosition ) > Radius ) return;
		if ( !OwnerAffected && Connection.Local?.Id == OwnerId ) return;
		var noclip = me.GameObject.Components.GetAll().FirstOrDefault( c => c.GetType().Name == "NoclipMoveMode" && c.Enabled );
		if ( noclip is not null ) noclip.Enabled = false;
	}

	[Rpc.Host]
	void Toggle()
	{
		Active = !Active;
		if ( OwnerId == Guid.Empty ) OwnerId = Rpc.Caller?.Id ?? Guid.Empty;
	}

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) => new IPressable.Tooltip( Active ? "Switch off" : "Block noclip around it", "block", null );
	bool IPressable.Press( IPressable.Event e ) { Toggle(); return true; }
}

/// <summary>Arthur's mantle: Use cloaks or uncloaks you.</summary>
[Title( "Arthur's Mantle" ), Icon( "visibility_off" ), Pip( PipCategory.Device )]
public sealed class ArthurMantle : Component, Component.IPressable
{
	protected override void OnUpdate()
	{
		// cl_init: the device looks dormant (skin 0) to someone cloaked, lit to everyone else.
		var me = Scene.GetAllComponents<Player>().FirstOrDefault( p => !p.IsProxy );
		GadgetSkin.Set( GameObject, !(me.IsValid() && CapPlayerEffects.Find( me ) is { Cloaked: true }) );
	}

	[Rpc.Host]
	void Toggle()
	{
		var player = Scene.GetAllComponents<Player>().FirstOrDefault( p => p.Network.Owner == Rpc.Caller );
		if ( !player.IsValid() ) return;
		var fx = CapPlayerEffects.For( player );
		fx.Cloaked = !fx.Cloaked;
		CapFx.BroadcastSound( "tech/mantle_exit_enter.wav", WorldPosition, 1f, Game.Random.Float( 0.97f, 1.03f ) );
		CapFx.BroadcastGlow( player.WorldPosition + Vector3.Up * 40, new Color( 0.7f, 0.85f, 1f ), 40f, 0.6f );
	}

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) => new IPressable.Tooltip( "Cloak / uncloak yourself", "visibility_off", null );
	bool IPressable.Press( IPressable.Event e ) { Toggle(); return true; }
}

/// <summary>Call forwarding device: travellers into the gate it sits by bounce back out of the gate they came from.</summary>
[Title( "Call Forwarding Device" ), Icon( "call_missed" ), Pip( PipCategory.Device )]
public sealed class CallForwardingDevice : Component, Component.IPressable
{
	[Property] public float Range { get; set; } = 1000f;
	[Sync( SyncFlags.FromHost )] public bool Active { get; set; }

	[SignalInput( Id = nameof( ActivateInput ), Default = true ), Title( "Activate" )]
	public void ActivateInput( bool on ) { if ( Networking.IsHost ) Active = on; }

	/// <summary>Host: does an active CFD turn living travellers away from <paramref name="gate"/>? (BlockedCFD)</summary>
	public static bool Blocks( Scene scene, Stargate gate ) =>
		scene.GetAllComponents<CallForwardingDevice>().Any( c => c.Active
			&& c.WorldPosition.Distance( gate.WorldCenter ) <= c.Range
			&& CapFind.Gate( scene, c.WorldPosition, c.Range ) == gate );

	[Rpc.Host]
	void Toggle() => Active = !Active;

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) =>
		new IPressable.Tooltip( Active ? "Online: people can't come through the gate" : "Offline", "call_missed", null );
	bool IPressable.Press( IPressable.Event e ) { Toggle(); return true; }
}

/// <summary>Lantean hologram: a star map lights up while someone stands at it.</summary>
[Title( "Lantean Hologram" ), Icon( "public" ), Pip( PipCategory.Device )]
public sealed class LanteanHolo : Component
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
			var go = new GameObject( GameObject, true, "star" ) { NetworkMode = NetworkMode.Never };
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
		var lg = new GameObject( GameObject, true, "light" ) { NetworkMode = NetworkMode.Never, LocalPosition = new Vector3( 0, 0, 30 ) };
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
public sealed class DestinyTimer : Component, Component.IPressable
{
	[Property, ClientEditable, Range( 0, 59 )] public int Minutes { get; set; } = 1;
	[Property, ClientEditable, Range( 0, 59 )] public int Seconds { get; set; } = 0;
	[Property, ClientEditable] public bool AutoStart { get; set; } = true;
	[Property, ClientEditable] public bool AutoReset { get; set; } = true;
	[Property, ClientEditable] public bool AutoClose { get; set; } = true;
	[Property, ClientEditable] public bool CountUp { get; set; }

	/// <summary>Tenths of a second shown.</summary>
	[Sync( SyncFlags.FromHost )] public int Tenths { get; set; }
	[Sync( SyncFlags.FromHost )] public bool Running { get; set; }

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool( Default = true ), Title( "End" )]
	public SignalOutput EndSignal { get; set; } = new();

	int Total => (Minutes * 60 + Seconds) * 10;
	TimeSince _tick;
	bool _gateWasOpen;
	TextRenderer _text;

	protected override void OnStart()
	{
		if ( Networking.IsHost ) Reset();
		var go = new GameObject( GameObject, true, "display" ) { NetworkMode = NetworkMode.Never, LocalPosition = new Vector3( 2, 0, 2.5f ) * 1f };
		go.LocalRotation = Rotation.FromYaw( 0 );
		_text = go.Components.Create<TextRenderer>();
		_text.Scale = 0.25f;
	}

	void Reset() => Tenths = CountUp ? 0 : Total;

	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost ) return;
		var gate = CapFind.Gate( Scene, WorldPosition, 1024f );
		var open = gate.IsValid() && gate.IsActive;
		if ( open && !_gateWasOpen && AutoStart ) { Reset(); Start(); }
		if ( !open && _gateWasOpen && AutoReset ) { Running = false; Reset(); }
		_gateWasOpen = open;

		if ( !Running || _tick < 0.1f ) return;
		_tick = 0;
		Tenths += CountUp ? 1 : -1;
		var done = CountUp ? Tenths >= Total : Tenths <= 0;
		if ( !done ) return;

		Running = false;
		CapFx.BroadcastSound( "destiny/timer_stop.wav", WorldPosition, 1f, Game.Random.Float( 0.9f, 1.1f ) );
		EndSignal.Emit( this, true );
		if ( AutoClose && gate.IsValid() && gate.State != GateState.Idle ) gate.Close();
	}

	void Start()
	{
		Running = true;
		_tick = 0;
		CapFx.BroadcastSound( "destiny/timer_start.wav", WorldPosition, 1f, Game.Random.Float( 0.9f, 1.1f ) );
	}

	protected override void OnUpdate()
	{
		if ( !_text.IsValid() ) return;
		var secs = Tenths / 10;
		var left = CountUp ? Total - Tenths : Tenths;
		var color = left <= 100 ? new Color( 0.88f, 0.2f, 0.2f ) : new Color( 0.78f, 0.9f, 1f );
		_text.TextScope = new TextRendering.Scope( $"{secs / 60:00}:{secs % 60:00}", color, 64 );
	}

	[Rpc.Host]
	void Toggle()
	{
		if ( Running ) { Running = false; return; }
		if ( CountUp ? Tenths >= Total : Tenths <= 0 ) Reset();
		Start();
	}

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) => new IPressable.Tooltip( Running ? "Stop" : "Start", "timer", null );
	bool IPressable.Press( IPressable.Event e ) { Toggle(); return true; }
}

/// <summary>Molecular construction device: builds the picked item, which materialises over a few seconds.</summary>
[Title( "Molecular Construction Device" ), Icon( "precision_manufacturing" ), Pip( PipCategory.Device )]
public sealed class MolecularConstructionDevice : Component, Component.IPressable
{
	/// <summary>What it can build, in the order of <see cref="Item"/>.</summary>
	[Property] public List<GameObject> Items { get; set; } = new();
	[Property, ClientEditable] public int Item { get; set; }
	[Property, ClientEditable] public Color EffectColor { get; set; } = new( 0.97f, 0.2f, 0.05f );
	[Property] public float BuildTime { get; set; } = 8f;

	[Sync( SyncFlags.FromHost )] public bool Busy { get; set; }

	GameObject _building;
	TimeSince _since;
	readonly List<Rigidbody> _bodies = new();
	readonly List<Collider> _colliders = new();
	SoundHandle _idle;

	string ItemName => Items.Count == 0 ? "nothing" : Items[Math.Clamp( Item, 0, Items.Count - 1 )]?.Name ?? "?";

	[Rpc.Host]
	void Build()
	{
		if ( Busy || Items.Count == 0 ) return;
		var prefab = Items[Math.Clamp( Item, 0, Items.Count - 1 )];
		if ( !prefab.IsValid() ) return;

		Busy = true;
		_since = 0;
		_building = prefab.Clone( new Transform( WorldPosition + WorldRotation.Up * 57, WorldRotation ) );
		_bodies.Clear(); _colliders.Clear();
		foreach ( var rb in _building.GetComponentsInChildren<Rigidbody>() ) { if ( rb.MotionEnabled ) _bodies.Add( rb ); rb.MotionEnabled = false; }
		foreach ( var c in _building.GetComponentsInChildren<Collider>() ) { if ( c.Enabled ) _colliders.Add( c ); c.Enabled = false; }
		_building.NetworkSpawn();
		CapFx.BroadcastSound( "tech/mcd_spawn.wav", WorldPosition, 1f, 0.77f );
	}

	protected override void OnUpdate()
	{
		GadgetSkin.Set( GameObject, Busy );
		if ( Busy && (!_idle.IsValid() || !_idle.IsPlaying) ) { _idle = Sound.PlayFile( SoundFile.Load( "sounds/tech/mcd_idle.vsnd" ), 0.5f, 0.97f ); _idle.Position = WorldPosition; }
		else if ( !Busy && _idle.IsValid() && _idle.IsPlaying ) _idle.Stop( 0.5f );
	}

	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost || !Busy ) return;
		if ( !_building.IsValid() ) { Busy = false; return; }

		// Spin while it forms, then lower onto the device (CAP: progress to 240, then down to "stop").
		var t = _since / BuildTime;
		var drop = MathF.Max( 0f, (t - 0.94f) / 0.06f );
		_building.WorldPosition = WorldPosition + WorldRotation.Up * MathX.Lerp( 57f, 34f, drop.Clamp( 0f, 1f ) );
		_building.WorldRotation = WorldRotation * Rotation.FromYaw( _since * 30f );
		var tint = Color.Lerp( EffectColor.WithAlpha( 0.1f ), Color.White, MathF.Min( 1f, t * 1.4f ) );
		foreach ( var mr in _building.GetComponentsInChildren<ModelRenderer>() ) mr.Tint = tint;
		if ( Game.Random.Float() < 0.3f )
			CapFx.BroadcastGlow( _building.WorldPosition + Vector3.Random * 50, EffectColor, 4f, 0.4f );

		if ( t < 1f ) return;
		foreach ( var mr in _building.GetComponentsInChildren<ModelRenderer>() ) mr.Tint = Color.White;
		foreach ( var c in _colliders ) if ( c.IsValid() ) c.Enabled = true;
		foreach ( var rb in _bodies ) if ( rb.IsValid() ) rb.MotionEnabled = true;
		CapFx.BroadcastSound( "tech/asgard_teleport.mp3", WorldPosition, 1f, 0.75f );
		CapFx.BroadcastGlow( _building.WorldPosition, EffectColor, 40f, 0.5f );
		_building = null;
		Busy = false;
	}

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) =>
		new IPressable.Tooltip( Busy ? "Building..." : $"Build {ItemName} (pick it in the C menu)", "precision_manufacturing", null );
	bool IPressable.Press( IPressable.Event e ) { Build(); return true; }
}
