// Port of the Dakara superweapon: dakara_building.lua, dakara_wave.lua, dakara_door.lua, dakara_button.lua,
// ancient_control_panel.lua and effects/dakara_charging.lua, dakara_wave.lua (Madman07, Iziraider, PyroSpirit).
// CC BY-NC-SA 4.0 / GPL, see LICENSE.md.
//
// The console inside sets the power and the targets. After 5 to 10 seconds every stargate opens, the building opens and
// charges; 8 seconds later a wave grows out of its top at 1000 units a second, dissolving the chosen targets, and a wave
// leaves every other stargate when it reaches the first one. What touches the building, or is less than 2000 units from
// the wave's origin, is spared; shields cover what is inside, but lose half their strength, then all of it once the wave
// has passed over them.
// Not ported: replicators (CAP's are an addon of their own).

/// <summary>What a button of the Dakara building does.</summary>
public enum CapDakaraPart
{
	Console,
	MainDoor,
	SecretDoor,
}

[Title( "Dakara Weapon" ), Icon( "waves" ), Pip( PipCategory.Device )]
public class CapDakaraWeapon : Component
{
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Range( 0, 10 )] public float PowerLevel { get; set; } = 5f;
	[Property, Sync( SyncFlags.FromHost ), ClientEditable] public bool HitPlayers { get; set; } = true;
	[Property, Sync( SyncFlags.FromHost ), ClientEditable] public bool HitProps { get; set; } = true;
	[Property, Sync( SyncFlags.FromHost ), ClientEditable] public bool HitVehicles { get; set; } = true;
	[Property, Sync( SyncFlags.FromHost ), ClientEditable] public bool HitNpcs { get; set; } = true;
	/// <summary>Improvement on CAP: off, the gates stay as they are.</summary>
	[Property, ClientEditable] public bool OpenEveryGate { get; set; } = true;
	/// <summary>dakara_wave SafeZoneRadius: nothing this close to where the wave starts is hit.</summary>
	[Property] public float SafeZone { get; set; } = 2000f;
	[Property] public float WaveSpeed { get; set; } = 1000f;
	/// <summary>It has been moved away from who spawned it (kept in copies).</summary>
	[Property, Hide] public bool Placed { get; set; }

	public float MaxRadius => 15000 + PowerLevel * 1000;

	/// <summary>From the console's buttons to the last wave.</summary>
	[Sync( SyncFlags.FromHost )] public bool Busy { get; private set; }
	[Sync( SyncFlags.FromHost )] public bool MainOpen { get; private set; }
	[Sync( SyncFlags.FromHost )] public bool SecretOpen { get; private set; }

	[SignalInput( Id = nameof( FireInput ), Default = true ), Title( "Fire" )]
	public void FireInput() => Fire();
	[SignalInput( Id = nameof( MainInput ) ), Title( "Main door" )]
	public void MainInput() => ToggleDoor( CapDakaraPart.MainDoor );
	[SignalInput( Id = nameof( SecretInput ) ), Title( "Secret door" )]
	public void SecretInput() => ToggleDoor( CapDakaraPart.SecretDoor );

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool( Default = true ), Title( "Busy" )]
	public SignalOutput BusySignal { get; set; } = new();

	SkinnedModelRenderer _model, _console;
	CapDakaraDoor _main, _secret;
	SoundHandle _loop;
	TimeSince _doorsMoved = 10, _noclip;

	/// <summary>The top of the building, where the energy gathers.</summary>
	Vector3 Top => WorldPosition + Vector3.Up * 2300f;

	protected override void OnStart()
	{
		_model = Components.Get<SkinnedModelRenderer>( FindMode.EverythingInDescendants );
		if ( _model is not null ) { _model.UseAnimGraph = false; _model.Sequence.Name = "idle"; }

		// The console and the doors inside, and their buttons (SpawnStuff)
		_console = Skinned( "console", "models/iziraider/dakara/console.vmdl", new Vector3( 70, 0, 240 ) );
		_console.GameObject.Components.Create<ModelCollider>().Model = _console.Model;
		CapDakaraButton.On( _console.GameObject, this, CapDakaraPart.Console );
		_main = new CapDakaraDoor( Skinned( "door_main", "models/iziraider/dakara/door_main.vmdl", Vector3.Zero ) );
		_secret = new CapDakaraDoor( Skinned( "door_secret", "models/iziraider/dakara/door_secret.vmdl", Vector3.Zero ) );
		Button( new Vector3( 608, 105, 277 ), new Vector3( 0, -1, 0 ), CapDakaraPart.MainDoor );
		Button( new Vector3( 514, -158, 277 ), new Vector3( -1, 0, 0 ), CapDakaraPart.MainDoor );
		Button( new Vector3( 550, 330, 277 ), new Vector3( 1, 0, 0 ), CapDakaraPart.SecretDoor );
		Button( new Vector3( -75, 125, 231 ), new Vector3( -0.64f, -0.77f, 0 ), CapDakaraPart.SecretDoor );

		// Improvement: some light inside, on the way in, over the console and in the secret room
		Lamp( new Vector3( 560, 0, 380 ), 500f );
		Lamp( new Vector3( 400, -60, 380 ), 450f );
		Lamp( new Vector3( 70, 0, 420 ), 1100f, 4f );
		Lamp( new Vector3( 560, 400, 360 ), 400f );

		if ( !Networking.IsHost || Placed ) return;
		Placed = true;
		// CAP puts it 2000 units further, its door facing you
		var player = CapDeviceParts.NearestPlayer( Scene, WorldPosition, 3000f );
		if ( !player.IsValid() ) return;
		var away = (WorldPosition - player.WorldPosition).WithZ( 0 ).Normal;
		if ( away.IsNearZeroLength ) away = player.EyeTransform.Rotation.Forward.WithZ( 0 ).Normal;
		WorldRotation = Rotation.LookAt( -away );
		// Improvement: down on the ground there, not hanging in the air when you spawn it from a roof
		var spot = WorldPosition + away * 2000f;
		var ground = Scene.Trace.Ray( spot + Vector3.Up * 100f, spot + Vector3.Down * 5000f ).IgnoreGameObjectHierarchy( GameObject ).IgnoreDynamic().IgnoreKeyframed().Run();
		WorldPosition = (ground.Hit ? ground.EndPosition : spot) - Vector3.Up * 15f;
	}

	SkinnedModelRenderer Skinned( string name, string model, Vector3 at )
	{
		var go = new GameObject( GameObject, true, name ) { NetworkMode = NetworkMode.Never, Flags = GameObjectFlags.NotSaved, LocalPosition = at, LocalRotation = CapDeviceParts.ModelToSource };
		var r = go.Components.Create<SkinnedModelRenderer>();
		r.UseAnimGraph = false;
		r.Model = Model.Load( model );
		return r;
	}

	void Lamp( Vector3 at, float radius, float strength = 1f )
	{
		var light = new GameObject( GameObject, true, "lamp" ) { NetworkMode = NetworkMode.Never, Flags = GameObjectFlags.NotSaved, LocalPosition = at }.Components.Create<PointLight>();
		light.LightColor = new Color( 1f, 0.82f, 0.6f ) * 3f * strength;
		light.Radius = radius;
		light.Shadows = false;
	}

	/// <summary>A stone button on a wall (CAP used Wiremod's numpad, which isn't CAP's to give).</summary>
	void Button( Vector3 at, Vector3 facing, CapDakaraPart part )
	{
		var go = new GameObject( GameObject, true, "button" ) { NetworkMode = NetworkMode.Never, Flags = GameObjectFlags.NotSaved, LocalPosition = at, LocalRotation = Rotation.LookAt( facing ) };
		CapDeviceParts.Part( go, "plate", CapDeviceParts.Box, Vector3.Zero, new Vector3( 3, 10, 14 ), new Color( 0.45f, 0.4f, 0.32f ) );
		CapDeviceParts.Part( go, "gem", CapDeviceParts.Sphere, new Vector3( 1.5f, 0, 2 ), new Vector3( 3, 5, 5 ), new Color( 0.4f, 0.7f, 1f ), false );
		CapDakaraButton.On( go, this, part );
	}

	/// <summary>Someone pressed a button, on their machine.</summary>
	public void Pressed( CapDakaraPart part )
	{
		if ( part == CapDakaraPart.Console ) OpenMenu( _console.GameObject );
		else RequestDoor( part );
	}

	[Rpc.Host]
	void RequestDoor( CapDakaraPart part ) => ToggleDoor( part );

	/// <summary>dakara_door.lua Toggle: five seconds between two moves.</summary>
	void ToggleDoor( CapDakaraPart part )
	{
		if ( !Networking.IsHost || _doorsMoved < 5f ) return;
		_doorsMoved = 0;
		var main = part == CapDakaraPart.MainDoor;
		if ( main ) MainOpen = !MainOpen; else SecretOpen = !SecretOpen;
		var at = WorldTransform.PointToWorld( main ? new Vector3( 608, 105, 277 ) : new Vector3( 550, 330, 277 ) );
		CapFx.BroadcastSound( "dakara/dakara_door.wav", at, 1f, 1f );
		CapFx.BroadcastShake( at, 2f, 4f, 400f );
	}

	protected override void OnUpdate()
	{
		_main?.Show( MainOpen );
		_secret?.Show( SecretOpen );
		if ( !_loop.IsValid() || !_loop.IsPlaying ) _loop = Sound.PlayFile( SoundFile.Load( "sounds/tech/background_loop.vsnd" ), 0.6f, 1f );
		if ( _loop.IsValid() ) { _loop.Position = WorldPosition + Vector3.Up * 300f; _loop.Distance = 3000f; }

		// Nobody flies through its walls (Think)
		if ( _noclip < 0.2f ) return;
		_noclip = 0;
		var me = Scene.GetAllComponents<PlayerController>().FirstOrDefault( p => !p.IsProxy );
		if ( !me.IsValid() || me.WorldPosition.Distance( WorldPosition + Vector3.Up * 1000f ) > 1000f ) return;
		if ( me.GameObject.Components.GetAll().OfType<NoclipMoveMode>().FirstOrDefault( c => c.Enabled ) is { } noclip ) noclip.Enabled = false;
	}

	protected override void OnDestroy()
	{
		if ( _loop.IsValid() ) _loop.Stop( 0f );
	}

	protected override void OnFixedUpdate()
	{
		if ( Networking.IsHost ) BusySignal.Emit( this, Busy );
	}

	// ---- Firing (host) --------------------------------------------------------------------------------------

	public void Fire()
	{
		if ( !Networking.IsHost || Busy ) return;
		Busy = true;
		_ = Sequence( PowerLevel );
	}

	/// <summary>The console's Launch: sets the options and starts.</summary>
	[Rpc.Host]
	public void Launch( float power, bool players, bool props, bool vehicles, bool npcs )
	{
		if ( Busy ) return;
		PowerLevel = Math.Clamp( power, 0, 10 );
		HitPlayers = players;
		HitProps = props;
		HitVehicles = vehicles;
		HitNpcs = npcs;
		Fire();
	}

	async Task Sequence( float power )
	{
		ShowConsole( power );
		await Task.DelaySeconds( power / 2f );
		if ( OpenEveryGate ) OpenGates();
		await Task.DelaySeconds( 5f );
		CapFx.BroadcastShake( WorldPosition, 4f, 12f, 1500f );
		CapFx.BroadcastSound( "dakara/dakara_charge.wav", Top, 1f, 1f );
		ShowBuilding( true );
		await Task.DelaySeconds( 1f );
		ShowCharge();
		await Task.DelaySeconds( 7f );
		CapFx.BroadcastSound( "dakara/dakara_release_energy.wav", Top, 1f, Game.Random.Float( 0.98f, 1.02f ) );
		CapDakaraWave.Start( this, Top, true );
		await Task.DelaySeconds( 4f );
		CapFx.BroadcastShake( WorldPosition, 4f, 8f, 1500f );
		ShowBuilding( false );
		await Task.DelaySeconds( 10f );
		Busy = false;
	}

	/// <summary>The gate nearest to the building calls all the others at once (DiallAllGates).</summary>
	void OpenGates()
	{
		var first = CapStargate.FindAll( Scene ).Where( g => CapDakaraWave.Carries( g ) ).OrderBy( g => g.WorldCenter.DistanceSquared( WorldPosition ) ).FirstOrDefault();
		if ( !first.IsValid() || first.WorldCenter.Distance( WorldPosition ) > 10000f ) return;
		foreach ( var g in CapStargate.FindAll( Scene ).Where( g => CapDakaraWave.Carries( g ) ).ToList() ) g.OpenAlone( 10f, g == first );
	}

	[Rpc.Broadcast( NetFlags.HostOnly )]
	void ShowBuilding( bool open ) => CapFlightVehicle.PlayOnce( _model, open ? "open" : "close" );

	[Rpc.Broadcast( NetFlags.HostOnly )]
	void ShowCharge() => CapDakaraCharge.At( Scene, Top + Vector3.Up * 100f );

	[Rpc.Broadcast( NetFlags.HostOnly )]
	void ShowConsole( float power ) => CapAncientControlPanel.Play( _console, power );

	/// <summary>Its window, on the presser's screen; <paramref name="panel"/> is the console it was opened from.</summary>
	public void OpenMenu( GameObject panel )
	{
		if ( Busy ) return;
		var power = PowerLevel;
		var players = HitPlayers;
		var props = HitProps;
		var vehicles = HitVehicles;
		var npcs = HitNpcs;
		var menu = CapWindow.Open( "Dakara Device Control Panel", panel ?? GameObject );
		menu.Info( "Set the power of the device, which affects its radius and charging time." );
		menu.Slider( "Faster - Stronger", 0, 10, power, 1f, v => { power = v; } );
		menu.Live( () => $"Radius {15000 + power * 1000:0} units, fires after {13 + power / 2:0.0} s" );
		menu.Check( "Disintegrate Players", players, v => { players = v; } );
		menu.Check( "Disintegrate Props", props, v => { props = v; } );
		menu.Check( "Disintegrate Vehicles", vehicles, v => { vehicles = v; } );
		menu.Check( "Disintegrate NPCs", npcs, v => { npcs = v; } );
		menu.AddCommand( "Launch", () => { Launch( power, players, props, vehicles, npcs ); } );
		menu.AddCommand( "Close", () => { } );
	}

	/// <summary>Is <paramref name="go"/> one of the chosen targets? CAP's other machines are none of them.</summary>
	public bool IsTarget( GameObject go )
	{
		if ( go == GameObject.Root ) return false;
		if ( go.Components.Get<Player>() is { } player ) return HitPlayers && !CapCombat.IsUntouchable( player );
		if ( go.Components.Get<Sandbox.Npcs.BaseNpc>( FindMode.EverythingInSelfAndDescendants ) is not null ) return HitNpcs;
		if ( go.Components.Get<CapFlightVehicle>() is not null || go.Components.Get<BaseChair>( FindMode.EverythingInSelfAndDescendants ) is not null ) return HitVehicles;
		return HitProps && CapCombat.HasProp( go );
	}
}

/// <summary>One of the building's doors: plays its sequence, and blocks while closed.</summary>
public sealed class CapDakaraDoor
{
	readonly SkinnedModelRenderer _model;
	readonly ModelCollider _block;
	bool _shown;

	public CapDakaraDoor( SkinnedModelRenderer model )
	{
		_model = model;
		_block = model.GameObject.Components.Create<ModelCollider>();
		_block.Flags |= ComponentFlags.NotSaved;
		_block.Model = model.Model;
	}

	public void Show( bool open )
	{
		if ( open == _shown || !_model.IsValid() ) return;
		_shown = open;
		_block.Enabled = !open;
		CapFlightVehicle.PlayOnce( _model, open ? "open" : "close" );
	}
}

/// <summary>A button or the console inside the building. Local: the press goes to the weapon.</summary>
[Hide]
public sealed class CapDakaraButton : Component, Component.IPressable
{
	public CapDakaraWeapon Weapon;
	public CapDakaraPart Kind;

	public static void On( GameObject go, CapDakaraWeapon weapon, CapDakaraPart part )
	{
		var b = go.Components.Create<CapDakaraButton>();
		b.Weapon = weapon;
		b.Kind = part;
	}

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e )
	{
		if ( !Weapon.IsValid() ) return null;
		if ( Kind == CapDakaraPart.Console ) return new IPressable.Tooltip( Weapon.Busy ? "The weapon is firing" : "Dakara Device Control Panel", "tune", null );
		var open = Kind == CapDakaraPart.MainDoor ? Weapon.MainOpen : Weapon.SecretOpen;
		return new IPressable.Tooltip( open ? "Close" : "Open", "door_sliding", null );
	}

	bool IPressable.CanPress( IPressable.Event e ) => Weapon.IsValid() && !(Kind == CapDakaraPart.Console && Weapon.Busy);
	bool IPressable.Press( IPressable.Event e ) { Weapon.Pressed( Kind ); return true; }
}

/// <summary>One wave (dakara_wave.lua): what it reaches on the host, and its sphere on every machine.</summary>
[Hide]
public sealed class CapDakaraWave : Component
{
	[Sync( SyncFlags.FromHost )] public float MaxRadius { get; set; }
	[Sync( SyncFlags.FromHost )] public float Speed { get; set; }
	[Sync( SyncFlags.FromHost )] public float Radius { get; set; }

	CapDakaraWeapon _weapon;
	bool _spreads;
	TimeSince _step;
	readonly HashSet<GameObject> _passed = new();
	readonly HashSet<CapShield> _halved = new();
	ModelRenderer _a, _b;
	float _shown;

	/// <summary>Does the wave go through this gate?</summary>
	public static bool Carries( CapStargate g ) => g.IsValid() && g.Type != CapGateType.Orlin && !g.IsSupergate && !g.IsUniverse;

	/// <summary>Host. <paramref name="spreads"/>: it goes on out of every gate when it reaches one.</summary>
	public static void Start( CapDakaraWeapon weapon, Vector3 centre, bool spreads )
	{
		var go = weapon.Scene.CreateObject();
		go.Name = "dakara_wave";
		go.WorldPosition = centre;
		var wave = go.Components.Create<CapDakaraWave>();
		wave.MaxRadius = weapon.MaxRadius;
		wave.Speed = weapon.WaveSpeed;
		wave._weapon = weapon;
		wave._spreads = spreads;
		go.NetworkSpawn();
	}

	protected override void OnStart()
	{
		_step = 0;
		_a = Bubble( "materials/effects/shielda.vmat" );
		_b = Bubble( "materials/effects/shieldb.vmat" );
	}

	ModelRenderer Bubble( string material )
	{
		var go = new GameObject( GameObject, true, "wave" ) { NetworkMode = NetworkMode.Never, Flags = GameObjectFlags.NotSaved };
		var r = go.Components.Create<ModelRenderer>();
		r.Model = Model.Load( "models/madman07/shields/sphere.vmdl" );
		r.MaterialOverride = Material.Load( material );
		r.RenderType = ModelRenderer.ShadowRenderType.Off;
		return r;
	}

	protected override void OnUpdate()
	{
		_shown = MathF.Max( Radius, _shown + Speed * Time.Delta );
		foreach ( var r in new[] { _a, _b } )
		{
			if ( !r.IsValid() ) continue;
			r.WorldScale = Vector3.One * MathF.Max( _shown, 1f ) * 2f / r.Model.Bounds.Size.x;
			// Brighter from inside and close by, gone at the end
			r.Tint = new Color( 0.45f, 0.65f, 1f ) * (1.5f * (1f - _shown / MathF.Max( MaxRadius, 1f )).Clamp( 0.1f, 1f ));
		}
	}

	protected override void OnFixedUpdate()
	{
		if ( IsProxy || _step < 0.1f ) return;
		Radius += Speed * MathF.Min( _step, 0.5f );
		_step = 0;
		if ( Radius > MaxRadius || !_weapon.IsValid() ) { GameObject.Destroy(); return; }
		HitShields();
		var at = WorldPosition;
		var touching = _weapon.GameObject.GetBounds().Grow( 10f );
		foreach ( var go in Targets() )
		{
			if ( !go.IsValid() || _passed.Contains( go ) ) continue;
			var centre = go.GetBounds().Center;
			var dist = centre.Distance( at );
			if ( dist > Radius ) continue;
			_passed.Add( go );
			if ( dist < _weapon.SafeZone && _spreads || touching.Contains( centre ) || CapShield.IsProtected( Scene, centre, at ) ) continue;
			if ( _weapon.IsTarget( go ) ) Dissolve( go );
		}
		if ( _spreads && CapStargate.FindAll( Scene ).FirstOrDefault( g => Carries( g ) && g.WorldCenter.Distance( at ) < Radius ) is { } gate ) Spread( gate );
	}

	IEnumerable<GameObject> Targets() => Scene.GetAllComponents<Rigidbody>().Select( b => b.GameObject.Root )
		.Concat( Scene.GetAllComponents<Player>().Select( p => p.GameObject ) )
		.Concat( Scene.GetAllComponents<Sandbox.Npcs.BaseNpc>().Select( n => n.GameObject ) ).Distinct().ToList();

	void Dissolve( GameObject go )
	{
		var centre = go.GetBounds().Center;
		CapFx.BroadcastGlow( centre, new Color( 0.5f, 0.7f, 1f ), go.GetBounds().Size.Length.Clamp( 40f, 400f ), 1f );
		var dmg = new DamageInfo( 999999, _weapon.GameObject, null ) { Origin = WorldPosition, Position = centre };
		if ( go.Components.Get<Player>().IsValid() || go.Components.Get<CapFlightVehicle>().IsValid() || CapCombat.DamageableOf( go ) is Component and not Prop ) CapDeviceParts.Kill( go, dmg );
		else go.Destroy();
	}

	/// <summary>PropagateThroughGate: a wave out of every other gate, that goes no further.</summary>
	void Spread( CapStargate reached )
	{
		_spreads = false;
		foreach ( var g in CapStargate.FindAll( Scene ).Where( g => g != reached && Carries( g ) ).ToList() )
		{
			Start( _weapon, g.WorldCenter, false );
			CapFx.BroadcastSound( "dakara/dakara_release_energy.wav", g.WorldCenter, 1f, 1f );
		}
	}

	/// <summary>HitShields: half its strength when the wave touches it, all of it once it has gone over.</summary>
	void HitShields()
	{
		foreach ( var shield in Scene.GetAllComponents<CapShield>().ToList() )
		{
			if ( !shield.Up ) continue;
			var dist = shield.BubbleCentre.Distance( WorldPosition );
			if ( Radius > dist + shield.MaxExtent ) shield.Weaken( 0f, WorldPosition );
			else if ( Radius > dist - shield.MaxExtent && _halved.Add( shield ) ) shield.Weaken( 0.5f, WorldPosition );
		}
	}
}

/// <summary>effects/dakara_charging.lua: ten rings of light that spin and grow around the top of the building for ten
/// seconds, with sparks falling to the middle. Local.</summary>
[Hide]
public sealed class CapDakaraCharge : Component
{
	const int Rings = 10;
	readonly List<LineRenderer> _lines = new();
	readonly List<Angles> _now = new(), _goal = new();
	TimeSince _age, _spark;
	PointLight _light;

	public static void At( Scene scene, Vector3 position )
	{
		var go = scene.CreateObject();
		go.Name = "dakara_charging";
		go.NetworkMode = NetworkMode.Never;
		go.Flags |= GameObjectFlags.NotSaved;
		go.WorldPosition = position;
		go.Components.Create<CapDakaraCharge>();
	}

	protected override void OnStart()
	{
		_age = 0;
		for ( var i = 0; i < Rings; i++ )
		{
			var line = CapFx.Streak( GameObject );
			line.Color = new Color( 0.45f, 0.6f, 1f ) * 2f;
			line.Width = 40f;
			_lines.Add( line );
			_now.Add( new Angles( Game.Random.Float( -180, 180 ), Game.Random.Float( -180, 180 ), 0 ) );
			_goal.Add( _now[i] );
		}
		_light = Components.Create<PointLight>();
		_light.Radius = 4000f;
		_light.Shadows = false;
	}

	protected override void OnUpdate()
	{
		float t = _age;
		if ( t > 10f ) { GameObject.Destroy(); return; }
		_light.LightColor = new Color( 0.45f, 0.6f, 1f ) * (t * 2f);
		var step = 100f * Time.Delta;
		for ( var i = 0; i < Rings; i++ )
		{
			var a = _now[i];
			var goal = _goal[i];
			if ( MathF.Abs( a.pitch - goal.pitch ) < 1f ) goal.pitch += Game.Random.Float( -180, 180 );
			if ( MathF.Abs( a.yaw - goal.yaw ) < 1f ) goal.yaw += Game.Random.Float( -180, 180 );
			a.pitch += (goal.pitch - a.pitch).Clamp( -step, step );
			a.yaw += (goal.yaw - a.yaw).Clamp( -step, step );
			_now[i] = a;
			_goal[i] = goal;
			var radius = MathF.Max( 0f, (1f - 3f / MathF.Max( t, 0.01f )).Clamp( 0f, 1f ) * 900f + MathF.Sin( t + i ) * 150f );
			var turn = a.ToRotation();
			var points = new List<Vector3>();
			for ( var k = 0; k <= 36; k++ )
			{
				var angle = k * MathF.PI / 18f;
				points.Add( WorldPosition + (turn.Right * MathF.Cos( angle ) + turn.Up * MathF.Sin( angle )) * radius );
			}
			_lines[i].VectorPoints = points;
			if ( _spark > 0.05f && radius > 50f && i == (int)(t * 20f) % Rings )
				CapFx.Puff( points[Game.Random.Int( 0, 36 )], (WorldPosition - points[0]) * 0.4f, new Color( 0.6f, 0.6f, 1f ) * 2f, 60f, 4f, 2f );
		}
		if ( _spark > 0.05f ) _spark = 0;
	}
}

/// <summary>ancient_control_panel.lua on its own: the console of the nearest Dakara weapon.</summary>
[Title( "Ancient Control Panel" ), Icon( "tune" ), Pip( PipCategory.Control )]
public sealed class CapAncientControlPanel : Component, Component.IPressable
{
	CapDakaraWeapon Dakara => Scene.GetAllComponents<CapDakaraWeapon>().OrderBy( d => d.WorldPosition.DistanceSquared( WorldPosition ) ).FirstOrDefault();
	bool _shown;

	protected override void OnUpdate()
	{
		// It works by itself while the weapon it commands fires
		var busy = Dakara is { Busy: true };
		if ( busy == _shown ) return;
		_shown = busy;
		if ( busy ) Play( Components.Get<SkinnedModelRenderer>( FindMode.EverythingInDescendants ), Dakara.PowerLevel );
	}

	/// <summary>The keys go down one after the other, then the crystals work by themselves. Any machine.</summary>
	public static void Play( SkinnedModelRenderer console, float power )
	{
		if ( console.IsValid() ) console.GameObject.GetOrAddComponent<CapDakaraKeys>().Run( console, power );
	}

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) => Dakara is null
		? new IPressable.Tooltip( "Ancient Control Panel", "tune", "Spawn a Dakara weapon to control it from here" )
		: new IPressable.Tooltip( Dakara.Busy ? "The weapon is firing" : "Dakara Device Control Panel", "tune", null );

	bool IPressable.CanPress( IPressable.Event e ) => Dakara is { Busy: false };

	bool IPressable.Press( IPressable.Event e )
	{
		Dakara?.OpenMenu( GameObject );
		return true;
	}
}

/// <summary>Plays a Dakara console by itself. Local, on its model.</summary>
[Hide]
public sealed class CapDakaraKeys : Component
{
	public void Run( SkinnedModelRenderer console, float power ) => _ = Keys( console, power );

	async Task Keys( SkinnedModelRenderer console, float power )
	{
		var steps = new[] { "push1", "push2", "push3", "push4", "push5", "random", "random", "reset" };
		var times = new[] { 0f, 1.5f, 3f, 4.5f, 6f, 7.5f + power / 2f, 11.5f + power / 2f, 17.5f + power / 2f };
		TimeSince start = 0;
		for ( var i = 0; i < steps.Length; i++ )
		{
			while ( start < times[i] ) await Task.DelaySeconds( 0.05f );
			if ( !console.IsValid() ) return;
			CapFlightVehicle.PlayOnce( console, steps[i] );
			CapFx.Sound( steps[i] == "random" ? "dakara/dakara_control_panel2.wav" : "dakara/dakara_control_panel.wav", console.WorldPosition, 0.8f, Game.Random.Float( 0.9f, 1.1f ) );
		}
	}
}
