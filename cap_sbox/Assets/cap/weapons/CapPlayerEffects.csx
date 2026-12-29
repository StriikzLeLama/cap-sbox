// Per-player status set by CAP weapons: stun (zat, wraith stunner, dexgun, TAC), personal shield, Sodan cloak,
// adrenaline overdose. Ports the bits of energy_pulse_stun.lua, personal_shield.lua, sodan_cloak.lua and
// sg_adrenaline.lua that live outside the SWEPs.
//
// The state lives on its own small host-owned networked object that points at the player, so the host never has
// to add components to a player object owned by a client. A stunned player falls down limp: CapStunnedBody.

/// <summary>CAP status effects of one player. Created on demand by the host through <see cref="For"/>.</summary>
[Title( "CAP Player Effects" ), Icon( "bolt" )]
public sealed class CapPlayerEffects : Component, Component.IDamageable.IEvents, Local.IPlayerEvents, Global.IPlayerEvents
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

	/// <summary>Taken by a Wraith culling beam, or away in a wormhole: hidden and held at <see cref="HoldAt"/> until released.</summary>
	[Sync( SyncFlags.FromHost )] public bool Harvested { get; set; }
	[Sync( SyncFlags.FromHost )] public Vector3 HoldAt { get; set; }
	/// <summary>The harvester or the Dart they are in; null in a wormhole.</summary>
	[Sync( SyncFlags.FromHost )] public GameObject Holder { get; set; }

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

	/// <summary>Freeze the player for <paramref name="seconds"/>, unless nothing may hurt them. They fall down limp, but
	/// for who sits or is already held somewhere. Host only.</summary>
	public static void Stun( Player player, float seconds )
	{
		if ( CapCombat.IsUntouchable( player ) || player.Health <= 0 || For( player ) is not { } fx ) return;
		fx._stunEnd = fx.Stunned ? MathF.Max( fx._stunEnd, seconds ) : seconds;
		fx.Stunned = true;
		if ( fx.Harvested || fx._body.IsValid() || player.GameObject.GetComponentInParent<BaseChair>( true ) is not null ) return;
		fx._body = CapStunnedBody.Lay( player );
		fx._fell = fx._body.IsValid();
	}

	/// <summary>The body of a stunned player on the ground. Host.</summary>
	CapStunnedBody _body;
	bool _fell;

	void GetUp()
	{
		_fell = false;
		if ( _body.IsValid() ) _body.GameObject.Destroy();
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
		// energy_pulse_stun.lua: whoever loses their body, to a wormhole say, dies
		if ( _fell && Stunned && !_body.IsValid() )
		{
			_fell = Stunned = false;
			Kill( Target, Target.GameObject );
			return;
		}
		if ( _fell && (!Stunned || Harvested) ) GetUp();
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

		if ( !Harvested ) _landed = false;
		if ( Held && Holder.IsValid() ) StayIn();
		else if ( _inside ) ComeOut();

		// Harvested: the owner keeps the body inside the harvester.
		if ( Held && !Target.IsProxy )
		{
			Target.WorldPosition = HoldAt;
			if ( Target.Controller?.Body is { } still ) still.Velocity = Vector3.Zero;
		}

		// Hide a cloaked player from everyone else, with what they hold (looked for every frame: weapons change).
		var hide = _inside || Target.IsValid() && Target.IsProxy && (Held || !Seen());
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
		if ( _fell ) GetUp();
		if ( _inside ) ComeOut();
		Unhide();
		RestoreSpeeds();
		if ( Target.IsValid() && !Target.IsProxy ) CapScreenTint.Show( Scene, false );
	}

	// ---- Inside a Wraith harvester or a Dart (wraith_harvester.lua Think and Spit) -----------------

	BaseCombatWeapon _putAway;

	/// <summary>Host: a culling beam takes them into <paramref name="holder"/>, their weapon put away.</summary>
	public void TakeIn( GameObject holder, Vector3 at )
	{
		HoldAt = at;
		Holder = holder;
		Harvested = true;
		if ( Target.GetComponent<PlayerInventory>() is not { } inventory || !inventory.ActiveWeapon.IsValid() ) return;
		_putAway = inventory.ActiveWeapon;
		inventory.SwitchWeapon( null, true );
	}

	/// <summary>Host: out again, at <paramref name="at"/>.</summary>
	public void LetOut( Vector3 at )
	{
		Harvested = false;
		Holder = null;
		Land( at );
		if ( _putAway.IsValid() ) Target.GetComponent<PlayerInventory>()?.SwitchWeapon( _putAway );
		_putAway = null;
	}

	/// <summary>No weapon in there (CAP takes them all away for that time).</summary>
	void Global.IPlayerEvents.OnPlayerSwitchWeapon( PlayerSwitchWeaponEvent e )
	{
		if ( Harvested && Holder.IsValid() && e.Player == Target && e.To.IsValid() ) e.Cancelled = true;
	}

	// Let out, though this machine may still have to hear that they are no longer held
	bool _landed;
	bool Held => Harvested && !_landed && Target.IsValid();

	[Rpc.Broadcast( NetFlags.HostOnly )]
	void Land( Vector3 at )
	{
		if ( !Target.IsValid() ) return;
		_landed = true;
		if ( _inside ) ComeOut();
		if ( Target.IsProxy ) return;
		Target.WorldPosition = at;
		Target.Transform.ClearInterpolation();
	}

	bool _inside;
	Angles _look;
	// What this machine switched off on them, so only that comes back
	readonly List<Component> _off = new();

	/// <summary>Every machine, each frame: there is nothing of them left to bump into, and on their own one they look at what
	/// holds them, not from it.</summary>
	void StayIn()
	{
		if ( Target.Controller is not { } walker ) return;
		if ( !_inside ) _look = walker.EyeAngles.WithRoll( 0f );
		_inside = true;
		// It would make them solid again at every step
		if ( walker.Enabled ) Off( walker );
		foreach ( var c in Target.GameObject.Components.GetAll<Collider>( FindMode.EnabledInSelfAndDescendants ).ToList() ) Off( c );
		if ( Target.IsProxy ) return;
		if ( walker.Body.IsValid() ) walker.Body.MotionEnabled = false;

		_look += Input.AnalogLook;
		_look.pitch = _look.pitch.Clamp( -85f, 85f );
		var own = Holder.GetComponent<CapWraithHarvester>().IsValid() && CapFind.OwnedBy( Holder, Connection.Local );
		if ( own && Input.Pressed( "use" ) ) AskOut();
		var u = CapKeysTool.Unit();
		DebugOverlay.ScreenText( new Vector2( Screen.Width * 0.5f, Screen.Height * 0.12f ),
			own ? $"In your own Wraith Harvester  ·  {Input.GetButtonOrigin( "use" )?.ToUpperInvariant()} get out" : "Taken by a Wraith culling beam",
			19f * u, TextFlag.CenterTop | TextFlag.SingleLine, Color.White );
	}

	void ComeOut()
	{
		_inside = false;
		foreach ( var c in _off )
			if ( c.IsValid() ) c.Enabled = true;
		_off.Clear();
		if ( !Target.IsValid() || Target.IsProxy || Target.Controller is not { } walker ) return;
		walker.EyeAngles = _look;
		if ( !walker.Body.IsValid() ) return;
		walker.Body.MotionEnabled = true;
		walker.Body.Velocity = Vector3.Zero;
	}

	void Off( Component c )
	{
		c.Enabled = false;
		if ( !_off.Contains( c ) ) _off.Add( c );
	}

	[Rpc.Host]
	void AskOut()
	{
		if ( Target.IsValid() && Target.Network.Owner == Rpc.Caller && Harvested && Holder.IsValid()
			&& Holder.GetComponent<CapWraithHarvester>() is { } harvester && CapFind.OwnedBy( Holder, Rpc.Caller ) ) harvester.LetOut( Target );
	}

	/// <summary>CAP has them spectate it (OBS_MODE_CHASE): their view turns around what they are in.</summary>
	void Local.IPlayerEvents.OnCameraPostSetup( CameraComponent camera )
	{
		if ( !_inside || !Holder.IsValid() || Target.IsProxy || Scene.Camera != camera ) return;
		var look = _look.ToRotation();
		var far = Holder.GetComponent<CapFlightVehicle>() is { } ship ? ship.CameraDistance : 110f;
		camera.WorldPosition = Scene.Trace.Ray( HoldAt, HoldAt + look.Backward * far ).Radius( 6f ).IgnoreGameObjectHierarchy( Holder.Root ).WithoutTags( "player", "npc", "ragdoll", "trigger" ).Run().EndPosition;
		camera.WorldRotation = look;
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

/// <summary>
/// A stunned player lying on the ground (energy_pulse_stun.lua): a limp body, which the player's own model follows on
/// every machine. What hurts it hurts them, and they get up where it lies.
/// </summary>
[Title( "CAP Stunned Body" ), Icon( "airline_seat_flat" ), Hide]
public sealed class CapStunnedBody : Component, Local.IPlayerEvents, Global.IPlayerEvents
{
	[Sync( SyncFlags.FromHost )] public Player Of { get; set; }

	SkinnedModelRenderer _limp;
	ModelPhysics _physics;
	// What this machine switched off on the player, so only that comes back.
	readonly List<Component> _off = new();
	// The weapon in their own eyes. Not switched off: the game switches it on again every frame, and it would start over
	readonly HashSet<ModelRenderer> _unseen = new();
	bool _held;
	Vector3 _lies;

	/// <summary>Host: lays <paramref name="player"/> down, as Sandbox makes the body of a dead one.</summary>
	public static CapStunnedBody Lay( Player player )
	{
		if ( player.Controller?.Renderer is not { } from || !from.IsValid() || !from.Model.IsValid() ) return null;
		var go = new GameObject( true, "cap_stunned_body" ) { WorldTransform = from.WorldTransform };
		go.Tags.Add( "ragdoll" );
		var limp = go.Components.Create<SkinnedModelRenderer>();
		limp.CopyFrom( from );
		limp.BoneMergeTarget = null;
		limp.UseAnimGraph = false;
		limp.RenderType = ModelRenderer.ShadowRenderType.ShadowsOnly; // the player's own model shows, in their clothes
		var physics = go.Components.Create<ModelPhysics>();
		physics.Model = limp.Model;
		physics.Renderer = limp;
		physics.CopyBonesFrom( from, true );
		var body = go.Components.Create<CapStunnedBody>();
		body.Of = player;
		go.NetworkSpawn();
		CapHull.Add( go, d => { if ( player.IsValid() ) player.OnDamage( d ); }, _ => body.Middle );
		return body;
	}

	Vector3 Middle
	{
		get
		{
			_physics ??= GetComponent<ModelPhysics>();
			return _physics.IsValid() && _physics.Bodies.Count > 0 && _physics.Bodies[0].Component is { } pelvis && pelvis.IsValid() ? pelvis.WorldPosition : WorldPosition;
		}
	}

	protected override void OnUpdate()
	{
		if ( !Of.IsValid() || Of.Controller is not { } walker || !walker.Renderer.IsValid() ) return;
		_limp ??= GetComponent<SkinnedModelRenderer>();
		walker.Renderer.BoneMergeTarget = _limp;
		// It would make them solid again at every step, and shove the body about
		if ( walker.Enabled ) Off( walker );
		foreach ( var c in Of.GameObject.Components.GetAll<Collider>( FindMode.EnabledInSelfAndDescendants ).ToList() ) Off( c );
		var weapon = Of.GetComponent<PlayerInventory>()?.ActiveWeapon;
		if ( weapon.IsValid() ) Hide( weapon.WorldModel );
		if ( Of.IsProxy ) return;

		if ( !_held && walker.Body.IsValid() )
		{
			_held = true;
			walker.Body.MotionEnabled = false;
		}
		Follow();
		// Not the inside of a hat, seen from their own head
		foreach ( var r in Of.GameObject.Components.GetAll<ModelRenderer>( FindMode.EverythingInDescendants ).Where( x => x.Tags.Has( "firstperson-hidden" ) ).ToList() )
			if ( !walker.ThirdPerson ) Off( r );
			else if ( _off.Remove( r ) ) r.Enabled = true;
	}

	protected override void OnPreRender()
	{
		if ( !Of.IsValid() || Of.IsProxy || Of.GetComponent<PlayerInventory>()?.ActiveWeapon is not { } weapon || !weapon.ViewModel.IsValid() ) return;
		foreach ( var r in weapon.ViewModel.Components.GetAll<ModelRenderer>( FindMode.EnabledInSelfAndDescendants ) )
		{
			if ( !r.SceneObject.IsValid() ) continue;
			r.SceneObject.RenderingEnabled = false;
			_unseen.Add( r );
		}
	}

	/// <summary>Out of the way of the body the game makes for a dead player, in the same place and pose.</summary>
	void Global.IPlayerEvents.OnPlayerDied( Player player, PlayerDiedParams args )
	{
		if ( player != Of ) return;
		foreach ( var r in _off )
			if ( r.IsValid() && r is ModelRenderer ) r.Enabled = true;
		foreach ( var c in Components.GetAll<Collider>( FindMode.EnabledInSelfAndDescendants ).ToList() ) c.Enabled = false;
		new GameObject( true, "cap_calm" ) { NetworkMode = NetworkMode.Never, Flags = GameObjectFlags.NotSaved }.Components.Create<CapCalmCorpse>().Of = player.Network.Owner;
	}

	protected override void OnFixedUpdate() => Follow();

	void Follow()
	{
		if ( !_held || !Of.IsValid() ) return;
		_lies = Middle;
		Of.WorldPosition = _lies;
	}

	void Hide( GameObject held )
	{
		if ( !held.IsValid() ) return;
		foreach ( var r in held.Components.GetAll<ModelRenderer>( FindMode.EnabledInSelfAndDescendants ).ToList() ) Off( r );
	}

	void Off( Component c )
	{
		c.Enabled = false;
		if ( !_off.Contains( c ) ) _off.Add( c );
	}

	protected override void OnDestroy()
	{
		foreach ( var c in _off )
			if ( c.IsValid() ) c.Enabled = true;
		foreach ( var r in _unseen )
			if ( r.IsValid() && r.SceneObject.IsValid() ) r.SceneObject.RenderingEnabled = true;
		if ( !Of.IsValid() || Of.Controller is not { } walker ) return;
		if ( walker.Renderer.IsValid() ) walker.Renderer.BoneMergeTarget = null;
		if ( Of.IsProxy || !_held ) return;
		if ( walker.Body.IsValid() )
		{
			walker.Body.MotionEnabled = true;
			walker.Body.Velocity = Vector3.Zero;
		}
		Of.WorldPosition = StandingRoom( Scene, _lies );
		Of.Transform.ClearInterpolation();
	}

	/// <summary>Where someone lying at <paramref name="at"/> gets up: on the ground below, a step aside if it is too low there.</summary>
	public static Vector3 StandingRoom( Scene scene, Vector3 at )
	{
		var box = new BBox( new Vector3( -16f, -16f, 0f ), new Vector3( 16f, 16f, 72f ) );
		var ground = scene.Trace.Ray( at + Vector3.Up * 8f, at + Vector3.Down * 64f ).WithoutTags( "player", "npc", "ragdoll", "trigger" ).Run();
		var floor = ground.Hit && !ground.StartedSolid ? ground.EndPosition : at;
		for ( var ring = 0; ring < 4; ring++ )
			for ( var k = 0; k < (ring == 0 ? 1 : 8); k++ )
				for ( var up = 1f; up < 40f; up += 12f )
				{
					var spot = floor + Rotation.FromYaw( k * 45f ).Forward * ring * 20f + Vector3.Up * up;
					// Not on the other side of a wall
					if ( ring > 0 && scene.Trace.Ray( floor + Vector3.Up * 8f, spot + Vector3.Up * 8f ).WithoutTags( "player", "npc", "ragdoll", "trigger" ).Run().Hit ) continue;
					if ( !scene.Trace.Box( box, spot, spot + Vector3.Up ).WithoutTags( "player", "npc", "ragdoll", "trigger" ).Run().StartedSolid ) return spot;
				}
		return floor;
	}

	/// <summary>energy_pulse_stun.lua CalcView: they see through the eyes of the body on the ground. In third person, it
	/// from behind.</summary>
	void Local.IPlayerEvents.OnCameraPostSetup( CameraComponent camera )
	{
		if ( !Of.IsValid() || Of.IsProxy || Scene.Camera != camera || Of.Controller is not { } walker || !_limp.IsValid() ) return;
		if ( walker.ThirdPerson )
		{
			var look = walker.EyeAngles.WithPitch( 25f ).ToRotation();
			var from = Middle + Vector3.Up * 24f;
			camera.WorldPosition = Scene.Trace.Ray( from, from + look.Backward * 140f ).Radius( 6f ).WithoutTags( "player", "npc", "ragdoll", "trigger" ).Run().EndPosition;
			camera.WorldRotation = look;
		}
		else if ( _limp.GetAttachment( "eyes" ) is { } eyes )
		{
			camera.WorldPosition = eyes.Position;
			camera.WorldRotation = eyes.Rotation;
		}
	}
}

/// <summary>
/// Stops the body the game makes for someone who dies lying down. It takes the speed of its limbs from one frame to the
/// next, and gets that wrong for a model that follows another: it would fly off. This machine only.
/// </summary>
[Hide]
public sealed class CapCalmCorpse : Component
{
	public Connection Of { get; set; }
	TimeSince _age;

	protected override void OnStart() => _age = 0;

	protected override void OnFixedUpdate()
	{
		var corpse = Scene.GetAllComponents<DeathCameraTarget>().FirstOrDefault( x => x.Connection == Of && (DateTime.Now - x.Created).TotalSeconds < 1 );
		if ( corpse.IsValid() && corpse.GetComponent<ModelPhysics>() is { } physics && physics.Bodies.Count > 0 )
			foreach ( var part in physics.Bodies )
				if ( part.Component.IsValid() )
				{
					part.Component.Velocity = Vector3.Zero;
					part.Component.AngularVelocity = Vector3.Zero;
				}
		if ( corpse.IsValid() || _age > 1f ) GameObject.Destroy();
	}
}

/// <summary>
/// An NPC that doesn't think until it comes round. Knocked out (energy_pulse_stun.lua) it lies there limp and gets up
/// where it lies; frozen (weapon_zat.lua) it only stands still. Host.
/// </summary>
[Title( "CAP NPC Stun" ), Icon( "bolt" )]
public sealed class CapNpcStun : Component
{
	TimeUntil _wake;
	Sandbox.Npcs.BaseNpc _npc;
	bool _limp;

	public static void Stun( GameObject go, float seconds, bool falls = true )
	{
		if ( !Networking.IsHost || !go.IsValid() ) return;
		var npc = go.Components.Get<Sandbox.Npcs.BaseNpc>( FindMode.EverythingInSelfAndAncestors );
		if ( !npc.IsValid() || npc.Health <= 0 ) return;
		var stun = npc.GameObject.GetOrAddComponent<CapNpcStun>();
		stun._npc = npc;
		stun._wake = MathF.Max( stun._wake, seconds );
		npc.Movement?.Stop();
		npc.Enabled = false;
		// The character's own component is off, so the game's weapons don't find it
		CapHull.Add( npc.GameObject, d => { if ( npc.IsValid() ) (npc as Component.IDamageable).OnDamage( d ); }, _ => stun.Middle );
		if ( !falls || stun._limp || BodyOf( npc.GameObject ) is null ) return;
		stun._limp = true;
		Fall( npc.GameObject, true );
	}

	/// <summary>The limp body every character of Sandbox carries on its model, off until the game knocks it down.</summary>
	static ModelPhysics BodyOf( GameObject npc ) => npc.Components.Get<ModelPhysics>( FindMode.EverythingInSelfAndDescendants );

	[Rpc.Broadcast( NetFlags.HostOnly )]
	static void Fall( GameObject npc, bool down )
	{
		if ( !npc.IsValid() || BodyOf( npc ) is not { } body ) return;
		// Its hull, on itself or on an object of its own, would hold the body up
		foreach ( var c in npc.Components.GetAll<Collider>( FindMode.EverythingInSelfAndChildren ).ToList() )
			if ( c.GameObject != body.GameObject ) c.Enabled = !down;
		if ( npc.Components.Get<Rigidbody>() is { } hull ) hull.MotionEnabled = !down;
		body.Enabled = down;
		if ( !down && body.Renderer.IsValid() ) body.Renderer.ClearPhysicsBones();
	}

	Vector3 Middle => !_limp ? WorldPosition + Vector3.Up * 40f
		: BodyOf( GameObject ) is { } body && body.Bodies.Count > 0 && body.Bodies[0].Component is { } pelvis && pelvis.IsValid() ? pelvis.WorldPosition : WorldPosition;

	void End()
	{
		CapHull.Remove( GameObject );
		if ( _npc.IsValid() )
		{
			if ( _limp )
			{
				var at = Middle;
				Fall( _npc.GameObject, false );
				var spot = CapStunnedBody.StandingRoom( Scene, at );
				_npc.WorldPosition = spot;
				_npc.Components.Get<NavMeshAgent>()?.SetAgentPosition( spot );
				_npc.Transform.ClearInterpolation();
			}
			_npc.Enabled = true;
		}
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
