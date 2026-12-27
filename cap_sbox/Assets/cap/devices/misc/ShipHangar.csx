// Ship hangar. Port of reference/cap_lua/lua/entities/ship_hangar.lua, ship_hangar_button.lua and ship_hangar_door.lua
// (Iziraider/Madman07; CC BY-NC-SA 4.0 / GPL, see LICENSE.md).
//
// Ported: the panel's previous / next ship (the screen skin shows it: F-302, Jumper, Death Glider, Gate Glider, Dart),
// spawn ship (in the bay), lock doors, the two door buttons, the doors sliding 400 units apart over 5 s with their sound
// and a shake, repairing ships within 1000 units (+5 health a second), the five wire inputs.
// Added: ceiling lights, labelled door switches that show their state (CAP used a bare Half-Life 2 button), a railing on the
// control deck, a floor level with the ground, doors that open again rather than close on someone, one ship in the bay
// at a time.

/// <summary>A pressable spot on the hangar (1 previous, 2 next, 3 spawn, 4 lock, 5 doors).</summary>
[Hide]
public sealed class CapHangarButton : Component, Component.IPressable
{
	public CapShipHangar Hangar { get; set; }
	public int Id { get; set; }

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) => new IPressable.Tooltip( CapShipHangar.Label( Id, Hangar ), "garage", null );
	bool IPressable.Press( IPressable.Event e )
	{
		Hangar?.RequestPress( Id, WorldPosition );
		return true;
	}
}

[Title( "Ship Hangar" ), Icon( "garage" ), Pip( PipCategory.Device )]
public sealed class CapShipHangar : Component
{
	/// <summary>The ships, in the order of the screen skins (default, skin1..skin4).</summary>
	[Property] public List<GameObject> Ships { get; set; } = new();
	public static readonly string[] ShipNames = { "F-302", "Puddle Jumper", "Death Glider", "Gate Glider", "Wraith Dart" };

	[Sync( SyncFlags.FromHost )] public int Ship { get; set; }
	[Sync( SyncFlags.FromHost )] public bool DoorsOpen { get; set; }
	[Sync( SyncFlags.FromHost )] public bool Locked { get; set; }

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool( Default = true ), Title( "Doors Open" )]
	public SignalOutput DoorsSignal { get; set; } = new();

	public static string Label( int id, CapShipHangar h ) => id switch
	{
		1 => "Previous ship",
		2 => "Next ship",
		3 => h.IsValid() ? $"Spawn {ShipNames[Math.Clamp( h.Ship, 0, ShipNames.Length - 1 )]}" : "Spawn ship",
		4 => h.IsValid() && h.Locked ? "Unlock doors" : "Lock doors",
		_ => h.IsValid() && h.Locked ? "Doors locked" : "Open / close doors",
	};

	[Property, Sync( SyncFlags.FromHost ), ClientEditable] public bool Lights { get; set; } = true;

	/// <summary>The hangar has been let into the ground, so that its floor (a slab 19 units thick, too high a step) is level
	/// with it: once, so that a copy or a saved one stays where it was.</summary>
	[Property, Hide] public bool Settled { get; set; }
	const float Sink = 17f;

	[SignalInput( Id = nameof( DoorsInput ), Default = true ), Title( "Toggle Doors" )]
	public void DoorsInput() { if ( Networking.IsHost ) ToggleDoors(); }
	[SignalInput( Id = nameof( LockInput ) ), Title( "Lock Doors" )]
	public void LockInput( bool on ) { if ( Networking.IsHost ) Locked = on; }
	[SignalInput( Id = nameof( NextInput ) ), Title( "Next Ship" )]
	public void NextInput() { if ( Networking.IsHost ) Ship = (Ship + 1) % ShipNames.Length; }
	[SignalInput( Id = nameof( PreviousInput ) ), Title( "Previous Ship" )]
	public void PreviousInput() { if ( Networking.IsHost ) Ship = (Ship + ShipNames.Length - 1) % ShipNames.Length; }
	[SignalInput( Id = nameof( SpawnInput ) ), Title( "Spawn Ship" )]
	public void SpawnInput() { if ( Networking.IsHost ) SpawnShip( CapDeviceParts.OwnerOf( GameObject ) ); }
	[SignalInput( Id = nameof( LightsInput ) ), Title( "Lights" )]
	public void LightsInput( bool on ) { if ( Networking.IsHost ) Lights = on; }

	TimeSince _used;
	TimeSince _moved;
	readonly List<GameObject> _doors = new();
	float _open; // 0 closed .. 1 open, animated on every machine
	ModelRenderer _led, _hull;
	// The two door switches and the lamps
	readonly List<ModelRenderer> _knobs = new();
	readonly List<SpriteRenderer> _knobGlows = new();
	readonly List<TextRenderer> _states = new();
	readonly List<ModelRenderer> _tubes = new();
	readonly List<GameObject> _lamps = new();

	protected override void OnStart()
	{
		if ( Networking.IsHost && !Settled )
		{
			Settled = true;
			WorldPosition -= WorldRotation.Up * Sink * WorldScale.z;
		}
		_hull = GameObject.Children.FirstOrDefault( c => c.Name == "model" )?.Components.Get<ModelRenderer>();
		_used = 10f;
		_moved = 10f;
		_open = DoorsOpen ? 1 : 0;

		// ship_hangar SpawnButtons, Source frame (forward, left, up): the panel's numpad, the door buttons, the LED.
		Spot( 1, new Vector3( -469.94f, -622.5f, 48f ) );
		Spot( 2, new Vector3( -457.69f, -622.5f, 48f ) );
		Spot( 3, new Vector3( -444.71f, -622.5f, 48f ) );
		Spot( 4, new Vector3( -422.40f, -621.5f, 48f ) );
		DoorSwitch( new Vector3( 72f, -459f, -30f ), 0 );
		DoorSwitch( new Vector3( -19f, -473f, -28f ), 180 );
		_led = CapDeviceParts.Part( GameObject, "led", CapDeviceParts.Sphere, new Vector3( -430f, -621.5f, 49f ), new Vector3( 2, 2, 2 ), Color.Black, false ).Components.Get<ModelRenderer>();

		// Under the five beams
		foreach ( var y in new[] { -823f, -401.5f, 3.5f, 410.5f, 807.5f } )
		{
			Tube( new Vector3( -690f, y, 322f ) );
			Tube( new Vector3( -240f, y, 322f ) );
			Lamp( new Vector3( -465f, y, 316f ) );
		}

		// The control deck: its edge over the bay, and beside the stairs
		Railing( new Vector3( -922f, -577f, 9f ), new Vector3( -167f, -577f, 9f ) );
		Railing( new Vector3( -167f, -577f, 9f ), new Vector3( -167f, -742f, 9f ) );

		// ship_hangar_door: two doors sliding apart from the centre. The first is the one turned around, and moved ahead by
		// what that shifts it (PhysicsUpdate: yaw -90 - 90 * Factor, + forward * 14.1).
		foreach ( var factor in new[] { 1f, -1f } )
		{
			var door = new GameObject( GameObject, true, "door" ) { NetworkMode = NetworkMode.Never, Flags = GameObjectFlags.NotSaved };
			var mr = CapDeviceParts.CapModel( door, "model", "models/iziraider/capbuild/hangardoor.vmdl", Vector3.Zero );
			mr.GameObject.LocalRotation = CapDeviceParts.ModelToSource * Rotation.FromYaw( factor > 0 ? 180 : 0 );
			_doors.Add( door );
		}
		PlaceDoors();
	}

	/// <summary>One of the panel's keys: they are drawn on the model, this makes them work.</summary>
	void Spot( int id, Vector3 pos )
	{
		var go = new GameObject( GameObject, true, "button" ) { NetworkMode = NetworkMode.Never, Flags = GameObjectFlags.NotSaved, LocalPosition = pos };
		go.Components.Create<BoxCollider>().Scale = new Vector3( 10, 10, 10 );
		var b = go.Components.Create<CapHangarButton>();
		b.Hangar = this;
		b.Id = id;
	}

	static readonly Color SafetyYellow = new( 0.8f, 0.55f, 0.05f );

	/// <summary>A painted piece that only draws.</summary>
	static void Metal( GameObject parent, string name, Vector3 at, Vector3 size, Color paint ) => CapDeviceParts.Part( parent, name, CapDeviceParts.Box, at, size, paint, false );

	/// <summary>A door control on the wall: a lit button on a plate, under its label and over what it will do.</summary>
	void DoorSwitch( Vector3 at, float yaw )
	{
		var box = new GameObject( GameObject, true, "door_switch" ) { NetworkMode = NetworkMode.Never, Flags = GameObjectFlags.NotSaved, LocalPosition = at, LocalRotation = Rotation.FromYaw( yaw ) };
		var press = box.Components.Create<BoxCollider>();
		press.Center = new Vector3( 2.5f, 0, 0 );
		press.Scale = new Vector3( 5, 20, 28 );
		var b = box.Components.Create<CapHangarButton>();
		b.Hangar = this;
		b.Id = 5;
		Metal( box, "plate", new Vector3( 0.8f, 0, 0 ), new Vector3( 1.6f, 20, 28 ), SafetyYellow );
		Metal( box, "face", new Vector3( 1.2f, 0, 0 ), new Vector3( 1.8f, 18, 26 ), new Color( 0.06f, 0.065f, 0.07f ) );
		var knob = CapDeviceParts.Part( box, "knob", CapDeviceParts.Sphere, new Vector3( 2.2f, 0, 0 ), new Vector3( 4, 10, 10 ), Color.White, false );
		_knobs.Add( knob.Components.Get<ModelRenderer>() );
		var glow = new GameObject( box, true, "glow" ) { NetworkMode = NetworkMode.Never, Flags = GameObjectFlags.NotSaved, LocalPosition = new Vector3( 5f, 0, 0 ) };
		var sprite = glow.Components.Create<SpriteRenderer>();
		sprite.Sprite = CapFx.GlowSprite();
		sprite.Size = new Vector2( 22, 22 );
		sprite.Additive = true;
		sprite.Lighting = false;
		sprite.Shadows = false;
		sprite.Billboard = SpriteRenderer.BillboardMode.Always;
		_knobGlows.Add( sprite );
		Words( box, new Vector3( 2.4f, 0, 9.5f ), "DOORS", 0.11f );
		_states.Add( Words( box, new Vector3( 2.4f, 0, -9.5f ), "", 0.09f ) );
	}

	static TextRenderer Words( GameObject parent, Vector3 at, string text, float scale )
	{
		var go = new GameObject( parent, true, "text" ) { NetworkMode = NetworkMode.Never, Flags = GameObjectFlags.NotSaved, LocalPosition = at, LocalRotation = Rotation.FromYaw( 180 ) };
		var words = go.Components.Create<TextRenderer>();
		words.Scale = scale;
		words.Text = text;
		words.Color = Color.White;
		return words;
	}

	void Tube( Vector3 at )
	{
		var tube = CapDeviceParts.Part( GameObject, "lamp", CapDeviceParts.Box, at, new Vector3( 110, 10, 4 ), Color.White, false ).Components.Get<ModelRenderer>();
		tube.RenderType = ModelRenderer.ShadowRenderType.Off;
		_tubes.Add( tube );
	}

	/// <summary>The light of a beam's two tubes: one for both, as its shadows are what costs. Without them it would shine on
	/// the ground outside.</summary>
	void Lamp( Vector3 at )
	{
		var go = new GameObject( GameObject, true, "lamp_light" ) { NetworkMode = NetworkMode.Never, Flags = GameObjectFlags.NotSaved, LocalPosition = at, LocalRotation = Rotation.FromPitch( 90 ) };
		var light = go.Components.Create<SpotLight>();
		light.LightColor = new Color( 1f, 0.94f, 0.84f ) * 65f;
		light.Radius = 1100f;
		light.ConeInner = 45f;
		light.ConeOuter = 78f;
		light.Shadows = true;
		_lamps.Add( go );
	}

	/// <summary>A railing 40 high from one point to another, with a post every 90 units or less.</summary>
	void Railing( Vector3 from, Vector3 to )
	{
		var along = to - from;
		var length = along.Length;
		var rail = new GameObject( GameObject, true, "railing" ) { NetworkMode = NetworkMode.Never, Flags = GameObjectFlags.NotSaved, LocalPosition = from, LocalRotation = Rotation.LookAt( along ) };
		var body = rail.Components.Create<BoxCollider>();
		body.Center = new Vector3( length * 0.5f, 0, 20 );
		body.Scale = new Vector3( length, 2, 40 );
		var paint = SafetyYellow;
		Metal( rail, "bar", new Vector3( length * 0.5f, 0, 39 ), new Vector3( length, 2.4f, 2.4f ), paint );
		Metal( rail, "bar", new Vector3( length * 0.5f, 0, 20 ), new Vector3( length, 1.6f, 1.6f ), paint );
		var spans = MathF.Ceiling( length / 90f );
		for ( var i = 0; i <= spans; i++ ) Metal( rail, "post", new Vector3( length * i / spans, 0, 19 ), new Vector3( 2.4f, 2.4f, 38 ), paint );
	}

	void PlaceDoors()
	{
		for ( var i = 0; i < _doors.Count; i++ )
		{
			var factor = i == 0 ? 1f : -1f;
			var closed = factor > 0 ? new Vector3( 14.1f, 0, 0 ) : Vector3.Zero;
			_doors[i].LocalPosition = closed + new Vector3( 0, -factor * 400f * _open, 0 );
		}
	}

	public void RequestPress( int id, Vector3 at ) => Press( id, at );

	[Rpc.Host]
	void Press( int id, Vector3 at )
	{
		var pos = at.Distance( WorldPosition ) < 2000f ? at : WorldPosition;
		// CAP: a second between two presses, whatever the key. Too slow to look through the ships.
		if ( _used < (id <= 2 ? 0.2f : 1f) ) return;
		_used = 0;
		CapFx.BroadcastSound( id == 5 ? "button/button_hangar2.wav" : "button/button_hangar1.wav", pos, 1f, Game.Random.Float( 0.95f, 1.05f ) );

		var count = ShipNames.Length;
		switch ( id )
		{
			case 1: Ship = (Ship + count - 1) % count; break;
			case 2: Ship = (Ship + 1) % count; break;
			case 3: SpawnShip( Rpc.Caller ); break;
			case 4: Locked = !Locked; break;
			case 5: ToggleDoors(); break;
		}
	}

	/// <summary>The doors go all the way before they answer again (CAP).</summary>
	void ToggleDoors()
	{
		if ( Locked || _moved < 5f ) return;
		_moved = 0;
		DoorsOpen = !DoorsOpen;
		DoorsSignal.Emit( this, DoorsOpen );
		CapFx.BroadcastSound( "tech/hangar_door.wav", WorldPosition, 1f, 1f );
		CapFx.BroadcastShake( WorldPosition, 2f, 5f, 700f );
	}

	/// <summary>Someone, or a ship, stands where the doors meet.</summary>
	bool DoorwayBlocked()
	{
		// As wide as what is still open, less what the doors push aside by themselves
		var gap = 400f * _open;
		if ( gap < 20f ) return false;
		var at = WorldTransform.PointToWorld( new Vector3( 7f, 0, 100f ) );
		foreach ( var hit in Scene.Trace.Box( new Vector3( 40f, gap * 2f - 10f, 340f ), at, at + WorldRotation.Up ).Rotated( WorldRotation ).IgnoreGameObjectHierarchy( GameObject ).RunAll() )
			if ( hit.GameObject.IsValid() && (hit.GameObject.GetComponentInParent<PlayerController>( true ) is not null || hit.GameObject.GetComponentInParent<CapFlightVehicle>( true ) is not null) ) return true;
		return false;
	}

	void SpawnShip( Connection who )
	{
		if ( Ship >= Ships.Count || !Ships[Ship].IsValid() ) return;
		var at = new Transform( WorldPosition + Vector3.Up * 30 - WorldRotation.Forward * 400, Rotation.FromYaw( WorldRotation.Yaw() ) );
		if ( Scene.GetAllComponents<CapFlightVehicle>().Any( s => s.WorldPosition.Distance( at.Position ) < 300f ) )
		{
			if ( who is not null ) Sandbox.UI.Notices.SendNotice( who, "error", Color.Red, "There is already a ship in the bay" );
			return;
		}
		var ship = Ships[Ship].Clone( at );
		CapDeviceParts.SpawnFor( ship, who );
	}

	TimeSince _sinceRepair;

	// Think: every second, ships within Range (1000) get 5 health back, up to their maximum.
	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost ) return;
		if ( !DoorsOpen && _open > 0f && DoorwayBlocked() )
		{
			DoorsOpen = true;
			_moved = 0;
			DoorsSignal.Emit( this, true );
		}
		if ( _sinceRepair < 1f ) return;
		_sinceRepair = 0;
		foreach ( var ship in Scene.GetAllComponents<CapFlightVehicle>() )
			if ( ship.WorldPosition.Distance( WorldPosition ) < 1000f ) ship.Repair( 5f );
	}

	protected override void OnUpdate()
	{
		// The screen shows the selected ship (CAP: hangar skin 0-4).
		var skin = Ship == 0 ? "default" : $"skin{Ship}";
		if ( _hull.IsValid() && _hull.MaterialGroup != skin ) _hull.MaterialGroup = skin;

		// Red while locked, blinking amber while the doors move, green when they answer
		var moving = _open != (DoorsOpen ? 1f : 0f);
		var state = Locked ? new Color( 1f, 0.12f, 0.08f ) : moving ? new Color( 1f, 0.6f, 0.1f ) * (Time.Now % 0.6f < 0.35f ? 1f : 0.25f) : new Color( 0.2f, 1f, 0.3f );
		if ( _led.IsValid() ) _led.Tint = Locked ? state * 2f : new Color( 0.08f, 0.2f, 0.08f );
		foreach ( var knob in _knobs ) knob.Tint = state * 1.5f;
		foreach ( var glow in _knobGlows ) glow.Color = state * 0.5f;
		var words = Locked ? "LOCKED" : moving ? "MOVING" : DoorsOpen ? "CLOSE" : "OPEN";
		foreach ( var text in _states ) if ( text.Text != words ) text.Text = words;

		foreach ( var lamp in _lamps ) if ( lamp.Enabled != Lights ) lamp.Enabled = Lights;
		foreach ( var tube in _tubes )
		{
			tube.MaterialOverride = Lights ? Material.Load( "materials/iziraider/kinoremote/white.vmat" ) : null;
			tube.Tint = Lights ? Color.White : new Color( 0.2f, 0.2f, 0.2f );
		}

		var target = DoorsOpen ? 1f : 0f;
		if ( _open != target )
		{
			_open = _open.Approach( target, Time.Delta / 5f ); // 5 s, linear
			PlaceDoors();
		}
	}
}
