// Port of the gate sections of CAP's config (reference/cap_lua/lua/data/stargate/config.lua: [stargate],
// [dhd], [mobile_dhd]) and of the gate convars (reference/cap_lua/lua/stargate/server/convars.lua).
// ponytail: s&box scripts can't declare static properties, so these are constants, not convars yet.
//
// Not ported: energy/resource transfer, wormhole jumps and water no-close (the features don't exist yet),
// [iris] nox_bypass (no Nox hands), [gatespawner] (no gate spawner). The other sections of config.lua
// (staff, zpm, shield, drones...) belong to the sessions porting those devices.

public static class StargateConfig
{

	/// <summary>[stargate] autoclose: close the gate a few seconds after something went through.</summary>
	// Close a gate shortly after something went through it.
	public const bool AutoClose = true;

	/// <summary>[stargate] autoclose_time: a wormhole can't stay open longer than this, in minutes. 0 disables.</summary>
	// Minutes before an open wormhole shuts down (38 in the show). 0 disables.
	public const float AutoCloseMinutes = 38;

	/// <summary>[stargate] disintegrate: the kawoosh destroys what stands in front of the gate.</summary>
	// The kawoosh destroys what stands in front of the gate.
	public const bool Disintegrate = true;

	/// <summary>[stargate] dial_blocked: allow dialling a gate whose horizon is obstructed.</summary>
	// Allow dialling gates whose horizon is covered (buried, against a wall).
	public const bool DialBlocked = false;

	/// <summary>[stargate] world_blocked: only the map (not props) counts as blocking a gate.</summary>
	// Only map geometry, not props, can block a gate.
	public const bool WorldBlocked = false;

	/// <summary>stargate_show_inbound_address: 0 never, 1 unless the caller is private, 2 always.</summary>
	// Show the caller's address on an incoming gate: 0 never, 1 unless private, 2 always.
	public const int ShowInboundAddress = 2;

	/// <summary>stargate_sgu_find_range: Universe gates reach 3-symbol groups within this range with 7 chevrons. 0 = everywhere.</summary>
	// Range in which a Universe gate dials other Universe gates with 7 chevrons. 0 = unlimited.
	public const float UniverseFindRange = 16000;

	/// <summary>stargate_atlantis_override: when several gates match an address, an Atlantis gate wins.</summary>
	// When several gates share an address, the Atlantis gate is dialled.
	public const bool AtlantisOverride = true;

	/// <summary>stargate_dhd_close_incoming: a DHD may close an incoming wormhole.</summary>
	// DHDs can close incoming wormholes.
	public const bool DhdCloseIncoming = true;

	/// <summary>[dhd] range.</summary>
	// Distance at which a DHD links to a stargate.
	public const float DhdRange = 1500;

	/// <summary>[mobile_dhd] range.</summary>
	// Distance at which a mobile DHD links to a stargate.
	public const float MobileDhdRange = 3000;
}
