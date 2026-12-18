// Thrown CAP devices. Ports of reference/cap_lua/lua/weapons/:
//   wraith_grenade.lua + entities/wraiths_grenade.lua
//       3 charges. Primary throws a grenade (1200 u/s, 1 s wind-up) that explodes after 3-6 s (300 dmg, r 200).
//       Secondary drops a mine that arms after 1 s and explodes when a player or NPC other than the owner comes
//       within 200. The owner gets a charge back by pressing Use on an unexploded mine.
//   weapon_sg_tac.lua + entities/tac_bomb.lua
//       3 charges, secondary cycles Kill / Stun / Smoke, primary throws; primary again triggers the thrown TAC.
//       Kill: shoots up to 5 targets within 800 every 0.5 s (200 dmg), 50 shots, then explodes (200 dmg, r 200).
//       Stun: 3 s later stuns everyone within 800 for 10 s. Smoke: placeholder smoke puffs.
//       Use on a TAC gives the charge back.
// Not ported: CAP's models, sounds and particles (placeholder spheres), the tracer effect, the TAC flash blind.

public enum CapBombKind { Grenade, Mine, TacKill, TacStun, TacSmoke }

/// <summary>A thrown or dropped CAP explosive. Host-simulated, built in code.</summary>
[Title( "CAP Bomb" ), Icon( "brightness_high" )]
public sealed class CapBomb : Component, Component.IPressable, Component.IDamageable
{
	[Sync( SyncFlags.FromHost )] public CapBombKind Kind { get; set; }

	// Host only.
	public GameObject Thrower { get; set; }
	public CapThrownWeapon Weapon { get; set; }
	TimeSince _alive;
	TimeUntil _fuse;
	TimeSince _lastShot;
	int _shots;
	bool _done;

	public const float BlastRadius = 200f;
	public float BlastDamage => Kind is CapBombKind.Grenade or CapBombKind.Mine ? 300f : 200f;

	public static CapBomb Spawn( Scene scene, CapBombKind kind, Vector3 position, Vector3 velocity, GameObject thrower, CapThrownWeapon weapon )
	{
		if ( !Networking.IsHost ) return null;

		var go = scene.CreateObject();
		go.Name = $"cap_{kind.ToString().ToLowerInvariant()}";
		go.WorldPosition = position;
		go.Tags.Add( "removable" );

		// ponytail: placeholder sphere; the wraith grenade / TAC models come from the assets session.
		go.WorldScale = 0.2f;
		var mr = go.Components.Create<ModelRenderer>();
		mr.Model = Model.Sphere;
		mr.Tint = kind is CapBombKind.Grenade or CapBombKind.Mine ? new Color( 0.3f, 0.5f, 0.3f ) : new Color( 0.3f, 0.3f, 0.35f );
		go.Components.Create<SphereCollider>().Radius = 25f;
		var body = go.Components.Create<Rigidbody>();

		var bomb = go.Components.Create<CapBomb>();
		bomb.Kind = kind;
		bomb.Thrower = thrower;
		bomb.Weapon = weapon;
		bomb._fuse = kind == CapBombKind.Grenade ? Game.Random.Float( 3, 6 ) : kind == CapBombKind.TacStun ? 3f : 0f;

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
				foreach ( var v in Victims( 800f ).Take( 5 ) ) Shoot( v );
				if ( ++_shots >= 50 ) Explode();
				break;

			case CapBombKind.TacStun:
				if ( !_fuse ) break;
				foreach ( var v in Victims( 800f ) )
					if ( v.GetComponent<Player>() is { } p ) CapPlayerEffects.Stun( p, EnergyPulse.StunSeconds );
				CapFx.BroadcastGlow( WorldPosition, Color.White, 120f, 0.4f );
				Remove();
				break;

			case CapBombKind.TacSmoke:
				if ( _alive < 1f ) break;
				// ponytail: grey glows instead of tac_smoke particles.
				for ( var i = 0; i < 6; i++ )
					CapFx.BroadcastGlow( WorldPosition + Vector3.Random.WithZ( 0 ) * 80f + Vector3.Up * 40f, Color.Gray, 160f, 15f );
				Remove();
				break;
		}
	}

	/// <summary>Players and NPCs other than the thrower within <paramref name="radius"/>, nearest first.</summary>
	IEnumerable<GameObject> Victims( float radius ) =>
		Scene.FindInPhysics( new Sphere( WorldPosition, radius ) )
			.Select( x => CapCombat.DamageableOf( x ) as Component )
			.Where( x => x.IsValid() && x.GameObject != GameObject && x.GameObject != Thrower && (x is Player || x.Tags.Has( "npc" )) )
			.Select( x => x.GameObject )
			.Distinct()
			.OrderBy( x => x.WorldPosition.DistanceSquared( WorldPosition ) );

	void Shoot( GameObject target )
	{
		var from = WorldPosition + Vector3.Up * 10f;
		var to = target.GetBounds().Center;
		var tr = Scene.Trace.Ray( from, to ).IgnoreGameObjectHierarchy( GameObject ).WithoutTags( "trigger", "playercontroller" ).UseHitboxes().Run();
		if ( tr.GameObject.IsValid() && CapCombat.DamageableOf( tr.GameObject ) is Component hit && hit.GameObject == target )
			CapCombat.Hurt( target, 200f, Thrower, GameObject, tr.HitPosition );
		CapFx.BroadcastBeam( from, tr.EndPosition, CapFx.Zat, 1.5f );
	}

	/// <summary>Primary on the TAC weapon with a TAC out: the kill/stun TAC explodes, the smoke TAC smokes.</summary>
	public void Trigger()
	{
		if ( Kind == CapBombKind.TacSmoke ) _alive = 1f;
		else Explode();
	}

	public void Explode()
	{
		if ( _done ) return;
		CapCombat.Blast( Scene, WorldPosition + Vector3.Up * 4f, BlastRadius, BlastDamage, Thrower, GameObject );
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
		RequestPickup( e.Source?.GetComponentInParent<Player>() );
		return true;
	}

	[Rpc.Host]
	void RequestPickup( Player player )
	{
		if ( _done || !player.IsValid() || player.GameObject != Thrower || Kind == CapBombKind.Grenade ) return;
		if ( Weapon.IsValid() ) Weapon.Charges++;
		Remove();
	}

	// Shooting a TAC sets it off (tac_bomb.lua OnTakeDamage).
	float Component.IDamageable.Health { get => 1; set { } }
	void Component.IDamageable.OnDamage( in DamageInfo damage )
	{
		if ( Networking.IsHost && Kind is CapBombKind.TacKill or CapBombKind.TacStun ) Explode();
	}
}

/// <summary>A weapon that throws <see cref="CapBomb"/>s from a small stock of charges.</summary>
public abstract class CapThrownWeapon : CapWeapon
{
	[Property, Sync( SyncFlags.FromHost )] public int Charges { get; set; } = 3;
	[Property] public float ThrowSpeed { get; set; } = 1200f;
	[Property] public float WindUp { get; set; } = 1f;

	protected CapThrownWeapon()
	{
		HoldType = "holditem";
		PrimaryAutomatic = false;
		SecondaryAutomatic = false;
	}

	public override bool CanPrimaryAttack() => Charges > 0 && base.CanPrimaryAttack();

	protected async Task ThrowLater( CapBombKind kind, bool drop )
	{
		await Task.DelaySeconds( WindUp );
		if ( !IsValid ) return;
		RequestThrow( kind, AimRay, drop );
	}

	[Rpc.Host]
	void RequestThrow( CapBombKind kind, Ray aim, bool drop )
	{
		if ( !CallerAllowed || Charges <= 0 ) return;
		Charges--;

		var holder = Holder;
		var baseVelocity = holder.IsValid() && holder.Controller.IsValid() ? holder.Controller.Velocity : Vector3.Zero;
		var right = Rotation.LookAt( aim.Forward ).Right;

		var bomb = drop
			? CapBomb.Spawn( Scene, kind, (holder.IsValid() ? holder.WorldPosition : aim.Position) + aim.Forward.WithZ( 0 ).Normal * 20f + Vector3.Up * 10f, Vector3.Zero, DamageOwner, this )
			: CapBomb.Spawn( Scene, kind, aim.Position + aim.Forward * 18f + right * 8f, baseVelocity + aim.Forward * ThrowSpeed, DamageOwner, this );

		OnThrown( bomb );
	}

	protected virtual void OnThrown( CapBomb bomb ) { }

	/// <summary>Host: a bomb from this weapon exploded or was picked up.</summary>
	public virtual void OnBombGone( CapBomb bomb ) { }
}

[Title( "Wraith Grenade" ), Icon( "brightness_high" )]
public sealed class WraithGrenadeWeapon : CapThrownWeapon
{
	public WraithGrenadeWeapon()
	{
		DisplayName = "Wraith Grenade";
		PrimaryDelay = 1.75f;
		SecondaryDelay = 2.5f;
	}

	public override bool CanSecondaryAttack() => Charges > 0 && NextSecondaryFire <= 0;

	public override void PrimaryAttack()
	{
		SetNextPrimaryFire( PrimaryDelay );
		_ = ThrowLater( CapBombKind.Grenade, drop: false );
	}

	public override void SecondaryAttack()
	{
		SetNextSecondaryFire( SecondaryDelay );
		SetNextPrimaryFire( SecondaryDelay );
		_ = ThrowLater( CapBombKind.Mine, drop: true );
	}
}

[Title( "TAC" ), Icon( "brightness_high" )]
public sealed class TacWeapon : CapThrownWeapon
{
	/// <summary>Kill, stun or smoke. Secondary cycles.</summary>
	[Sync] public CapBombKind Mode { get; set; } = CapBombKind.TacKill;

	[Sync( SyncFlags.FromHost )] public CapBomb Thrown { get; set; }

	public TacWeapon()
	{
		DisplayName = "TAC";
		PrimaryDelay = 2f;
		SecondaryDelay = 0.2f;
	}

	public override bool CanPrimaryAttack() => (Thrown.IsValid() || Charges > 0) && NextPrimaryFire <= 0;

	public override bool CanSecondaryAttack() => NextSecondaryFire <= 0;

	public override void PrimaryAttack()
	{
		SetNextPrimaryFire( PrimaryDelay );
		if ( Thrown.IsValid() ) RequestTrigger();
		else _ = ThrowLater( Mode, drop: false );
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

	protected override void OnThrown( CapBomb bomb ) => Thrown = bomb;

	public override void OnBombGone( CapBomb bomb )
	{
		if ( Thrown == bomb ) Thrown = null;
	}

	public override void DrawCrosshair( Painter painter, Vector2 center )
	{
		using var scope = painter.Scope();
		painter.Fill = Mode switch { CapBombKind.TacKill => Color.Red, CapBombKind.TacStun => CapFx.Zat, _ => Color.Gray };
		painter.Circle( center, 4f );
	}
}
