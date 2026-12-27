// Per-player status set by CAP weapons: stun (zat, wraith stunner, dexgun, TAC), personal shield, Sodan cloak,
// adrenaline overdose. Ports the bits of energy_pulse_stun.lua, personal_shield.lua, sodan_cloak.lua and
// sg_adrenaline.lua that live outside the SWEPs.
//
// The state lives on its own small host-owned networked object that points at the player, so the host never has
// to add components to a player object owned by a client.
// Not ported: the stun ragdoll (CAP swaps the player for a ragdoll; here the player is just frozen).

/// <summary>CAP status effects of one player. Created on demand by the host through <see cref="For"/>.</summary>
[Title( "CAP Player Effects" ), Icon( "bolt" )]
public sealed class CapPlayerEffects : Component, Component.IDamageable.IEvents
{
	[Sync( SyncFlags.FromHost )] public Player Target { get; set; }

	/// <summary>Frozen in place: the owner's movement input is ignored.</summary>
	[Sync( SyncFlags.FromHost )] public bool Stunned { get; set; }

	/// <summary>Slowed to a walk without sprinting (weapon_zat.lua: 150 u/s for 4 s).</summary>
	[Sync( SyncFlags.FromHost )] public bool Slowed { get; set; }

	/// <summary>Run and jump speed multipliers of what the player wears (Atanik armband, Wraith hand).</summary>
	[Sync( SyncFlags.FromHost )] public float SpeedBoost { get; set; } = 1f;
	[Sync( SyncFlags.FromHost )] public float JumpBoost { get; set; } = 1f;

	/// <summary>Personal shield up: damage drains <see cref="ShieldStrength"/> instead of health.</summary>
	[Sync( SyncFlags.FromHost )] public bool Shielded { get; set; }

	/// <summary>0 to 100, drains while the shield is up and recharges while it's down (personal_shield.lua).</summary>
	[Sync( SyncFlags.FromHost )] public float ShieldStrength { get; set; } = 100f;

	/// <summary>Sodan cloak: hidden from other players.</summary>
	[Sync( SyncFlags.FromHost )] public bool Cloaked { get; set; }

	/// <summary>Under the cloak of Arthur's mantle, until they use it again: it neither hurts nor clouds their sight.</summary>
	[Sync( SyncFlags.FromHost )] public bool Mantled { get; set; }

	/// <summary>Taken by a Wraith culling beam: hidden and held at <see cref="HoldAt"/> until released.</summary>
	[Sync( SyncFlags.FromHost )] public bool Harvested { get; set; }
	[Sync( SyncFlags.FromHost )] public Vector3 HoldAt { get; set; }

	TimeUntil _stunEnd;
	TimeUntil _slowEnd;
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

	/// <summary>Freeze the player for <paramref name="seconds"/>, unless nothing may hurt them. Host only.</summary>
	public static void Stun( Player player, float seconds )
	{
		if ( CapCombat.IsUntouchable( player ) || For( player ) is not { } fx ) return;
		fx._stunEnd = fx.Stunned ? MathF.Max( fx._stunEnd, seconds ) : seconds;
		fx.Stunned = true;
	}

	/// <summary>Slow the player for <paramref name="seconds"/>, unless nothing may hurt them. Host only.</summary>
	public static void Slow( Player player, float seconds )
	{
		if ( CapCombat.IsUntouchable( player ) || For( player ) is not { } fx ) return;
		fx.Slowed = true;
		fx._slowEnd = seconds;
	}

	/// <summary>Freezes a player or an NPC for <paramref name="seconds"/>. Host only.</summary>
	public static void StunAny( GameObject go, float seconds )
	{
		if ( CapCombat.PlayerOf( go ) is { } player ) Stun( player, seconds );
		else CapNpcStun.Stun( go, seconds );
	}

	/// <summary>tac_bomb.lua FlashStun: the stunned player's screen flashes white for a quarter of a second. Host.</summary>
	[Rpc.Broadcast( NetFlags.HostOnly )]
	public void FlashStun()
	{
		if ( Target.IsValid() && !Target.IsProxy ) CapScreenFlash.White( 0.25f );
	}

	/// <summary>
	/// Host: seven seconds in a wormhole that leads nowhere, then back out of the same gate; there is no way back if it
	/// has closed meanwhile (event_horizon DoSecret).
	/// </summary>
	public async Task GoElsewhere( CapStargate gate )
	{
		if ( Harvested ) return;
		HoldAt = Target.WorldPosition;
		Harvested = true;
		Stun( Target, CapElsewhereTrip.Seconds );
		await Task.DelaySeconds( CapElsewhereTrip.Seconds );
		Harvested = false;
		await Task.DelaySeconds( 0.15f ); // until the traveller's machine lets go of them too
		if ( !Target.IsValid() ) return;
		var back = gate.IsValid() && gate.LeadsNowhere && gate.State == CapGateState.Open;
		ReturnFromElsewhere( back ? gate : null );
		if ( !back && !CapCombat.IsUntouchable( Target ) ) CapCombat.Hurt( Target.GameObject, 10000f, null, null, Target.WorldPosition );
	}

	[Rpc.Broadcast( NetFlags.HostOnly )]
	void ReturnFromElsewhere( CapStargate gate )
	{
		if ( !Target.IsValid() || Target.IsProxy ) return;
		CapElsewhereTrip.End( Scene );
		if ( !gate.IsValid() ) return;
		CapEventHorizon.Travel( Target.GameObject, gate, gate );
		CapElsewhereLook.Toggle( Scene );
	}

	/// <summary>Raises or drops the Sodan cloak. Host only.</summary>
	public void SetCloak( bool on )
	{
		if ( Cloaked == on ) return;
		Cloaked = on;
		_nextCloakHurt = Game.Random.Float( 7, 20 );
		CapFx.BroadcastSound( on ? "tech/sodan_cloak_on.mp3" : "tech/sodan_cloak_off.mp3", Target.WorldPosition, 1f, Game.Random.Float( 0.97f, 1.03f ) );
		CapFx.BroadcastVeil( Target.GameObject );
	}

	/// <summary>Raises or drops the personal shield. Host only.</summary>
	public void SetShield( bool on )
	{
		if ( Shielded == on ) return;
		Shielded = on;
		CapFx.BroadcastSound( on ? "shields/personal_activate.wav" : "shields/personal_deactivate.wav", Target.WorldPosition, 1f, Game.Random.Float( 0.97f, 1.03f ) );
		CapFx.BroadcastBubble( Target.GameObject, on ? 1 : -1 );
	}

	bool Carries( Func<Component, bool> what ) => Target.GameObject.Components.GetAll<CapWeapon>( FindMode.EverythingInDescendants ).Any( w => what( w ) );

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
		if ( Slowed && _slowEnd ) Slowed = false;

		if ( _overdosePending && _overdoseAt )
		{
			_overdosePending = false;
			if ( Target.Health >= 180 ) Kill( Target, Target.GameObject );
		}

		// personal_shield.lua: a 0.1 s timer, -0.2 while up (only below 100), +0.5 while down.
		if ( _tick >= 0.1f )
		{
			_tick = 0;
			// Both go off with the device: dropped, or taken away
			if ( Shielded && !Carries( w => w is CapPersonalShieldWeapon ) ) SetShield( false );
			if ( Cloaked && !Carries( w => w is CapSodanCloakWeapon ) ) SetCloak( false );
			if ( Shielded )
			{
				if ( ShieldStrength < 100 ) ShieldStrength -= 0.2f;
				if ( ShieldStrength <= 0 ) { ShieldStrength = 0f; SetShield( false ); }
			}
			else ShieldStrength = MathF.Min( 100, ShieldStrength + 0.5f );
		}

		if ( Unseen != _unnoticed || _unnoticed && _sinceNoticed > 0.1f ) Conceal();

		// sodan_cloak.lua: the cloak hurts rand(1,5) every rand(7,20) seconds.
		if ( Cloaked && _nextCloakHurt )
		{
			_nextCloakHurt = Game.Random.Float( 7, 20 );
			CapCombat.Hurt( Target.GameObject, Game.Random.Int( 1, 5 ), Target.GameObject, null, Target.WorldPosition );
		}
	}

	// ---- Not seen by the game's characters (CAP: SetNoTarget) -------------------------------------

	/// <summary>The priority of the relationship that makes a character overlook this player, to know it from others.</summary>
	const int Overlooked = 999;

	bool _unnoticed;
	TimeSince _sinceNoticed;
	TimeUntil _hiddenFor;
	CapCloak _field;

	/// <summary>Host: what they are in hides them, a cloaked ship or a cloaking <paramref name="field"/>. It lasts half a
	/// second: to be called again for as long as it does.</summary>
	public static void Hide( Player player, CapCloak field = null )
	{
		if ( For( player ) is not { } fx ) return;
		fx._hiddenFor = 0.5f;
		fx._field = field;
	}

	bool Unseen => Mantled || Cloaked || !_hiddenFor;

	/// <summary>Host: out of phase with the world, by Arthur's mantle or in a phase shifting field: energy pulses fly
	/// through them (CAP: COLLISION_GROUP_WORLD).</summary>
	public bool OutOfPhase => Mantled || !_hiddenFor && _field.IsValid() && _field.PhaseShifting;

	void Conceal()
	{
		_sinceNoticed = 0;
		_unnoticed = Unseen;
		// Whoever walks into a cloaking field finds the people in it, unless those are out of phase
		var field = Mantled || Cloaked || OutOfPhase ? null : _field;
		foreach ( var npc in Scene.GetAllComponents<Sandbox.Npcs.BaseNpc>() )
		{
			var overlooks = npc.GetRelationship( Target.GameObject ).Priority == Overlooked;
			if ( _unnoticed && !(field.IsValid() && field.InField( npc.WorldPosition )) )
			{
				if ( !overlooks ) npc.SetRelationship( Target.GameObject, Sandbox.Npcs.Disposition.Neutral, Overlooked );
			}
			else if ( overlooks ) npc.ClearRelationship( Target.GameObject );
		}
	}

	// Host: a character turns on whoever hurts it, seen or not (BaseCombatNpc, just before this)
	void Component.IDamageable.IEvents.OnDamaged( Component.IDamageable.DamageEvent e )
	{
		if ( !IsProxy && _unnoticed && Target.IsValid() && e.Instigator == Target.GameObject ) Conceal();
	}

	// Renderers this machine hid for the cloak, so only those are shown again.
	readonly List<ModelRenderer> _hidden = new();

	// The owner's own speeds while they are changed.
	bool _speedsChanged;
	float _walk, _run, _ducked, _jump;

	/// <summary>Owner's machine: stunned players stay put, slowed ones walk, boosted ones run and jump further.</summary>
	void ApplySpeeds( PlayerController c )
	{
		if ( !Stunned && !Slowed && SpeedBoost == 1f && JumpBoost == 1f ) { RestoreSpeeds(); return; }
		if ( !_speedsChanged )
		{
			_speedsChanged = true;
			_walk = c.WalkSpeed;
			_run = c.RunSpeed;
			_ducked = c.DuckedSpeed;
			_jump = c.JumpSpeed;
		}
		c.WalkSpeed = Stunned ? 0f : _walk * (Slowed ? 0.6f : 1f);
		c.RunSpeed = Stunned ? 0f : Slowed ? _walk * 0.6f : _run * SpeedBoost;
		c.DuckedSpeed = Stunned ? 0f : _ducked;
		c.JumpSpeed = Stunned ? 0f : _jump * JumpBoost;
	}

	void RestoreSpeeds()
	{
		if ( !_speedsChanged ) return;
		_speedsChanged = false;
		if ( !Target.IsValid() || Target.Controller is not { } c ) return;
		c.WalkSpeed = _walk;
		c.RunSpeed = _run;
		c.DuckedSpeed = _ducked;
		c.JumpSpeed = _jump;
	}

	protected override void OnUpdate()
	{
		if ( Target.IsValid() && !Target.IsProxy && Target.Controller is { } me )
		{
			ApplySpeeds( me );
			if ( Stunned )
			{
				if ( me.Body is { } body ) body.Velocity = body.Velocity.WithX( 0 ).WithY( 0 );
				Target.GetComponent<PlayerInventory>()?.ActiveWeapon?.SetNextFire( 0.25f );
			}
			CapScreenTint.Show( Scene, Cloaked );
		}

		// Harvested: the owner keeps the body inside the harvester.
		if ( Harvested && Target.IsValid() && !Target.IsProxy )
		{
			Target.WorldPosition = HoldAt;
			if ( Target.Controller?.Body is { } held ) held.Velocity = Vector3.Zero;
		}

		// Hide a cloaked player from everyone else, with what they hold (looked for every frame: weapons change).
		var hide = Target.IsValid() && Target.IsProxy && (Harvested || !Seen());
		if ( hide )
		{
			foreach ( var r in Target.GameObject.GetComponentsInChildren<ModelRenderer>() )
			{
				r.Enabled = false;
				_hidden.Add( r );
			}
		}
		else if ( _hidden.Count > 0 ) Unhide();
	}

	protected override void OnDestroy()
	{
		Unhide();
		RestoreSpeeds();
		if ( Target.IsValid() && !Target.IsProxy ) CapScreenTint.Show( Scene, false );
	}

	/// <summary>Each cloak hides from whoever isn't under the same one (arthur_mantle/cl_init.lua PrePlayerDraw).</summary>
	bool Seen()
	{
		if ( !Cloaked && !Mantled ) return true;
		var me = Scene.GetAllComponents<CapPlayerEffects>().FirstOrDefault( x => x.Target.IsValid() && !x.Target.IsProxy );
		return (!Cloaked || me is { Cloaked: true }) && (!Mantled || me is { Mantled: true });
	}

	void Unhide()
	{
		foreach ( var r in _hidden )
			if ( r.IsValid() ) r.Enabled = true;
		_hidden.Clear();
	}


	TimeSince _shown = 1f;

	// Host: the personal shield soaks damage. personal_shield.lua: strength -= damage / 10.
	void Component.IDamageable.IEvents.OnDamaging( Component.IDamageable.DamageEvent e )
	{
		if ( IsProxy || !Shielded || e.Cancelled || !Target.IsValid() || e.Victim != Target.GameObject ) return;

		ShieldStrength -= e.AcceptedDamage / 10f;
		var at = Target.WorldPosition + Vector3.Up * 40f;
		CapFx.BroadcastSound( "shields/personal_impact.wav", at, Game.Random.Float( 0.7f, 1f ), Game.Random.Float( 0.9f, 1.1f ) );
		if ( _shown > 0.15f )
		{
			_shown = 0;
			CapFx.BroadcastBubble( Target.GameObject, 0 );
			var way = e.DamageInfo.Position.IsNearZeroLength ? Vector3.Up : (e.DamageInfo.Position - at).Normal;
			CapFx.BroadcastRipple( at + way * new Vector3( 32f, 32f, 60f ), way, Vector3.Zero, new Vector2( 10f, 10f ), new Vector2( 60f, 60f ), 0.5f, 0.2f, Target.GameObject );
		}
		if ( ShieldStrength > 0 ) { e.AcceptedDamage = 0; e.Cancelled = true; return; }

		// What the shield couldn't take goes through (CAP set it to the negative leftover: a bug).
		e.AcceptedDamage = -ShieldStrength * 10f;
		ShieldStrength = 0f;
		SetShield( false );
	}

	void Component.IDamageable.IEvents.OnDied( Component.IDamageable.DeathEvent e )
	{
		if ( IsProxy || !Target.IsValid() || e.Victim != Target.GameObject ) return;
		GameObject.Destroy();
	}
}

/// <summary>An NPC knocked out: it stops thinking until it wakes up, or until a CAP weapon hurts it. Host.</summary>
[Title( "CAP NPC Stun" ), Icon( "bolt" )]
public sealed class CapNpcStun : Component
{
	TimeUntil _wake;
	Sandbox.Npcs.BaseNpc _npc;

	public static void Stun( GameObject go, float seconds )
	{
		if ( !Networking.IsHost || !go.IsValid() ) return;
		var npc = go.Components.Get<Sandbox.Npcs.BaseNpc>( FindMode.EverythingInSelfAndAncestors );
		if ( !npc.IsValid() || npc.Health <= 0 ) return;
		var stun = npc.GameObject.GetOrAddComponent<CapNpcStun>();
		stun._npc = npc;
		stun._wake = MathF.Max( stun._wake, seconds );
		npc.Movement?.Stop();
		npc.Enabled = false;
	}

	/// <summary>Wakes an NPC up at once (it was hurt).</summary>
	public static void Wake( GameObject go )
	{
		if ( go.IsValid() && go.Components.Get<CapNpcStun>( FindMode.EverythingInSelfAndAncestors ) is { } stun ) stun.End();
	}

	void End()
	{
		if ( _npc.IsValid() ) _npc.Enabled = true;
		Destroy();
	}

	protected override void OnFixedUpdate()
	{
		if ( _wake ) End();
	}
}

/// <summary>
/// What a cloaked player sees (sodan_cloak.lua RenderScreenspaceEffects): washed out, dark, bluish, blurred at the
/// edges. Local screen only.
/// </summary>
[Title( "CAP Screen Tint" ), Icon( "filter_b_and_w" ), Hide]
public sealed class CapScreenTint : PanelComponent
{
	public static void Show( Scene scene, bool on )
	{
		var tint = scene.GetAllComponents<CapScreenTint>().FirstOrDefault();
		if ( on == tint.IsValid() ) return;
		if ( !on ) { tint.GameObject.Destroy(); return; }
		var go = new GameObject( true, "cap_screen_tint" ) { NetworkMode = NetworkMode.Never, Flags = GameObjectFlags.NotSaved };
		go.Components.Create<ScreenPanel>().ZIndex = -10;
		go.Components.Create<CapScreenTint>();
	}

	protected override void OnTreeFirstBuilt()
	{
		base.OnTreeFirstBuilt();
		Panel.StyleSheet.Parse( ".tint { position: absolute; left: 0; top: 0; right: 0; bottom: 0; pointer-events: none; background-color: rgba( 0, 90, 150, 0.28 ); backdrop-filter: saturate( 0.25 ) blur( 1px ); }" );
		Panel.AddClass( "tint" );
	}
}
