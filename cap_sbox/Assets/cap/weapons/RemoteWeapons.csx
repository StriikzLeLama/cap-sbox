// Remotes and gate/ring tools. Ports of reference/cap_lua/lua/weapons/:
//   weapon_ringcaller.lua      primary: call the nearest ring transporter; secondary: dial its Dial Address
//   weapon_hand_device.lua     Goa'uld hand device: 4 modes (push, kill beam, call rings, ring window), 100 energy
//   nox_hands.lua              primary: dial the nearest gate; hold secondary: heal who you look at (+1 HP, max 150)
//   kinoremote.lua             3 modes: fly your Kinos, dial the nearest gate, call rings
//   weapon_malp_remote.lua     primary: take control of your MALPs; secondary: release them
//   weapon_jumper_remote.lua   primary: cloak (or drops the shield), Use + primary: shield, secondary: door,
//                              reload: self-destruct
//   weapon_gdo.lua             sends the iris code (console variable cap_gdo_code) through your open outbound gate
//   goauld_dhd.lua             places a DHD on the gate you look at; primary on it again takes it back
//   v_virus.lua                plants the Ancient gate virus on a gate (CapGateVirus); Use on it takes it back
//   lucian_door_opener_wep.lua goes on the locks of a Destiny door, or works another CAP door you look at
//   minidrone_key.lua          fires your minidrone platform at what you look at
//
// s&box scripts can't declare interfaces or generic methods, so the remotes use the entity classes directly. CAP's
// VGUI menus open as CapWindows on the holder's screen.

/// <summary>Finds hook implementations around the player.</summary>
public static class CapFind
{
	/// <summary>Is that place under water?</summary>
	public static bool InWater( Scene scene, Vector3 at ) => scene.Trace.Sphere( 1f, at, at + Vector3.Up ).HitTriggersOnly().WithTag( "water" ).Run().Hit;

	/// <summary>
	/// The ring transporter CAP would use: a free one within 500 of where the player looks, else within 500 of the
	/// player (weapon_ringcaller.lua FindRing).
	/// </summary>
	public static CapRingTransporter Ring( Scene scene, Vector3 lookAt, Vector3 player ) =>
		RingsNear( scene, lookAt ).FirstOrDefault( r => !r.Busy ) ?? RingsNear( scene, player ).FirstOrDefault();

	static IEnumerable<CapRingTransporter> RingsNear( Scene scene, Vector3 center ) =>
		scene.GetAllComponents<CapRingTransporter>().Where( r => r.WorldPosition.DistanceSquared( center ) <= 500f * 500f )
			.OrderBy( r => r.WorldPosition.DistanceSquared( center ) );

	/// <summary>Every body joined to <paramref name="go"/>'s, its own included. (Sandbox's PhysicsHold.GetConnectedBodies
	/// throws while one of them is being removed.)</summary>
	public static HashSet<Rigidbody> Connected( GameObject go )
	{
		var found = new HashSet<Rigidbody>();
		var todo = new List<GameObject> { go };
		while ( todo.Count > 0 )
		{
			var root = todo[todo.Count - 1]?.Root;
			todo.RemoveAt( todo.Count - 1 );
			if ( root is null || root.Components is null ) continue;
			foreach ( var body in root.Components.GetAll<Rigidbody>() )
			{
				if ( !body.IsValid() || !found.Add( body ) || body.Joints is null ) continue;
				foreach ( var joint in body.Joints )
				{
					if ( !joint.IsValid() ) continue;
					todo.Add( joint.Object1 );
					todo.Add( joint.Object2 );
				}
			}
		}
		return found;
	}

	/// <summary>Whether <paramref name="who"/> spawned <paramref name="go"/> (Sandbox's Ownable); unowned things are everyone's.
	/// (GameObject.HasAccess isn't available to scripts.)</summary>
	public static bool OwnedBy( GameObject go, Connection who )
	{
		var owner = (go.Components.Get<Ownable>( FindMode.EverythingInSelfAndAncestors ) ?? go.Root.Components.Get<Ownable>( FindMode.EverythingInSelfAndDescendants ))?.Owner;
		return owner is null || who is not null && owner.Id == who.Id;
	}

	public static CapStargate Gate( Scene scene, Vector3 center, float range ) =>
		CapStargate.FindAll( scene )
			.Where( g => g.WorldCenter.DistanceSquared( center ) <= range * range )
			.OrderBy( g => g.WorldCenter.DistanceSquared( center ) )
			.FirstOrDefault();
}

/// <summary>Base for tools whose clicks run on the host with the aim ray.</summary>
public class CapToolWeapon : CapWeapon
{
	public CapToolWeapon()
	{
		HoldType = "pistol";
		PrimaryAutomatic = false;
		SecondaryAutomatic = false;
		PrimaryDelay = 0.5f;
		SecondaryDelay = 0.5f;
	}

	public override void PrimaryAttack()
	{
		SetNextPrimaryFire( PrimaryDelay );
		PlayShot();
		HostPrimary( AimRay );
	}

	public override void SecondaryAttack()
	{
		SetNextSecondaryFire( SecondaryDelay );
		PlayShot( second: true );
		HostSecondary( AimRay );
	}

	/// <summary>Owner: opens the dial window of the rings the holder looks at or stands near.</summary>
	public void OpenRings()
	{
		var ring = CapFind.Ring( Scene, LookAt( AimRay ), HolderPosition );
		if ( ring.IsValid() ) ring.OpenWindow( Holder.GameObject );
		else Note( "No ring transporter in range" );
	}

	/// <summary>Owner: opens the dial menu of the nearest gate within <paramref name="range"/>.</summary>
	public void OpenGate( float range )
	{
		var gate = CapFind.Gate( Scene, HolderPosition, range );
		if ( gate.IsValid() ) CapDialMenu.Open( gate, Holder.GameObject );
		else Note( "No stargate in range" );
	}

	[Rpc.Host]
	public void HostPrimary( Ray aim )
	{
		if ( CallerAllowed ) OnPrimary( aim );
	}

	[Rpc.Host]
	public void HostSecondary( Ray aim )
	{
		if ( CallerAllowed ) OnSecondary( aim );
	}

	/// <summary>Host: primary click.</summary>
	public virtual void OnPrimary( Ray aim ) { }

	/// <summary>Host: secondary click.</summary>
	public virtual void OnSecondary( Ray aim ) { }

	public Vector3 LookAt( Ray aim, float range = 16384f ) => TraceRay( aim, range ).EndPosition;
	protected Vector3 HolderPosition => Holder.IsValid() ? Holder.WorldPosition : WorldPosition;
	public bool OwnedByHolder( GameObject go ) => Holder.IsValid() && CapFind.OwnedBy( go, Holder.Network.Owner );

	/// <summary>The remote vehicle the holder drives now, or null.</summary>
	public CapRemoteVehicle Driven
	{
		get
		{
			var me = Holder?.Network.Owner?.Id ?? Guid.Empty;
			return me == Guid.Empty ? null : Scene.GetAllComponents<CapRemoteVehicle>().FirstOrDefault( v => v.ControllerId == me );
		}
	}

	/// <summary>Host: hand the holder the next of their vehicles after the one they drive, or the nearest one.</summary>
	public string DriveNext( bool kinos, string what )
	{
		var me = Holder?.Network.Owner;
		if ( me is null ) return null;
		var pos = HolderPosition;
		var mine = Scene.GetAllComponents<CapRemoteVehicle>()
			.Where( v => (v is CapKino) == kinos && CapFind.OwnedBy( v.GameObject, me ) && (!v.Controlled || v.ControllerId == me.Id) )
			.OrderBy( v => v.GameObject.Id ).ToList();
		if ( mine.Count == 0 ) return $"No {what} of yours";
		var current = mine.FindIndex( v => v.ControllerId == me.Id );
		if ( current < 0 ) mine.MinBy( v => v.WorldPosition.Distance( pos ) ).TakeControl( me.Id );
		else if ( mine.Count > 1 )
		{
			mine[current].TakeControl( Guid.Empty );
			mine[(current + 1) % mine.Count].TakeControl( me.Id );
		}
		return null;
	}
}

[Title( "Ring Caller" ), Icon( "settings_input_antenna" )]
public sealed class CapRingCallerWeapon : CapToolWeapon
{
	public CapRingCallerWeapon() { DisplayName = "Ring Caller"; }

	public override void OnPrimary( Ray aim )
	{
		var ring = CapFind.Ring( Scene, LookAt( aim ), HolderPosition );
		if ( ring is null ) { Status = "No ring transporter in range"; return; }
		ring.Dial( "" );
		Status = "Rings called";
	}

	public override void SecondaryAttack()
	{
		SetNextSecondaryFire( SecondaryDelay );
		PlayShot( second: true );
		OpenRings();
	}
}

[Title( "Goa'uld Hand Device" ), Icon( "back_hand" )]
public sealed class CapHandDeviceWeapon : CapToolWeapon
{
	public enum HandMode { Push, KillBeam, CallRings, RingMenu }

	[Sync] public HandMode Mode { get; set; }

	/// <summary>Recharges 1 per 0.1 s up to 100. Push costs 20, the beam 1 per tick (+2 with a target).</summary>
	[Sync( SyncFlags.FromHost )] public float Energy { get; set; } = 100f;

	[Property] public float PushDamage { get; set; } = 70f;
	[Property] public float PushForce { get; set; } = 10000f;
	[Property] public float BeamDamage { get; set; } = 8f;

	TimeSince _recharge;
	TimeSince _beamSound = 10f;

	public CapHandDeviceWeapon()
	{
		DisplayName = "Goa'uld Hand Device";
		HoldType = "fists";
		PrimaryAutomatic = true;
	}

	// CAP's own names for the four modes
	string ModeName => Mode switch { HandMode.Push => "Push", HandMode.KillBeam => "Cook Brain", HandMode.CallRings => "Call Nearest Rings", _ => "Open Ring Dial Menu" };

	protected override string HudText => $"{ModeName}  {Energy:0}%" + (string.IsNullOrEmpty( Message ) ? "" : $"  {Message}");

	const float BeamRange = 200f;

	/// <summary>Its beam is on.</summary>
	[Sync] public bool Cooking { get; set; }
	CapHandBeam _look;
	GameObject _victim, _cooked;
	TimeSince _seen, _cookedAt = 10f;

	public override void PrimaryAttack()
	{
		SetNextPrimaryFire( Mode switch { HandMode.Push => 0.8f, HandMode.KillBeam => 0.1f, _ => 3f } );
		if ( Mode == HandMode.RingMenu ) { SetNextPrimaryFire( 0.5f ); OpenRings(); return; }
		if ( Mode == HandMode.Push )
		{
			if ( Energy < 20 ) { Note( "Depleted" ); return; }
			PlayShot();
			ShowPush( AimRay );
			_ = PushLater();
			return;
		}
		// The beam is one long gesture, not one per tick
		if ( Mode == HandMode.KillBeam && !Cooking ) PlayShot( second: true );
		Cooking = Mode == HandMode.KillBeam && Energy >= 3;
		Fire( AimRay, Mode );
	}

	protected override void OnControl()
	{
		base.OnControl();
		if ( !Input.Down( "attack1" ) ) Cooking = false;
	}

	/// <summary>hd_push.lua: a ring of bent air that flies ahead and widens, a tenth of a second after the sound.</summary>
	[Rpc.Broadcast]
	void ShowPush( Ray aim )
	{
		CapFx.Sound( "weapons/hd_shot1.mp3", aim.Position, 1f, Game.Random.Float( 0.96f, 1.02f ) );
		_ = Ring( aim );
	}

	async Task Ring( Ray aim )
	{
		await Task.DelaySeconds( 0.1f );
		CapFx.Ripple( aim.Position, aim.Forward, aim.Forward * 150f / 0.7f, new Vector2( 10f, 10f ), new Vector2( 230f, 230f ), 0.7f, 0.2f );
	}

	/// <summary>hd_kill.lua: one beam for as long as the button is down, drawn by every machine; it holds on to a head for a
	/// quarter of a second after the aim has left it.</summary>
	protected override void OnUpdate()
	{
		base.OnUpdate();
		var holder = CapCombat.PlayerOf( GameObject );
		if ( !Cooking || !holder.IsValid() || !holder.Controller.IsValid() )
		{
			_look?.Destroy();
			_look = null;
			_victim = null;
			return;
		}
		var eye = holder.Controller.EyeTransform;
		var aim = new Ray( eye.Position, eye.Rotation.Forward );
		var tr = Scene.Trace.Ray( aim, BeamRange ).IgnoreGameObjectHierarchy( holder.GameObject ).WithoutTags( "trigger", "playercontroller", "projectile" ).UseHitboxes().Run();
		if ( CapCombat.DamageableOf( tr.GameObject ) is Component seen && CapCombat.IsLiving( seen ) ) { _victim = seen.GameObject; _seen = 0; }
		else if ( _seen > 0.25f ) _victim = null;
		var end = tr.EndPosition;
		if ( _victim.IsValid() ) end = _victim.Components.Get<PlayerController>() is { } walker ? walker.EyePosition : _victim.WorldPosition + Vector3.Up * 60f;
		_look ??= new CapHandBeam();
		_look.Set( MuzzlePosition( aim ), end );
	}

	protected override void OnDisabled()
	{
		base.OnDisabled();
		_look?.Destroy();
		_look = null;
		if ( !IsProxy ) Cooking = false;
	}

	public override void SecondaryAttack()
	{
		SetNextSecondaryFire( 0.3f );
		Mode = (HandMode)(((int)Mode + 1) % 4);
	}

	async Task PushLater()
	{
		await Task.DelaySeconds( 0.3f );
		if ( IsValid && InHand ) Fire( AimRay, HandMode.Push );
	}

	[Rpc.Host]
	void Fire( Ray aim, HandMode mode )
	{
		if ( !CallerAllowed ) return;
		Status = null;

		switch ( mode )
		{
			case HandMode.Push:
			{
				if ( Energy < 20 ) { Status = "Depleted"; return; }
				Energy -= 20f;
				var center = aim.Position + aim.Forward * 100f;
				foreach ( var go in CapCombat.UnitsIn( Scene, center, 75f ) )
				{
					if ( go == AimIgnoreRoot.Root || CapCombat.IsUntouchable( CapCombat.PlayerOf( go ) ) ) continue;
					if ( CapCombat.IsLiving( CapCombat.DamageableOf( go ) as Component ) ) CapCombat.Push( go, aim.Forward * 900f + Vector3.Up * 250f );
					else if ( go.Components.GetInDescendantsOrSelf<Rigidbody>() is { MotionEnabled: true } rb )
						rb.ApplyImpulse( aim.Forward * PushForce * MathF.Min( rb.Mass, 500f ) / 10f );
					if ( !CapCombat.HurtMachine( go, PushDamage, DamageOwner ) && CapCombat.DamageableOf( go ) is not null )
					{
						var info = new DamageInfo( PushDamage, DamageOwner, GameObject ) { Position = center, Impulse = aim.Forward * PushForce };
						CapCombat.DamageableOf( go ).OnDamage( in info );
					}
				}
				break;
			}

			case HandMode.KillBeam:
			{
				if ( Energy < 3 ) { Status = "Depleted"; return; }
				Energy -= 1f;
				if ( _beamSound > 0.9f )
				{
					_beamSound = 0;
					CapFx.BroadcastSound( "weapons/hd_shot2.mp3", aim.Position, 1f, Game.Random.Float( 0.96f, 1.02f ) );
				}
				var tr = TraceRay( aim, BeamRange );
				if ( CapCombat.HurtMachine( tr.GameObject, BeamDamage, DamageOwner ) ) { Energy -= 2f; break; }
				var hit = CapCombat.DamageableOf( tr.GameObject ) as Component;
				if ( CapCombat.IsLiving( hit ) ) { _cooked = hit.GameObject; _cookedAt = 0; }
				var cooked = hit.IsValid() ? hit.GameObject : _cookedAt < 0.25f ? _cooked : null;
				if ( cooked.IsValid() )
				{
					Energy -= 2f;
					CapCombat.Hurt( cooked, BeamDamage, DamageOwner, GameObject, tr.EndPosition );
					CapPlayerEffects.Slow( CapCombat.PlayerOf( cooked ), 4f );
				}
				break;
			}

			case HandMode.CallRings:
			{
				var ring = CapFind.Ring( Scene, TraceRay( aim, 16384f ).EndPosition, Holder.IsValid() ? Holder.WorldPosition : WorldPosition );
				if ( ring is null ) { Status = "No ring transporter in range"; return; }
				ring.Dial( "" );
				break;
			}
		}
	}

	protected override void OnFixedUpdate()
	{
		base.OnFixedUpdate();
		if ( !Networking.IsHost || _recharge < 0.1f ) return;
		_recharge = 0;
		if ( Energy < 100 ) Energy = MathF.Min( 100, Energy + 1 );
	}
}

/// <summary>The beam of the hand device: orange, with a glow that beats at both ends.</summary>
public sealed class CapHandBeam
{
	static readonly Color Orange = new( 1f, 0.5f, 0f );
	GameObject _go;
	LineRenderer _halo, _core;
	SpriteRenderer _hand, _end;
	PointLight _light;

	static SpriteRenderer Glow( GameObject parent )
	{
		var glow = new GameObject( parent, true, "glow" ).Components.Create<SpriteRenderer>();
		glow.Sprite = CapFx.GlowSprite();
		glow.Additive = true;
		glow.Lighting = false;
		glow.Shadows = false;
		glow.Billboard = SpriteRenderer.BillboardMode.Always;
		return glow;
	}

	public void Set( Vector3 from, Vector3 to )
	{
		if ( !_go.IsValid() )
		{
			_go = new GameObject( true, "cap_fx_hand_beam" ) { NetworkMode = NetworkMode.Never, Flags = GameObjectFlags.NotSaved };
			_halo = CapFx.Streak( _go );
			_core = CapFx.Streak( _go );
			_hand = Glow( _go );
			_end = Glow( _go );
			_light = _end.GameObject.Components.Create<PointLight>();
			_light.Shadows = false;
			_light.Radius = 120f;
			_light.LightColor = Orange * 2f;
		}
		var beat = 0.9f + 0.1f * MathF.Sin( RealTime.Now * MathF.Tau );
		// It runs with light, from the hand to the end
		var points = new List<Vector3>();
		for ( var i = 0; i <= 24; i++ ) points.Add( Vector3.Lerp( from, to, i / 24f ) );
		_halo.VectorPoints = points;
		_core.VectorPoints = points;
		_halo.Width = new Curve( new Curve.Frame( 0f, 2f ), new Curve.Frame( 0.08f, 9f ), new Curve.Frame( 0.92f, 9f ), new Curve.Frame( 1f, 2f ) );
		_core.Width = 3.5f;
		_halo.Color = Running( Orange * 1.6f, 0.55f );
		_core.Color = Running( new Color( 1f, 0.78f, 0.4f ) * 1.8f, 0.7f );
		_hand.WorldPosition = from;
		_hand.Size = new Vector2( 48f, 48f );
		_hand.Color = Orange * beat;
		_end.WorldPosition = to;
		_end.Size = new Vector2( 24f, 24f );
		_end.Color = Orange * 1.6f * beat;
	}

	static Gradient Running( Color color, float low )
	{
		var frames = new List<Gradient.ColorFrame>();
		for ( var i = 0; i <= 7; i++ )
		{
			var wave = 0.5f + 0.5f * MathF.Sin( i / 7f * MathF.Tau * 1.5f - RealTime.Now * MathF.Tau * 2f );
			frames.Add( new Gradient.ColorFrame( i / 7f, color * (low + (1f - low) * wave) ) );
		}
		return new Gradient( frames.ToArray() );
	}

	public void Destroy()
	{
		_go?.Destroy();
		_go = null;
	}
}

[Title( "Nox Hands" ), Icon( "pan_tool" )]
public sealed class CapNoxHandsWeapon : CapToolWeapon
{
	[Property] public float HealRange { get; set; } = 500f;
	[Property] public float MaxHeal { get; set; } = 150f;

	TimeSince _heal;

	public CapNoxHandsWeapon()
	{
		DisplayName = "Nox Hands";
		HoldType = "fists";
		PrimaryDelay = 1f;
	}

	public override bool CanSecondaryAttack() => false;

	// nox_hands.lua: primary opens the dial menu of the gate within 1000 (no DHD needed).
	public override void PrimaryAttack()
	{
		SetNextPrimaryFire( PrimaryDelay );
		OpenGate( 1000f );
	}

	protected override void OnControl()
	{
		base.OnControl();
		if ( Input.Down( "attack2" ) && _heal > 0.1f )
		{
			_heal = 0;
			Heal( AimRay );
		}
	}

	[Rpc.Host]
	void Heal( Ray aim )
	{
		if ( !CallerAllowed ) return;
		var p = CapCombat.PlayerOf( TraceRay( aim, HealRange ).GameObject );
		if ( !p.IsValid() || p.Health >= MaxHeal ) return;
		p.MaxHealth = MathF.Max( p.MaxHealth, MaxHeal );
		p.Health = MathF.Min( p.Health + 1, MaxHeal );
		// ponytail: CAP shows nothing while healing; a soft glow on the patient says it works.
		CapFx.BroadcastGlow( p.WorldPosition + Vector3.Up * 50, new Color( 0.7f, 0.9f, 1f ), 40f, 0.15f );
	}
}

[Title( "Kino Remote" ), Icon( "settings_remote" )]
public sealed class CapKinoRemoteWeapon : CapToolWeapon
{
	public enum KinoMode { Kino, Dial, Rings }

	[Sync] public KinoMode Mode { get; set; }

	public CapKinoRemoteWeapon() { DisplayName = "Kino Remote"; }

	protected override string HudText => Driven.IsValid() ? null : $"{(Mode == KinoMode.Kino ? "Fly a Kino" : Mode == KinoMode.Dial ? "Dial a stargate" : "Dial the rings")}  {Message}";

	/// <summary>The next mode, or the next Kino while one flies.</summary>
	public override void SecondaryAttack()
	{
		if ( Driven.IsValid() ) { base.SecondaryAttack(); return; }
		SetNextSecondaryFire( SecondaryDelay );
		Mode = (KinoMode)(((int)Mode + 1) % 3);
		CapFx.Sound( "kino/kino_mode2.wav", HolderPosition );
	}

	public override void PrimaryAttack()
	{
		if ( Mode == KinoMode.Kino || Driven.IsValid() ) { base.PrimaryAttack(); return; }
		SetNextPrimaryFire( PrimaryDelay );
		PlayShot();
		if ( Mode == KinoMode.Dial ) OpenGate( 3000f );
		else OpenRings();
	}

	/// <summary>Flies the nearest Kino, or lets go of the one that flies.</summary>
	public override void OnPrimary( Ray aim )
	{
		CapFx.BroadcastSound( "kino/kino_mode1.wav", HolderPosition, 0.8f, 1f );
		var flying = Driven;
		if ( flying.IsValid() ) flying.TakeControl( Guid.Empty );
		else Status = DriveNext( true, "Kino" );
	}

	public override void OnSecondary( Ray aim )
	{
		if ( Driven.IsValid() ) DriveNext( true, "Kino" );
	}
}

[Title( "MALP Remote" ), Icon( "settings_remote" )]
public sealed class CapMalpRemoteWeapon : CapToolWeapon
{
	public CapMalpRemoteWeapon() { DisplayName = "MALP Remote"; }

	public override void OnPrimary( Ray aim ) => Status = DriveNext( false, "MALP" );

	public override void OnSecondary( Ray aim )
	{
		Driven?.TakeControl( Guid.Empty );
		Status = null;
	}
}

[Title( "Jumper Remote" ), Icon( "settings_remote" )]
public sealed class CapJumperRemoteWeapon : CapToolWeapon
{
	public CapJumperRemoteWeapon() { DisplayName = "Jumper Remote"; }

	List<CapPuddleJumper> Mine()
	{
		var mine = Scene.GetAllComponents<CapPuddleJumper>().Where( j => OwnedByHolder( j.GameObject ) ).ToList();
		Status = mine.Count == 0 ? "No jumper of yours" : null;
		return mine;
	}

	protected override string HudText => Message ?? "Primary: cloak   Use + primary: shield   Secondary: door   Reload: self-destruct";

	public override void PrimaryAttack()
	{
		SetNextPrimaryFire( PrimaryDelay );
		PlayShot();
		RequestVeil( Input.Down( "use" ) );
	}

	/// <summary>weapon_jumper_remote.lua: the click drops a raised shield, else it toggles the cloak; with Use, the shield.</summary>
	[Rpc.Host]
	void RequestVeil( bool shield )
	{
		if ( !CallerAllowed ) return;
		foreach ( var j in Mine() )
		{
			if ( shield || j.HasShield && j.ShipShield.Active ) j.ToggleShield();
			else j.ToggleCloak();
		}
	}

	public override void OnSecondary( Ray aim ) { foreach ( var j in Mine() ) j.ToggleDoor(); }

	protected override void OnControl()
	{
		base.OnControl();
		if ( !Input.Pressed( "reload" ) ) return;
		if ( ViewModel.IsValid() && ViewModel.GetComponent<CapViewModel>() is { } model ) model.Play( "reload", false );
		SelfDestruct();
	}

	[Rpc.Host]
	void SelfDestruct()
	{
		if ( !CallerAllowed ) return;
		foreach ( var j in Mine() ) j.BlowUp();
	}
}

[Title( "GDO" ), Icon( "pin" )]
public sealed class CapGdoWeapon : CapToolWeapon
{
	/// <summary>The iris code you send, like CAP's cl_weapon_gdo_iriscode. Digits 1-9.</summary>
	[Property, ClientEditable, Sync] public string Code { get; set; } = "";

	bool _sending;

	public CapGdoWeapon()
	{
		DisplayName = "GDO";
		PrimaryDelay = 4f;
	}

	protected override string HudText => Message ?? $"GDO  {(string.IsNullOrEmpty( Code ) ? "no code" : Code)}  (secondary: code)";
	protected override bool StatusFades => false;

	public override void PrimaryAttack()
	{
		SetNextPrimaryFire( PrimaryDelay );
		PlayShot();
		Send( Clean( Code ) );
	}

	/// <summary>Digits 1 to 9 only.</summary>
	static string Clean( string code ) => new string( (code ?? "").Where( c => c is >= '1' and <= '9' ).ToArray() );

	/// <summary>weapon_gdo.lua: the secondary opens "GDO Menu", where the iris code is typed.</summary>
	public override void SecondaryAttack()
	{
		SetNextSecondaryFire( SecondaryDelay );
		var code = Clean( Code );
		var window = CapWindow.Open( "GDO Menu", Holder.GameObject );
		window.Info( "Your iris code, digits 1 to 9. The iris computer of the gate you go to must know it." );
		window.Text( "Iris code", code, v => { code = Clean( v ); }, () => code, () => { Code = code; } );
		window.AddCommand( "Save and Exit", () => { Code = code; } );
	}

	[Rpc.Host]
	void Send( string code )
	{
		if ( !CallerAllowed || _sending ) return;
		_ = SendAsync( code );
	}

	async Task SendAsync( string code )
	{
		var gate = CapFind.Gate( Scene, HolderPosition, 2000f );
		if ( !gate.IsValid() || !gate.IsActive || !gate.Outbound || !gate.Target.IsValid() ) { _ = Flash( "NO GATE" ); return; }

		_sending = true;
		Status = string.IsNullOrEmpty( code ) ? "NO CODE" : code;
		await Task.DelaySeconds( 2f );
		if ( !IsValid ) return;

		var target = gate.Target;
		var computer = target.IsValid() ? Scene.GetAllComponents<CapIrisComputer>().Where( c => c.WorldPosition.Distance( target.WorldCenter ) <= 2000f ).OrderBy( c => c.WorldPosition.DistanceSquared( target.WorldCenter ) ).FirstOrDefault() : null;
		var answer = computer is null ? 2 : computer.ReceiveCode( code );
		// An SGC server analyses it: show how far it is
		if ( answer == 3 )
		{
			while ( computer.IsValid() && computer.GdoText != "" && gate.IsValid() && gate.IsActive )
			{
				Status = computer.GdoText;
				await Task.DelaySeconds( 0.2f );
				if ( !IsValid ) return;
			}
			_ = Flash( Status );
			_sending = false;
			return;
		}
		if ( answer != 2 )
		{
			_ = Flash( answer switch { 1 => "OPEN", 0 => "WRONG", -1 => "BUSY", _ => "ERROR" } );
			_sending = false;
			return;
		}

		// Someone has to open it by hand: watch the iris twice a second until it opens or the wormhole closes; without
		// an iris computer there, only for a few seconds (weapon_gdo.lua, GDOTimer).
		TimeSince watched = 0;
		while ( gate.IsValid() && gate.IsActive && target.IsValid() && (computer.IsValid() || watched < 11f) )
		{
			if ( !target.IrisClosed ) break;
			Status = computer.IsValid() ? "STAND-BY" : "CLOSED";
			await Task.DelaySeconds( 0.5f );
			if ( !IsValid ) return;
		}
		_ = Flash( !target.IsValid() || !gate.IsValid() ? "ERROR" : target.IrisClosed ? "CLOSED" : "OPEN" );
		_sending = false;
	}

	async Task Flash( string text )
	{
		Status = text;
		await Task.DelaySeconds( 5f );
		if ( IsValid && Status == text ) Status = null;
	}
}

[Title( "Portable DHD" ), Icon( "dialpad" )]
public sealed class CapGoauldDhdWeapon : CapToolWeapon
{
	/// <summary>The small portable DHD (cap/stargate/goauld_dhd_prop.prefab).</summary>
	[Property] public GameObject DhdPrefab { get; set; }

	// Host only: the DHD this weapon placed.
	GameObject _placed;

	public CapGoauldDhdWeapon() { DisplayName = "Portable DHD"; }

	public override bool CanSecondaryAttack() => false;

	public override void OnPrimary( Ray aim )
	{
		// Take the DHD back if there is one.
		if ( _placed.IsValid() ) { _placed.Destroy(); _placed = null; Status = null; return; }

		var tr = TraceRay( aim, 150f );
		var gate = tr.GameObject?.GetComponentInParent<CapStargate>();
		if ( !gate.IsValid() ) { Status = "Aim at a stargate within 150"; return; }

		if ( !DhdPrefab.IsValid() ) { Status = "DHD prefab missing"; return; }

		var go = DhdPrefab.Clone( new Transform( tr.HitPosition + tr.Normal * 4f, Rotation.LookAt( tr.Normal ) ) );
		go.SetParent( gate.GameObject, true );
		var body = go.Components.Get<Rigidbody>();
		if ( body.IsValid() ) body.Destroy(); // one piece with the gate, or it would push it around once loose
		go.NetworkSpawn();
		_placed = go;
		Status = "DHD placed (press it to dial, primary again to take it back)";
	}
}

/// <summary>The Ancient gate virus (v_virus.lua / entities/virus.lua), stuck on a gate. Use takes it back.</summary>
[Title( "Gate Virus" ), Icon( "coronavirus" )]
public sealed class CapGateVirus : Component, Component.IPressable
{
	[Sync( SyncFlags.FromHost )] public CapStargate Gate { get; set; }

	/// <summary>Whether a virus sits within 200 of <paramref name="gate"/>. For the stargate code (CAP: gate:Viru(true)).</summary>
	public static bool IsInfected( CapStargate gate ) =>
		gate.IsValid() && gate.Scene.GetAllComponents<CapGateVirus>().Any( v => v.Gate == gate || v.WorldPosition.Distance( gate.WorldCenter ) < 200f );

	bool IPressable.Press( IPressable.Event e )
	{
		Take();
		return true;
	}

	[Rpc.Host]
	void Take()
	{
		// Its own owner, not the gate's it hangs on
		var player = CapCombat.PlayerOfCaller( Scene );
		if ( !player.IsValid() || Components.Get<Ownable>()?.Owner is { } owner && owner.Id != player.Network.Owner?.Id ) return;
		CapWeapon.Give( player, "cap/weapons/virus.prefab" );
		GameObject.Destroy();
	}
}

[Title( "Gate Virus" ), Icon( "coronavirus" )]
public sealed class CapVirusWeapon : CapToolWeapon
{
	public CapVirusWeapon() { DisplayName = "Gate Virus"; }

	public override bool CanSecondaryAttack() => false;

	public override void OnPrimary( Ray aim )
	{
		var tr = TraceRay( aim, 75f );
		var gate = tr.GameObject?.GetComponentInParent<CapStargate>();
		if ( !gate.IsValid() ) { Status = "Aim at a stargate within 75"; return; }

		var go = Scene.CreateObject();
		go.Name = "cap_gate_virus";
		go.WorldPosition = tr.HitPosition + tr.Normal * 2f;
		go.WorldRotation = Rotation.LookAt( tr.Normal );
		go.SetParent( gate.GameObject, true ); // before it gets its collider, or that one stays apart and throws a loose gate away
		// virus.lua: the AGV model (assassin21/agv), stuck on the gate.
		var model = new GameObject( go, true, "model" ) { LocalRotation = CapDeviceParts.ModelToSource };
		var agv = Model.Load( "models/assassin21/agv/agv.vmdl" );
		model.Components.Create<ModelRenderer>().Model = agv;
		model.Components.Create<ModelCollider>().Model = agv;
		go.Components.Create<CapGateVirus>().Gate = gate;
		if ( Holder.IsValid() ) Ownable.Set( go, Holder.Network.Owner );
		go.NetworkSpawn();

		Consume();
	}
}

/// <summary>The Lucian opener on a Destiny door (lucian_door_opener.lua), one half on each lock. Use works the door through them,
/// locked down or not; held, it takes them off again. Whoever comes by can do both, as in CAP.</summary>
[Title( "Lucian Door Opener" ), Icon( "door_open" )]
public sealed class CapLucianOpener : Component, Component.IPressable
{
	[Property, Sync( SyncFlags.FromHost )] public CapDoor Door { get; set; }
	/// <summary>Its lights: red, green once it has the lock.</summary>
	[Sync( SyncFlags.FromHost )] public bool Through { get; set; }

	readonly List<GameObject> _halves = new();
	readonly List<SpriteRenderer> _lights = new();
	TimeSince _used = 10f, _held;

	protected override void OnStart()
	{
		var model = Model.Load( "models/gmod4phun/lucian_door_opener.vmdl" );
		for ( var i = 0; i < 2; i++ )
		{
			var half = new GameObject( GameObject, true, i == 0 ? "right" : "left" ) { NetworkMode = NetworkMode.Never, Flags = GameObjectFlags.NotSaved };
			half.Components.Create<ModelRenderer>().Model = model;
			half.Components.Create<ModelCollider>().Model = model;
			for ( var k = 0; k < 4; k++ )
			{
				var light = new GameObject( half, true, "light" ) { LocalPosition = new Vector3( k < 2 ? 1.5f : -1.5f, k % 2 == 0 ? 1.5f : -1.5f, 0.7f ) }.Components.Create<SpriteRenderer>();
				light.Sprite = CapFx.GlowSprite();
				light.Additive = true;
				light.Lighting = false;
				light.Shadows = false;
				light.Billboard = SpriteRenderer.BillboardMode.Always;
				light.Size = 0.9f;
				_lights.Add( light );
			}
			_halves.Add( half );
		}
		Follow();
	}

	protected override void OnUpdate()
	{
		Follow();
		foreach ( var light in _lights ) light.Color = Through ? new Color( 0f, 2f, 0f ) : new Color( 2f, 0f, 0f );
	}

	/// <summary>The locks turn, then part with the door.</summary>
	void Follow()
	{
		if ( !Door.IsValid() ) return;
		for ( var i = 0; i < _halves.Count; i++ )
		{
			if ( !Door.LockAt( i == 1, out var at ) ) continue;
			at.Rotation *= Rotation.FromPitch( 90f ); // flat on it
			var half = _halves[i];
			if ( half.WorldPosition.Distance( at.Position ) > 0.01f || half.WorldRotation.Distance( at.Rotation ) > 0.1f ) half.WorldTransform = at;
		}
	}

	protected override void OnFixedUpdate()
	{
		if ( Networking.IsHost && (!Door.IsValid() || !Door.HasLocks) ) GameObject.Destroy();
	}

	// Gone, it lets the door shut
	protected override void OnDestroy()
	{
		if ( Networking.IsHost && Door.IsValid() && Door.Open ) Door.Pick();
	}

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) => new IPressable.Tooltip( Door.IsValid() && Door.Open ? "Close" : "Open", "door_open", "Hold to take it back" );

	bool IPressable.Press( IPressable.Event e )
	{
		_held = 0;
		Work();
		return true;
	}

	bool IPressable.Pressing( IPressable.Event e )
	{
		if ( _held < 0.75f ) return true;
		Take();
		return false;
	}

	[Rpc.Host]
	void Work()
	{
		if ( _used < 2.5f || !Door.IsValid() ) return;
		_used = 0;
		if ( Door.Open ) Door.Pick();
		else _ = OpenLater();
	}

	async Task OpenLater()
	{
		// ponytail: CAP plays Half-Life 2's scanner here, which Sandbox doesn't have
		CapFx.BroadcastSound( "kino/kino_turn_on.wav", WorldPosition, 1f, 1f );
		await Task.DelaySeconds( 0.7f );
		if ( !IsValid ) return;
		CapFx.BroadcastSound( "glebqip/idc_beep_start.wav", WorldPosition, 1f, 1f );
		Through = true;
		await Task.DelaySeconds( 0.5f );
		if ( !IsValid ) return;
		if ( Door.IsValid() && !Door.Open ) Door.Pick();
		await Task.DelaySeconds( 0.8f );
		if ( IsValid ) Through = false;
	}

	[Rpc.Host]
	void Take()
	{
		var player = CapCombat.PlayerOfCaller( Scene );
		if ( !player.IsValid() ) return;
		CapWeapon.Give( player, "cap/weapons/lucian_door_opener.prefab" );
		GameObject.Destroy();
	}
}

[Title( "Lucian Door Opener" ), Icon( "door_open" )]
public sealed class CapLucianDoorOpenerWeapon : CapToolWeapon
{
	public CapLucianDoorOpenerWeapon()
	{
		DisplayName = "Lucian Door Opener";
		PrimaryDelay = 1f;
	}

	public override bool CanSecondaryAttack() => false;

	public override void OnPrimary( Ray aim ) => _ = OpenLater( aim );

	async Task OpenLater( Ray aim )
	{
		await Task.DelaySeconds( 0.8f ); // the hand gets there
		if ( !IsValid ) return;
		var tr = TraceRay( aim, 75f );
		var door = tr.GameObject?.Root.Components.GetAll<Component>( FindMode.EverythingInSelfAndDescendants ).OfType<CapDoor>().FirstOrDefault();
		if ( door is null ) { Status = "Aim at a CAP door"; return; }
		Status = null;
		// CAP's does nothing on the other doors
		if ( !door.HasLocks ) { door.Pick(); return; }
		if ( door.GameObject.Components.Get<CapLucianOpener>( FindMode.EverythingInDescendants ).IsValid() ) { Status = "It already has one"; return; }

		var go = Scene.CreateObject();
		go.Name = "cap_lucian_opener";
		go.SetParent( door.GameObject, false );
		go.LocalPosition = Vector3.Up * 50f;
		go.Components.Create<CapLucianOpener>().Door = door;
		if ( Holder.IsValid() ) Ownable.Set( go, Holder.Network.Owner );
		go.NetworkSpawn();
		Consume();
	}
}

[Title( "Minidrone Key" ), Icon( "key" )]
public sealed class CapMinidroneKeyWeapon : CapToolWeapon
{
	public CapMinidroneKeyWeapon()
	{
		DisplayName = "Minidrone Key";
		PrimaryAutomatic = true;
		PrimaryDelay = 0.15f;
	}

	public override bool CanSecondaryAttack() => false;

	// Host: the platform the key works (minidrone_key.lua: within 500)
	CapDroneLauncher _platform;
	TimeSince _looked;

	CapDroneLauncher Platform() => Scene.GetAllComponents<CapDroneLauncher>()
		.Where( p => p.Mini && p.WorldPosition.Distance( HolderPosition ) <= 500f && OwnedByHolder( p.GameObject ) )
		.OrderBy( p => p.WorldPosition.DistanceSquared( HolderPosition ) ).FirstOrDefault();

	public override void OnPrimary( Ray aim )
	{
		if ( !_platform.IsValid() ) { Status = "No minidrone platform of yours within 500"; return; }
		Status = null;
		_platform.Aim( LookAt( aim ) );
		_platform.Fire();
	}

	// The platform wakes up near its key, and its drones go where the holder looks, even after they left (Think)
	protected override void OnFixedUpdate()
	{
		base.OnFixedUpdate();
		if ( !Networking.IsHost || !InHand ) return;
		if ( _looked > 0.2f )
		{
			_looked = 0;
			_platform = Platform();
		}
		if ( !_platform.IsValid() ) return;
		_platform.KeyNear();
		var eye = Holder.EyeTransform;
		_platform.Aim( LookAt( new Ray( eye.Position, eye.Rotation.Forward ) ) );
	}
}

