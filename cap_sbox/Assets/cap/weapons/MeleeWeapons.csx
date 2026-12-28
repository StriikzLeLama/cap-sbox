// Close-range CAP weapons, on Sandbox's MeleeWeapon (trace, damage claim, swing effects). Ports of
// reference/cap_lua/lua/weapons/:
//   dagger.lua           primary 5 dmg / 0.5 s, secondary 10 dmg / 1 s, reach 75
//   atanik_armband.lua   primary 55 / 0.4 s, secondary 200 / 1 s, reach 75; while held: 200 armour, runs twice as
//                        fast and jumps 2.5 times harder (stargate/shared/init.lua)
//   weapon_wraith.lua    feeding hand: primary 20 / 0.65 s, reach 67; holding secondary on someone within 100
//                        drains 1 HP per tick into the wraith, up to 500 HP; the better fed, the faster it runs.

/// <summary>A melee weapon whose secondary is a heavier, slower swing.</summary>
public class CapMeleeWeapon : MeleeWeapon
{
	[Property, Group( "Secondary" )] public float SecondaryDamage { get; set; } = 10f;

	/// <summary>CAP's sounds for a swing in the air, into flesh and into anything else ('|': one at random).</summary>
	[Property, Group( "Sound" )] public string MissSound { get; set; }
	[Property, Group( "Sound" )] public string FleshSound { get; set; }
	[Property, Group( "Sound" )] public string WallSound { get; set; }

	/// <summary>Bare hands have nothing to leave on the ground: they stay.</summary>
	protected override bool OnDrop() => DroppedGameObject.IsValid() && base.OnDrop();

	public CapMeleeWeapon()
	{
		UsableByNpcs = false;
		AttackDamageTags = [DamageTags.Melee];
		PrimaryAutomatic = true;
		SecondaryAutomatic = true;
	}

	public override Ray AimRay => CapWeapon.FromHolder( base.AimRay, Owner );

	public override void PrimaryAttack()
	{
		SwingSound();
		base.PrimaryAttack();
	}

	void SwingSound()
	{
		if ( string.IsNullOrEmpty( MissSound ) ) return;
		var tr = Scene.Trace.Ray( AimRay, Range ).IgnoreGameObjectHierarchy( AimIgnoreRoot ).WithoutTags( "trigger", "playercontroller" ).UseHitboxes().Run();
		RequestSound( !tr.Hit ? 0 : CapCombat.IsLiving( CapCombat.DamageableOf( tr.GameObject ) as Component ) ? 1 : 2 );
	}

	[Rpc.Host]
	public void RequestSound( int kind )
	{
		if ( Rpc.Caller is null || Rpc.Caller.IsHost || Rpc.Caller == Network.Owner )
			CapFx.BroadcastSound( kind == 0 ? MissSound : kind == 1 ? FleshSound : WallSound, WorldPosition, 0.8f, 1f );
	}

	/// <summary>Owner: the view model's next attack is its secondary one.</summary>
	protected void UseSecondSwing()
	{
		if ( ViewModel.IsValid() && ViewModel.GetComponent<CapViewModel>() is { } model ) model.Alternate = true;
	}

	// Host: whose legs this weapon speeds up while it is in hand
	Player _boosted;

	/// <summary>Host: the holder runs and jumps this many times better; 1, 1 gives them their own legs back.</summary>
	public void Boost( Player player, float speed, float jump )
	{
		if ( !Networking.IsHost ) return;
		if ( _boosted.IsValid() && _boosted != player && CapPlayerEffects.Find( _boosted ) is { } old ) old.SpeedBoost = old.JumpBoost = 1f;
		_boosted = player;
		if ( !player.IsValid() || speed == 1f && jump == 1f && CapPlayerEffects.Find( player ) is null ) return;
		var fx = CapPlayerEffects.For( player );
		fx.SpeedBoost = speed;
		fx.JumpBoost = jump;
	}

	protected override void OnHolstered()
	{
		base.OnHolstered();
		Boost( _boosted, 1f, 1f );
	}

	protected override void OnDisabled()
	{
		base.OnDisabled();
		if ( _boosted.IsValid() ) Boost( _boosted, 1f, 1f );
	}

	public override bool CanSecondaryAttack() => SecondaryDamage > 0 && NextSecondaryFire <= 0 && CanAttack();

	public override void SecondaryAttack()
	{
		var damage = Damage;
		Damage = SecondaryDamage;
		UseSecondSwing();
		SwingSound();
		base.PrimaryAttack();
		Damage = damage;
		SetNextSecondaryFire( SecondaryDelay );
		SetNextPrimaryFire( SecondaryDelay );
	}
}

[Title( "Dagger" ), Icon( "content_cut" )]
public sealed class CapDaggerWeapon : CapMeleeWeapon
{
	public CapDaggerWeapon()
	{
		DisplayName = "Dagger";
		HoldType = "melee";
		Range = 75f;
		Damage = 5f;
		SwingDelay = 0.5f;
		MissSwingDelay = 0.5f;
		SecondaryDamage = 10f;
		SecondaryDelay = 1f;
		MissSound = "dagger/knife_slash1.wav";
		FleshSound = "dagger/knife_hit1.wav|dagger/knife_hit2.wav|dagger/knife_hit3.wav|dagger/knife_hit4.wav";
		WallSound = "dagger/knife_hitwall1.wav";
	}
}

[Title( "Atanik Armband" ), Icon( "fitness_center" )]
public sealed class CapAtanikArmbandWeapon : CapMeleeWeapon
{
	[Property] public float HeldArmour { get; set; } = 200f;

	public CapAtanikArmbandWeapon()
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
		Boost( Owner, 2f, 2.5f );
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
public sealed class CapWraithHandWeapon : CapMeleeWeapon
{
	[Property, Group( "Feeding" )] public float FeedRange { get; set; } = 100f;
	[Property, Group( "Feeding" )] public float MaxFedHealth { get; set; } = 500f;
	[Property, Group( "Feeding" )] public float FeedInterval { get; set; } = 0.05f;

	TimeSince _lastFeed;
	TimeSince _feedSound = 10f;

	public CapWraithHandWeapon()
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
		if ( Input.Pressed( "attack2" ) && ViewModel.IsValid() && ViewModel.GetComponent<CapViewModel>() is { } model )
		{
			model.Alternate = true;
			model.OnAttack();
		}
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
		if ( victim is null || victim.Health <= 0 || !CapCombat.IsLiving( victim as Component ) ) return;
		if ( CapCombat.IsUntouchable( CapCombat.PlayerOf( tr.GameObject ) ) ) return;

		if ( _feedSound > 2f )
		{
			_feedSound = 0;
			CapFx.BroadcastSound( "weapons/wraith_feeding.wav", me.WorldPosition + Vector3.Up * 50f, 1f, 1f );
		}
		CapCombat.Hurt( tr.GameObject, 1, me.GameObject, GameObject, tr.HitPosition );

		// A personal shield still bleeds HP but feeds the wraith nothing.
		if ( CapCombat.PlayerOf( tr.GameObject ) is { } p && CapPlayerEffects.Find( p ) is { Shielded: true } ) return;

		me.MaxHealth = MathF.Max( me.MaxHealth, MaxFedHealth );
		me.Health = MathF.Min( me.Health + 1, MaxFedHealth );
	}

	// weapon_wraith.lua Think: run 500 → 750 above 200 HP, 850 above 300, 1000 at 500; jump twice as hard above 400,
	// four times at 500 (its elseif order only ever gave the first step: a bug)
	protected override void OnFixedUpdate()
	{
		base.OnFixedUpdate();
		if ( !Networking.IsHost || Owner is not { } me || !me.IsValid() || me.GetComponent<PlayerInventory>()?.ActiveWeapon != this ) return;
		var hp = me.Health;
		Boost( me, hp >= 500f ? 2f : hp > 300f ? 1.7f : hp > 200f ? 1.5f : 1f, hp >= 500f ? 4f : hp > 400f ? 2f : 1f );
	}
}
