// Ship hangar. Port of reference/cap_lua/lua/entities/ship_hangar.lua, ship_hangar_button.lua and ship_hangar_door.lua
// (Iziraider/Madman07; CC BY-NC-SA 4.0 / GPL, see LICENSE.md).
//
// Ported: the panel's previous / next ship (the screen skin shows it: F-302, Jumper, Death Glider, Gate Glider, Dart),
// spawn ship (in front of the hangar), lock doors (LED green while locked), the two door buttons, the doors sliding 400 units
// apart over 5 s with their sound and a shake, repairing ships within 1000 units (+5 health a second).

/// <summary>A pressable spot on the hangar (1 previous, 2 next, 3 spawn, 4 lock, 5 doors).</summary>
[Hide]
public sealed class HangarButton : Component, Component.IPressable
{
	public ShipHangar Hangar { get; set; }
	public int Id { get; set; }

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) => new IPressable.Tooltip( ShipHangar.Label( Id, Hangar ), "garage", null );
	bool IPressable.Press( IPressable.Event e )
	{
		Hangar?.RequestPress( Id );
		return true;
	}
}

[Title( "Ship Hangar" ), Icon( "garage" ), Pip( PipCategory.Device )]
public sealed class ShipHangar : Component
{
	/// <summary>The ships, in the order of the screen skins (default, skin1..skin4).</summary>
	[Property] public List<GameObject> Ships { get; set; } = new();
	public static readonly string[] ShipNames = { "F-302", "Puddle Jumper", "Death Glider", "Gate Glider", "Wraith Dart" };

	[Sync( SyncFlags.FromHost )] public int Ship { get; set; }
	[Sync( SyncFlags.FromHost )] public bool DoorsOpen { get; set; }
	[Sync( SyncFlags.FromHost )] public bool Locked { get; set; }

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool( Default = true ), Title( "Doors Open" )]
	public SignalOutput DoorsSignal { get; set; } = new();

	public static string Label( int id, ShipHangar h ) => id switch
	{
		1 => "Previous ship",
		2 => "Next ship",
		3 => h.IsValid() ? $"Spawn {ShipNames[Math.Clamp( h.Ship, 0, ShipNames.Length - 1 )]}" : "Spawn ship",
		4 => h.IsValid() && h.Locked ? "Unlock doors" : "Lock doors",
		_ => h.IsValid() && h.Locked ? "Doors locked" : "Open / close doors",
	};

	/// <summary>The model reaches 101 units below its origin (CAP spawned it 100 up): everything is lifted by this.</summary>
	static readonly Vector3 Lift = new( 0, 0, 101 );

	[SignalInput( Id = nameof( DoorsInput ), Default = true ), Title( "Toggle Doors" )]
	public void DoorsInput() { if ( Networking.IsHost ) ToggleDoors(); }
	[SignalInput( Id = nameof( LockInput ) ), Title( "Lock Doors" )]
	public void LockInput( bool on ) { if ( Networking.IsHost ) Locked = on; }

	TimeSince _used;
	TimeSince _moved;
	readonly List<GameObject> _doors = new();
	float _open; // 0 closed .. 1 open, animated on every machine
	ModelRenderer _led;

	protected override void OnStart()
	{
		_used = 10f;
		_moved = 10f;
		_open = DoorsOpen ? 1 : 0;

		// ship_hangar SpawnButtons, Source frame (forward, left, up): the panel's numpad, the door buttons, the LED.
		Spot( 1, new Vector3( -469.94f, -622.5f, 48f ), false );
		Spot( 2, new Vector3( -457.69f, -622.5f, 48f ), false );
		Spot( 3, new Vector3( -444.71f, -622.5f, 48f ), false );
		Spot( 4, new Vector3( -422.40f, -621.5f, 48f ), false );
		Spot( 5, new Vector3( 77f, -459f, -42f ), true );
		Spot( 5, new Vector3( -24f, -473f, -28f ), true );
		_led = DeviceParts.Part( GameObject, "led", DeviceParts.Sphere, new Vector3( -430f, -621.5f, 49f ) + Lift, new Vector3( 2, 2, 2 ), Color.Black, false ).Components.Get<ModelRenderer>();
		_led.GameObject.NetworkMode = NetworkMode.Never;

		// ship_hangar_door: two doors, the second turned around, sliding apart from the centre.
		foreach ( var factor in new[] { 1f, -1f } )
		{
			var door = new GameObject( GameObject, true, "door" ) { NetworkMode = NetworkMode.Never };
			var mr = DeviceParts.CapModel( door, "model", "models/iziraider/capbuild/hangardoor.vmdl", Vector3.Zero );
			mr.GameObject.LocalRotation = DeviceParts.ModelToSource * Rotation.FromYaw( factor > 0 ? 0 : 180 );
			_doors.Add( door );
		}
		PlaceDoors();
	}

	void Spot( int id, Vector3 pos, bool visible )
	{
		GameObject go;
		if ( visible ) go = DeviceParts.Part( GameObject, "button", DeviceParts.Box, pos + Lift, new Vector3( 6, 6, 10 ), new Color( 0.75f, 0.2f, 0.15f ) );
		else
		{
			go = new GameObject( GameObject, true, "button" ) { LocalPosition = pos + Lift };
			go.Components.Create<BoxCollider>().Scale = new Vector3( 10, 10, 10 );
		}
		go.NetworkMode = NetworkMode.Never;
		var b = go.Components.Create<HangarButton>();
		b.Hangar = this;
		b.Id = id;
	}

	void PlaceDoors()
	{
		for ( var i = 0; i < _doors.Count; i++ )
		{
			var factor = i == 0 ? 1f : -1f;
			var closed = factor > 0 ? new Vector3( 14.1f, 0, 0 ) : Vector3.Zero;
			_doors[i].LocalPosition = Lift + closed + new Vector3( 0, -factor * 400f * _open, 0 );
		}
	}

	public void RequestPress( int id ) => Press( id );

	[Rpc.Host]
	void Press( int id )
	{
		var pos = WorldPosition;
		CapFx.BroadcastSound( id == 5 ? "button/button_hangar2.wav" : "button/button_hangar1.wav", pos, 1f, Game.Random.Float( 0.95f, 1.05f ) );
		if ( _used < 1f ) return;
		_used = 0;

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

	void SpawnShip( Connection who )
	{
		if ( Ship >= Ships.Count || !Ships[Ship].IsValid() ) return;
		var at = new Transform( WorldPosition + Vector3.Up * (30 + Lift.z) - WorldRotation.Forward * 400, Rotation.FromYaw( WorldRotation.Yaw() ) );
		var ship = Ships[Ship].Clone( at );
		DeviceParts.SpawnFor( ship, who );
	}

	TimeSince _sinceRepair;

	// Think: every second, ships within Range (1000) get 5 health back, up to their maximum.
	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost || _sinceRepair < 1f ) return;
		_sinceRepair = 0;
		foreach ( var ship in Scene.GetAllComponents<FlightVehicle>() )
			if ( ship.WorldPosition.Distance( WorldPosition ) < 1000f ) ship.Repair( 5f );
	}

	protected override void OnUpdate()
	{
		// The screen shows the selected ship (CAP: hangar skin 0-4).
		var mr = GameObject.Children.FirstOrDefault( c => c.Name == "model" )?.Components.Get<ModelRenderer>();
		var skin = Ship == 0 ? "default" : $"skin{Ship}";
		if ( mr is not null && mr.MaterialGroup != skin ) mr.MaterialGroup = skin;

		if ( _led.IsValid() ) _led.Tint = Locked ? new Color( 0f, 1f, 0f ) * 2f : new Color( 0.08f, 0.2f, 0.08f );

		var target = DoorsOpen ? 1f : 0f;
		if ( _open != target )
		{
			_open = _open.Approach( target, Time.Delta / 5f ); // 5 s, linear
			PlaceDoors();
		}
	}
}
