// Port of reference/cap_lua/lua/weapons/weapon_zat.lua (Zat'nik'tel, (C) 2007 aVoN, GPL).
//
// Ported: hitscan beam (8192 u, with a ring of 10 extra traces to forgive near misses, then a 50 u sphere),
// first hit stuns (player: health cut by CAP's formula, armour cut, slowed 4 s; NPC: health halved, dazed 2 s),
// second hit within 15 s kills, third hit disintegrates (ragdolls, and loose props under 110 u),
// 0.4 s charge on a slow shot (aimed when it leaves), no charge on a quick follow-up (< 1 s).
// Not ported: shots through stargates and shields, the tesla/disintegration particles (placeholders),
// constrained-contraption checks before dissolving, ammo.

[Title( "Zat'nik'tel" ), Icon( "bolt" )]
public sealed class ZatWeapon : CapWeapon
{
	[Property, Group( "Zat" )] public float Range { get; set; } = 8192f;
	/// <summary>A second hit only kills within this distance of the impact (CAP cfg zat.kill_distance).</summary>
	[Property, Group( "Zat" )] public float KillDistance { get; set; } = 100f;
	/// <summary>Props bigger than this survive the third hit (CAP cfg zat.max_size).</summary>
	[Property, Group( "Zat" )] public float MaxDissolveSize { get; set; } = 110f;
	/// <summary>Seconds after which a target forgets it was zatted (CAP: 15).</summary>
	[Property, Group( "Zat" )] public float Memory { get; set; } = 15f;
	[Property, Group( "Zat" )] public float StunSeconds { get; set; } = 4f;

	// Host only: what each target has had. 1 = stunned, 2 = killed (next hit dissolves).
	static readonly Dictionary<GameObject, ZatMark> _zatted = new();

	RealTimeSince _lastShot = 10;

	public ZatWeapon()
	{
		DisplayName = "Zat'nik'tel";
		FireSound = "zat/zat_shot1.mp3|zat/zat_shot2.mp3";
		HoldType = "pistol";
		PrimaryAutomatic = false;
	}

	public override bool CanSecondaryAttack() => false;

	public override void PrimaryAttack()
	{
		// weapon_zat.lua: a shot right after another (< 1 s) fires at once, otherwise the zat charges 0.4 s; its sound
		// starts at the click, the bolt leaves after it.
		var quick = _lastShot < 1f;
		_lastShot = quick ? 0.3f : 0f;
		var charge = quick ? 0f : 0.4f;
		SetNextPrimaryFire( 0.4f + charge );
		PlayShot();
		RequestSound( quick );
		_ = Shoot( charge );
	}

	async Task Shoot( float charge )
	{
		if ( charge > 0 ) await Task.DelaySeconds( charge );
		if ( !IsValid || !InHand ) return;
		KickView();
		RequestShot( AimRay, MuzzlePosition( AimRay ) );
	}

	[Rpc.Host]
	void RequestSound( bool quick )
	{
		if ( CallerAllowed ) CapFx.BroadcastSound( quick ? "zat/zat_shot2.mp3" : "zat/zat_shot1.mp3", WorldPosition, 1f, Game.Random.Float( 0.96f, 1.02f ) );
	}

	protected override void OnHolstered()
	{
		base.OnHolstered();
		if ( !IsProxy ) CapFx.Sound( "zat/zat_holster.mp3", WorldPosition, 0.8f );
	}

	[Rpc.Host]
	void RequestShot( Ray aim, Vector3 muzzle )
	{
		if ( !CallerAllowed ) return;

		var targets = FindTargets( aim, out var tr );
		CapFx.BroadcastGlow( muzzle, CapFx.Zat, 10f, 0.1f );
		CapFx.BroadcastZatBeam( muzzle, tr.EndPosition, tr.Hit );
		if ( tr.Hit && targets.Count == 0 ) CapFx.BroadcastEnergyImpact( tr.HitPosition + tr.Normal * 2f, tr.Normal, CapFx.Zat, 0.6f );
		else if ( tr.Hit ) CapFx.BroadcastGlow( tr.HitPosition + tr.Normal * 5f, CapFx.Zat, 25f, 0.4f );
		if ( targets.Count > 0 ) CapFx.BroadcastSound( "zat/zat_hit.mp3", tr.EndPosition, 1f, 1f );

		foreach ( var target in targets )
			Zap( target, tr );

		Prune();
	}

	List<GameObject> FindTargets( Ray aim, out SceneTraceResult tr )
	{
		tr = ShotRay( aim, Range, 10 );
		var targets = new List<GameObject>();

		if ( Target( tr.GameObject ) is { } direct )
		{
			targets.Add( direct );
			return targets;
		}

		if ( !tr.Hit && tr.EndPosition.Distance( aim.Position ) < Range - 1f ) return targets; // a shield took it

		// Missed: try a ring of 10 traces 10 u around the aim to catch near misses.
		var rot = Rotation.LookAt( aim.Forward );
		for ( var i = 1; i <= 10; i++ )
		{
			var rad = MathX.DegreeToRadian( i * 36 );
			var offset = rot * new Vector3( 0, MathF.Cos( rad ), MathF.Sin( rad ) ) * 10f;
			var ring = TraceRay( new Ray( aim.Position + offset, aim.Forward ), Range );
			if ( Target( ring.GameObject ) is { } near )
			{
				targets.Add( near );
				tr = ring;
				return targets;
			}
		}

		// Still nothing: anything physical within 50 u of the impact.
		if ( tr.Hit )
		{
			targets.AddRange( Scene.FindInPhysics( new Sphere( tr.HitPosition, 50f ) )
				.Select( x => Target( x ) )
				.Where( x => x is not null && x != AimIgnoreRoot )
				.Distinct() );
		}

		return targets;
	}

	/// <summary>The thing a hit object counts as: its player, damageable, rigidbody or ragdoll root, or null.</summary>
	static GameObject Target( GameObject go )
	{
		if ( !go.IsValid() ) return null;
		if ( CapCombat.PlayerOf( go ) is { } player ) return player.GameObject;
		if ( CapCombat.DamageableOf( go ) is Component d ) return d.GameObject;
		if ( go.Root.Tags.Has( "ragdoll" ) ) return go.Root;
		if ( go.Components.GetInAncestorsOrSelf<Rigidbody>() is { } rb ) return rb.GameObject;
		return null;
	}

	void Zap( GameObject target, SceneTraceResult tr )
	{
		var mode = _zatted.TryGetValue( target, out var s ) && s.Since < Memory ? s.Mode : 0;
		var player = target.GetComponent<Player>();
		var damageable = CapCombat.DamageableOf( target );
		var health = damageable?.Health ?? 0;
		var lowHp = damageable is not null && health > 0 && health < 20;
		var dist = target.WorldPosition.Distance( tr.HitPosition );

		// Ragdolls are local on every peer and were killed by the previous hit: dissolve them everywhere.
		if ( target.Tags.Has( "ragdoll" ) )
		{
			DissolveRagdolls( tr.HitPosition );
			return;
		}

		if ( target.Components.GetInAncestorsOrSelf<Rigidbody>() is { } body && body.MotionEnabled )
			body.ApplyImpulseAt( tr.HitPosition, (tr.Direction * 0.7f + Vector3.Random * 0.3f) * MathF.Min( body.Mass, 500f ) * 100f );

		if ( CapCombat.IsUntouchable( player ) ) return;

		if ( mode == 0 && !lowHp )
		{
			// The mark is only left on what is weak enough: a tougher one takes more hits to die.
			if ( player.IsValid() )
			{
				StunPlayer( player );
				if ( player.Health >= 150f ) return;
			}
			else if ( CapCombat.IsLiving( damageable as Component ) && health > 1 )
			{
				// weapon_zat.lua: an NPC drops to clamp(health/2 ± 20, 1, health); never killed by the first hit.
				var newHealth = Math.Clamp( health / 2f + Game.Random.Float( -20, 20 ), 1f, health );
				CapCombat.Hurt( target, health - newHealth, DamageOwner, GameObject, tr.HitPosition );
				CapNpcStun.Stun( target, 2f );
				if ( newHealth >= 90f ) return;
			}
			_zatted[target] = new ZatMark { Mode = 1, Since = 0 };
		}
		else if ( (mode == 1 || lowHp) && dist < KillDistance + target.GetBounds().Size.Length )
		{
			if ( damageable is not null )
			{
				var armour = player.IsValid() ? player.Armour : 0;
				CapCombat.Hurt( target, health + armour + 10, DamageOwner, GameObject, tr.HitPosition );
			}
			_zatted[target] = new ZatMark { Mode = 2, Since = 0 };
		}
		else if ( mode == 2 && !player.IsValid() )
		{
			var size = target.GetBounds().Size.Length;
			if ( target.Components.Get<Rigidbody>() is { MotionEnabled: true } && size < MaxDissolveSize * 2f )
			{
				CapFx.BroadcastGlow( target.WorldPosition, CapFx.Zat, size, 0.6f );
				target.Destroy();
			}
			_zatted.Remove( target );
		}
	}

	void StunPlayer( Player p )
	{
		// weapon_zat.lua: health - health / (1.3 * clamp(armour/100, 1, 5)) ± 20, at least 10; armour - armour/3 ± 20.
		var health = p.Health;
		var armour = p.Armour;
		p.Health = Math.Clamp( health - health / (1.3f * Math.Clamp( armour / 100f, 1f, 5f )) + Game.Random.Float( -20, 20 ), MathF.Min( 10, health ), health );
		p.Armour = Math.Clamp( armour - armour / 3f + Game.Random.Float( -20, 20 ), 0, armour );
		CapPlayerEffects.Slow( p, StunSeconds );
	}

	[Rpc.Broadcast( NetFlags.HostOnly )]
	static void DissolveRagdolls( Vector3 position )
	{
		var scene = Game.ActiveScene;
		if ( !scene.IsValid() ) return;

		// ponytail: instant removal with a flash; CAP fades the body out over 2 s.
		foreach ( var go in scene.FindInPhysics( new Sphere( position, 60f ) ).Select( x => x.Root ).Where( x => x.Tags.Has( "ragdoll" ) ).Distinct().ToList() )
		{
			CapFx.Glow( go.WorldPosition, CapFx.Zat, 60f, 0.6f );
			go.Destroy();
		}
	}

	static void Prune()
	{
		foreach ( var key in _zatted.Keys.Where( k => !k.IsValid() ).ToList() )
			_zatted.Remove( key );
	}
}

/// <summary>What the zat did to something last: 1 = stunned, 2 = killed, and when.</summary>
public class ZatMark
{
	public int Mode;
	public RealTimeSince Since;
}
