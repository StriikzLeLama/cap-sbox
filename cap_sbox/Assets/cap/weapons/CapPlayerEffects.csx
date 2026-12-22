// Per-player status set by CAP weapons: stun (zat, wraith stunner, dexgun, TAC), personal shield, Sodan cloak,
// adrenaline overdose. Ports the bits of energy_pulse_stun.lua, personal_shield.lua, sodan_cloak.lua and
// sg_adrenaline.lua that live outside the SWEPs.
//
// The state lives on its own small host-owned networked object that points at the player, so the host never has
// to add components to a player object owned by a client.
// Not ported: the stun ragdoll (CAP swaps the player for a ragdoll; here the player is just frozen), NoTarget.

/// <summary>CAP status effects of one player. Created on demand by the host through <see cref="For"/>.</summary>
[Title( "CAP Player Effects" ), Icon( "bolt" )]
public sealed class CapPlayerEffects : Component, Component.IDamageable.IEvents
{
	[Sync( SyncFlags.FromHost )] public Player Target { get; set; }

	/// <summary>Frozen in place: the owner's movement input is ignored.</summary>
	[Sync( SyncFlags.FromHost )] public bool Stunned { get; set; }

	/// <summary>Personal shield up: damage drains <see cref="ShieldStrength"/> instead of health.</summary>
	[Sync( SyncFlags.FromHost )] public bool Shielded { get; set; }

	/// <summary>0 to 100, drains while the shield is up and recharges while it's down (personal_shield.lua).</summary>
	[Sync( SyncFlags.FromHost )] public float ShieldStrength { get; set; } = 100f;

	/// <summary>Sodan cloak: hidden from other players.</summary>
	[Sync( SyncFlags.FromHost )] public bool Cloaked { get; set; }

	/// <summary>Taken by a Wraith culling beam: hidden and held at <see cref="HoldAt"/> until released.</summary>
	[Sync( SyncFlags.FromHost )] public bool Harvested { get; set; }
	[Sync( SyncFlags.FromHost )] public Vector3 HoldAt { get; set; }

	TimeUntil _stunEnd;
	TimeUntil _nextCloakHurt;
	TimeUntil _overdoseAt;
	bool _overdosePending;
	TimeSince _tick;

	/// <summary>The effects object of <paramref name="player"/>, created if missing. Host only.</summary>
	public static CapPlayerEffects For( Player player )
	{
		if ( !Networking.IsHost || !player.IsValid() ) return null;

		var fx = Find( player );
		if ( fx.IsValid() ) return fx;

		var go = new GameObject( true, "cap_player_effects" );
		fx = go.Components.Create<CapPlayerEffects>();
		fx.Target = player;
		go.NetworkSpawn();
		return fx;
	}

	/// <summary>The existing effects object of <paramref name="player"/>, or null. Any machine.</summary>
	public static CapPlayerEffects Find( Player player ) =>
		player.IsValid() ? player.Scene.GetAllComponents<CapPlayerEffects>().FirstOrDefault( x => x.Target == player ) : null;

	/// <summary>Freeze the player for <paramref name="seconds"/>. Host only.</summary>
	public static void Stun( Player player, float seconds )
	{
		var fx = For( player );
		if ( fx is null ) return;
		fx.Stunned = true;
		fx._stunEnd = MathF.Max( fx._stunEnd, seconds );
	}

	/// <summary>
	/// sg_adrenaline / sg_medkit heal ladder: under 120 → 120, under 165 → 165, under 200 → 200 and an overdose
	/// check 15 s later (still ≥ 180 kills), 200 or more kills. Host only.
	/// </summary>
	public static void Adrenaline( Player player, GameObject attacker )
	{
		if ( !Networking.IsHost || !player.IsValid() ) return;

		var hp = player.Health;
		if ( hp >= 200 ) { Kill( player, attacker ); return; }

		player.MaxHealth = MathF.Max( player.MaxHealth, 200 );
		if ( hp < 120 ) player.Health = 120f;
		else if ( hp < 165 ) player.Health = 165f;
		else
		{
			player.Health = 200f;
			var fx = For( player );
			fx._overdosePending = true;
			fx._overdoseAt = 15f;
		}
	}

	static void Kill( Player player, GameObject attacker )
	{
		var info = new DamageInfo( player.Health + player.Armour + 1000, attacker, null );
		player.OnDamage( info );
	}

	protected override void OnFixedUpdate()
	{
		if ( IsProxy ) return;

		if ( !Target.IsValid() ) { GameObject.Destroy(); return; }

		if ( Stunned && _stunEnd ) Stunned = false;

		if ( _overdosePending && _overdoseAt )
		{
			_overdosePending = false;
			if ( Target.Health >= 180 ) Kill( Target, Target.GameObject );
		}

		// personal_shield.lua: a 0.1 s timer, -0.2 while up (only below 100), +0.5 while down.
		if ( _tick >= 0.1f )
		{
			_tick = 0;
			if ( Shielded )
			{
				if ( ShieldStrength < 100 ) ShieldStrength -= 0.2f;
				if ( ShieldStrength <= 0 ) { ShieldStrength = 0f; Shielded = false; }
			}
			else ShieldStrength = MathF.Min( 100, ShieldStrength + 0.5f );
		}

		// sodan_cloak.lua: the cloak hurts rand(1,5) every rand(7,20) seconds.
		if ( Cloaked && _nextCloakHurt )
		{
			_nextCloakHurt = Game.Random.Float( 7, 20 );
			CapCombat.Hurt( Target.GameObject, Game.Random.Int( 1, 5 ), Target.GameObject, null, Target.WorldPosition );
		}
	}

	// Renderers this machine hid for the cloak, so only those are shown again.
	readonly List<ModelRenderer> _hidden = new();

	protected override void OnUpdate()
	{
		// The stunned player's own machine stops them walking. Scripts can't implement IPlayerEvents.OnMove (ref).
		// ponytail: zeroes horizontal speed each frame; use OnMove if scripts gain ref interface methods.
		if ( Stunned && Target.IsValid() && !Target.IsProxy && Target.Controller?.Body is { } body )
			body.Velocity = body.Velocity.WithX( 0 ).WithY( 0 );

		// Harvested: the owner keeps the body inside the harvester.
		if ( Harvested && Target.IsValid() && !Target.IsProxy )
		{
			Target.WorldPosition = HoldAt;
			if ( Target.Controller?.Body is { } held ) held.Velocity = Vector3.Zero;
		}

		// Hide a cloaked player from everyone else. ponytail: plain renderer toggle, no shimmer/blur effect.
		var hide = (Cloaked || Harvested) && Target.IsValid() && Target.IsProxy;
		if ( hide && _hidden.Count == 0 )
		{
			// Clothing spawned later stays visible until the next cloak; fine for a placeholder.
			foreach ( var r in Target.GameObject.GetComponentsInChildren<ModelRenderer>() )
			{
				r.Enabled = false;
				_hidden.Add( r );
			}
		}
		else if ( !hide && _hidden.Count > 0 ) Unhide();
	}

	protected override void OnDestroy() => Unhide();

	void Unhide()
	{
		foreach ( var r in _hidden )
			if ( r.IsValid() ) r.Enabled = true;
		_hidden.Clear();
	}


	// Host: the personal shield soaks damage. personal_shield.lua: strength -= damage / 10.
	void Component.IDamageable.IEvents.OnDamaging( Component.IDamageable.DamageEvent e )
	{
		if ( IsProxy || !Shielded || !Target.IsValid() || e.Victim != Target.GameObject ) return;

		ShieldStrength -= e.AcceptedDamage / 10f;
		var at = Target.WorldPosition + Vector3.Up * 40f;
		CapFx.BroadcastSound( "shields/personal_impact.wav", at, Game.Random.Float( 0.7f, 1f ), Game.Random.Float( 0.9f, 1.1f ) );
		if ( ShieldStrength > 0 ) { e.AcceptedDamage = 0; e.Cancelled = true; return; }
		CapFx.BroadcastSound( "shields/personal_deactivate.wav", at, 1f, 1f );

		// What the shield couldn't take goes through (CAP set it to the negative leftover: a bug).
		e.AcceptedDamage = -ShieldStrength * 10f;
		ShieldStrength = 0f;
		Shielded = false;
	}

	void Component.IDamageable.IEvents.OnDied( Component.IDamageable.DeathEvent e )
	{
		if ( IsProxy || !Target.IsValid() || e.Victim != Target.GameObject ) return;
		GameObject.Destroy();
	}
}
