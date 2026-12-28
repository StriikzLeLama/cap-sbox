// Personal gear. Ports of reference/cap_lua/lua/weapons/:
//   personal_shield.lua   primary on, secondary off; strength 0-100 soaks damage/10 (CapPlayerEffects)
//   sodan_cloak.lua       primary cloaks, secondary uncloaks; the cloak hurts 1-5 HP now and then
//   sg_adrenaline.lua     single use: after 1.6 s the heal ladder (120 / 165 / 200, overdose kills)
//   sg_medkit.lua         primary: heal ladder on yourself after 3 s; secondary: throws an adrenaline shot after 2.8 s
//   lsd.lua               life signs detector: dots for players and NPCs around you
// Not ported: muted footsteps under the cloak, the adrenaline screen effect.

[Title( "Personal Shield" ), Icon( "shield" )]
public sealed class CapPersonalShieldWeapon : CapToolWeapon
{
	public CapPersonalShieldWeapon()
	{
		DisplayName = "Personal Shield";
		HoldType = "holditem";
		PrimaryDelay = 0.8f;
		SecondaryDelay = 0.8f;
	}

	protected override string HudText => CapPlayerEffects.Find( Owner ) is { } fx
		? $"Shield {(fx.Shielded ? "ON" : "off")}  {fx.ShieldStrength:0}%"
		: "Shield off  100%";

	public override void OnPrimary( Ray aim )
	{
		var fx = CapPlayerEffects.For( Holder );
		if ( fx is null || fx.ShieldStrength <= 0 ) return;
		fx.SetShield( true );
	}

	public override void OnSecondary( Ray aim ) => CapPlayerEffects.Find( Holder )?.SetShield( false );
}

[Title( "Sodan Cloak" ), Icon( "visibility_off" )]
public sealed class CapSodanCloakWeapon : CapToolWeapon
{
	public CapSodanCloakWeapon()
	{
		DisplayName = "Sodan Cloak";
		HoldType = "holditem";
		PrimaryDelay = 0.8f;
		SecondaryDelay = 0.8f;
	}

	protected override string HudText => CapPlayerEffects.Find( Owner ) is { Cloaked: true } ? "Cloaked" : "Visible";

	public override void OnPrimary( Ray aim ) => CapPlayerEffects.For( Holder )?.SetCloak( true );
	public override void OnSecondary( Ray aim ) => CapPlayerEffects.Find( Holder )?.SetCloak( false );
}

[Title( "Adrenaline" ), Icon( "vaccines" )]
public sealed class CapAdrenalineWeapon : CapToolWeapon
{
	bool _used;

	public CapAdrenalineWeapon()
	{
		DisplayName = "Adrenaline";
		HoldType = "holditem";
		PrimaryDelay = 3.4f;
	}

	public override bool CanSecondaryAttack() => false;

	public override void OnPrimary( Ray aim )
	{
		if ( _used ) return;
		_used = true;
		_ = Inject();
	}

	async Task Inject()
	{
		await Task.DelaySeconds( 0.6f );
		if ( !IsValid ) return;
		CapFx.BroadcastSound( "weapons/p90/p90_clipout.wav", WorldPosition, 0.4f, 1.7f );
		await Task.DelaySeconds( 1f );
		if ( !IsValid ) return;
		CapPlayerEffects.Adrenaline( Holder, DamageOwner );
		await Task.DelaySeconds( 1.4f );
		if ( IsValid ) Consume();
	}
}

[Title( "Atlantis Medkit" ), Icon( "medical_services" )]
public sealed class CapMedkitWeapon : CapToolWeapon
{
	[Property] public GameObject ShotPrefab { get; set; }

	public CapMedkitWeapon()
	{
		DisplayName = "Atlantis Medkit";
		HoldType = "holditem";
		PrimaryDelay = 4f;
		SecondaryDelay = 4f;
	}

	public override void OnPrimary( Ray aim ) => _ = HealSelf();

	async Task HealSelf()
	{
		await Task.DelaySeconds( 2.2f );
		if ( !IsValid ) return;
		CapFx.BroadcastSound( "weapons/p90/p90_clipout.wav", WorldPosition, 0.4f, 1.7f );
		await Task.DelaySeconds( 0.8f );
		if ( IsValid ) CapPlayerEffects.Adrenaline( Holder, DamageOwner );
	}

	public override void OnSecondary( Ray aim ) => _ = ThrowShot();

	// The one who throws it doesn't catch it: it leaves faster than they walk
	async Task ThrowShot()
	{
		await Task.DelaySeconds( 2.8f );
		if ( !IsValid || !Holder.IsValid() || !ShotPrefab.IsValid() ) return;
		var eye = Holder.EyeTransform;
		var way = eye.Forward;
		var at = eye.Position + way * 24f - Vector3.Up * 15f;
		var go = ShotPrefab.Clone( new Transform( at, Rotation.FromYaw( eye.Rotation.Yaw() ) ) );
		go.NetworkSpawn();
		if ( go.GetComponent<BaseSandboxWeapon>( true ) is { } shot ) shot.DropIntoWorld( at, (way * 250f).WithZ( 0f ), Holder.Network.Owner );
	}
}

[Title( "Life Signs Detector" ), Icon( "radar" )]
public sealed class CapLifeSignsDetectorWeapon : CapWeapon
{
	/// <summary>Of the radar in third person.</summary>
	[Property] public float Range { get; set; } = 2048f;

	public CapLifeSignsDetectorWeapon()
	{
		DisplayName = "Life Signs Detector";
		HoldType = "holditem";
	}

	public override bool CanPrimaryAttack() => false;
	public override bool CanSecondaryAttack() => false;

	// lsd.lua: weapons/atlantis_scanner.wav beeps while it is in hand, for its holder
	SoundHandle _beep;

	protected override void OnUpdate()
	{
		base.OnUpdate();
		var on = !IsProxy && InHand;
		if ( on && (!_beep.IsValid() || !_beep.IsPlaying) ) _beep = CapFx.Play( "weapons/atlantis_scanner", WorldPosition, 0.5f, 1f );
		else if ( !on && _beep.IsValid() && _beep.IsPlaying ) _beep.Stop( 0.2f );
		if ( _beep.IsValid() ) _beep.Position = WorldPosition;
		if ( on && _drawn > 0.04f ) DrawScreen();
	}

	const float ScreenWidth = 512f, ScreenHeight = 1024f;
	Texture _screen;
	TimeSince _drawn;

	/// <summary>lsd.lua RenderScreen: whoever is within 350 up or down on the glass of the thing itself, ahead is up;
	/// orange: they are out to get you.</summary>
	void DrawScreen()
	{
		if ( !Owner.IsValid() || !ViewModel.IsValid() || ViewModel.GetComponent<CapViewModel>() is not { } model || !model.Renderer.IsValid() ) return;
		_drawn = 0;
		_screen ??= Texture.CreateRenderTarget( "life signs", ImageFormat.RGBA8888, new Vector2( ScreenWidth, ScreenHeight ) );
		var back = Texture.Load( "materials/markjaw/lsd/screen_bg.png" );
		var dot = Texture.Load( "materials/markjaw/lsd/dot.png" );
		var enemy = Texture.Load( "materials/gmod4phun/lsd_dot_white.png" );
		var turn = Rotation.FromYaw( -Owner.EyeTransform.Rotation.Yaw() );
		using ( var p = Painter.Begin( _screen ) )
		{
			p.Clear( Color.Black );
			p.Texture( back, new Rect( 0f, 0f, ScreenWidth, ScreenHeight ), Color.White );
			foreach ( var life in Scene.GetAllComponents<Component.IDamageable>().OfType<Component>() )
			{
				if ( !CapCombat.IsLiving( life ) ) continue;
				var away = turn * (life.WorldPosition - Owner.WorldPosition);
				if ( MathF.Abs( away.z ) > 350f ) continue;
				var at = new Rect( ScreenWidth * 0.5f - away.y / 5f - 16f, ScreenHeight * 0.5f - away.x * 0.3f - 24f, 32f, 48f );
				var foe = life.GameObject.Components.GetInAncestorsOrSelf<Sandbox.Npcs.BaseNpc>() is { } npc && npc.GetDisposition( Owner.GameObject ) == Sandbox.Npcs.Disposition.Hostile;
				p.Texture( foe ? enemy : dot, at, foe ? new Color( 1f, 100f / 255f, 0f ) : Color.White );
			}
		}
		model.Renderer.Attributes.Set( "Screen", _screen );
	}

	protected override void OnDestroy()
	{
		base.OnDestroy();
		_screen?.Dispose();
	}

	protected override void OnDisabled()
	{
		base.OnDisabled();
		if ( _beep.IsValid() ) _beep.Stop( 0f );
	}

	public override void DrawCapHud( Vector2 crosshair )
	{
		base.DrawCapHud( crosshair );

		// In first person the thing's own screen shows it
		var me = Owner;
		if ( !me.IsValid() || !me.Controller.IsValid() || !me.Controller.ThirdPerson ) return;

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
			if ( MathF.Abs( rel.z ) > 350f || rel.WithZ( 0 ).Length > Range ) continue; // off the disc

			var local = yaw * rel / Range * (size * 0.5f);
			var color = life == me ? Color.White : life is Player ? new Color( 0.4f, 0.9f, 1f ) : new Color( 1f, 0.6f, 0.2f );
			HudDot( center + new Vector2( -local.y, -local.x ), 7f, color );
		}
	}
}
