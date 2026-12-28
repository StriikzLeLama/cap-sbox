// Energy-pulse guns. Ports of reference/cap_lua/lua/weapons/:
//   weapon_staff.lua (aVoN)   staff weapon: size 2 pulse (110 dmg, r 80), 0.4 s, secondary engages/disengages
//   ori_staff_weapon.lua      Ori staff: size 2 pulse, blue, 0.5 s
//   weapon_asura.lua          Asuran gun: size 1 pulse (70 dmg, r 50), 0.2 s
//   wraith_blaster.lua        Wraith stunner: size 1 pulse 0.4 s, secondary stun pulse 0.5 s
//   weapon_dexgun.lua         Ronon's gun: size 1 red pulse 0.2 s, secondary toggles kill/stun
// The bolt itself is CapEnergyPulse. Not ported: CAP's muzzle offsets and HUD mode text (the mode shows in the
// crosshair colour), ammo.

/// <summary>A gun that fires <see cref="CapEnergyPulse"/> bolts.</summary>
public class CapPulseWeapon : CapWeapon
{
	[Property, Group( "Pulse" )] public float PulseSize { get; set; } = 1f;
	[Property, Group( "Pulse" )] public float PulseSpeed { get; set; } = 8000f;
	[Property, Group( "Pulse" )] public Color PulseColor { get; set; } = CapFx.Staff;

	/// <summary>CAP's random velocity added to each shot, before movement/crouch scaling.</summary>
	[Property, Group( "Pulse" )] public float Spread { get; set; } = 3f;

	/// <summary>Whether its muzzle glows as it fires.</summary>
	protected virtual bool MuzzleFlash => true;

	public CapPulseWeapon()
	{
		PrimaryAutomatic = false;
		SecondaryAutomatic = false;
		UsableByNpcs = true;
		Npc = new NpcUsage { MaxRange = 2000, BurstMin = 1, BurstMax = 1, RestMin = 0.6f, RestMax = 1f, SpreadScale = 3 };
	}

	public override void PrimaryAttack()
	{
		SetNextPrimaryFire( PrimaryDelay );
		ShootPulse( AimRay, false );
	}

	public void ShootPulse( Ray aim, bool stun, bool second = false )
	{
		KickView();
		PlayShot( second );
		RequestPulse( aim, MuzzlePosition( aim ), stun );
	}

	[Rpc.Host]
	public void RequestPulse( Ray aim, Vector3 muzzle, bool stun )
	{
		if ( !CallerAllowed ) return;

		// CAP re-aims the bolt from the muzzle at whatever the eye trace hits; with the target closer than the muzzle
		// it leaves from the eye instead, or it would fly backwards.
		muzzle = ClearMuzzle( aim, muzzle );
		var tr = TraceRay( aim, 16384f );
		var direction = (tr.EndPosition - muzzle).Normal;
		if ( Vector3.Dot( direction, aim.Forward ) < 0.7f )
		{
			muzzle = aim.Position;
			direction = aim.Forward;
		}

		var spread = Spread;
		if ( Holder.IsValid() && Holder.Controller.IsValid() )
		{
			var c = Holder.Controller;
			spread *= c.IsDucking ? 0.1f : 1f;
			spread *= Math.Clamp( c.Velocity.Length / 500f, 0.3f, 3f );
		}
		// CAP's NPCs never miss; these aim as well as Sandbox lets them (up to about a degree off for each point)
		else if ( HeldByNpc ) spread = PulseSpeed * 0.02f * SpreadScale;

		CapEnergyPulse.Fire( Scene, muzzle, direction, DamageOwner, PulseSize, PulseSpeed, spread, PulseColor, stun );
		FireFx( muzzle, PulseColor, MuzzleFlash );
	}
}

[Title( "Staff Weapon" ), Icon( "flare" )]
public sealed class CapStaffWeapon : CapPulseWeapon
{
	/// <summary>weapon_staff.lua: the staff only fires while its head is open (secondary toggles).</summary>
	[Sync] public bool Engaged { get; set; } = true;

	public CapStaffWeapon()
	{
		DisplayName = "Staff Weapon";
		FireSound = "pulse_weapon/staff_weapon.mp3";
		HoldType = "shotgun";
		PulseSize = 2f;
		Spread = 10f;
		PrimaryDelay = 0.4f;
		SecondaryDelay = 0.5f;
		PrimaryAutomatic = true;
	}

	public override bool CanPrimaryAttack() => Engaged && base.CanPrimaryAttack();

	public override void SecondaryAttack()
	{
		SetNextSecondaryFire( SecondaryDelay );
		Engaged = !Engaged;
		RequestSwitchSound( Engaged );
	}

	// The head stays closed until it is opened again
	protected override void OnUpdate()
	{
		base.OnUpdate();
		if ( !IsProxy && ViewModel.IsValid() && ViewModel.GetComponent<CapViewModel>() is { } model ) model.Stay( Engaged ? null : model.Attack2Sequence );
	}

	[Rpc.Host]
	void RequestSwitchSound( bool on )
	{
		if ( CallerAllowed ) CapFx.BroadcastSound( on ? "pulse_weapon/staff_engage.mp3" : "pulse_weapon/staff_holster.mp3", WorldPosition, 0.9f, Game.Random.Float( 0.9f, 1.1f ) );
	}

	// Taken out, the head opens again
	protected override void OnEquipped()
	{
		base.OnEquipped();
		if ( !IsProxy ) Engaged = true;
	}

	protected override void OnHolstered()
	{
		base.OnHolstered();
		if ( !IsProxy && Engaged ) CapFx.Sound( "pulse_weapon/staff_holster.mp3", WorldPosition, 0.8f, Game.Random.Float( 0.9f, 1.1f ) );
	}

	protected override string HudText => Engaged ? Message : "Closed  (secondary: open)";
}

[Title( "Ori Staff" ), Icon( "flare" )]
public sealed class CapOriStaffWeapon : CapPulseWeapon
{
	public CapOriStaffWeapon()
	{
		DisplayName = "Ori Staff";
		FireSound = "pulse_weapon/ori_staff.wav";
		HoldType = "shotgun";
		PulseSize = 2f;
		PulseColor = new Color( 119 / 255f, 176 / 255f, 255 / 255f );
		PrimaryDelay = 0.5f;
	}

	protected override bool MuzzleFlash => false; // ori_staff_weapon.lua has none

	public override bool CanSecondaryAttack() => false;
}

[Title( "Asuran Gun" ), Icon( "flare" )]
public sealed class CapAsuranWeapon : CapPulseWeapon
{
	public CapAsuranWeapon()
	{
		DisplayName = "Asuran Gun";
		FireSound = "pulse_weapon/asuran_hand_fire.wav";
		HoldType = "pistol";
		PulseSize = 1f;
		PulseColor = new Color( 119 / 255f, 176 / 255f, 255 / 255f );
		PrimaryDelay = 0.2f;
	}

	public override bool CanSecondaryAttack() => false;
}

[Title( "Wraith Stunner" ), Icon( "flare" )]
public sealed class CapWraithBlasterWeapon : CapPulseWeapon
{
	public CapWraithBlasterWeapon()
	{
		DisplayName = "Wraith Stunner";
		FireSound = "weapons/wraith_stunner.wav";
		HoldType = "shotgun";
		PulseSize = 1f;
		PulseColor = new Color( 119 / 255f, 176 / 255f, 255 / 255f );
		PrimaryDelay = 0.4f;
		SecondaryDelay = 0.5f;
	}

	public override void SecondaryAttack()
	{
		SetNextSecondaryFire( SecondaryDelay );
		ShootPulse( AimRay, stun: true );
	}
}

[Title( "Ronon's Gun" ), Icon( "flare" )]
public sealed class CapDexGunWeapon : CapPulseWeapon
{
	/// <summary>weapon_dexgun.lua: secondary switches between stun and kill.</summary>
	[Sync] public bool StunMode { get; set; }

	public CapDexGunWeapon()
	{
		DisplayName = "Ronon's Gun";
		FireSound = "pulse_weapon/dexgun1.mp3|pulse_weapon/dexgun2.mp3";
		HoldType = "pistol";
		PulseSize = 1f;
		PulseColor = new Color( 255 / 255f, 50 / 255f, 50 / 255f );
		PrimaryDelay = 0.2f;
		SecondaryDelay = 1f;
	}

	public override void PrimaryAttack()
	{
		SetNextPrimaryFire( PrimaryDelay );
		ShootPulse( AimRay, StunMode );
	}

	public override void SecondaryAttack()
	{
		SetNextSecondaryFire( SecondaryDelay );
		StunMode = !StunMode;
		RequestSwitchSound( StunMode );
	}

	[Rpc.Host]
	void RequestSwitchSound( bool stun )
	{
		if ( CallerAllowed ) CapFx.BroadcastSound( "pulse_weapon/dexgun_engage.mp3", WorldPosition, 1f, stun ? 1.15f : 1.05f );
	}

	protected override string HudText => StunMode ? "Stun" : "Kill";

	public override void DrawCapHud( Vector2 crosshair )
	{
		base.DrawCapHud( crosshair );
		HudDot( crosshair, 5f, StunMode ? CapFx.Zat : Color.Red );
	}
}
