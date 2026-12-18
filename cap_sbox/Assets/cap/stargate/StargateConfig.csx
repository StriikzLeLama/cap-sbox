// Port of the gate sections of CAP's config (reference/cap_lua/lua/data/stargate/config.lua: [stargate],
// [dhd], [mobile_dhd]) and of the gate convars (reference/cap_lua/lua/stargate/server/convars.lua).
// Server settings, replicated to clients, editable from the console and the game settings.
//
// Not ported: energy/resource transfer, wormhole jumps and water no-close (the features don't exist yet),
// [iris] nox_bypass (no Nox hands), [gatespawner] (no gate spawner). The other sections of config.lua
// (staff, zpm, shield, drones...) belong to the sessions porting those devices.

public static class StargateConfig
{
	const ConVarFlags Server = ConVarFlags.Replicated | ConVarFlags.Server | ConVarFlags.GameSetting;

	/// <summary>[stargate] autoclose: close the gate a few seconds after something went through.</summary>
	[ConVar( "cap.stargate.autoclose", Server, Help = "Close a gate shortly after something went through it." )]
	public static bool AutoClose { get; set; } = true;

	/// <summary>[stargate] autoclose_time: a wormhole can't stay open longer than this, in minutes. 0 disables.</summary>
	[ConVar( "cap.stargate.autoclose_time", Server, Help = "Minutes before an open wormhole shuts down (38 in the show). 0 disables." )]
	public static float AutoCloseMinutes { get; set; } = 38;

	/// <summary>[stargate] disintegrate: the kawoosh destroys what stands in front of the gate.</summary>
	[ConVar( "cap.stargate.disintegrate", Server, Help = "The kawoosh destroys what stands in front of the gate." )]
	public static bool Disintegrate { get; set; } = true;

	/// <summary>[stargate] dial_blocked: allow dialling a gate whose horizon is obstructed.</summary>
	[ConVar( "cap.stargate.dial_blocked", Server, Help = "Allow dialling gates whose horizon is covered (buried, against a wall)." )]
	public static bool DialBlocked { get; set; } = false;

	/// <summary>[stargate] world_blocked: only the map (not props) counts as blocking a gate.</summary>
	[ConVar( "cap.stargate.world_blocked", Server, Help = "Only map geometry, not props, can block a gate." )]
	public static bool WorldBlocked { get; set; } = false;

	/// <summary>stargate_show_inbound_address: 0 never, 1 unless the caller is private, 2 always.</summary>
	[ConVar( "cap.stargate.show_inbound_address", Server, Help = "Show the caller's address on an incoming gate: 0 never, 1 unless private, 2 always." )]
	public static int ShowInboundAddress { get; set; } = 2;

	/// <summary>stargate_sgu_find_range: Universe gates reach 3-symbol groups within this range with 7 chevrons. 0 = everywhere.</summary>
	[ConVar( "cap.stargate.sgu_find_range", Server, Help = "Range in which a Universe gate dials other Universe gates with 7 chevrons. 0 = unlimited." )]
	public static float UniverseFindRange { get; set; } = 16000;

	/// <summary>stargate_atlantis_override: when several gates match an address, an Atlantis gate wins.</summary>
	[ConVar( "cap.stargate.atlantis_override", Server, Help = "When several gates share an address, the Atlantis gate is dialled." )]
	public static bool AtlantisOverride { get; set; } = true;

	/// <summary>stargate_dhd_close_incoming: a DHD may close an incoming wormhole.</summary>
	[ConVar( "cap.stargate.dhd_close_incoming", Server, Help = "DHDs can close incoming wormholes." )]
	public static bool DhdCloseIncoming { get; set; } = true;

	/// <summary>[dhd] range.</summary>
	[ConVar( "cap.dhd.range", Server, Help = "Distance at which a DHD links to a stargate." )]
	public static float DhdRange { get; set; } = 1500;

	/// <summary>[mobile_dhd] range.</summary>
	[ConVar( "cap.dhd.mobile_range", Server, Help = "Distance at which a mobile DHD links to a stargate." )]
	public static float MobileDhdRange { get; set; } = 3000;
}
