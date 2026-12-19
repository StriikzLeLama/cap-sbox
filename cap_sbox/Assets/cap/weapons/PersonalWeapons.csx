// Personal gear. Ports of reference/cap_lua/lua/weapons/:
//   personal_shield.lua   primary on, secondary off; strength 0-100 soaks damage/10 (CapPlayerEffects)
//   sodan_cloak.lua       primary cloaks, secondary uncloaks; the cloak hurts 1-5 HP now and then
//   sg_adrenaline.lua     single use: after 1.6 s the heal ladder (120 / 165 / 200, overdose kills)
//   sg_medkit.lua         primary: heal ladder on yourself after 3 s; secondary: give an adrenaline shot to the
//                         player you look at (CAP throws a pickup instead)
//   lsd.lua               life signs detector: dots for players and NPCs around you
// Engage/hit and cloak sounds are ported. Not ported: engage/cloak particles, the cloak's screen blur and muted footsteps, the adrenaline
// screen effect, the LSD's render-target screen (drawn on the HUD instead).

[Title( "Personal Shield" ), Icon( "shield" )]
public sealed class PersonalShieldWeapon : CapToolWeapon
{
	public PersonalShieldWeapon()
	{
		DisplayName = "Personal Shield";
		HoldType = "holditem";
		PrimaryDelay = 0.8f;
		SecondaryDelay = 0.8f;
	}

	protected override string HudText => CapPlayerEffects.Find( Owner ) is { } fx
		? $"Shield {(fx.Shielded ? "ON" : "off")}  {fx.ShieldStrength:0}%"
		: "Shield off  100%";

	protected override void OnPrimary( Ray aim )
	{
		var fx = CapPlayerEffects.For( Holder );
		if ( fx is null || fx.ShieldStrength <= 0 || fx.Shielded ) return;
		fx.Shielded = true;
		CapFx.BroadcastSound( "shields/personal_activate.wav", Holder.WorldPosition, 1f, Game.Random.Float( 0.97f, 1.03f ) );
		CapFx.BroadcastGlow( Holder.WorldPosition + Vector3.Up * 40f, new Color( 1f, 0.8f, 0.4f ), 80f, 0.3f );
	}

	protected override void OnSecondary( Ray aim )
	{
		if ( CapPlayerEffects.Find( Holder ) is not { Shielded: true } fx ) return;
		fx.Shielded = false;
		CapFx.BroadcastSound( "shields/personal_deactivate.wav", Holder.WorldPosition, 1f, Game.Random.Float( 0.97f, 1.03f ) );
	}
}

[Title( "Sodan Cloak" ), Icon( "visibility_off" )]
public sealed class SodanCloakWeapon : CapToolWeapon
{
	public SodanCloakWeapon()
	{
		DisplayName = "Sodan Cloak";
		HoldType = "holditem";
		PrimaryDelay = 0.8f;
		SecondaryDelay = 0.8f;
	}

	protected override string HudText => CapPlayerEffects.Find( Owner ) is { Cloaked: true } ? "Cloaked" : "Visible";

	protected override void OnPrimary( Ray aim )
	{
		if ( CapPlayerEffects.For( Holder ) is not { Cloaked: false } fx ) return;
		fx.Cloaked = true;
		CapFx.BroadcastSound( "tech/sodan_cloak_on.mp3", Holder.WorldPosition, 1f, Game.Random.Float( 0.97f, 1.03f ) );
	}

	protected override void OnSecondary( Ray aim )
	{
		if ( CapPlayerEffects.Find( Holder ) is not { Cloaked: true } fx ) return;
		fx.Cloaked = false;
		CapFx.BroadcastSound( "tech/sodan_cloak_off.mp3", Holder.WorldPosition, 1f, Game.Random.Float( 0.97f, 1.03f ) );
	}
}

[Title( "Adrenaline" ), Icon( "vaccines" )]
public sealed class AdrenalineWeapon : CapToolWeapon
{
	bool _used;

	public AdrenalineWeapon()
	{
		DisplayName = "Adrenaline";
		HoldType = "holditem";
		PrimaryDelay = 3.4f;
	}

	public override bool CanSecondaryAttack() => false;

	protected override void OnPrimary( Ray aim )
	{
		if ( _used ) return;
		_used = true;
		_ = Inject();
	}

	async Task Inject()
	{
		await Task.DelaySeconds( 1.6f );
		if ( !IsValid ) return;
		CapPlayerEffects.Adrenaline( Holder, DamageOwner );
		await Task.DelaySeconds( 1.4f );
		if ( IsValid ) Consume();
	}
}

[Title( "Atlantis Medkit" ), Icon( "medical_services" )]
public sealed class MedkitWeapon : CapToolWeapon
{
	public MedkitWeapon()
	{
		DisplayName = "Atlantis Medkit";
		HoldType = "holditem";
		PrimaryDelay = 4f;
		SecondaryDelay = 4f;
	}

	protected override void OnPrimary( Ray aim ) => _ = HealSelf();

	async Task HealSelf()
	{
		await Task.DelaySeconds( 3f );
		if ( IsValid ) CapPlayerEffects.Adrenaline( Holder, DamageOwner );
	}

	protected override void OnSecondary( Ray aim )
	{
		var target = CapCombat.PlayerOf( TraceRay( aim, 250f ).GameObject );
		if ( !target.IsValid() ) { Status = "Look at a player within 250"; return; }
		CapWeapon.Give( target, "cap/weapons/adrenaline.prefab" );
		Status = null;
	}
}

[Title( "Life Signs Detector" ), Icon( "radar" )]
public sealed class LifeSignsDetectorWeapon : CapWeapon
{
	[Property] public float Range { get; set; } = 2048f;

	public LifeSignsDetectorWeapon()
	{
		DisplayName = "Life Signs Detector";
		HoldType = "holditem";
	}

	public override bool CanPrimaryAttack() => false;
	public override bool CanSecondaryAttack() => false;

	protected override void DrawCapHud( Vector2 crosshair )
	{
		base.DrawCapHud( crosshair );

		var me = Owner;
		if ( !me.IsValid() ) return;

		// A radar in the bottom-right corner, up = where you look. lsd.lua ignores anything more than 350 above/below.
		const float size = 220f;
		var screen = Screen.Size;
		var center = new Vector2( screen.x - size * 0.5f - 40f, screen.y - size * 0.5f - 40f );
		var yaw = Rotation.FromYaw( -me.EyeTransform.Rotation.Yaw() );

		HudDot( center, size, new Color( 0f, 0.15f, 0.25f, 0.6f ) );

		foreach ( var life in Scene.GetAllComponents<Component.IDamageable>().OfType<Component>() )
		{
			if ( !CapCombat.IsLiving( life ) ) continue;
			var rel = life.WorldPosition - me.WorldPosition;
			if ( MathF.Abs( rel.z ) > 350f || rel.WithZ( 0 ).Length > Range ) continue;

			var local = yaw * rel / Range * (size * 0.5f);
			var color = life == me ? Color.White : life is Player ? new Color( 0.4f, 0.9f, 1f ) : new Color( 1f, 0.6f, 0.2f );
			HudDot( center + new Vector2( -local.y, -local.x ), 8f, color );
		}
	}
}
