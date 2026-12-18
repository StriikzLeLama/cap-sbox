// Remotes and gate/ring tools. Ports of reference/cap_lua/lua/weapons/:
//   weapon_ringcaller.lua      primary: call the nearest ring transporter; secondary: its address window
//   weapon_hand_device.lua     Goa'uld hand device: 4 modes (push, kill beam, call rings, ring window), 100 energy
//   nox_hands.lua              primary: dial the nearest gate; hold secondary: heal who you look at (+1 HP, max 150)
//   kinoremote.lua             3 modes: fly your Kinos, dial the nearest gate, call rings
//   weapon_malp_remote.lua     primary: take control of your MALPs; secondary: release them
//   weapon_jumper_remote.lua   primary: shield (or cloak), secondary: door, reload: self-destruct
//   weapon_gdo.lua             sends the iris code (console variable cap_gdo_code) through your open outbound gate
//   goauld_dhd.lua             places a DHD on the gate you look at; primary on it again takes it back
//   v_virus.lua                plants the Ancient gate virus on a gate (CapGateVirus); Use on it takes it back
//   lucian_door_opener_wep.lua opens or closes the CAP door you look at
//   minidrone_key.lua          fires your minidrone platform at what you look at
//
// The entities these drive belong to rings/, vehicles/ and devices/; they implement the interfaces in
// CapWeaponHooks.csx. CAP's VGUI menus aren't ported: "dial a gate" uses the gate's own Dial Address (C menu),
// like the DHD.

/// <summary>Finds hook implementations around the player.</summary>
public static class CapFind
{
	/// <summary>Every component implementing <typeparamref name="T"/>, nearest to <paramref name="center"/> first, within <paramref name="radius"/>.</summary>
	public static IEnumerable<T> Near<T>( Scene scene, Vector3 center, float radius ) where T : class =>
		scene.GetAllComponents<Component>()
			.Where( c => c is T && c.WorldPosition.DistanceSquared( center ) <= radius * radius )
			.OrderBy( c => c.WorldPosition.DistanceSquared( center ) )
			.Cast<T>();

	/// <summary>
	/// The ring transporter CAP would use: a free one within 500 of where the player looks, else within 500 of the
	/// player (weapon_ringcaller.lua FindRing).
	/// </summary>
	public static ICapRingTransporter Ring( Scene scene, Vector3 lookAt, Vector3 player ) =>
		Near<ICapRingTransporter>( scene, lookAt, 500f ).FirstOrDefault( r => !r.IsBusy )
		?? Near<ICapRingTransporter>( scene, player, 500f ).FirstOrDefault();

	public static Stargate Gate( Scene scene, Vector3 center, float range ) =>
		Stargate.FindAll( scene )
			.Where( g => g.WorldCenter.DistanceSquared( center ) <= range * range )
			.OrderBy( g => g.WorldCenter.DistanceSquared( center ) )
			.FirstOrDefault();

	/// <summary>Dial a gate's stored address fast, or close it if it's our open outbound wormhole.</summary>
	public static string DialOrClose( Stargate gate )
	{
		if ( !gate.IsValid() ) return "No stargate in range";
		if ( gate.IsActive && gate.Outbound ) { gate.Close(); return "Closing"; }
		if ( gate.State != GateState.Idle ) return "Stargate busy";
		if ( string.IsNullOrEmpty( gate.DialAddress ) ) return "Set the gate's Dial Address (C menu)";
		gate.Dial( gate.DialAddress, fast: true );
		return $"Dialling {gate.DialAddress}";
	}
}

/// <summary>Base for tools whose clicks run on the host with the aim ray.</summary>
public abstract class CapToolWeapon : CapWeapon
{
	protected CapToolWeapon()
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
		HostPrimary( AimRay );
	}

	public override void SecondaryAttack()
	{
		SetNextSecondaryFire( SecondaryDelay );
		HostSecondary( AimRay );
	}

	[Rpc.Host]
	void HostPrimary( Ray aim )
	{
		if ( CallerAllowed ) OnPrimary( aim );
	}

	[Rpc.Host]
	void HostSecondary( Ray aim )
	{
		if ( CallerAllowed ) OnSecondary( aim );
	}

	/// <summary>Host: primary click.</summary>
	protected virtual void OnPrimary( Ray aim ) { }

	/// <summary>Host: secondary click.</summary>
	protected virtual void OnSecondary( Ray aim ) { }

	protected Vector3 LookAt( Ray aim, float range = 16384f ) => TraceRay( aim, range ).EndPosition;
	protected Vector3 HolderPosition => Holder.IsValid() ? Holder.WorldPosition : WorldPosition;
	protected bool OwnedByHolder( GameObject go ) => Holder.IsValid() && go.HasAccess( Holder.Network.Owner );
}

[Title( "Ring Caller" ), Icon( "settings_input_antenna" )]
public sealed class RingCallerWeapon : CapToolWeapon
{
	public RingCallerWeapon() { DisplayName = "Ring Caller"; }

	protected override void OnPrimary( Ray aim )
	{
		var ring = CapFind.Ring( Scene, LookAt( aim ), HolderPosition );
		if ( ring is null ) { Status = "No ring transporter in range"; return; }
		ring.DialNearest( Holder );
		Status = "Rings called";
	}

	protected override void OnSecondary( Ray aim )
	{
		var ring = CapFind.Ring( Scene, LookAt( aim ), HolderPosition );
		if ( ring is null ) { Status = "No ring transporter in range"; return; }
		ring.OpenDialMenu( Holder );
		SetNextSecondaryFire( 3f );
	}
}

[Title( "Goa'uld Hand Device" ), Icon( "back_hand" )]
public sealed class HandDeviceWeapon : CapToolWeapon
{
	public enum HandMode { Push, KillBeam, CallRings, RingMenu }

	[Sync] public HandMode Mode { get; set; }

	/// <summary>Recharges 1 per 0.1 s up to 100. Push costs 20, the beam 1 per tick (+2 with a target).</summary>
	[Sync( SyncFlags.FromHost )] public float Energy { get; set; } = 100f;

	[Property] public float PushDamage { get; set; } = 70f;
	[Property] public float PushForce { get; set; } = 10000f;
	[Property] public float BeamDamage { get; set; } = 8f;

	TimeSince _recharge;

	public HandDeviceWeapon()
	{
		DisplayName = "Goa'uld Hand Device";
		HoldType = "fists";
		PrimaryAutomatic = true;
	}

	protected override string HudText => $"{Mode}  {Energy:0}%" + (string.IsNullOrEmpty( Status ) ? "" : $"  {Status}");

	public override void PrimaryAttack()
	{
		SetNextPrimaryFire( Mode switch { HandMode.Push => 0.8f, HandMode.KillBeam => 0.1f, _ => 3f } );
		if ( Mode == HandMode.Push ) _ = PushLater( AimRay );
		else Fire( AimRay, Mode );
	}

	public override void SecondaryAttack()
	{
		SetNextSecondaryFire( 0.3f );
		Mode = (HandMode)(((int)Mode + 1) % 4);
	}

	async Task PushLater( Ray aim )
	{
		await Task.DelaySeconds( 0.3f );
		if ( IsValid ) Fire( aim, HandMode.Push );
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
				Energy -= 20;
				var center = aim.Position + aim.Forward * 100f;
				CapFx.BroadcastGlow( center, new Color( 1f, 0.7f, 0.3f ), 75f, 0.3f );
				foreach ( var go in Scene.FindInPhysics( new Sphere( center, 75f ) ).Select( x => x.Root ).Distinct().ToList() )
				{
					if ( go == AimIgnoreRoot.Root ) continue;
					if ( go.Components.GetInDescendantsOrSelf<Rigidbody>() is { MotionEnabled: true } rb )
						rb.ApplyImpulse( aim.Forward * PushForce * MathF.Min( rb.Mass, 500f ) / 10f );
					if ( CapCombat.DamageableOf( go ) is not null )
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
				Energy -= 1;
				var tr = TraceRay( aim, 200f );
				CapFx.BroadcastBeam( MuzzlePosition( aim ), tr.EndPosition, new Color( 1f, 0.6f, 0.2f ), 2f );
				if ( CapCombat.DamageableOf( tr.GameObject ) is not null )
				{
					Energy -= 2;
					CapCombat.Hurt( tr.GameObject, BeamDamage, DamageOwner, GameObject, tr.HitPosition );
				}
				break;
			}

			case HandMode.CallRings:
			case HandMode.RingMenu:
			{
				var ring = CapFind.Ring( Scene, TraceRay( aim, 16384f ).EndPosition, Holder.IsValid() ? Holder.WorldPosition : WorldPosition );
				if ( ring is null ) { Status = "No ring transporter in range"; return; }
				if ( mode == HandMode.CallRings ) ring.DialNearest( Holder );
				else ring.OpenDialMenu( Holder );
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

[Title( "Nox Hands" ), Icon( "pan_tool" )]
public sealed class NoxHandsWeapon : CapToolWeapon
{
	[Property] public float HealRange { get; set; } = 500f;
	[Property] public float MaxHeal { get; set; } = 150f;

	TimeSince _heal;

	public NoxHandsWeapon()
	{
		DisplayName = "Nox Hands";
		HoldType = "fists";
		PrimaryDelay = 1f;
	}

	public override bool CanSecondaryAttack() => false;

	protected override void OnPrimary( Ray aim ) => Status = CapFind.DialOrClose( CapFind.Gate( Scene, HolderPosition, 1000f ) );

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
	}
}

[Title( "Kino Remote" ), Icon( "settings_remote" )]
public sealed class KinoRemoteWeapon : CapToolWeapon
{
	public enum KinoMode { Kino, Dial, Rings }

	[Sync] public KinoMode Mode { get; set; }

	// Host only.
	ICapKino _flying;

	public KinoRemoteWeapon() { DisplayName = "Kino Remote"; }

	protected override string HudText => _flying is null ? $"{Mode}  {Status}" : $"Flying Kino  {Status}";

	public override void SecondaryAttack()
	{
		SetNextSecondaryFire( SecondaryDelay );
		Mode = (KinoMode)(((int)Mode + 1) % 3);
		HostSecondary2( AimRay );
	}

	[Rpc.Host]
	void HostSecondary2( Ray aim )
	{
		// While flying, secondary switches to the next Kino instead (CAP).
		if ( CallerAllowed && _flying is not null ) Fly( next: true );
	}

	protected override void OnPrimary( Ray aim )
	{
		Status = null;
		switch ( Mode )
		{
			case KinoMode.Kino:
				if ( _flying is not null ) { _flying.StopControl( Holder ); _flying = null; }
				else Fly( next: false );
				break;
			case KinoMode.Dial:
				Status = CapFind.DialOrClose( CapFind.Gate( Scene, HolderPosition, 3000f ) );
				break;
			case KinoMode.Rings:
				var ring = CapFind.Ring( Scene, LookAt( aim ), HolderPosition );
				if ( ring is null ) Status = "No ring transporter in range";
				else ring.OpenDialMenu( Holder );
				break;
		}
	}

	void Fly( bool next )
	{
		var kinos = Scene.GetAllComponents<Component>().OfType<ICapKino>().Where( k => OwnedByHolder( k.GameObject ) ).ToList();
		if ( kinos.Count == 0 ) { Status = "No Kino of yours"; return; }

		var index = next && _flying is not null ? (kinos.IndexOf( _flying ) + 1) % kinos.Count : 0;
		_flying?.StopControl( Holder );
		_flying = kinos[index];
		_flying.StartControl( Holder );
	}

	protected override void OnDisabled()
	{
		base.OnDisabled();
		if ( Networking.IsHost && _flying is not null ) { _flying.StopControl( Holder ); _flying = null; }
	}
}

[Title( "MALP Remote" ), Icon( "settings_remote" )]
public sealed class MalpRemoteWeapon : CapToolWeapon
{
	public MalpRemoteWeapon() { DisplayName = "MALP Remote"; }

	IEnumerable<ICapMalp> Mine() => Scene.GetAllComponents<Component>().OfType<ICapMalp>().Where( m => OwnedByHolder( m.GameObject ) );

	protected override void OnPrimary( Ray aim )
	{
		var n = 0;
		foreach ( var m in Mine().Where( m => !m.IsControlled ).ToList() ) { m.StartControl( Holder ); n++; }
		Status = n == 0 ? "No free MALP of yours" : $"Controlling {n} MALP";
	}

	protected override void OnSecondary( Ray aim )
	{
		foreach ( var m in Mine().Where( m => m.IsControlled ).ToList() ) m.StopControl( Holder );
		Status = null;
	}
}

[Title( "Jumper Remote" ), Icon( "settings_remote" )]
public sealed class JumperRemoteWeapon : CapToolWeapon
{
	public JumperRemoteWeapon() { DisplayName = "Jumper Remote"; }

	List<ICapJumper> Mine() => Scene.GetAllComponents<Component>().OfType<ICapJumper>().Where( j => OwnedByHolder( j.GameObject ) ).ToList();

	protected override string HudText => Status ?? "Primary: shield/cloak  Secondary: door  Reload: self-destruct";

	protected override void OnPrimary( Ray aim ) => Each( j => { if ( j.HasShield ) j.ToggleShield(); else j.ToggleCloak(); } );
	protected override void OnSecondary( Ray aim ) => Each( j => j.ToggleDoor() );

	protected override void OnControl()
	{
		base.OnControl();
		if ( Input.Pressed( "reload" ) ) SelfDestruct();
	}

	[Rpc.Host]
	void SelfDestruct()
	{
		if ( CallerAllowed ) Each( j => j.SelfDestruct() );
	}

	void Each( Action<ICapJumper> action )
	{
		var jumpers = Mine();
		Status = jumpers.Count == 0 ? "No jumper of yours" : null;
		foreach ( var j in jumpers ) action( j );
	}
}

[Title( "GDO" ), Icon( "pin" )]
public sealed class GdoWeapon : CapToolWeapon
{
	/// <summary>The iris code you send, like CAP's cl_weapon_gdo_iriscode. Digits 1-9.</summary>
	[ConVar( "cap_gdo_code", ConVarFlags.Saved )] public static string Code { get; set; } = "";

	bool _sending;

	public GdoWeapon()
	{
		DisplayName = "GDO";
		PrimaryDelay = 4f;
	}

	protected override string HudText => Status ?? "GDO  (code: console cap_gdo_code)";

	public override bool CanSecondaryAttack() => false;

	public override void PrimaryAttack()
	{
		SetNextPrimaryFire( PrimaryDelay );
		Send( new string( (Code ?? "").Where( c => c is >= '1' and <= '9' ).ToArray() ) );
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
		var computer = target.IsValid() ? CapFind.Near<ICapIrisComputer>( Scene, target.WorldCenter, 2000f ).FirstOrDefault() : null;
		if ( computer is not null )
		{
			_ = Flash( computer.ReceiveIrisCode( code ) switch { 1 => "OPEN", 0 => "WRONG", -1 => "BUSY", -2 => "ERROR", _ => "STAND-BY" } );
		}
		else
		{
			// ponytail: no iris computer on the far side; CAP's "Transmit" wire input isn't ported, just report the iris.
			_ = Flash( !target.IsValid() ? "ERROR" : target.IrisClosed ? "CLOSED" : "OPEN" );
		}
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
public sealed class GoauldDhdWeapon : CapToolWeapon
{
	public const string DhdPrefab = "cap/stargate/dhd.prefab";

	// Host only: the DHD this weapon placed.
	GameObject _placed;

	public GoauldDhdWeapon() { DisplayName = "Portable DHD"; }

	public override bool CanSecondaryAttack() => false;

	protected override void OnPrimary( Ray aim )
	{
		// Take the DHD back if there is one.
		if ( _placed.IsValid() ) { _placed.Destroy(); _placed = null; Status = null; return; }

		var tr = TraceRay( aim, 150f );
		var gate = tr.GameObject?.GetComponentInParent<Stargate>();
		if ( !gate.IsValid() ) { Status = "Aim at a stargate within 150"; return; }

		var prefab = ResourceLibrary.Get<PrefabFile>( DhdPrefab );
		if ( prefab is null ) { Status = "DHD prefab missing"; return; }

		// ponytail: the full-size DHD stands in for CAP's small goauld_dhd_prop until it's converted.
		var go = GameObject.Clone( prefab, new CloneConfig { Transform = new Transform( tr.HitPosition + tr.Normal * 4f, Rotation.LookAt( tr.Normal ) ), StartEnabled = true } );
		go.SetParent( gate.GameObject, true );
		go.NetworkSpawn();
		_placed = go;
		Status = "DHD placed (press it to dial, primary again to take it back)";
	}
}

/// <summary>The Ancient gate virus (v_virus.lua / entities/virus.lua), stuck on a gate. Use takes it back.</summary>
[Title( "Gate Virus" ), Icon( "coronavirus" )]
public sealed class CapGateVirus : Component, Component.IPressable
{
	[Sync( SyncFlags.FromHost )] public Stargate Gate { get; set; }

	/// <summary>Whether a virus sits within 200 of <paramref name="gate"/>. For the stargate code (CAP: gate:Viru(true)).</summary>
	public static bool IsInfected( Stargate gate ) =>
		gate.IsValid() && gate.Scene.GetAllComponents<CapGateVirus>().Any( v => v.Gate == gate || v.WorldPosition.Distance( gate.WorldCenter ) < 200f );

	bool IPressable.Press( IPressable.Event e )
	{
		Take( e.Source?.GetComponentInParent<Player>() );
		return true;
	}

	[Rpc.Host]
	void Take( Player player )
	{
		if ( !player.IsValid() || !GameObject.HasAccess( player.Network.Owner ) ) return;
		CapWeapon.Give( player, "cap/weapons/virus.prefab" );
		GameObject.Destroy();
	}
}

[Title( "Gate Virus" ), Icon( "coronavirus" )]
public sealed class VirusWeapon : CapToolWeapon
{
	public VirusWeapon() { DisplayName = "Gate Virus"; }

	public override bool CanSecondaryAttack() => false;

	protected override void OnPrimary( Ray aim )
	{
		var tr = TraceRay( aim, 75f );
		var gate = tr.GameObject?.GetComponentInParent<Stargate>();
		if ( !gate.IsValid() ) { Status = "Aim at a stargate within 75"; return; }

		var go = Scene.CreateObject();
		go.Name = "cap_gate_virus";
		go.WorldPosition = tr.HitPosition + tr.Normal * 2f;
		go.WorldRotation = Rotation.LookAt( tr.Normal );
		go.WorldScale = 0.15f;
		// ponytail: placeholder box until the virus model is converted.
		go.Components.Create<ModelRenderer>().Model = Model.Cube;
		go.Components.Create<BoxCollider>().Scale = 50f;
		go.Components.Create<CapGateVirus>().Gate = gate;
		go.SetParent( gate.GameObject, true );
		if ( Holder.IsValid() ) Ownable.Set( go, Holder.Network.Owner );
		go.NetworkSpawn();

		Consume();
	}
}

[Title( "Lucian Door Opener" ), Icon( "door_open" )]
public sealed class LucianDoorOpenerWeapon : CapToolWeapon
{
	public LucianDoorOpenerWeapon()
	{
		DisplayName = "Lucian Door Opener";
		PrimaryDelay = 1f;
	}

	public override bool CanSecondaryAttack() => false;

	protected override void OnPrimary( Ray aim ) => _ = OpenLater( aim );

	async Task OpenLater( Ray aim )
	{
		// CAP attaches a device to the door's locks, then Use toggles it. Here the door just toggles after 0.8 s.
		await Task.DelaySeconds( 0.8f );
		if ( !IsValid ) return;
		var tr = TraceRay( aim, 75f );
		var door = tr.GameObject?.Root.Components.GetAll<Component>( FindMode.EverythingInSelfAndDescendants ).OfType<ICapDoor>().FirstOrDefault();
		if ( door is null ) { Status = "Aim at a CAP door"; return; }
		door.Toggle();
		Status = null;
	}
}

[Title( "Minidrone Key" ), Icon( "key" )]
public sealed class MinidroneKeyWeapon : CapToolWeapon
{
	public MinidroneKeyWeapon()
	{
		DisplayName = "Minidrone Key";
		PrimaryAutomatic = true;
		PrimaryDelay = 0.15f;
	}

	public override bool CanSecondaryAttack() => false;

	protected override void OnPrimary( Ray aim )
	{
		var platform = CapFind.Near<ICapMinidronePlatform>( Scene, HolderPosition, 500f ).FirstOrDefault( p => OwnedByHolder( p.GameObject ) );
		if ( platform is null ) { Status = "No minidrone platform of yours within 500"; return; }
		Status = null;
		platform.FireDrones( Holder, LookAt( aim ) );
	}
}
