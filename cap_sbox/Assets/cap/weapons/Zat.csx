// Port of reference/cap_lua/lua/weapons/weapon_zat.lua (Zat'nik'tel, (C) 2007 aVoN, GPL).
//
// Ported: hitscan beam (8192 u, with a ring of 10 extra traces to forgive near misses, then a 50 u sphere),
// first hit stuns (player: health cut by CAP's formula, armour cut, slowed 4 s; NPC: health halved, dazed 2 s),
// second hit within 15 s kills, third hit disintegrates (ragdolls, and loose props under 110 u),
// 0.4 s charge on a slow shot (aimed when it leaves), no charge on a quick follow-up (< 1 s). It jumps to things within
// 30 u of what it hit, up to six in all, and leaves electric arcs on each of them.
// Shields stop it; a wormhole lets it through, once. What is dissolved turns to energy for 2 s, unless it is held by
// something frozen, too big or by more than 20 others.
// Not ported: ammo.

[Title( "Zat'nik'tel" ), Icon( "bolt" )]
public sealed class CapZatWeapon : CapWeapon
{
	[Property, Group( "Zat" )] public float Range { get; set; } = 8192f;
	/// <summary>A second hit only kills within this distance of the impact (CAP cfg zat.kill_distance).</summary>
	[Property, Group( "Zat" )] public float KillDistance { get; set; } = 100f;
	/// <summary>Props bigger than this survive the third hit (CAP cfg zat.max_size).</summary>
	[Property, Group( "Zat" )] public float MaxDissolveSize { get; set; } = 110f;
	/// <summary>Seconds after which a target forgets it was zatted (CAP: 15).</summary>
	[Property, Group( "Zat" )] public float Memory { get; set; } = 15f;
	[Property, Group( "Zat" )] public float StunSeconds { get; set; } = 4f;

	/// <summary>Its muzzle and its strand, darker than its bolt.</summary>
	static readonly Color Blue = new( 40 / 255f, 142 / 255f, 1f );

	// Host only: what each target has had. 1 = stunned, 2 = killed (next hit dissolves).
	static readonly Dictionary<GameObject, CapZatMark> _zatted = new();

	RealTimeSince _lastShot = 10;

	public CapZatWeapon()
	{
		DisplayName = "Zat'nik'tel";
		FireSound = "zat/zat_shot1.mp3|zat/zat_shot2.mp3";
		HoldType = "pistol";
		PrimaryAutomatic = false;
		UsableByNpcs = true;
		Npc = new NpcUsage { MaxRange = 1400, BurstMin = 1, BurstMax = 1, RestMin = 0.8f, RestMax = 1.2f, SpreadScale = 3 };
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
		if ( !IsValid || !InHand && !HeldByNpc ) return;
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
		FlashMuzzle( muzzle, Blue );
		if ( CapGateShot.Find( Scene, aim.Position, tr.EndPosition ) is { } gate )
		{
			CapFx.BroadcastZatBeam( muzzle, gate.At, false );
			gate.Ripple();
			if ( gate.Lost ) return;
			muzzle = gate.Exit;
			targets = FindTargets( new Ray( gate.Exit, gate.Turn * aim.Forward ), out tr );
		}
		CapFx.BroadcastZatBeam( muzzle, tr.EndPosition, tr.Hit );
		if ( tr.Hit || targets.Count > 0 ) CapFx.BroadcastSound( "zat/zat_hit.mp3", tr.EndPosition, 1f, Game.Random.Float( 0.9f, 1.1f ) );
		if ( targets.Count == 0 )
		{
			if ( tr.Hit ) CapFx.BroadcastZap( null, tr.HitPosition + tr.Normal * 10f, 1f );
			return;
		}

		Spread( targets );
		foreach ( var target in targets )
		{
			// The bigger it is the sooner they are gone (StunEffect)
			CapFx.BroadcastZap( target, target.WorldPosition, 1f / Math.Clamp( target.GetBounds().Size.Length / 200f, 1f, 5f ) );
			Zap( target, tr );
		}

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

	/// <summary>FindNearEnts: it goes on to what is within 30 units of what it hit, from one to the next, up to six.</summary>
	void Spread( List<GameObject> targets )
	{
		for ( var i = 0; i < targets.Count && targets.Count < 6; i++ )
		{
			var box = targets[i].GetBounds();
			if ( box.Size.Length > 240f ) continue;
			foreach ( var near in Scene.FindInPhysics( box.Grow( 30f ) ).Select( x => Target( x ) ).Where( x => x.IsValid() ).Distinct() )
			{
				if ( targets.Count >= 6 ) break;
				if ( near != AimIgnoreRoot && !targets.Contains( near ) ) targets.Add( near );
			}
		}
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
				CapNpcStun.Stun( target, 2f, false );
				if ( newHealth >= 90f ) return;
			}
			_zatted[target] = new CapZatMark { Mode = 1, Since = 0 };
		}
		else if ( (mode == 1 || lowHp) && dist < KillDistance + target.GetBounds().Size.Length )
		{
			if ( damageable is not null )
			{
				var armour = player.IsValid() ? player.Armour : 0;
				CapCombat.Hurt( target, health + armour + 10, DamageOwner, GameObject, tr.HitPosition );
			}
			_zatted[target] = new CapZatMark { Mode = 2, Since = 0 };
		}
		else if ( mode == 2 && !player.IsValid() )
		{
			if ( CanDissolve( target ) )
			{
				foreach ( var part in target.Components.GetAll<Rigidbody>( FindMode.EnabledInSelfAndDescendants ).ToList() ) part.MotionEnabled = false;
				foreach ( var solid in target.Components.GetAll<Collider>( FindMode.EnabledInSelfAndDescendants ).ToList() ) solid.Enabled = false;
				CapDissolve.Broadcast( target );
			}
			_zatted.Remove( target );
		}
	}

	bool CanDissolve( GameObject target )
	{
		var linked = new LinkedGameObjectBuilder();
		linked.AddConnected( target );
		if ( linked.Objects.Count > 20 || !linked.Objects.Contains( target ) ) return false;
		return linked.Objects.All( go => go.Components.Get<Rigidbody>() is { MotionEnabled: true } && go.GetBounds().Size.Length < MaxDissolveSize * 2f );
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

		foreach ( var go in scene.FindInPhysics( new Sphere( position, 60f ) ).Select( x => x.Root ).Where( x => x.Tags.Has( "ragdoll" ) ).Distinct().ToList() )
		{
			CapDissolve.Start( go );
		}
	}

	static void Prune()
	{
		foreach ( var key in _zatted.Keys.Where( k => !k.IsValid() ).ToList() )
			_zatted.Remove( key );
	}
}

/// <summary>Turns something to energy that is eaten away for 2 seconds, then removes it (zat_disintegrate.lua). Built on
/// every machine.</summary>
[Hide]
public sealed class CapDissolve : Component
{
	const float Life = 2f;
	TimeSince _born;
	List<ModelRenderer> _parts = new();

	[Rpc.Broadcast( NetFlags.HostOnly )]
	public static void Broadcast( GameObject go ) => Start( go );

	public static void Start( GameObject go )
	{
		if ( !go.IsValid() || go.Components.Get<CapDissolve>().IsValid() ) return;
		CapFx.Glow( go.GetBounds().Center, CapFx.Zat, go.GetBounds().Size.Length.Clamp( 20f, 300f ), 0.6f );
		var fade = go.Components.Create<CapDissolve>();
		fade.Flags |= ComponentFlags.NotSaved | ComponentFlags.NotNetworked;
	}

	protected override void OnStart()
	{
		_born = 0;
		_parts = Components.GetAll<ModelRenderer>( FindMode.EnabledInSelfAndDescendants ).ToList();
		var energy = Material.Load( "materials/cap/dissolve.vmat" );
		foreach ( var part in _parts )
		{
			part.MaterialOverride = energy;
			part.Attributes.Set( "Gone", 0f );
		}
	}

	protected override void OnUpdate()
	{
		foreach ( var part in _parts ) if ( part.IsValid() ) part.Attributes.Set( "Gone", MathF.Min( _born / Life, 1f ) );
		if ( _born > Life && !IsProxy ) GameObject.Destroy();
	}
}

/// <summary>What the zat did to something last: 1 = stunned, 2 = killed, and when.</summary>
public class CapZatMark
{
	public int Mode;
	public RealTimeSince Since;
}
