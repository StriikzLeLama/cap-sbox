// Shared base and helpers for the CAP weapons (reference/cap_lua/lua/weapons/*).
// CAP (C) the CAP team, CC BY-NC-SA 4.0; zat and staff code originally GPL (aVoN).
//
// A CAP weapon is a Sandbox weapon: a component deriving from BaseSandboxWeapon on a prefab, listed by a .sent
// whose Category starts with "Weapon" (spawn menu > Weapons gives it to the player through PlayerInventory.Pickup).
// The attack hooks (PrimaryAttack...) run on the owning client; everything that changes the world goes through
// an [Rpc.Host] method that checks CallerAllowed.

/// <summary>Base for every CAP weapon. No ammo: CAP's ammo types (GaussEnergy, CombineCannon...) aren't ported.</summary>
public class CapWeapon : BaseSandboxWeapon
{
	public CapWeapon()
	{
		// ponytail: infinite ammo; add .ammo resources if limited ammo is ever wanted.
		UsesAmmo = false;
		AttackDamageTags = [];
		UsableByNpcs = false; // only the guns CAP lists in NPCUsableWeapons
	}

	/// <summary>Bare hands have nothing to leave on the ground: they stay.</summary>
	protected override bool OnDrop() => DroppedGameObject.IsValid() && base.OnDrop();

	/// <summary>True inside a host RPC sent by this weapon's owner (or run by the host itself).</summary>
	protected bool CallerAllowed => Rpc.Caller is null || Rpc.Caller.IsHost || Rpc.Caller == Network.Owner;

	/// <summary>The object credited with this weapon's damage (the holding player).</summary>
	protected GameObject DamageOwner => Attacker;

	public override Ray AimRay => FromHolder( base.AimRay, Holder );

	/// <summary>In third person Sandbox aims from the camera: here from the holder, along that same line, or shots would
	/// leave from behind them.</summary>
	public static Ray FromHolder( Ray aim, Player holder )
	{
		if ( !holder.IsValid() || !holder.Controller.IsValid() ) return aim;
		var gap = Vector3.Dot( holder.Controller.EyePosition - aim.Position, aim.Forward );
		return gap > 1f ? new Ray( aim.Position + aim.Forward * gap, aim.Forward ) : aim;
	}

	/// <summary>A trace along <paramref name="ray"/> that skips the holder and hits players by their hitboxes.</summary>
	public SceneTraceResult TraceRay( Ray ray, float range ) =>
		Scene.Trace.Ray( ray, range )
			.IgnoreGameObjectHierarchy( AimIgnoreRoot )
			.WithoutTags( "trigger", "playercontroller", "projectile" )
			.UseHitboxes()
			.Run();

	/// <summary>Host: the trace of a hitscan shot, stopped by the first shield on its way (which takes
	/// <paramref name="strength"/>).</summary>
	public SceneTraceResult ShotRay( Ray ray, float range, float strength )
	{
		var tr = TraceRay( ray, range );
		var end = tr.EndPosition;
		return CapShield.Stop( Scene, ray.Position, ref end, strength, AimIgnoreRoot ) is null ? tr : TraceRay( ray, ray.Position.Distance( end ) );
	}

	/// <summary>Where projectiles leave from: the muzzle if there is a model, else a bit in front of the eye; short of
	/// the wall when it reaches into one.</summary>
	public Vector3 MuzzlePosition( Ray aim )
	{
		var muzzle = GetMuzzleTransform().Position;
		// a model without a muzzle gives the weapon's own place: the holder's feet
		var found = muzzle.Distance( WorldPosition ) > 1f && muzzle.Distance( aim.Position ) < 100f;
		return ClearMuzzle( aim, found ? muzzle : aim.Position + aim.Forward * 20f );
	}

	/// <summary><paramref name="muzzle"/>, or the last free point between it and the eye.</summary>
	public Vector3 ClearMuzzle( Ray aim, Vector3 muzzle )
	{
		var way = muzzle - aim.Position;
		var length = MathF.Min( way.Length, 100f );
		if ( length < 1f ) return aim.Position;
		var tr = TraceRay( new Ray( aim.Position, way.Normal ), length );
		return aim.Position + way.Normal * (tr.Hit ? MathF.Max( tr.Distance - 4f, 0f ) : length);
	}

	/// <summary>Owner: plays the view model's attack, or its secondary one.</summary>
	protected void PlayShot( bool second = false )
	{
		if ( !ViewModel.IsValid() || ViewModel.GetComponent<CapViewModel>() is not { } model ) return;
		model.Alternate = second;
		model.OnAttack();
	}

	/// <summary>Whether the player carries this weapon in hand right now (any machine that knows the holder).</summary>
	protected bool InHand => Holder.IsValid() && Holder.GetComponent<PlayerInventory>()?.ActiveWeapon == this;

	/// <summary>Host: an NPC has this weapon in hand.</summary>
	protected bool HeldByNpc => Networking.IsHost && IsHeld && !Holder.IsValid();

	/// <summary>The player holding this weapon, valid only on the host and the owner.</summary>
	protected Player Holder => Owner;

	/// <summary>A line of status text drawn under the crosshair (CAP's HUD boxes: modes, shield strength...).</summary>
	protected virtual string HudText => Message;

	/// <summary>The local note while it is fresh, else the host's status.</summary>
	protected string Message => _note is not null && _noteAge < StatusSeconds ? _note : Status;

	string _note;
	TimeSince _noteAge;

	/// <summary>Owner: shows <paramref name="text"/> under the crosshair for a few seconds.</summary>
	protected void Note( string text )
	{
		_note = text;
		_noteAge = 0;
	}

	/// <summary>How long a status stays up.</summary>
	const float StatusSeconds = 4f;
	string _lastStatus;
	TimeSince _statusAge;

	protected override void OnFixedUpdate()
	{
		base.OnFixedUpdate();
		if ( !Networking.IsHost ) return;
		if ( Status != _lastStatus ) { _lastStatus = Status; _statusAge = 0; }
		else if ( Status is not null && StatusFades && _statusAge > StatusSeconds ) Status = null;
	}

	/// <summary>False for a weapon that clears its <see cref="Status"/> itself.</summary>
	protected virtual bool StatusFades => true;

	/// <summary>Last message from the host ("No ring in range", "OPEN"...), shown by the default <see cref="HudText"/>.</summary>
	[Sync( SyncFlags.FromHost )] public string Status { get; set; }

	// Scripts can't use Painter (DrawHud/DrawCrosshair) nor reach Camera.Hud at run time: they draw through DebugOverlay.
	protected override void OnControl()
	{
		base.OnControl();
		if ( Scene.Camera.IsValid() ) DrawCapHud( Screen.Size * 0.5f );
	}

	/// <summary>Owner's machine, every frame while held: draw on the HUD. Default: <see cref="HudText"/> under the crosshair.</summary>
	public virtual void DrawCapHud( Vector2 crosshair )
	{
		var text = HudText;
		if ( !string.IsNullOrEmpty( text ) ) DebugOverlay.ScreenText( crosshair + new Vector2( 0, 48f ), text, 16f, TextFlag.CenterTop | TextFlag.SingleLine, Color.White );
	}

	/// <summary>A filled dot on the HUD, <paramref name="size"/> pixels across.</summary>
	public void HudDot( Vector2 at, float size, Color color ) => DebugOverlay.ScreenText( at - new Vector2( 0, size * 0.3f ), "●", size * 2.33f, TextFlag.Center, color ); // the sign fills 43% of its line, and hangs low in it

	/// <summary>CAP's shot sound(s) for this weapon ('|' separates random choices), see <see cref="CapFx.Sound"/>.</summary>
	[Property, Group( "Sound" )] public string FireSound { get; set; }

	/// <summary>Host: everyone hears <see cref="FireSound"/> and, with <paramref name="flash"/>, sees the muzzle glow.</summary>
	protected void FireFx( Vector3 muzzle, Color color, bool flash = true )
	{
		CapFx.BroadcastSound( FireSound, muzzle, 1f, Game.Random.Float( 0.95f, 1.05f ) );
		if ( flash ) FlashMuzzle( muzzle, color );
	}

	/// <summary>Host: a glow on the muzzle, on every machine (<see cref="CapFxMuzzle"/>).</summary>
	[Rpc.Broadcast( NetFlags.HostOnly )]
	protected void FlashMuzzle( Vector3 at, Color color )
	{
		var go = new GameObject( true, "cap_fx_muzzle" ) { NetworkMode = NetworkMode.Never, Flags = GameObjectFlags.NotSaved, WorldPosition = at };
		var glow = go.Components.Create<CapFxMuzzle>();
		glow.Gun = this;
		glow.Color = color;
	}

	/// <summary>Host: take this weapon out of its holder's inventory and delete it (single-use items).</summary>
	protected void Consume()
	{
		if ( !Networking.IsHost ) return;
		Inventory?.Remove( this );
		if ( IsValid ) GameObject.Destroy();
	}

	/// <summary>Host: <see cref="Consume"/> after the throwing or handling animation.</summary>
	protected async Task ConsumeLater( float seconds )
	{
		await Task.DelaySeconds( seconds );
		if ( IsValid ) Consume();
	}

	/// <summary>Host: give <paramref name="player"/> the CAP weapon at <paramref name="prefab"/>.</summary>
	public static void Give( Player player, string prefab ) =>
		player?.GetComponent<PlayerInventory>()?.Pickup( prefab, -1 );
}

/// <summary>Host-side damage helpers shared by the weapons.</summary>
public static class CapCombat
{
	/// <summary>The player a hit object belongs to (hitbox, collider or root), or null.</summary>
	public static Player PlayerOf( GameObject go ) =>
		go.IsValid() ? go.GetComponentInParent<Player>( true ) ?? go.GetComponentInParent<CapStunnedBody>( true )?.Of : null;

	/// <summary>The damageable thing a hit object belongs to (a stunned NPC too), or null. CAP's machines aren't: see
	/// <see cref="HurtMachine"/>.</summary>
	public static Component.IDamageable DamageableOf( GameObject go )
	{
		if ( !go.IsValid() ) return null;
		var found = go.Components.GetInAncestorsOrSelf<Component.IDamageable>();
		if ( found is not null && !CapHull.Is( found as Component ) ) return found;
		// A character that is switched off, or the body of a player on the ground
		return go.Components.Get<Sandbox.Npcs.BaseNpc>( FindMode.EverythingInSelfAndAncestors ) as Component.IDamageable ?? PlayerOf( go ) as Component.IDamageable;
	}

	/// <summary>What can be damaged in <paramref name="go"/>, hulls of CAP's machines left out.</summary>
	public static List<Component.IDamageable> DamageablesIn( GameObject go ) =>
		go.Components.GetAll<Component.IDamageable>( FindMode.EnabledInSelfAndDescendants ).Where( d => !CapHull.Is( d as Component ) ).ToList();

	/// <summary>Is there a real prop in <paramref name="go"/>?</summary>
	public static bool HasProp( GameObject go ) => go.Components.GetAll<Prop>( FindMode.EverythingInSelfAndDescendants ).Any( p => !CapHull.Is( p ) );

	/// <summary>A player nothing may hurt or stun: in god mode, or only just spawned.</summary>
	public static bool IsUntouchable( Player player ) =>
		player.IsValid() && (player.IsSpawnProtected || player.PlayerData.IsValid() && player.PlayerData.IsGodMode);

	/// <summary>Pushes a player (on their own machine) or a prop to <paramref name="velocity"/>. Host only.</summary>
	public static void Push( GameObject go, Vector3 velocity )
	{
		if ( !Networking.IsHost || !go.IsValid() ) return;
		if ( go.Components.Get<PlayerController>().IsValid() ) PushPlayer( go, velocity ); // players move themselves
		else if ( go.Components.Get<Sandbox.Npcs.BaseNpc>( FindMode.EverythingInSelf ) is { } npc ) npc.Launch( velocity );
		else if ( go.Components.GetInDescendantsOrSelf<Rigidbody>() is { MotionEnabled: true } body ) body.Velocity += velocity;
	}

	[Rpc.Broadcast( NetFlags.HostOnly )]
	static void PushPlayer( GameObject go, Vector3 velocity )
	{
		if ( !go.IsValid() || go.IsProxy || go.Components.Get<PlayerController>() is not { Body: { } body } player ) return;
		if ( velocity.z > 0 ) player.PreventGrounding( 0.2f );
		body.Velocity += velocity;
	}

	/// <summary>
	/// The whole thing a hit object belongs to: what was spawned (its root). Everything on a map has the map for root,
	/// so there it is the part that can break or move, and null for the map itself.
	/// </summary>
	public static GameObject UnitOf( GameObject go )
	{
		if ( !go.IsValid() ) return null;
		if ( !go.Root.Components.Get<MapInstance>( FindMode.EverythingInSelf ).IsValid() ) return go.Root;
		if ( DamageableOf( go ) is Component d ) return d.GameObject;
		return go.Components.GetInAncestorsOrSelf<Rigidbody>() is { MotionEnabled: true } body ? body.GameObject : null;
	}

	/// <summary>The things a sphere touches (see <see cref="UnitOf"/>), each once.</summary>
	public static List<GameObject> UnitsIn( Scene scene, Vector3 center, float radius ) =>
		scene.FindInPhysics( new Sphere( center, radius ) ).Select( x => UnitOf( x ) ).Where( x => x.IsValid() ).Distinct().ToList();

	/// <summary>
	/// The blast of an energy bolt (energy_pulse.lua Blast): radius damage with falloff and a push for props, without the
	/// fire, the smoke and the throw into the air of Sandbox's explosion. Host only.
	/// </summary>
	public static void EnergyBlast( Scene scene, Vector3 position, float radius, float damage, GameObject attacker, GameObject source )
	{
		if ( !Networking.IsHost || radius <= 0 || damage <= 0 ) return;
		foreach ( var go in UnitsIn( scene, position, radius ) )
		{
			if ( go == source ) continue;
			var hulls = go.Components.GetAll<CapHull>( FindMode.EnabledInSelfAndDescendants ).ToList();
			foreach ( var hull in hulls ) hull.Blast( position, radius, damage, attacker, source );
			if ( hulls.Count > 0 ) continue;
			// a player's bounds take in what they carry: an Ori staff reaches far ahead of them
			var shape = go.Components.Get<PlayerController>() is { } walker ? walker.BodyBox( 1f, 1f ).Translate( go.WorldPosition ) : go.GetBounds();
			var near = shape.ClosestPoint( position );
			var part = 1f - (near.Distance( position ) / radius).Clamp( 0, 1 );
			if ( part <= 0f ) continue;
			var dmg = new DamageInfo( damage * part, attacker, source ) { Origin = position, Position = near };
			foreach ( var d in DamageablesIn( go ) ) d.OnDamage( dmg );
			if ( go.IsValid() && go.Components.Get<Rigidbody>() is { MotionEnabled: true } body && !go.Components.Get<PlayerController>().IsValid() )
				body.ApplyImpulseAt( near, (go.WorldPosition - position).Normal * MathF.Min( body.Mass, 500f ) * 2f * damage * part );
		}
	}

	/// <summary>Damage one object. <paramref name="origin"/> is where the shot came from, for the shields. Host only.</summary>
	public static void Hurt( GameObject target, float amount, GameObject attacker, GameObject weapon, Vector3 position, Vector3 origin = default )
	{
		if ( !Networking.IsHost ) return;
		if ( HurtMachine( target, amount, attacker ) ) return;
		var d = DamageableOf( target );
		if ( d is null ) return;
		var info = new DamageInfo( amount, attacker, weapon ) { Position = position, Origin = origin };
		d.OnDamage( in info );
	}

	/// <summary>
	/// Radius damage with falloff, like GMod's util.BlastDamage, through Sandbox's own explosion (networked, with
	/// its effect and RadiusDamage). <paramref name="source"/> is the exploding thing; it isn't damaged. Host only.
	/// </summary>
	public static void Blast( Vector3 position, float radius, float damage, GameObject attacker, GameObject source )
	{
		if ( !Networking.IsHost || radius <= 0 || damage <= 0 ) return;

		// ponytail: Sandbox's fire explosion stands in for CAP's energy blast effect.
		Explosion.Spawn( new ExplosionEvent
		{
			Source = source,
			Attacker = attacker,
			Position = position,
			Rotation = Rotation.Identity,
			Radius = radius,
			Damage = damage,
			ForceScale = 1f,
		} );
	}

	/// <summary>Damages the ship, power source or other CAP machine a hit object belongs to; false if it isn't part of one
	/// that can be hurt. Host.</summary>
	public static bool HurtMachine( GameObject target, float amount, GameObject attacker )
	{
		if ( !target.IsValid() ) return false;
		if ( target.Components.GetInAncestorsOrSelf<CapFlightVehicle>() is { } ship ) return ship.TakeHit( amount, attacker );
		if ( target.Components.GetInAncestorsOrSelf<CapEnergySource>() is { } power ) { power.TakeDamage( amount ); return true; }
		if ( target.Components.GetInAncestorsOrSelf<CapHealth>() is { } health ) { health.TakeDamage( amount, attacker ); return true; }
		return false;
	}

	/// <summary>Inside a host RPC: the player of the connection that sent it.</summary>
	public static Player PlayerOfCaller( Scene scene ) => PlayerOf( scene, Rpc.Caller );

	/// <summary>The player of <paramref name="connection"/>, or null.</summary>
	public static Player PlayerOf( Scene scene, Connection connection ) =>
		connection is null ? null : scene.GetAllComponents<Player>().FirstOrDefault( p => p.Network.Owner == connection );

	/// <summary>Where to shoot at someone: the chest. The middle of their bounds can be beside them, as those take in
	/// what they hold. Anything else: its middle.</summary>
	public static Vector3 ChestOf( GameObject go )
	{
		if ( go.Components.Get<PlayerController>() is { } walker ) return Vector3.Lerp( go.WorldPosition, walker.EyePosition, 0.65f );
		if ( go.Components.Get<Sandbox.Npcs.BaseNpc>( FindMode.EverythingInSelf ).IsValid() ) return go.WorldPosition + Vector3.Up * 45f;
		return go.GetBounds().Center;
	}

	/// <summary>A player or a Sandbox NPC (the things CAP's mines, TAC and life signs detector care about).</summary>
	public static bool IsLiving( Component c ) =>
		c is Player || (c.IsValid() && c.GameObject.Components.GetInAncestorsOrSelf<Sandbox.Npcs.BaseNpc>() is not null);
}

/// <summary>
/// Placeholder effects built locally on every machine (NetworkMode.Never) until the assets session converts
/// CAP's particles. Call the Broadcast* methods from the host.
/// </summary>
public static class CapFx
{
	/// <summary>A picture on the local screen for this frame, once it has loaded.</summary>
	public static void Picture( Component from, string path, Rect at, Color tint )
	{
		if ( Texture.Load( path ) is { IsLoaded: true } picture ) from.DebugOverlay.Texture( picture, at, tint );
	}

	public static readonly Color Zat = new( 0.4f, 0.7f, 1f );
	public static readonly Color Staff = new( 1f, 0.8f, 0.45f );

	/// <summary>CAP's materials/effects/sprite_white, the soft round glow every effect uses. SpriteRenderer.Texture
	/// alone draws nothing; it needs a Sprite. (A cached static property comes back null in scripts.)</summary>
	public static Sprite GlowSprite() => Sprite.FromTexture( Texture.Load( "materials/effects/sprite_white.png" ) );

	/// <summary>A glowing sprite (CAP's materials/effects sprites, additive) with a light.</summary>
	public static void Glow( Vector3 position, Color color, float size = 20f, float life = 0.3f )
	{
		var scene = Game.ActiveScene;
		if ( !scene.IsValid() ) return; // ponytail: scripts can't read Application.IsDedicatedServer, so a dedicated server builds the effect too

		var go = scene.CreateObject();
		go.Name = "cap_fx_glow";
		go.NetworkMode = NetworkMode.Never;
		go.Flags |= GameObjectFlags.NotSaved;
		go.WorldPosition = position;

		var sprite = go.Components.Create<SpriteRenderer>();
		sprite.Sprite = GlowSprite();
		sprite.Size = new Vector2( size * 2f, size * 2f );
		sprite.Color = color * 1.5f;
		sprite.Additive = true;
		sprite.Lighting = false;
		sprite.Shadows = false;
		sprite.Billboard = SpriteRenderer.BillboardMode.Always;

		var light = go.Components.Create<PointLight>();
		light.LightColor = color * 2f;
		light.Radius = size * 8f;

		go.Components.Create<CapFxLifetime>().Life = life;
	}

	/// <summary>
	/// CAP's "transportcore" effect (effects/transportcore.lua): a big warm flash that swells and fades over about a
	/// second, with a light (150 for rings, 70 for the Atlantis booth). Local; call it on every machine.
	/// </summary>
	public static void TransportFlash( Vector3 position, float lightSize = 150f )
	{
		var scene = Game.ActiveScene;
		if ( !scene.IsValid() ) return;
		var go = scene.CreateObject();
		go.Name = "cap_fx_transport";
		go.NetworkMode = NetworkMode.Never;
		go.Flags |= GameObjectFlags.NotSaved;
		go.WorldPosition = position;

		var sprite = go.Components.Create<SpriteRenderer>();
		sprite.Sprite = GlowSprite();
		sprite.Size = new Vector2( 600f, 600f );
		sprite.Color = new Color( 244 / 255f, 247 / 255f, 172 / 255f ) * 1.5f;
		sprite.Additive = true;
		sprite.Lighting = false;
		sprite.Shadows = false;
		sprite.Billboard = SpriteRenderer.BillboardMode.Always;

		var light = go.Components.Create<PointLight>();
		light.LightColor = new Color( 250 / 255f, 211 / 255f, 169 / 255f ) * 10f;
		light.Radius = lightSize * 2f;

		// Alpha +15 a frame to 350, then -10 a frame (about 0.35 s up, 0.5 s down at 66 fps).
		var life = go.Components.Create<CapFxLifetime>();
		life.FadeIn = 0.35f;
		life.Life = 0.9f;
	}

	[Rpc.Broadcast( NetFlags.HostOnly )]
	public static void BroadcastTransportFlash( Vector3 position, float lightSize ) => TransportFlash( position, lightSize );

	/// <summary>One bright speck that flies and dies. Local.</summary>
	public static void Spark( Vector3 position, Vector3 velocity, Color color, float startSize, float endSize, float life )
	{
		var scene = Game.ActiveScene;
		if ( !scene.IsValid() ) return;
		var go = scene.CreateObject();
		go.Name = "cap_fx_spark";
		go.NetworkMode = NetworkMode.Never;
		go.Flags |= GameObjectFlags.NotSaved;
		go.WorldPosition = position;
		var r = go.Components.Create<SpriteRenderer>();
		r.Sprite = GlowSprite();
		r.Size = new Vector2( startSize, startSize );
		r.Color = color;
		r.Additive = true;
		r.Lighting = false;
		r.Shadows = false;
		r.Billboard = SpriteRenderer.BillboardMode.Always;
		var spark = go.Components.Create<CapFxSpark>();
		spark.Velocity = velocity;
		spark.Life = life;
		spark.StartSize = startSize;
		spark.EndSize = endSize;
	}

	/// <summary>
	/// CAP's energy_impact (effects/energy_impact.lua): sparks thrown off the surface along its normal and a glow that
	/// lingers; only the glow grows with <paramref name="size"/> (a staff's bolt is 2). CAP throws 128 particles; 24 local
	/// sprites read the same and stay cheap. Local; see BroadcastEnergyImpact.
	/// </summary>
	public static void EnergyImpact( Vector3 position, Vector3 normal, Color color, float size = 1f )
	{
		var scene = Game.ActiveScene;
		if ( !scene.IsValid() ) return;
		var sprite = GlowSprite();
		for ( int i = 0; i < 24; i++ )
		{
			var go = scene.CreateObject();
			go.Name = "cap_fx_spark";
			go.NetworkMode = NetworkMode.Never;
			go.Flags |= GameObjectFlags.NotSaved;
			go.WorldPosition = position + Vector3.Random * 5f;
			var r = go.Components.Create<SpriteRenderer>();
			r.Sprite = sprite;
			r.Color = color * 2f;
			r.Additive = true;
			r.Lighting = false;
			r.Shadows = false;
			r.Billboard = SpriteRenderer.BillboardMode.Always;
			var spark = go.Components.Create<CapFxSpark>();
			spark.Velocity = normal * Game.Random.Float( 50f, 100f ) + Vector3.Random * Game.Random.Float( 20f, 80f );
			spark.Life = Game.Random.Float( 0.1f, 0.8f );
			spark.StartSize = 8f;
			spark.EndSize = 2f;
		}
		Glow( position, color, 20f + 5f * size, 1.5f );
		Scorch( position, normal, 34f );
	}

	/// <summary>
	/// effects/shield_hit.lua: a ring that spreads over the shield where it was hit, a glow and a light. Local.
	/// </summary>
	public static void ShieldHit( Vector3 position, Vector3 normal, Color color, float strength )
	{
		var scene = Game.ActiveScene;
		if ( !scene.IsValid() ) return;
		var start = Game.Random.Float( 20f, 40f );
		var go = scene.CreateObject();
		go.Name = "cap_fx_shield_hit";
		go.NetworkMode = NetworkMode.Never;
		go.Flags |= GameObjectFlags.NotSaved;
		go.WorldPosition = position + normal * 2f;
		go.WorldRotation = Rotation.LookAt( normal );
		var r = go.Components.Create<SpriteRenderer>();
		r.Sprite = GlowSprite();
		r.Color = color * 2f;
		r.Additive = true;
		r.Lighting = false;
		r.Shadows = false;
		r.Billboard = SpriteRenderer.BillboardMode.None;
		var spark = go.Components.Create<CapFxSpark>();
		spark.Life = 0.9f;
		spark.StartSize = start;
		spark.EndSize = 2f * start + (strength * 6f).Clamp( 0, 100 );
		Glow( position, color, 18f, 0.6f );
	}

	/// <summary>A naquadah blast that kills at once within <paramref name="radius"/>: the light (<see cref="CapNukeEffect"/>),
	/// the rumble, the shake, and white in the eyes of who is near. CAP's HL2 rumble isn't in s&box: the directional
	/// nuke's blast stands in. Local; see BroadcastNuke.</summary>
	public static void Nuke( Vector3 position, float radius, Rotation tilt )
	{
		var scene = Game.ActiveScene;
		if ( !scene.IsValid() ) return;
		var go = scene.CreateObject();
		go.Name = "cap_fx_nuke";
		go.NetworkMode = NetworkMode.Never;
		go.Flags |= GameObjectFlags.NotSaved;
		go.WorldPosition = position + Vector3.Up * 20f;
		var light = go.Components.Create<CapNukeEffect>();
		light.Scale = Math.Clamp( radius / 2300f, 0.1f, 3f );
		light.Tilt = tilt;
		if ( scene.Camera.IsValid() && scene.Camera.WorldPosition.Distance( position ) < radius * 4f ) CapScreenFlash.White( 1.5f );
		Sound( "weapons/dir_nuke.wav", position, 1f, 0.8f );
		Shake( position, 10f, 3f, radius * 4f );
	}

	/// <summary>Glowing sprites under <paramref name="parent"/> that whoever asks for them moves, sizes and colours. Local.</summary>
	public static ParticleEffect Particles( GameObject parent, Texture texture, int count, float life, float feather )
	{
		var go = new GameObject( parent, true, "particles" );
		var pool = go.Components.Create<ParticleEffect>();
		pool.MaxParticles = count + 1;
		pool.Lifetime = life;
		pool.ApplyAlpha = false;
		pool.ApplyColor = false;
		pool.ApplyShape = false;
		pool.ApplyRotation = false;
		pool.Collision = false;
		pool.Force = false;
		var sprites = go.Components.Create<ParticleSpriteRenderer>();
		sprites.Sprite = Sprite.FromTexture( texture );
		sprites.Additive = true;
		sprites.Lighting = false;
		sprites.Shadows = false;
		sprites.DepthFeather = feather;
		sprites.Scale = 1f;
		return pool;
	}

	/// <summary>The shock wave of an AG-3 (<see cref="CapSatelliteBlast"/>): its light, its sound and the ground that
	/// shakes for eight seconds. Local; see BroadcastSatelliteBlast.</summary>
	public static void SatelliteBlast( Vector3 position )
	{
		var scene = Game.ActiveScene;
		if ( !scene.IsValid() ) return;
		var go = scene.CreateObject();
		go.Name = "cap_fx_satellite_blast";
		go.NetworkMode = NetworkMode.Never;
		go.Flags |= GameObjectFlags.NotSaved;
		go.WorldPosition = position;
		go.Components.Create<CapSatelliteBlastEffect>();
		Sound( "weapons/ag3_explosion_wave_effect.wav", position, 1f, Game.Random.Float( 0.98f, 1.02f ) );
		Shake( position, 16f, 8f, 15000f );
	}

	/// <summary>A local effect object at <paramref name="at"/>.</summary>
	static GameObject Local( string name, Vector3 at )
	{
		var scene = Game.ActiveScene;
		if ( !scene.IsValid() ) return null;
		var go = scene.CreateObject();
		go.Name = name;
		go.NetworkMode = NetworkMode.Never;
		go.Flags |= GameObjectFlags.NotSaved;
		go.WorldPosition = at;
		return go;
	}

	/// <summary>A zat's bolt (<see cref="CapFxZatBolt"/>), and zat_impact's blue light (size 400) when it hits. Local.</summary>
	public static void ZatBeam( Vector3 from, Vector3 to, bool hit )
	{
		if ( from.Distance( to ) < 1f || Local( "cap_fx_zat", from ) is not { } go ) return;
		var bolt = go.Components.Create<CapFxZatBolt>();
		bolt.From = from;
		bolt.To = to;
		if ( !hit ) return;
		var lit = Local( "cap_fx_light", to );
		var light = lit.Components.Create<PointLight>();
		light.LightColor = new Color( 40 / 255f, 142 / 255f, 1f ) * 3f;
		light.Radius = 400f;
		light.Shadows = false;
		lit.Components.Create<CapFxLifetime>().Life = 1.5f;
	}

	/// <summary>Electric arcs over <paramref name="on"/>, or about <paramref name="at"/> without it (<see cref="CapFxZap"/>). Local.</summary>
	public static void Zap( GameObject on, Vector3 at, float life )
	{
		if ( Local( "cap_fx_zap", at ) is not { } go ) return;
		var zap = go.Components.Create<CapFxZap>();
		zap.On = on;
		zap.At = at;
		zap.Life = life;
	}

	[Rpc.Broadcast( NetFlags.HostOnly )]
	public static void BroadcastZap( GameObject on, Vector3 at, float life ) => Zap( on, at, life );

	/// <summary>A ring of bent air that goes from <paramref name="start"/> to <paramref name="end"/> units across (width,
	/// height): <see cref="CapFxRipple"/>. Local.</summary>
	public static void Ripple( Vector3 at, Vector3 normal, Vector3 velocity, Vector2 start, Vector2 end, float life, float strength, GameObject with = null )
	{
		if ( Local( "cap_fx_ripple", at ) is not { } go ) return;
		var ring = go.Components.Create<CapFxRipple>();
		ring.With = with;
		ring.Normal = normal;
		ring.Velocity = velocity;
		ring.Start = start;
		ring.End = end;
		ring.Life = life;
		ring.Strength = strength;
	}

	[Rpc.Broadcast( NetFlags.HostOnly )]
	public static void BroadcastRipple( Vector3 at, Vector3 normal, Vector3 velocity, Vector2 start, Vector2 end, float life, float strength, GameObject with ) =>
		Ripple( at, normal, velocity, start, end, life, strength, with );

	[Rpc.Broadcast( NetFlags.HostOnly )]
	public static void BroadcastZatBeam( Vector3 from, Vector3 to, bool hit ) => ZatBeam( from, to, hit );

	/// <summary>A line of light on <paramref name="go"/>: additive, facing the camera, bright in its middle and soft at its
	/// edges. Give it its points, width and colour.</summary>
	public static LineRenderer Streak( GameObject go )
	{
		var line = go.Components.Create<LineRenderer>();
		line.UseVectorPoints = true;
		line.Additive = true;
		line.Opaque = false; // else its soft edges don't blend
		line.Lighting = false;
		line.CastShadows = false;
		line.Face = SceneLineObject.FaceMode.Camera;
		var texturing = line.Texturing;
		texturing.Material = Material.Load( "materials/effects/soft_line.vmat" );
		line.Texturing = texturing;
		return line;
	}

	/// <summary>A line of light through <paramref name="points"/> that fades away.</summary>
	public static void Arc( List<Vector3> points, Color color, Curve width, float life )
	{
		var scene = Game.ActiveScene;
		if ( !scene.IsValid() || points.Count < 2 ) return;
		var go = scene.CreateObject();
		go.Name = "cap_fx_beam";
		go.NetworkMode = NetworkMode.Never;
		go.Flags |= GameObjectFlags.NotSaved;
		go.WorldPosition = points[0];
		var line = Streak( go );
		line.VectorPoints = points;
		line.Color = color;
		line.Width = width;
		go.Components.Create<CapFxLifetime>().Life = life;
	}

	/// <summary>A straight additive beam with a glow at both ends.</summary>
	public static void Beam( Vector3 from, Vector3 to, Color color, float width = 2f, float life = 0.2f )
	{
		var scene = Game.ActiveScene;
		if ( !scene.IsValid() ) return; // ponytail: scripts can't read Application.IsDedicatedServer, so a dedicated server builds the effect too
		if ( from.Distance( to ) < 1f ) return;

		Arc( new List<Vector3> { from, to }, color * 1.5f, width * 3f, life );
		Glow( from, color, width * 3f, life );
		Glow( to, color, width * 5f, life * 2f );
	}

	/// <summary>Plays a CAP sound here: <paramref name="path"/> as CAP names it under sound/ ("zat/zat_shot1.mp3");
	/// several separated by '|' pick one at random.</summary>
	public static void Sound( string path, Vector3 position, float volume = 1f, float pitch = 1f )
	{
		if ( string.IsNullOrEmpty( path ) ) return;
		var choices = path.Split( '|' );
		Play( choices[Game.Random.Int( 0, choices.Length - 1 )], position, volume, pitch );
	}

	/// <summary>The same for one sound, handed back to whoever moves or stops it. Every CAP sound goes through here: it is
	/// turned down to the level of Sandbox's own (<see cref="CapLoudness"/>).</summary>
	public static SoundHandle Play( string file, Vector3 position, float volume = 1f, float pitch = 1f )
	{
		var dot = file.LastIndexOf( '.' );
		var name = (dot > 0 ? file.Substring( 0, dot ) : file).ToLowerInvariant();
		var handle = global::Sandbox.Sound.PlayFile( SoundFile.Load( "sounds/" + name + ".vsnd" ), volume * CapLoudness.Of( name ), pitch );
		if ( !handle.IsValid() ) return handle;
		handle.Distance = CapLoudness.Reach( name );
		handle.Position = position;
		return handle;
	}

	[Rpc.Broadcast( NetFlags.HostOnly )]
	public static void BroadcastSound( string path, Vector3 position, float volume, float pitch ) => Sound( path, position, volume, pitch );

	/// <summary>
	/// util.ScreenShake(pos, amplitude, freq, duration, radius): shakes this machine's camera when it is within
	/// <paramref name="radius"/>, fading with distance. Reuses the Sandbox prop impact camera effect. Local.
	/// </summary>
	public static void Shake( Vector3 position, float amplitude, float duration, float radius )
	{
		var scene = Game.ActiveScene;
		if ( !scene.IsValid() || scene.IsEditor ) return;
		var effects = scene.GetSystem<CameraEffectSystem>();
		var camera = scene.Camera;
		if ( effects is null || !camera.IsValid() || camera.WorldPosition.Distance( position ) >= radius ) return;
		var dir = (position - camera.WorldPosition).Normal;
		effects.Add( new PropImpactCameraEffect
		{
			Camera = camera, Epicenter = position, Radius = radius, Duration = duration,
			Amplitude = amplitude, Side = camera.WorldRotation.Right.Dot( dir )
		} );
	}

	[Rpc.Broadcast( NetFlags.HostOnly | NetFlags.Unreliable )]
	public static void BroadcastShake( Vector3 position, float amplitude, float duration, float radius ) => Shake( position, amplitude, duration, radius );

	[Rpc.Broadcast( NetFlags.HostOnly )]
	public static void BroadcastNuke( Vector3 position, float radius, Rotation tilt ) => Nuke( position, radius, tilt );

	[Rpc.Broadcast( NetFlags.HostOnly )]
	public static void BroadcastSatelliteBlast( Vector3 position ) => SatelliteBlast( position );

	[Rpc.Broadcast( NetFlags.HostOnly )]
	public static void BroadcastEnergyImpact( Vector3 position, Vector3 normal, Color color, float size ) => EnergyImpact( position, normal, color, size );

	[Rpc.Broadcast( NetFlags.HostOnly )]
	public static void BroadcastShieldHit( Vector3 position, Vector3 normal, Color color, float strength ) => ShieldHit( position, normal, color, strength );

	/// <summary>effects/sodan_cloak.lua: the air shivers around someone who vanishes or comes back. Local.</summary>
	public static void Veil( GameObject on, float life = 0.7f )
	{
		if ( !on.IsValid() ) return;
		var at = on.Components.Get<PlayerController>() is { } walker ? walker.EyePosition + walker.EyeAngles.Forward * 10f : on.GetBounds().Center;
		Ripple( at, Vector3.Zero, Vector3.Zero, new Vector2( 240f, 480f ), new Vector2( 140f, 280f ), life, 0.16f, on );
	}

	[Rpc.Broadcast( NetFlags.HostOnly )]
	public static void BroadcastVeil( GameObject on ) => Veil( on );

	/// <summary>effects/arthur_cloak.lua and arthur_cloak_light.lua, of Arthur's mantle and the obelisks: the air shivers for
	/// longer, in a white light; whoever goes sees everything whiten, and anything else glows. Local.</summary>
	public static void WhiteVeil( GameObject on )
	{
		if ( !on.IsValid() ) return;
		const float life = 1.7f;
		var player = on.Components.Get<PlayerController>();
		var at = player.IsValid() ? on.WorldPosition + Vector3.Up * 40f : on.GetBounds().Center;
		var lit = Local( "cap_fx_light", at );
		var light = lit.Components.Create<PointLight>();
		light.LightColor = Color.White * 2f;
		light.Radius = 500f;
		light.Shadows = false;
		var fade = lit.Components.Create<CapFxLifetime>();
		fade.Life = life;
		fade.FadeIn = 0.8f;
		if ( player.IsValid() )
		{
			Veil( on, life );
			if ( !on.IsProxy ) CapScreenFlash.Swell( life, 0.8f );
			return;
		}
		var glow = lit.Components.Create<SpriteRenderer>();
		glow.Sprite = GlowSprite();
		glow.Size = new Vector2( 340f, 340f );
		glow.Color = Color.White * 1.2f;
		glow.Additive = true;
		glow.Lighting = false;
		glow.Shadows = false;
		glow.Billboard = SpriteRenderer.BillboardMode.Always;
	}

	[Rpc.Broadcast( NetFlags.HostOnly )]
	public static void BroadcastWhiteVeil( GameObject on ) => WhiteVeil( on );

	/// <summary>effects/com_device_light.lua: only who changed bodies sees white, for a third of a second.</summary>
	[Rpc.Broadcast( NetFlags.HostOnly )]
	public static void BroadcastMindFlash( GameObject who )
	{
		if ( who.IsValid() && !who.IsProxy ) CapScreenFlash.White( 0.5f );
	}

	/// <summary>The bubble of a personal shield (<see cref="CapFxBubble"/>) and the air bent around it.</summary>
	[Rpc.Broadcast( NetFlags.HostOnly )]
	public static void BroadcastBubble( GameObject on, int way )
	{
		if ( !on.IsValid() || Local( "cap_fx_bubble", on.WorldPosition ) is not { } go ) return;
		var bubble = go.Components.Create<CapFxBubble>();
		bubble.On = on;
		bubble.Way = way;
		if ( way != 0 ) Ripple( on.WorldPosition + Vector3.Up * 38f, Vector3.Zero, Vector3.Zero, new Vector2( 60f, 120f ), new Vector2( 110f, 220f ), 1f, 0.14f, on );
	}

	/// <summary>
	/// A burnt mark on the wall at <paramref name="position"/> (util.Decal "SmallScorch"), <paramref name="size"/> units
	/// across, that goes after a while. Nothing on players and NPCs. Local.
	/// </summary>
	public static void Scorch( Vector3 position, Vector3 normal, float size )
	{
		var scene = Game.ActiveScene;
		if ( !scene.IsValid() || normal.IsNearZeroLength ) return;
		var tr = scene.Trace.Ray( position + normal * 8f, position - normal * 16f ).WithoutTags( "trigger", "player", "projectile", "playercontroller" ).Run();
		if ( !tr.Hit || !tr.Collider.IsValid() || CapCombat.IsLiving( CapCombat.DamageableOf( tr.GameObject ) as Component ) ) return;
		if ( GameResource.Load<DecalDefinition>( $"decals/scorchmarks/decal_scorchmark_0{Game.Random.Int( 1, 2 )}.decal" ) is not { } mark ) return;
		var go = scene.CreateObject();
		go.Name = "cap_fx_scorch";
		go.NetworkMode = NetworkMode.Never;
		go.Flags |= GameObjectFlags.NotSaved;
		go.WorldPosition = tr.HitPosition + tr.Normal;
		go.WorldRotation = Rotation.LookAt( -tr.Normal );
		if ( !tr.Collider.Static ) go.SetParent( tr.Collider.GameObject, true );
		var decal = go.Components.Create<Decal>();
		decal.Decals = new List<DecalDefinition> { mark };
		decal.Scale = size / MathF.Max( mark.Width, 1f );
		decal.Rotation = Game.Random.Float( 0f, 360f );
		decal.LifeTime = 30f;
		decal.Transient = true;
	}

	/// <summary>
	/// effects/tac_smoke.lua: thick white smoke thrown in every direction, that hangs for 12 to 14 seconds. CAP throws
	/// six times 64 puffs; 70 bigger ones hide as much. Local; see BroadcastSmoke.
	/// </summary>
	public static void Smoke( Vector3 position )
	{
		var scene = Game.ActiveScene;
		if ( !scene.IsValid() ) return;
		var sprite = Sprite.FromTexture( Texture.Load( "materials/particle/smoke01_g.png" ) );
		for ( var i = 0; i < 70; i++ )
		{
			var go = scene.CreateObject();
			go.Name = "cap_fx_smoke";
			go.NetworkMode = NetworkMode.Never;
			go.Flags |= GameObjectFlags.NotSaved;
			go.WorldPosition = position + Vector3.Up * 42f + Vector3.Random * 32f;
			var r = go.Components.Create<SpriteRenderer>();
			r.Sprite = sprite;
			var grey = Game.Random.Float( 0.82f, 1f );
			r.Color = new Color( grey, grey, grey, 0.75f );
			r.Lighting = true;
			r.Shadows = false;
			r.IsSorted = true;
			r.Billboard = SpriteRenderer.BillboardMode.Always;
			var puff = go.Components.Create<CapFxSpark>();
			// Speed 2000 against an air resistance of 570: about 350 units out
			var way = Vector3.Random.Normal;
			puff.Velocity = way.WithZ( MathF.Abs( way.z ) * 0.5f ) * Game.Random.Float( 250f, 720f );
			puff.Life = Game.Random.Float( 12f, 14f );
			puff.StartSize = 150f;
			puff.EndSize = 330f;
		}
	}

	[Rpc.Broadcast( NetFlags.HostOnly )]
	public static void BroadcastSmoke( Vector3 position ) => Smoke( position );

	/// <summary>One puff of smoke: drifts, grows and thins out (engines on fire, wreckage). Local.</summary>
	public static void Puff( Vector3 position, Vector3 velocity, Color color, float startSize, float endSize, float life )
	{
		var scene = Game.ActiveScene;
		if ( !scene.IsValid() ) return;
		var go = scene.CreateObject();
		go.Name = "cap_fx_puff";
		go.NetworkMode = NetworkMode.Never;
		go.Flags |= GameObjectFlags.NotSaved;
		go.WorldPosition = position;
		var r = go.Components.Create<SpriteRenderer>();
		r.Sprite = Sprite.FromTexture( Texture.Load( "materials/particle/smoke01_g.png" ) );
		r.Size = new Vector2( startSize, startSize );
		r.Color = color;
		r.Lighting = false;
		r.Shadows = false;
		r.IsSorted = true;
		r.Billboard = SpriteRenderer.BillboardMode.Always;
		var puff = go.Components.Create<CapFxSpark>();
		puff.Velocity = velocity;
		puff.Life = life;
		puff.StartSize = startSize;
		puff.EndSize = endSize;
	}

	/// <summary>effects/dirtyxplo.lua: the cloud a ship or a satellite leaves when it blows up: orange fire for three seconds
	/// and grey smoke for six. Local; CAP's 130 particles, here 30.</summary>
	public static void DirtyBlast( Vector3 position )
	{
		for ( var i = 0; i < 14; i++ )
		{
			var way = Vector3.Random;
			way = way.WithZ( Game.Random.Float( 0.1f, 1.5f ) );
			Puff( position + way * 40f, way * Game.Random.Float( 250f, 620f ), new Color( 0.59f, 0.59f, 0.55f, 0.85f ), 260f, 420f, Game.Random.Float( 4.5f, 6f ) );
		}
		for ( var i = 0; i < 16; i++ )
		{
			var way = Vector3.Random;
			way = way.WithZ( Game.Random.Float( 0.05f, 1.5f ) );
			Puff( position + way * 30f, way * Game.Random.Float( 120f, 380f ), new Color( 1f, 0.36f, 0.1f, 0.9f ), 190f, 250f, Game.Random.Float( 1.8f, 3f ) );
		}
	}

	[Rpc.Broadcast( NetFlags.HostOnly )]
	public static void BroadcastDirtyBlast( Vector3 position ) => DirtyBlast( position );

	/// <summary>effects/destiny_launch.lua: a bright cloud along the barrel for a second and thin smoke that hangs there. Local.</summary>
	public static void LaunchCloud( Vector3 muzzle, Vector3 way, Color color )
	{
		var points = new List<Vector3>();
		for ( var i = 0; i <= 10; i++ ) points.Add( muzzle + way * (i * 14f - 15f) );
		Arc( points, color * 0.7f, new Curve( new Curve.Frame( 0f, 6f ), new Curve.Frame( 0.25f, 52f ), new Curve.Frame( 1f, 4f ) ), 0.9f );
		for ( var i = 0; i < 5; i++ ) Puff( muzzle + way * (i * 26f), Vector3.Up * 6f + Vector3.Random * 6f, new Color( 0.59f, 0.59f, 0.59f, 0.2f ), 60f, 85f, 4f );
	}

	/// <summary>dart_harvester.lua Draw: a thin white beam and five pale strands that jump about, light where it ends. Local.</summary>
	public static void CullBeam( Vector3 from, Vector3 to )
	{
		Arc( new List<Vector3> { from, to }, Color.White * 1.6f, 14f, 0.25f );
		Glow( to, Color.White, 50f, 0.3f );
		if ( Local( "cap_fx_cull", from ) is { } go ) go.Components.Create<CapFxStrands>().To = to;
	}

	[Rpc.Broadcast( NetFlags.HostOnly )]
	public static void BroadcastCullBeam( Vector3 from, Vector3 to ) => CullBeam( from, to );

	/// <summary>
	/// A bullet from a CAP gun (their FireBullets): hits what is on the line, shields stop it, a tracer and sparks are
	/// shown. <paramref name="source"/> is the gun and is never hit. From 0 up, <paramref name="wait"/> makes it look like a
	/// machine gun's round (<see cref="Round"/>), seen that many seconds later. Host only. Returns where it ended.
	/// </summary>
	public static Vector3 Bullet( GameObject source, GameObject attacker, Vector3 from, Vector3 direction, float damage, Color tracer, float width = 2f, float range = 30000f, float wait = -1f )
	{
		if ( !Networking.IsHost || !source.IsValid() ) return from;
		var scene = source.Scene;
		var dir = direction.Normal;
		var tr = scene.Trace.Ray( from, from + dir * range ).IgnoreGameObjectHierarchy( source.Root ).WithoutTags( "trigger", "projectile" ).UseHitboxes().Run();
		var end = tr.EndPosition;
		var shield = CapShield.Stop( scene, from, ref end, damage / 20f, source );
		var normal = Vector3.Zero; // nothing struck: the shield shows its own hit
		if ( shield is null && tr.Hit )
		{
			if ( tr.GameObject.IsValid() ) CapCombat.Hurt( tr.GameObject, damage, attacker.IsValid() ? attacker : source, source, end, from );
			if ( tr.Body.IsValid() ) tr.Body.ApplyImpulseAt( end, dir * damage * 200f );
			CapStargate.IrisStruck( tr.Collider?.GameObject, end, tr.Normal );
			normal = tr.Normal;
		}
		if ( wait >= 0f ) Round( source, from, end, normal, tracer, width, wait );
		else BroadcastRailShot( from, end, normal, tracer, width );
		return end;
	}

	/// <summary>A machine gun's round: a flash at the muzzle of <paramref name="gun"/> and a thin, short tracer. The rounds
	/// fired together leave one after the other, by <paramref name="wait"/>.</summary>
	[Rpc.Broadcast( NetFlags.HostOnly | NetFlags.Unreliable )]
	public static void Round( GameObject gun, Vector3 from, Vector3 to, Vector3 normal, Color color, float width, float wait )
	{
		if ( RailShot( from, to, normal, color, width ) is not { } slug ) return;
		slug.Round = true;
		slug.Wait = wait;
		slug.Gun = gun;
	}

	/// <summary>
	/// effects/bullet_tracer.lua: a white-hot bar in a coloured glow that flies from the muzzle to where it hits, here with a
	/// faint trail behind it and <see cref="RailImpact"/> at the end. No impact when <paramref name="normal"/> is zero. Local.
	/// </summary>
	public static CapFxSlug RailShot( Vector3 from, Vector3 to, Vector3 normal, Color color, float width )
	{
		var scene = Game.ActiveScene;
		if ( !scene.IsValid() ) return null;
		var go = scene.CreateObject();
		go.Name = "cap_fx_slug";
		go.NetworkMode = NetworkMode.Never;
		go.Flags |= GameObjectFlags.NotSaved;
		go.WorldPosition = from;
		var slug = go.Components.Create<CapFxSlug>();
		slug.From = from;
		slug.To = to;
		slug.Normal = normal;
		slug.Color = color;
		slug.Width = width;
		return slug;
	}

	[Rpc.Broadcast( NetFlags.HostOnly | NetFlags.Unreliable )]
	public static void BroadcastRailShot( Vector3 from, Vector3 to, Vector3 normal, Color color, float width ) => RailShot( from, to, normal, color, width );

	/// <summary>A heavy bullet striking: the surface's own bullet impact (dust, chips, hole, sound), a flash, and hot sparks
	/// that bounce off it. Local.</summary>
	public static void RailImpact( Vector3 at, Vector3 normal, Vector3 way, Color color, float width )
	{
		var scene = Game.ActiveScene;
		if ( !scene.IsValid() ) return;
		var tr = scene.Trace.Ray( at + normal * 6f, at - normal * 12f ).WithoutTags( "trigger", "projectile", "playercontroller" ).UseHitboxes().Run();
		var living = tr.Hit && CapCombat.IsLiving( CapCombat.DamageableOf( tr.GameObject ) as Component );
		var surface = tr.Hit ? tr.Surface : null;
		var impact = surface?.PrefabCollection.BulletImpact ?? surface?.GetBaseSurface()?.PrefabCollection.BulletImpact;
		if ( impact.IsValid() )
		{
			var mark = impact.Clone( new Transform( at + normal, Rotation.LookAt( normal ) ) );
			mark.NetworkMode = NetworkMode.Never;
			mark.Flags |= GameObjectFlags.NotSaved;
			if ( tr.Collider.IsValid() && !tr.Collider.Static ) mark.SetParent( tr.GameObject, true );
		}
		var sound = surface?.SoundCollection.Bullet ?? surface?.GetBaseSurface()?.SoundCollection.Bullet;
		if ( sound is not null ) global::Sandbox.Sound.Play( sound, at );
		if ( living ) return;

		Glow( at + normal * 3f, Color.Lerp( color, Color.White, 0.4f ), 5f + 2.5f * width, 0.08f );
		var off = way - normal * 2f * Vector3.Dot( way, normal );
		for ( var i = 0; i < 3 + (int)width; i++ )
		{
			var go = scene.CreateObject();
			go.Name = "cap_fx_spark";
			go.NetworkMode = NetworkMode.Never;
			go.Flags |= GameObjectFlags.NotSaved;
			go.WorldPosition = at + normal * 2f;
			var spark = go.Components.Create<CapFxHotSpark>();
			spark.Velocity = (normal * 0.6f + off * 0.5f + Vector3.Random * 0.8f).Normal * Game.Random.Float( 200f, 700f );
			spark.Life = Game.Random.Float( 0.15f, 0.45f );
			spark.Width = Game.Random.Float( 0.8f, 1.6f );
		}
		if ( width >= 3f ) Puff( at + normal * 6f, normal * 70f + Vector3.Random * 40f, new Color( 0.62f, 0.6f, 0.56f, 0.3f ), 12f, 30f + 10f * width, 0.9f );
	}

	/// <summary>A tongue of flame: thickest near its root, thinning and fading to its tip.</summary>
	static void Flame( GameObject go, Vector3 at, Vector3 reach, float width, Color color )
	{
		var line = Streak( go );
		var points = new List<Vector3>();
		for ( var i = 0; i <= 8; i++ ) points.Add( at + reach * (i / 8f) );
		line.VectorPoints = points;
		line.Width = new Curve( new Curve.Frame( 0f, width * 0.3f ), new Curve.Frame( 0.25f, width ), new Curve.Frame( 1f, width * 0.1f ) );
		line.Color = new Gradient( new Gradient.ColorFrame( 0f, color ), new Gradient.ColorFrame( 0.35f, color ), new Gradient.ColorFrame( 1f, Color.Black ) );
	}

	/// <summary>A gun's muzzle as it fires: a flame ahead with three shorter ones around it, a flash and, when
	/// <paramref name="smoke"/>, a puff. Local.</summary>
	public static void MuzzleFlash( Vector3 at, Vector3 way, Color color, float size, bool smoke )
	{
		var scene = Game.ActiveScene;
		if ( !scene.IsValid() ) return;
		var go = scene.CreateObject();
		go.Name = "cap_fx_muzzle";
		go.NetworkMode = NetworkMode.Never;
		go.Flags |= GameObjectFlags.NotSaved;
		go.WorldPosition = at;
		var turn = Rotation.LookAt( way );
		var roll = Game.Random.Float( 0f, 120f );
		for ( var i = 0; i < 4; i++ )
		{
			var ahead = i == 0;
			var dir = ahead ? way : turn * Rotation.FromRoll( roll + 120f * i ) * Rotation.FromPitch( 42f ) * Vector3.Forward;
			var length = (ahead ? 58f : 24f) * size * Game.Random.Float( 0.75f, 1.25f );
			var wide = (ahead ? 13f : 7f) * size;
			Flame( go, at, dir * length, wide, color * 1.4f );
			Flame( go, at, dir * length * 0.6f, wide * 0.45f, Color.White * 1.4f );
		}
		go.Components.Create<CapFxBrief>();
		Glow( at + way * 8f * size, color, 13f * size, 0.06f );
		if ( smoke ) Puff( at + way * 14f * size, way * 60f + Vector3.Up * 24f + Vector3.Random * 10f, new Color( 0.75f, 0.75f, 0.78f, 0.22f ), 8f * size, 42f * size, 0.9f );
	}

	[Rpc.Broadcast( NetFlags.HostOnly )]
	public static void BroadcastGlow( Vector3 position, Color color, float size, float life ) => Glow( position, color, size, life );

	[Rpc.Broadcast( NetFlags.HostOnly )]
	public static void BroadcastBeam( Vector3 from, Vector3 to, Color color, float width ) => Beam( from, to, color, width );

	/// <summary>Moves <paramref name="go"/> on the machine that owns it (players move themselves).</summary>
	[Rpc.Broadcast( NetFlags.HostOnly )]
	public static void BroadcastPlace( GameObject go, Vector3 position )
	{
		if ( !go.IsValid() || go.IsProxy ) return;
		go.WorldPosition = position;
		go.Transform.ClearInterpolation();
	}
}

/// <summary>Removes a local effect object after <see cref="Life"/> seconds.</summary>
public sealed class CapFxLifetime : Component
{
	public float Life { get; set; } = 0.3f;
	/// <summary>Seconds to swell in before fading (0: starts at full).</summary>
	public float FadeIn { get; set; }
	TimeSince _born;
	SpriteRenderer _sprite;
	LineRenderer _line;
	PointLight _light;
	Color _spriteColor, _lightColor;
	readonly List<Vector2> _widths = new();

	protected override void OnStart()
	{
		_born = 0;
		_sprite = Components.Get<SpriteRenderer>();
		_line = Components.Get<LineRenderer>();
		_light = Components.Get<PointLight>();
		if ( _sprite.IsValid() ) _spriteColor = _sprite.Color;
		if ( _light.IsValid() ) _lightColor = _light.LightColor;
		if ( _line.IsValid() ) foreach ( var k in _line.Width.Frames ) _widths.Add( new Vector2( k.Time, k.Value ) );
	}

	protected override void OnUpdate()
	{
		if ( _born > Life ) { GameObject.Destroy(); return; }
		// Fade out over the last half of its life.
		var f = FadeIn > 0f && _born < FadeIn ? _born / FadeIn
			: FadeIn > 0f ? Math.Clamp( 1f - (_born - FadeIn) / (Life - FadeIn), 0f, 1f )
			: Math.Clamp( 2f * (1f - _born / Life), 0f, 1f );
		if ( _sprite.IsValid() ) _sprite.Color = _spriteColor * f;
		if ( _light.IsValid() ) _light.LightColor = _lightColor * f;
		if ( !_line.IsValid() || _widths.Count == 0 ) return;
		// Thinner and thinner, but of the same shape
		var frames = new List<Curve.Frame>();
		foreach ( var w in _widths ) frames.Add( new Curve.Frame( w.x, w.y * f ) );
		_line.Width = new Curve( frames.ToArray() );
	}
}

/// <summary>Gone after a twentieth of a second: three frames at 60.</summary>
public sealed class CapFxBrief : Component
{
	TimeSince _born;
	protected override void OnStart() { _born = 0; }
	protected override void OnUpdate() { if ( _born > 0.05f ) GameObject.Destroy(); }
}

/// <summary>The slug of <see cref="CapFx.RailShot"/> or the tracer of <see cref="CapFx.Round"/>, on its way.</summary>
public sealed class CapFxSlug : Component
{
	public Vector3 From { get; set; }
	public Vector3 To { get; set; }
	public Vector3 Normal { get; set; }
	public Color Color { get; set; }
	public float Width { get; set; } = 2f;
	public bool Round { get; set; }
	/// <summary>Seconds until a round leaves, and the gun it leaves from, which may have moved by then.</summary>
	public float Wait { get; set; }
	public GameObject Gun { get; set; }

	float Speed => Round ? 18000f : 30000f; // bullet_tracer.lua: 500 a frame
	Vector3 _muzzle;
	bool _waiting;
	const float TrailLife = 0.25f;
	TimeSince _born;
	LineRenderer _core, _glow, _trail;
	float _head, _far, _length;
	bool _landed;

	protected override void OnStart()
	{
		_born = 0;
		if ( Round )
		{
			_waiting = true;
			if ( Gun.IsValid() ) _muzzle = Gun.WorldTransform.PointToLocal( From );
			return;
		}
		_far = From.Distance( To );
		_length = 140f + 60f * Width;
		_head = Game.Random.Float( 0f, 400f ); // or every shot of a burst would be drawn at the same places
		var size = 8f + 4f * Width;
		_trail = CapFx.Streak( GameObject );
		_trail.Width = size * 0.45f;
		_glow = CapFx.Streak( GameObject );
		_glow.Width = new Curve( new Curve.Frame( 0f, size * 0.2f ), new Curve.Frame( 0.75f, size ), new Curve.Frame( 1f, size * 0.3f ) );
		_glow.Color = Fading( Color * 1.8f );
		_core = CapFx.Streak( GameObject );
		_core.Width = new Curve( new Curve.Frame( 0f, size * 0.1f ), new Curve.Frame( 0.75f, size * 0.42f ), new Curve.Frame( 1f, size * 0.15f ) );
		_core.Color = Fading( Color.White * 2f );
		Draw();
	}

	void Leave()
	{
		_waiting = false;
		if ( Gun.IsValid() ) From = Gun.WorldTransform.PointToWorld( _muzzle );
		_far = From.Distance( To );
		_length = 260f;
		CapFx.MuzzleFlash( From, (To - From).Normal, Color, Width * 0.5f, Game.Random.Int( 0, 3 ) == 0 );
		_glow = CapFx.Streak( GameObject );
		_glow.Width = new Curve( new Curve.Frame( 0f, Width * 0.4f ), new Curve.Frame( 0.8f, Width * 2.2f ), new Curve.Frame( 1f, Width ) );
		_glow.Color = Fading( Color * 0.8f );
		_core = CapFx.Streak( GameObject );
		_core.Width = new Curve( new Curve.Frame( 0f, Width * 0.2f ), new Curve.Frame( 0.8f, Width * 0.9f ), new Curve.Frame( 1f, Width * 0.5f ) );
		_core.Color = Fading( Color.Lerp( Color, Color.White, 0.5f ) * 1.8f );
		Draw();
	}

	/// <summary>From nothing at the tail to <paramref name="color"/> at the head.</summary>
	static Gradient Fading( Color color ) => new Gradient( new Gradient.ColorFrame( 0f, Color.Black ), new Gradient.ColorFrame( 0.6f, color ), new Gradient.ColorFrame( 1f, color ) );

	protected override void OnUpdate()
	{
		if ( _waiting )
		{
			if ( _born >= Wait ) Leave();
			return;
		}
		_head += Speed * Time.Delta;
		if ( !_landed && _head >= _far )
		{
			_landed = true;
			if ( !Normal.IsNearZeroLength ) CapFx.RailImpact( To, Normal, (To - From).Normal, Color, Width );
		}
		if ( _head - _length > _far && _born > TrailLife ) { GameObject.Destroy(); return; }
		Draw();
	}

	void Draw()
	{
		var way = (To - From).Normal;
		var front = From + way * Math.Min( _head, _far );
		var back = From + way * Math.Clamp( _head - _length, 0f, _far );
		var flying = front.Distance( back ) > 1f;
		_core.Enabled = _glow.Enabled = flying;
		if ( flying )
		{
			var points = new List<Vector3>();
			for ( var i = 0; i <= 6; i++ ) points.Add( Vector3.Lerp( back, front, i / 6f ) );
			_core.VectorPoints = points;
			_glow.VectorPoints = points;
		}
		if ( Round ) return;
		_trail.VectorPoints = new List<Vector3> { From, front };
		_trail.Color = Color * 0.35f * Math.Clamp( 1f - _born / TrailLife, 0f, 1f );
	}
}

/// <summary>A hot chip of <see cref="CapFx.RailImpact"/>: a short streak that flies, falls and cools.</summary>
public sealed class CapFxHotSpark : Component
{
	public Vector3 Velocity { get; set; }
	public float Life { get; set; } = 0.3f;
	public float Width { get; set; } = 1f;
	TimeSince _born;
	LineRenderer _line;

	protected override void OnStart()
	{
		_born = 0;
		_line = CapFx.Streak( GameObject );
		_line.Width = Width;
		Draw();
	}

	protected override void OnUpdate()
	{
		if ( _born > Life ) { GameObject.Destroy(); return; }
		Velocity += Vector3.Down * 800f * Time.Delta;
		WorldPosition += Velocity * Time.Delta;
		Draw();
	}

	void Draw()
	{
		var left = Math.Clamp( 1f - _born / Life, 0f, 1f );
		_line.VectorPoints = new List<Vector3> { WorldPosition - Velocity * 0.025f, WorldPosition };
		_line.Color = Color.Lerp( new Color( 1f, 0.35f, 0.08f ), new Color( 1f, 0.9f, 0.65f ), left ) * (0.4f + 1.6f * left);
	}
}

/// <summary>One spark of <see cref="CapFx.EnergyImpact"/>: flies, slows, shrinks and fades, then goes.</summary>
public sealed class CapFxSpark : Component
{
	public Vector3 Velocity { get; set; }
	public float Life { get; set; } = 0.5f;
	public float StartSize { get; set; } = 4f;
	public float EndSize { get; set; } = 1f;
	TimeSince _born;
	SpriteRenderer _sprite;
	Color _color;

	protected override void OnStart()
	{
		_born = 0;
		_sprite = Components.Get<SpriteRenderer>();
		if ( _sprite.IsValid() ) _color = _sprite.Color;
	}

	protected override void OnUpdate()
	{
		var t = _born / Life;
		if ( t >= 1f ) { GameObject.Destroy(); return; }
		WorldPosition += Velocity * Time.Delta;
		Velocity *= 1f - 2f * Time.Delta;
		if ( !_sprite.IsValid() ) return;
		var size = StartSize + (EndSize - StartSize) * t;
		_sprite.Size = new Vector2( size, size );
		// Additive sprites fade by darkening, the others by going see-through (late, as CAP's smoke does)
		_sprite.Color = _sprite.Additive ? _color * (1f - t) : _color.WithAlpha( _color.a * Math.Clamp( 2f * (1f - t), 0f, 1f ) );
	}
}
