// Port of reference/cap_lua/lua/weapons/fnp90.lua (FN P90).
// Ported: automatic 0.066 s fire, 20 damage, 50-round clip on the 9 mm reserve, reload, aim down sights
// (secondary, from Sandbox's IronSightsWeapon). Values live on the prefab (tools/gen_weapon_prefabs.py).
// The reload plays CAP's clip and bolt sounds at its times; the bolt only after an empty clip.
// Use + secondary switches between automatic and single shots.
// Not ported: Kull disruptor skin toggle, scope overlay, CAP's per-stance recoil table (Sandbox's own recoil/spread
// is used).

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

	protected override void OnControl()
	{
		if ( Input.Down( "use" ) && Input.Pressed( "attack2" ) )
		{
			PrimaryAutomatic = !PrimaryAutomatic;
			CapFx.Sound( "weapons/p90/clipempty_pistol.wav", WorldPosition, 0.6f, PrimaryAutomatic ? 0.9f : 1.2f );
			return;
		}
		base.OnControl();
	}

	bool _wasEmpty;

	protected override void OnReloadStarted()
	{
		_wasEmpty = Clip1 <= 0;
		base.OnReloadStarted();
		_ = ReloadSounds();
	}

	async Task ReloadSounds()
	{
		await At( 0.4f, "p90_cliprelease" );
		await At( 0.1f, "p90_clipout" );
		await At( 1.6f, "p90_clipin" );
		if ( _wasEmpty ) await At( 1.15f, "p90_boltpull" );
	}

	/// <summary>Waits, then plays one of the reload's sounds if it is still going.</summary>
	async Task At( float seconds, string sound )
	{
		await Task.DelaySeconds( seconds );
		if ( IsValid && (IsReloading || sound == "p90_boltpull") ) CapFx.Sound( $"weapons/p90/{sound}.wav", WorldPosition, 0.8f );
	}
}
