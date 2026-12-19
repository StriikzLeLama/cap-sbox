// Remotes and gate/ring tools. Ports of reference/cap_lua/lua/weapons/:
//   weapon_ringcaller.lua      primary: call the nearest ring transporter; secondary: dial its Dial Address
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
// s&box scripts can't declare interfaces or generic methods, so the remotes use the entity classes directly. CAP's VGUI menus aren't ported: "dial a gate" uses the gate's own Dial Address (C menu),
// like the DHD.

/// <summary>Finds hook implementations around the player.</summary>
public static class CapFind
{

	/// <summary>
	/// The ring transporter CAP would use: a free one within 500 of where the player looks, else within 500 of the
	/// player (weapon_ringcaller.lua FindRing).
	/// </summary>
	public static RingTransporter Ring( Scene scene, Vector3 lookAt, Vector3 player ) =>
		RingsNear( scene, lookAt ).FirstOrDefault( r => !r.Busy ) ?? RingsNear( scene, player ).FirstOrDefault();

	static IEnumerable<RingTransporter> RingsNear( Scene scene, Vector3 center ) =>
		scene.GetAllComponents<RingTransporter>().Where( r => r.WorldPosition.DistanceSquared( center ) <= 500f * 500f )
			.OrderBy( r => r.WorldPosition.DistanceSquared( center ) );

	/// <summary>Whether <paramref name="who"/> spawned <paramref name="go"/> (Sandbox's Ownable); unowned things are everyone's.
	/// (GameObject.HasAccess isn't available to scripts.)</summary>
	public static bool OwnedBy( GameObject go, Connection who )
	{
		var owner = go.Root.Components.Get<Ownable>( FindMode.EverythingInSelfAndDescendants )?.Owner;
		return owner is null || who is not null && owner.Id == who.Id;
	}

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
		HostPrimary( AimRay );
	}

	public override void SecondaryAttack()
	{
		SetNextSecondaryFire( SecondaryDelay );
		HostSecondary( AimRay );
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
	protected virtual void OnPrimary( Ray aim ) { }

	/// <summary>Host: secondary click.</summary>
	protected virtual void OnSecondary( Ray aim ) { }

	protected Vector3 LookAt( Ray aim, float range = 16384f ) => TraceRay( aim, range ).EndPosition;
	protected Vector3 HolderPosition => Holder.IsValid() ? Holder.WorldPosition : WorldPosition;
	protected bool OwnedByHolder( GameObject go ) => Holder.IsValid() && CapFind.OwnedBy( go, Holder.Network.Owner );

	/// <summary>Host: hand the holder the next of <paramref name="mine"/> after the one they drive (CAP: next Kino / MALP).</summary>
	protected string DriveNext( List<RemoteVehicle> mine, string what )
	{
		var me = Holder?.Network.Owner?.Id ?? Guid.Empty;
		if ( mine.Count == 0 ) return $"No {what} of yours";
		var current = mine.FindIndex( v => v.ControllerId == me );
		if ( current >= 0 ) mine[current].TakeControl( Guid.Empty );
		var next = mine[(current + 1) % mine.Count];
		next.TakeControl( me );
		return $"{what} {mine.IndexOf( next ) + 1}/{mine.Count}  (Use to let go)";
	}

	/// <summary>Host: the remote vehicles the holder may drive, nearest first.</summary>
	protected List<RemoteVehicle> Drivable( bool kinos )
	{
		var me = Holder?.Network.Owner?.Id ?? Guid.Empty;
		var pos = HolderPosition;
		return Scene.GetAllComponents<RemoteVehicle>()
			.Where( v => (v is Kino) == kinos && v.BelongsTo( me ) && (!v.Controlled || v.ControllerId == me) )
			.OrderBy( v => v.WorldPosition.Distance( pos ) ).ToList();
	}
}

[Title( "Ring Caller" ), Icon( "settings_input_antenna" )]
public sealed class RingCallerWeapon : CapToolWeapon
{
	public RingCallerWeapon() { DisplayName = "Ring Caller"; }

	protected override void OnPrimary( Ray aim )
	{
		var ring = CapFind.Ring( Scene, LookAt( aim ), HolderPosition );
		if ( ring is null ) { Status = "No ring transporter in range"; return; }
		ring.Dial( "" );
		Status = "Rings called";
	}

	protected override void OnSecondary( Ray aim )
	{
		var ring = CapFind.Ring( Scene, LookAt( aim ), HolderPosition );
		if ( ring is null ) { Status = "No ring transporter in range"; return; }
		ring.Dial( ring.DialAddress );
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
		FireSound = "weapons/hd_shot1.mp3|weapons/hd_shot2.mp3";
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
		if ( mode is HandMode.Push or HandMode.KillBeam ) CapFx.BroadcastSound( FireSound, aim.Position, 1f, 1f );

		switch ( mode )
		{
			case HandMode.Push:
			{
				if ( Energy < 20 ) { Status = "Depleted"; return; }
				Energy -= 20f;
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
				Energy -= 1f;
				var tr = TraceRay( aim, 200f );
				CapFx.BroadcastBeam( MuzzlePosition( aim ), tr.EndPosition, new Color( 1f, 0.6f, 0.2f ), 2f );
				if ( CapCombat.DamageableOf( tr.GameObject ) is not null )
				{
					Energy -= 2f;
					CapCombat.Hurt( tr.GameObject, BeamDamage, DamageOwner, GameObject, tr.HitPosition );
				}
				break;
			}

			case HandMode.CallRings:
			case HandMode.RingMenu:
			{
				var ring = CapFind.Ring( Scene, TraceRay( aim, 16384f ).EndPosition, Holder.IsValid() ? Holder.WorldPosition : WorldPosition );
				if ( ring is null ) { Status = "No ring transporter in range"; return; }
				if ( mode == HandMode.CallRings ) ring.Dial( "" );
				else ring.Dial( ring.DialAddress );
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

	// nox_hands.lua: primary opens the dial menu of the gate within 1000 (no DHD needed).
	public override void PrimaryAttack()
	{
		SetNextPrimaryFire( PrimaryDelay );
		var gate = CapFind.Gate( Scene, HolderPosition, 1000f );
		if ( gate.IsValid() ) DialMenu.Open( gate );
		else Status = "No gate in range";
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
public sealed class KinoRemoteWeapon : CapToolWeapon
{
	public enum KinoMode { Kino, Dial, Rings }

	[Sync] public KinoMode Mode { get; set; }

	public KinoRemoteWeapon() { DisplayName = "Kino Remote"; }

	protected override string HudText => $"{Mode}  {Status}";

	public override void SecondaryAttack()
	{
		SetNextSecondaryFire( SecondaryDelay );
		Mode = (KinoMode)(((int)Mode + 1) % 3);
		HostSecondary2( AimRay );
	}

	[Rpc.Host]
	void HostSecondary2( Ray aim )
	{
	}

	protected override void OnPrimary( Ray aim )
	{
		Status = null;
		switch ( Mode )
		{
			case KinoMode.Kino:
				Status = DriveNext( Drivable( true ), "Kino" );
				break;
			case KinoMode.Dial:
				Status = CapFind.DialOrClose( CapFind.Gate( Scene, HolderPosition, 3000f ) );
				break;
			case KinoMode.Rings:
				var ring = CapFind.Ring( Scene, LookAt( aim ), HolderPosition );
				if ( ring is null ) Status = "No ring transporter in range";
				else ring.Dial( ring.DialAddress );
				break;
		}
	}

}

[Title( "MALP Remote" ), Icon( "settings_remote" )]
public sealed class MalpRemoteWeapon : CapToolWeapon
{
	public MalpRemoteWeapon() { DisplayName = "MALP Remote"; }

	protected override void OnPrimary( Ray aim ) => Status = DriveNext( Drivable( false ), "MALP" );

	protected override void OnSecondary( Ray aim )
	{
		var me = Holder?.Network.Owner?.Id ?? Guid.Empty;
		foreach ( var v in Scene.GetAllComponents<RemoteVehicle>().Where( v => v.ControllerId == me ) ) v.TakeControl( Guid.Empty );
		Status = null;
	}
}

[Title( "Jumper Remote" ), Icon( "settings_remote" )]
public sealed class JumperRemoteWeapon : CapToolWeapon
{
	public JumperRemoteWeapon() { DisplayName = "Jumper Remote"; }

	List<PuddleJumper> Mine()
	{
		var mine = Scene.GetAllComponents<PuddleJumper>().Where( j => OwnedByHolder( j.GameObject ) ).ToList();
		Status = mine.Count == 0 ? "No jumper of yours" : null;
		return mine;
	}

	protected override string HudText => Status ?? "Primary: shield/cloak  Secondary: door  Reload: self-destruct";

	protected override void OnPrimary( Ray aim ) { foreach ( var j in Mine() ) { if ( j.HasShield ) j.ToggleShield(); else j.ToggleCloak(); } }
	protected override void OnSecondary( Ray aim ) { foreach ( var j in Mine() ) j.ToggleDoor(); }

	protected override void OnControl()
	{
		base.OnControl();
		if ( Input.Pressed( "reload" ) ) SelfDestruct();
	}

	[Rpc.Host]
	void SelfDestruct()
	{
		if ( !CallerAllowed ) return;
		foreach ( var j in Mine() ) j.SelfDestruct();
	}
}

[Title( "GDO" ), Icon( "pin" )]
public sealed class GdoWeapon : CapToolWeapon
{
	/// <summary>The iris code you send, like CAP's cl_weapon_gdo_iriscode. Digits 1-9.</summary>
	// ponytail: CAP kept it in a client convar; scripts can't have static properties, so it's a C-menu setting.
	[Property, ClientEditable, Sync] public string Code { get; set; } = "";

	bool _sending;

	public GdoWeapon()
	{
		DisplayName = "GDO";
		PrimaryDelay = 4f;
	}

	protected override string HudText => Status ?? "GDO  (set the code in the C menu)";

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
		var computer = target.IsValid() ? Scene.GetAllComponents<IrisComputer>().Where( c => c.WorldPosition.Distance( target.WorldCenter ) <= 2000f ).OrderBy( c => c.WorldPosition.DistanceSquared( target.WorldCenter ) ).FirstOrDefault() : null;
		if ( computer is not null )
		{
			_ = Flash( computer.ReceiveCode( code ) switch { 1 => "OPEN", 0 => "WRONG", -1 => "BUSY", -2 => "ERROR", _ => "STAND-BY" } );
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
	public const string DhdPrefab = "cap/stargate/goauld_dhd_prop.prefab"; // the small portable DHD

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

		var go = GameObject.Clone( prefab, new CloneConfig { Transform = new Transform( tr.HitPosition + tr.Normal * 4f, Rotation.LookAt( tr.Normal ) ), StartEnabled = true } );
		go.SetParent( gate.GameObject, true );
		var body = go.Components.Get<Rigidbody>();
		if ( body.IsValid() ) body.MotionEnabled = false; // stuck on the gate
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
		Take();
		return true;
	}

	[Rpc.Host]
	void Take()
	{
		var player = CapCombat.PlayerOfCaller( Scene );
		if ( !player.IsValid() || !CapFind.OwnedBy( GameObject, player.Network.Owner ) ) return;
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
		// virus.lua: the AGV model (assassin21/agv), stuck on the gate.
		var model = new GameObject( go, true, "model" ) { LocalRotation = DeviceParts.ModelToSource };
		var agv = Model.Load( "models/assassin21/agv/agv.vmdl" );
		model.Components.Create<ModelRenderer>().Model = agv;
		model.Components.Create<ModelCollider>().Model = agv;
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
		var door = tr.GameObject?.Root.Components.GetAll<Component>( FindMode.EverythingInSelfAndDescendants ).OfType<CapDoor>().FirstOrDefault();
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
		var platform = Scene.GetAllComponents<DroneLauncher>()
			.Where( p => p.WorldPosition.Distance( HolderPosition ) <= 500f && OwnedByHolder( p.GameObject ) )
			.OrderBy( p => p.WorldPosition.DistanceSquared( HolderPosition ) ).FirstOrDefault();
		if ( platform is null ) { Status = "No minidrone platform of yours within 500"; return; }
		Status = null;
		platform.FireSalvoAt( LookAt( aim ) );
	}
}

