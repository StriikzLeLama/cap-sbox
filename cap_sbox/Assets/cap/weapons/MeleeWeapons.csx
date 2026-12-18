// Close-range CAP weapons, on Sandbox's MeleeWeapon (trace, damage claim, swing effects). Ports of
// reference/cap_lua/lua/weapons/:
//   dagger.lua           primary 5 dmg / 0.5 s, secondary 10 dmg / 1 s, reach 75
//   atanik_armband.lua   primary 55 / 0.4 s, secondary 200 / 1 s, reach 75; while held: 200 armour
//                        (the speed and jump buff from stargate/shared/init.lua isn't ported)
//   weapon_wraith.lua    feeding hand: primary 20 / 0.65 s, reach 67; holding secondary on a target within 100
//                        drains 1 HP per tick into the wraith, up to 500 HP. Not ported: the speed-by-HP buff.

/// <summary>A melee weapon whose secondary is a heavier, slower swing.</summary>
public abstract class CapMeleeWeapon : MeleeWeapon
{
	[Property, Group( "Secondary" )] public float SecondaryDamage { get; set; } = 10f;

	protected CapMeleeWeapon()
	{
		AttackDamageTags = [DamageTags.Melee];
		PrimaryAutomatic = false;
		SecondaryAutomatic = false;
	}

	public override bool CanSecondaryAttack() => SecondaryDamage > 0 && NextSecondaryFire <= 0 && CanAttack();

	public override void SecondaryAttack()
	{
		var damage = Damage;
		Damage = SecondaryDamage;
		base.PrimaryAttack();
		Damage = damage;
		SetNextSecondaryFire( SecondaryDelay );
		SetNextPrimaryFire( SecondaryDelay );
	}
}

[Title( "Dagger" ), Icon( "content_cut" )]
public sealed class DaggerWeapon : CapMeleeWeapon
{
	public DaggerWeapon()
	{
		DisplayName = "Dagger";
		HoldType = "melee";
		Range = 75f;
		Damage = 5f;
		SwingDelay = 0.5f;
		MissSwingDelay = 0.5f;
		SecondaryDamage = 10f;
		SecondaryDelay = 1f;
	}
}

[Title( "Atanik Armband" ), Icon( "fitness_center" )]
public sealed class AtanikArmbandWeapon : CapMeleeWeapon
{
	[Property] public float HeldArmour { get; set; } = 200f;

	public AtanikArmbandWeapon()
	{
		DisplayName = "Atanik Armband";
		HoldType = "fists";
		Range = 75f;
		Damage = 55f;
		SwingDelay = 0.4f;
		MissSwingDelay = 0.4f;
		SecondaryDamage = 200f;
		SecondaryDelay = 1f;
	}

	// CAP sets armour 200 on switch-to and 0 on switch-away (and on drop). Called on every peer; the host acts.
	protected override void OnEquipped()
	{
		base.OnEquipped();
		SetArmour( true );
	}

	protected override void OnHolstered()
	{
		base.OnHolstered();
		SetArmour( false );
	}

	void SetArmour( bool on )
	{
		if ( !Networking.IsHost || !Owner.IsValid() ) return;
		Owner.MaxArmour = MathF.Max( Owner.MaxArmour, HeldArmour );
		Owner.Armour = on ? HeldArmour : 0;
	}
}

[Title( "Wraith Hand" ), Icon( "back_hand" )]
public sealed class WraithHandWeapon : CapMeleeWeapon
{
	[Property, Group( "Feeding" )] public float FeedRange { get; set; } = 100f;
	[Property, Group( "Feeding" )] public float MaxFedHealth { get; set; } = 500f;
	[Property, Group( "Feeding" )] public float FeedInterval { get; set; } = 0.05f;

	TimeSince _lastFeed;

	public WraithHandWeapon()
	{
		DisplayName = "Wraith Hand";
		HoldType = "fists";
		Range = 67f;
		Damage = 20f;
		SwingDelay = 0.65f;
		MissSwingDelay = 0.65f;
		PrimaryAutomatic = true;
		SecondaryDamage = 0f;
	}

	public override bool CanSecondaryAttack() => false;

	protected override void OnControl()
	{
		base.OnControl();
		if ( Input.Down( "attack2" ) && _lastFeed > FeedInterval )
		{
			_lastFeed = 0;
			Feed( AimRay );
		}
	}

	[Rpc.Host]
	void Feed( Ray aim )
	{
		if ( !(Rpc.Caller is null || Rpc.Caller.IsHost || Rpc.Caller == Network.Owner) ) return;
		var me = Owner;
		if ( !me.IsValid() || me.Health >= MaxFedHealth ) return;

		var tr = Scene.Trace.Ray( aim, FeedRange ).IgnoreGameObjectHierarchy( AimIgnoreRoot )
			.WithoutTags( "trigger", "playercontroller" ).UseHitboxes().Run();
		var victim = CapCombat.DamageableOf( tr.GameObject );
		if ( victim is null || victim.Health <= 0 ) return;

		CapCombat.Hurt( tr.GameObject, 1, me.GameObject, GameObject, tr.HitPosition );

		// A personal shield still bleeds HP but feeds the wraith nothing.
		if ( CapCombat.PlayerOf( tr.GameObject ) is { } p && CapPlayerEffects.Find( p ) is { Shielded: true } ) return;

		me.MaxHealth = MathF.Max( me.MaxHealth, MaxFedHealth );
		me.Health = MathF.Min( me.Health + 1, MaxFedHealth );
	}
}
