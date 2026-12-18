// Port of reference/cap_lua/lua/weapons/fnp90.lua (FN P90).
// Ported: automatic 0.066 s fire, 20 damage, 50-round clip on the 9 mm reserve, reload, aim down sights
// (secondary, from Sandbox's IronSightsWeapon). Values live on the prefab (tools/gen_weapon_prefabs.py).
// Not ported: Kull disruptor skin toggle, semi-auto toggle (Use + secondary), scope overlay, CAP's per-stance
// recoil table (Sandbox's own recoil/spread is used).

[Title( "FN P90" ), Icon( "gps_fixed" )]
public sealed class P90Weapon : IronSightsWeapon
{
	public P90Weapon()
	{
		DisplayName = "FN P90";
		HoldType = "smg";
		PrimaryAutomatic = true;
		PrimaryDelay = 0.066f;
	}
}
