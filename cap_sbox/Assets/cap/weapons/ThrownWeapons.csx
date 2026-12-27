// Thrown CAP devices. Ports of reference/cap_lua/lua/weapons/:
//   wraith_grenade.lua + entities/wraiths_grenade.lua
//       3 charges. Primary throws a grenade (1200 u/s, 1 s wind-up) that explodes after 3-6 s (300 dmg, r 200).
//       Secondary drops a mine that arms after 1 s and explodes when a player or NPC other than the owner comes
//       within 200. The owner gets a charge back by pressing Use on an unexploded mine.
//   weapon_sg_tac.lua + entities/tac_bomb.lua
//       3 charges, secondary cycles Kill / Stun / Smoke, primary throws; primary again triggers the thrown TAC.
//       Kill: shoots up to 5 targets within 800 every 0.5 s (200 dmg), 50 shots, then explodes (200 dmg, r 200).
//       Stun: waits for someone within 800 and 3 s later stuns everyone there for 10 s. Smoke: on the second click.
//       Use on a TAC gives the charge back.
// CAP's models are used. Not ported: sounds (CAP's are HL2's).

public enum CapBombKind { Grenade, Mine, TacKill, TacStun, TacSmoke }

/// <summary>A thrown or dropped CAP explosive. Host-simulated, built in code.</summary>
[Title( "CAP Bomb" ), Icon( "brightness_high" )]
public sealed class CapBomb : Component, Component.IPressable
{
	[Sync( SyncFlags.FromHost )] public CapBombKind Kind { get; set; }

	// Host only.
	/// <summary>Who threw it: a connection, so it stays theirs after they die.</summary>
	public Connection ThrownBy { get; set; }
	public CapThrownWeapon Weapon { get; set; }
	/// <summary>The thrower's current body.</summary>
	GameObject Thrower => ThrownBy is null ? null : Scene.GetAllComponents<Player>().FirstOrDefault( p => p.Network.Owner == ThrownBy )?.GameObject;
	TimeSince _alive;
	TimeUntil _fuse;
	TimeSince _lastShot;
	int _shots;
	bool _done;
	bool _stunning;
	bool _smoking;

	public const float BlastRadius = 200f;
	public float BlastDamage => Kind is CapBombKind.Grenade or CapBombKind.Mine ? 300f : 200f;

	public static CapBomb Spawn( Scene scene, CapBombKind kind, Vector3 position, Vector3 velocity, Connection thrower, CapThrownWeapon weapon )
	{
		if ( !Networking.IsHost ) return null;

		var go = scene.CreateObject();
		go.Name = $"cap_{kind.ToString().ToLowerInvariant()}";
		go.WorldPosition = position;
		go.Tags.Add( "removable" );

		// wraiths_grenade.lua / tac_bomb.lua models, with their collision.
		var model = Model.Load( kind is CapBombKind.Grenade or CapBombKind.Mine
			? "models/pg_props/pg_weapons/pg_wraith_hands_granate_w.vmdl" : "models/boba_fett/tac/w_tac.vmdl" );
		var part = new GameObject( go, true, "model" ) { LocalRotation = CapDeviceParts.ModelToSource };
		part.Components.Create<ModelRenderer>().Model = model;
		part.Components.Create<ModelCollider>().Model = model;
		var body = go.Components.Create<Rigidbody>();

		var bomb = go.Components.Create<CapBomb>();
		bomb.Kind = kind;
		bomb.ThrownBy = thrower;
		bomb.Weapon = weapon;
		bomb._fuse = Game.Random.Float( 3, 6 );
		bomb._alive = 0; // a TimeSince starts at game start, not at creation
		bomb._lastShot = 0;

		go.NetworkSpawn();
		body.Velocity = velocity;
		body.AngularVelocity = new Vector3( 10, Game.Random.Float( -20, 20 ), 0 );
		return bomb;
	}

	protected override void OnFixedUpdate()
	{
		if ( IsProxy || _done ) return;

		switch ( Kind )
		{
			case CapBombKind.Grenade:
				if ( _fuse ) Explode();
				break;

			case CapBombKind.Mine:
				if ( _alive > 1f && Victims( BlastRadius ).Any() ) Explode();
				break;

			case CapBombKind.TacKill:
				if ( _lastShot < 0.5f || _alive < 1f ) break;
				_lastShot = 0;
				// CAP's configuration: three targets at a time, and it is spent after thirty shots
				foreach ( var v in Victims( 800f ).Take( 3 ).ToList() )
				{
					if ( _shots++ >= 30 ) { Explode(); return; }
					Shoot( v );
				}
				break;

			case CapBombKind.TacStun:
				if ( !_stunning )
				{
					if ( _lastShot < 0.5f ) break;
					_lastShot = 0;
					_stunning = Victims( 800f ).Any();
					_fuse = 3f;
				}
				else if ( _fuse )
				{
					foreach ( var v in Victims( 800f ).ToList() )
					{
						CapPlayerEffects.StunAny( v, CapEnergyPulse.StunSeconds );
						if ( v.Components.Get<Player>() is { } player ) CapPlayerEffects.For( player )?.FlashStun();
						CapFx.BroadcastZap( v, v.WorldPosition, 0.4f );
					}
					CapFx.BroadcastGlow( WorldPosition, Color.White, 120f, 0.4f );
					Remove();
				}
				break;

			case CapBombKind.TacSmoke:
				if ( !_smoking ) break;
				CapFx.BroadcastSmoke( WorldPosition );
				Remove();
				break;
		}
	}

	/// <summary>Players and NPCs other than the thrower within <paramref name="radius"/>, nearest first.</summary>
	IEnumerable<GameObject> Victims( float radius )
	{
		var thrower = Thrower;
		return Scene.FindInPhysics( new Sphere( WorldPosition, radius ) )
			.Select( x => CapCombat.DamageableOf( x ) as Component )
			.Where( x => x.IsValid() && x.GameObject != GameObject && x.GameObject != thrower && CapCombat.IsLiving( x ) && !CapCombat.IsUntouchable( x as Player ) )
			.Select( x => x.GameObject )
			.Distinct()
			.OrderBy( x => x.WorldPosition.DistanceSquared( WorldPosition ) );
	}

	void Shoot( GameObject target )
	{
		var from = WorldPosition + Vector3.Up * 10f;
		var to = CapCombat.ChestOf( target );
		var tr = Scene.Trace.Ray( from, to ).IgnoreGameObjectHierarchy( GameObject ).WithoutTags( "trigger", "playercontroller" ).UseHitboxes().Run();
		if ( !tr.Hit || tr.GameObject.IsValid() && CapCombat.DamageableOf( tr.GameObject ) is Component hit && hit.GameObject == target )
			CapCombat.Hurt( target, 200f, Thrower, GameObject, tr.HitPosition );
		CapFx.BroadcastZatBeam( from, tr.EndPosition, tr.Hit );
		CapFx.BroadcastSound( "weapons/tac_shoot.wav", from, 0.8f, Game.Random.Float( 0.95f, 1.05f ) );
	}

	/// <summary>Primary on the TAC weapon with a TAC out: the kill/stun TAC explodes, the smoke TAC smokes.</summary>
	public void Trigger()
	{
		if ( Kind == CapBombKind.TacSmoke ) _smoking = true;
		else Explode();
	}

	public void Explode()
	{
		if ( _done ) return;
		CapCombat.Blast( WorldPosition + Vector3.Up * 4f, BlastRadius, BlastDamage, Thrower, GameObject );
		CapFx.BroadcastGlow( WorldPosition, new Color( 1f, 0.6f, 0.3f ), BlastRadius, 0.4f );
		Remove();
	}

	void Remove()
	{
		_done = true;
		if ( Weapon.IsValid() ) Weapon.OnBombGone( this );
		GameObject.Destroy();
	}

	// Use: the thrower takes an unexploded mine or TAC back.
	bool IPressable.CanPress( IPressable.Event e ) => Kind != CapBombKind.Grenade;

	bool IPressable.Press( IPressable.Event e )
	{
		RequestPickup();
		return true;
	}

	[Rpc.Host]
	void RequestPickup()
	{
		var player = CapCombat.PlayerOfCaller( Scene );
		if ( _done || !player.IsValid() || player.Network.Owner != ThrownBy || Kind == CapBombKind.Grenade ) return;
		var mine = Kind == CapBombKind.Mine;
		var weapon = Held( player, mine );
		if ( weapon.IsValid() ) weapon.Charges++;
		else
		{
			// The weapon is gone (its last charge, or death): it comes back with this one
			CapWeapon.Give( player, mine ? "cap/weapons/wraith_grenade.prefab" : "cap/weapons/tac.prefab" );
			if ( Held( player, mine ) is { } given ) given.Charges = 1;
		}
		Remove();
	}

	static CapThrownWeapon Held( Player player, bool mine ) =>
		player.GameObject.Components.GetAll<CapThrownWeapon>( FindMode.EverythingInDescendants ).FirstOrDefault( w => w is CapWraithGrenadeWeapon == mine );

	// ponytail: shooting a TAC (tac_bomb.lua OnTakeDamage) doesn't set it off: scripts can't implement IDamageable.
}

/// <summary>A weapon that throws <see cref="CapBomb"/>s from a small stock of charges.</summary>
public class CapThrownWeapon : CapWeapon
{
	[Property, Sync( SyncFlags.FromHost )] public int Charges { get; set; } = 3;
	[Property] public float ThrowSpeed { get; set; } = 1200f;
	[Property] public float WindUp { get; set; } = 1f;

	public CapThrownWeapon()
	{
		HoldType = "holditem";
		PrimaryAutomatic = false;
		SecondaryAutomatic = false;
	}

	public override bool CanPrimaryAttack() => Charges > 0 && base.CanPrimaryAttack();

	public async Task ThrowLater( CapBombKind kind, bool drop )
	{
		await Task.DelaySeconds( WindUp );
		if ( !IsValid ) return;
		RequestThrow( kind, AimRay, drop );
	}

	[Rpc.Host]
	public void RequestThrow( CapBombKind kind, Ray aim, bool drop )
	{
		if ( !CallerAllowed || Charges <= 0 ) return;
		Charges--;

		var holder = Holder;
		var by = holder.IsValid() ? holder.Network.Owner : Rpc.Caller;
		var baseVelocity = holder.IsValid() && holder.Controller.IsValid() ? holder.Controller.Velocity : Vector3.Zero;
		var right = Rotation.LookAt( aim.Forward ).Right;

		var bomb = drop
			? CapBomb.Spawn( Scene, kind, (holder.IsValid() ? holder.WorldPosition : aim.Position) + aim.Forward.WithZ( 0 ).Normal * 20f + Vector3.Up * 10f, Vector3.Zero, by, this )
			: CapBomb.Spawn( Scene, kind, ClearMuzzle( aim, aim.Position + aim.Forward * 18f + right * 8f ), baseVelocity + aim.Forward * ThrowSpeed, by, this );

		OnThrown( bomb );
	}

	public virtual void OnThrown( CapBomb bomb ) { }

	/// <summary>Host: a bomb from this weapon exploded or was picked up.</summary>
	public virtual void OnBombGone( CapBomb bomb ) { }

	protected override string HudText => string.IsNullOrEmpty( Message ) ? $"{Charges} left" : Message;
}

[Title( "Wraith Grenade" ), Icon( "brightness_high" )]
public sealed class CapWraithGrenadeWeapon : CapThrownWeapon
{
	public CapWraithGrenadeWeapon()
	{
		DisplayName = "Wraith Grenade";
		PrimaryDelay = 1.75f;
		SecondaryDelay = 2.5f;
	}

	public override bool CanSecondaryAttack() => Charges > 0 && NextSecondaryFire <= 0;

	public override void PrimaryAttack()
	{
		SetNextPrimaryFire( PrimaryDelay );
		PlayShot();
		_ = ThrowLater( CapBombKind.Grenade, drop: false );
	}

	public override void SecondaryAttack()
	{
		SetNextSecondaryFire( SecondaryDelay );
		SetNextPrimaryFire( SecondaryDelay );
		PlayShot( second: true );
		_ = ThrowLater( CapBombKind.Mine, drop: true );
	}

	// wraith_grenade.lua: the empty weapon goes
	public override void OnThrown( CapBomb bomb )
	{
		if ( Charges <= 0 ) _ = ConsumeLater( 0.7f );
	}
}

[Title( "TAC" ), Icon( "brightness_high" )]
public sealed class CapTacWeapon : CapThrownWeapon
{
	/// <summary>Kill, stun or smoke. Secondary cycles.</summary>
	[Sync] public CapBombKind Mode { get; set; } = CapBombKind.TacKill;

	[Sync( SyncFlags.FromHost )] public CapBomb Thrown { get; set; }

	public CapTacWeapon()
	{
		DisplayName = "TAC";
		FireSound = "weapons/tac_shoot.wav";
		PrimaryDelay = 2f;
		SecondaryDelay = 0.2f;
	}

	public override bool CanPrimaryAttack() => (Thrown.IsValid() || Charges > 0) && NextPrimaryFire <= 0;

	public override bool CanSecondaryAttack() => NextSecondaryFire <= 0;

	public override void PrimaryAttack()
	{
		SetNextPrimaryFire( PrimaryDelay );
		if ( Thrown.IsValid() ) { RequestTrigger(); return; }
		if ( ViewModel.IsValid() && ViewModel.GetComponent<CapViewModel>() is { } model ) model.Play( "pullpin", false );
		_ = ThrowTac( Mode );
	}

	async Task ThrowTac( CapBombKind mode )
	{
		await ThrowLater( mode, drop: false );
		if ( IsValid ) PlayShot();
	}

	public override void SecondaryAttack()
	{
		SetNextSecondaryFire( SecondaryDelay );
		Mode = Mode switch { CapBombKind.TacKill => CapBombKind.TacStun, CapBombKind.TacStun => CapBombKind.TacSmoke, _ => CapBombKind.TacKill };
	}

	[Rpc.Host]
	void RequestTrigger()
	{
		if ( CallerAllowed && Thrown.IsValid() ) Thrown.Trigger();
	}

	public override void OnThrown( CapBomb bomb ) => Thrown = bomb;

	public override void OnBombGone( CapBomb bomb )
	{
		if ( Thrown != bomb ) return;
		Thrown = null;
		if ( Charges <= 0 ) Consume(); // weapon_sg_tac.lua: the empty weapon goes with its last TAC
	}

	protected override string HudText => $"{(Mode == CapBombKind.TacKill ? "Kill" : Mode == CapBombKind.TacStun ? "Stun" : "Smoke")}  {Charges} left{(Thrown.IsValid() ? "  (primary: trigger)" : "")}";

	public override void DrawCapHud( Vector2 crosshair )
	{
		base.DrawCapHud( crosshair );
		HudDot( crosshair, 5f, Mode == CapBombKind.TacKill ? Color.Red : Mode == CapBombKind.TacStun ? CapFx.Zat : Color.Gray );
	}
}
