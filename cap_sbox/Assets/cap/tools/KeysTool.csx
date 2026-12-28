// The keys of CAP's ships, all in one place (reference/cap_lua/lua/stargate/client/ship_settings.lua and keyboard.lua: a
// page per ship in the utilities menu). They are the settings of a tool because Sandbox saves those for each player.
// Not ported: MALP and Kino keys (they follow Sandbox's own controls), camera zoom and height (the arrow keys).

/// <summary>The player's own keys: the ship they board answers to those they changed here until they leave it.</summary>
[Title( "Stargate Keys" ), Icon( "keyboard" ), ClassName( "cap_keys" ), Group( "Stargate" )]
public sealed class CapKeysTool : ToolMode
{
	public override string Description => "The keys of every ship. Change them in the tools menu: they are saved, and used in each ship you fly";

	/// <summary>How long the keys are shown to a ship's pilot or a probe's driver, unless kept.</summary>
	public const float Seconds = 30f;

	// Sync: the host refreshes a guest's tools each time they take another, with its own copy of the settings
	[Property, Sync, Group( "All ships" ), Title( "Always show keys" )] public bool KeepKeys { get; set; }
	[Property, Sync, Group( "All ships" ), Title( "Show / hide keys" )] public ClientInput KeysKey { get; set; } = new() { Key = "H" };
	[Property, Sync, Group( "All ships" ), Title( "Forward" )] public ClientInput Forward { get; set; } = new() { Action = "Forward" };
	[Property, Sync, Group( "All ships" ), Title( "Back" )] public ClientInput Back { get; set; } = new() { Action = "Backward" };
	[Property, Sync, Group( "All ships" ), Title( "Left" )] public ClientInput Left { get; set; } = new() { Action = "Left" };
	[Property, Sync, Group( "All ships" ), Title( "Right" )] public ClientInput Right { get; set; } = new() { Action = "Right" };
	[Property, Sync, Group( "All ships" ), Title( "Up" )] public ClientInput Up { get; set; } = new() { Action = "Jump" };
	[Property, Sync, Group( "All ships" ), Title( "Down" )] public ClientInput Down { get; set; } = new() { Action = "Duck" };
	[Property, Sync, Group( "All ships" ), Title( "Boost" )] public ClientInput Boost { get; set; } = new() { Action = "Run" };
	[Property, Sync, Group( "All ships" ), Title( "Roll left" )] public ClientInput RollLeft { get; set; } = new() { Action = "SlotNext" };
	[Property, Sync, Group( "All ships" ), Title( "Roll right" )] public ClientInput RollRight { get; set; } = new() { Action = "SlotPrev" };
	[Property, Sync, Group( "All ships" ), Title( "Level out" )] public ClientInput RollReset { get; set; } = new() { Action = "ToolMenu" };
	[Property, Sync, Group( "All ships" ), Title( "Landing mode" )] public ClientInput Land { get; set; } = new() { Action = "Slot3" };
	[Property, Sync, Group( "All ships" ), Title( "Fire" )] public ClientInput Shoot { get; set; } = new() { Action = "attack1" };
	[Property, Sync, Group( "All ships" ), Title( "Shield" )] public ClientInput ShieldKey { get; set; } = new() { Action = "Slot5" };
	[Property, Sync, Group( "All ships" ), Title( "Cloak" )] public ClientInput Cloak { get; set; } = new() { Action = "Walk" };
	[Property, Sync, Group( "All ships" ), Title( "Next view" )] public ClientInput ViewKey { get; set; } = new() { Action = "Slot1" };
	[Property, Sync, Group( "All ships" ), Title( "Dial a stargate" )] public ClientInput DialKey { get; set; } = new() { Action = "reload" };
	[Property, Sync, Group( "All ships" ), Title( "Self-destruct" )] public ClientInput SelfDestruct { get; set; } = new() { Action = "Slot9" };

	[Property, Sync, Group( "Puddle Jumper" ), Title( "Drones" )] public ClientInput Fire { get; set; } = new() { Action = "attack1" };
	[Property, Sync, Group( "Puddle Jumper" ), Title( "Weapon pods" )] public ClientInput WeaponPods { get; set; } = new() { Action = "Slot4" };
	[Property, Sync, Group( "Puddle Jumper" ), Title( "Rear hatch" )] public ClientInput Hatch { get; set; } = new() { Action = "Slot2" };
	[Property, Sync, Group( "Puddle Jumper" ), Title( "Hover" )] public ClientInput Standby { get; set; } = new() { Action = "Symmetry" };
	[Property, Sync, Group( "Puddle Jumper" ), Title( "Headlights" )] public ClientInput LightKey { get; set; } = new() { Action = "Flashlight" };
	[Property, Sync, Group( "Puddle Jumper" ), Title( "Autopilot" )] public ClientInput AutoPilotKey { get; set; } = new() { Action = "Slot3" };
	[Property, Sync, Group( "Puddle Jumper" ), Title( "Life signs" )] public ClientInput SensorKey { get; set; } = new() { Action = "Slot6" };

	[Property, Sync, Group( "F-302" ), Title( "Missiles" )] public ClientInput Missiles { get; set; } = new() { Action = "attack2" };
	[Property, Sync, Group( "F-302" ), Title( "Rocket booster" )] public ClientInput RocketKey { get; set; } = new() { Action = "Flashlight" };
	[Property, Sync, Group( "F-302" ), Title( "Airbrake" )] public ClientInput BrakeKey { get; set; } = new() { Action = "Jump" };
	[Property, Sync, Group( "F-302" ), Title( "Flares" )] public ClientInput FlareKey { get; set; } = new() { Action = "Walk" };
	[Property, Sync, Group( "F-302" ), Title( "Wheels" )] public ClientInput WheelKey { get; set; } = new() { Action = "Duck" };
	[Property, Sync, Group( "F-302" ), Title( "Canopy" )] public ClientInput CanopyKey { get; set; } = new() { Action = "Slot4" };
	[Property, Sync, Group( "F-302" ), Title( "Eject" )] public ClientInput EjectKey { get; set; } = new() { Action = "Slot2" };

	[Property, Sync, Group( "Wraith Dart" ), Title( "Culling beam" )] public ClientInput CullingBeam { get; set; } = new() { Action = "attack2" };
	[Property, Sync, Group( "Wraith Dart" ), Title( "Let one out" )] public ClientInput Release { get; set; } = new() { Action = "Walk" };

	[Property, Sync, Group( "Tel'tak" ), Title( "Outer door" )] public ClientInput DoorKey { get; set; } = new() { Action = "Slot2" };
	[Property, Sync, Group( "Tel'tak" ), Title( "Hyperspace" )] public ClientInput JumpKey { get; set; } = new() { Action = "reload" };

	[Property, Sync, Group( "Daedalus" ), Title( "Asgard beam" )] public ClientInput AsgardBeam { get; set; } = new() { Action = "attack2" };

	void EachKey( Func<string, ClientInput, ClientInput> f )
	{
		KeysKey = f( "KeysKey", KeysKey );
		Forward = f( "Forward", Forward );
		Back = f( "Back", Back );
		Left = f( "Left", Left );
		Right = f( "Right", Right );
		Up = f( "Up", Up );
		Down = f( "Down", Down );
		Boost = f( "Boost", Boost );
		RollLeft = f( "RollLeft", RollLeft );
		RollRight = f( "RollRight", RollRight );
		RollReset = f( "RollReset", RollReset );
		Land = f( "Land", Land );
		Shoot = f( "Shoot", Shoot );
		ShieldKey = f( "ShieldKey", ShieldKey );
		Cloak = f( "Cloak", Cloak );
		ViewKey = f( "ViewKey", ViewKey );
		DialKey = f( "DialKey", DialKey );
		SelfDestruct = f( "SelfDestruct", SelfDestruct );
		Fire = f( "Fire", Fire );
		WeaponPods = f( "WeaponPods", WeaponPods );
		Hatch = f( "Hatch", Hatch );
		Standby = f( "Standby", Standby );
		LightKey = f( "LightKey", LightKey );
		AutoPilotKey = f( "AutoPilotKey", AutoPilotKey );
		SensorKey = f( "SensorKey", SensorKey );
		Missiles = f( "Missiles", Missiles );
		RocketKey = f( "RocketKey", RocketKey );
		BrakeKey = f( "BrakeKey", BrakeKey );
		FlareKey = f( "FlareKey", FlareKey );
		WheelKey = f( "WheelKey", WheelKey );
		CanopyKey = f( "CanopyKey", CanopyKey );
		EjectKey = f( "EjectKey", EjectKey );
		CullingBeam = f( "CullingBeam", CullingBeam );
		Release = f( "Release", Release );
		DoorKey = f( "DoorKey", DoorKey );
		JumpKey = f( "JumpKey", JumpKey );
		AsgardBeam = f( "AsgardBeam", AsgardBeam );
	}

	readonly Dictionary<string, string> _defaults = new();

	public CapKeysTool() => EachKey( ( name, key ) => { _defaults[name] = Line( name, key ); return key; } );

	/// <summary>The keys that aren't the usual ones any more, to send to a ship.</summary>
	public string Changed()
	{
		var changed = "";
		EachKey( ( name, key ) => { if ( Line( name, key ) is { } line && line != _defaults[name] ) changed += line; return key; } );
		return changed;
	}

	/// <summary>The local player's settings, as last saved: this tool may not have been out yet. Null without a tool gun.</summary>
	public static CapKeysTool Mine( Scene scene )
	{
		var player = scene.GetAllComponents<Player>().FirstOrDefault( p => !p.IsProxy );
		var mine = player?.GetComponentInChildren<CapKeysTool>( true );
		if ( mine is not null ) CookieSourceExtensions.LoadCookies( mine );
		return mine;
	}

	/// <summary>Remembers whether the local player wants the key list all the time.</summary>
	public static void Keep( Scene scene, bool on )
	{
		if ( Mine( scene ) is not { } mine ) return;
		mine.KeepKeys = on;
		CookieSourceExtensions.SaveCookies( mine );
	}

	/// <summary>The key list grows with the screen: one unit is a pixel at 1080p.</summary>
	public static float Unit() => MathF.Max( 0.8f, Screen.Height / 1080f );

	/// <summary>The key to press, for the hints.</summary>
	public static string NameOf( ClientInput key ) => !key.IsEnabled ? "-" : key.HasKey ? key.Key.ToUpperInvariant() : Input.GetButtonOrigin( key.Action )?.ToUpperInvariant() ?? key.Action;

	/// <summary>A key as a line of text; <see cref="Read"/> reads them back.</summary>
	public static string Line( string name, ClientInput key ) => $"{name}={(key.HasKey ? "key:" + key.Key : key.Action)}\n";

	public static Dictionary<string, ClientInput> Read( string lines )
	{
		var keys = new Dictionary<string, ClientInput>();
		foreach ( var line in lines.Split( '\n' ) )
		{
			var at = line.IndexOf( '=' );
			if ( at < 1 ) continue;
			var key = line[(at + 1)..];
			keys[line[..at]] = key == "" ? new ClientInput() : key.StartsWith( "key:" ) ? new ClientInput { Key = key[4..] } : new ClientInput { Action = key };
		}
		return keys;
	}
}
