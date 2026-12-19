// Port of CAP's shield system: shield_generator.lua + shield/init.lua + shield/modules/bullets.lua (aVoN),
// shield_core + shield_core_buble (ellipsoid city shield), ship_shield + ship_shield_generator.
// (reference/cap_lua/lua/entities/...)
//
// Ported: engage/disengage on Use or signal, strength that drains when hit and regenerates (faster when off),
// depletion and the restore threshold, the -5..5 strength level (stronger = slower to regenerate),
// stationary shields being 10x stronger, things inside when it engages may leave, owner immunity,
// shield identifiers (frequency), containment mode, blocking players/props/projectiles/bullets/blast
// damage, a bubble visual that flashes when hit. Sphere and ellipsoid (shield core) shapes.
// Not ported: energy cost (no power system yet), atmosphere, fire frequency, the "Allowed Players [ARRAY]"
// wire input (Signals carry no arrays), the "only one shield per place" rule.

/// <summary>
/// A CAP energy shield. The bubble is an ellipsoid of semi-axes <see cref="Size"/> around the object.
/// Every machine pushes out the things it owns (players move themselves, the host moves props);
/// the host keeps the strength and cancels damage that crosses the bubble.
/// </summary>
[Title( "CAP Shield" ), Icon( "shield" ), Pip( PipCategory.Device )]
public class CapShield : Component, Component.IPressable, Component.IDamageable.IEvents
{
	// ---- Settings ---------------------------------------------------------------------------------

	/// <summary>Semi-axes of the bubble in units (equal = sphere). CAP: Size, 1..2048.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Group( "Shield" )]
	public Vector3 Size { get; set; } = new( 150, 150, 150 );

	/// <summary>-5 (weak, regenerates fast) .. 5 (strong, regenerates slowly). CAP wire input "Strength".</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Range( -5, 5 ), Group( "Shield" )]
	public float StrengthLevel { get; set; }

	/// <summary>Shield identifiers on this frequency let their carrier through.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Range( 0, 1500 ), Group( "Shield" )]
	public int Frequency { get; set; }

	/// <summary>Keeps what is inside in, instead of keeping the outside out.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Group( "Shield" )]
	public bool Containment { get; set; }

	/// <summary>The player who spawned the shield can walk through it.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Group( "Shield" )]
	public bool ImmuneOwner { get; set; } = true;

	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Group( "Shield" )]
	public bool DisableUse { get; set; }

	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Group( "Shield" )]
	public Color ShieldColor { get; set; } = new( 0.4f, 0.6f, 1f );

	/// <summary>Strength (%) a depleted shield must regain before it works again (CAP restore_thresold).</summary>
	[Property, Group( "Shield" )] public float RestoreThreshold { get; set; } = 15f;

	/// <summary>Where the generator body sits; false for a shield that only exists as a bubble (ship shields welded to a hull).</summary>
	[Property, Group( "Shield" )] public bool DrawGenerator { get; set; } = true;

	// ---- State ------------------------------------------------------------------------------------

	[Sync( SyncFlags.FromHost )] public bool Active { get; private set; }
	[Sync( SyncFlags.FromHost )] public float Strength { get; private set; } = 100f;
	[Sync( SyncFlags.FromHost )] public bool Depleted { get; private set; }

	/// <summary>True while the bubble blocks things.</summary>
	public bool Up => Active && !Depleted;

	// ---- Signals (CAP wire: Activate, Strength, Disable Use, Frequency / Active, Strength) ---------

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool( Default = true ), Title( "Active" )]
	public SignalOutput ActiveSignal { get; set; } = new();

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog, Title( "Strength" )]
	public SignalOutput StrengthSignal { get; set; } = new();

	[SignalInput( Id = nameof( ActivateInput ), Default = true ), Title( "Activate" )]
	public void ActivateInput( bool on ) => SetActive( on );

	[SignalInput( Id = nameof( StrengthInput ) ), Title( "Strength Level" )]
	public void StrengthInput( float level ) { if ( Networking.IsHost ) StrengthLevel = level.Clamp( -5, 5 ); }

	[SignalInput( Id = nameof( FrequencyInput ) ), Title( "Frequency" )]
	public void FrequencyInput( float f ) { if ( Networking.IsHost ) Frequency = (int)f.Clamp( 0, 1500 ); }

	[SignalInput( Id = nameof( DisableUseInput ) ), Title( "Disable Use" )]
	public void DisableUseInput( bool off ) { if ( Networking.IsHost ) DisableUse = off; }

	// ---- Shape ------------------------------------------------------------------------------------

	public float MaxExtent => MathF.Max( Size.x, MathF.Max( Size.y, Size.z ) );

	/// <summary>0 at the centre, 1 on the bubble.</summary>
	public float Depth( Vector3 world )
	{
		var local = WorldTransform.PointToLocal( world ) * WorldScale; // undo object scale: Size is in world units
		return (local / Size).Length;
	}

	public bool Contains( Vector3 world ) => Depth( world ) < 1f;

	/// <summary>The point <paramref name="margin"/> units outside (positive) or inside (negative) the bubble, in line with <paramref name="world"/>.</summary>
	Vector3 SurfacePoint( Vector3 world, float margin, out Vector3 normal )
	{
		var local = WorldTransform.PointToLocal( world ) * WorldScale;
		var dir = local / Size;
		if ( dir.LengthSquared < 0.0001f ) dir = Vector3.Up;
		var surface = dir.Normal * Size;
		normal = WorldRotation * (surface / (Size * Size)).Normal;
		return WorldPosition + WorldRotation * surface + normal * margin;
	}

	/// <summary>Is <paramref name="point"/> shielded from something at <paramref name="from"/>? (CAP: StarGate.IsInShield.)</summary>
	public static bool IsProtected( Scene scene, Vector3 point, Vector3 from ) => Blocking( scene, point, from ) is not null;

	/// <summary>The shield that stops something going from <paramref name="from"/> to <paramref name="point"/>, or null.</summary>
	public static CapShield Blocking( Scene scene, Vector3 point, Vector3 from ) =>
		scene.GetAllComponents<CapShield>().FirstOrDefault( s => s.Up && s.Contains( point ) != s.Contains( from ) && (s.Contains( point ) || s.Containment) );

	/// <summary>Is <paramref name="point"/> inside any working shield?</summary>
	public static bool IsInShield( Scene scene, Vector3 point ) => scene.GetAllComponents<CapShield>().Any( s => s.Up && s.Contains( point ) );

	// ---- Lifecycle --------------------------------------------------------------------------------

	readonly HashSet<GameObject> _inside = new();  // may be inside: there when it went up, allowed, or appeared inside
	readonly HashSet<GameObject> _outside = new(); // seen outside: blocked if it then turns up inside
	bool _wasUp;
	TimeSince _think;
	TimeSince _flash = 10;
	GameObject _bubble;

	protected override void OnStart()
	{
		if ( DrawGenerator && !DeviceParts.HasModel( this ) )
		{
			DeviceParts.Part( GameObject, "base", DeviceParts.Box, new Vector3( 0, 0, 6 ), new Vector3( 24, 24, 12 ), new Color( 0.3f, 0.3f, 0.32f ) );
			DeviceParts.Part( GameObject, "emitter", DeviceParts.Sphere, new Vector3( 0, 0, 16 ), new Vector3( 10, 10, 10 ), new Color( 0.5f, 0.7f, 1f ), false );
		}
		_bubble = DeviceParts.Part( GameObject, "bubble", DeviceParts.Sphere, Vector3.Zero, Vector3.One, ShieldColor, false );
		_bubble.Enabled = false;
	}

	protected override void OnUpdate()
	{
		if ( !_bubble.IsValid() ) return;
		_bubble.Enabled = Up;
		if ( !Up ) return;
		_bubble.WorldScale = Size * 2f / DeviceParts.Sphere.Bounds.Size;
		_bubble.WorldRotation = WorldRotation;
		var hit = 1f - (_flash / 0.3f).Clamp( 0, 1 );
		var c = ShieldColor;
		DeviceParts.Tint( _bubble, new Color( c.r + hit * 0.5f, c.g + hit * 0.5f, c.b + hit * 0.5f, 0.2f + hit * 0.4f ) );
	}

	protected override void OnFixedUpdate()
	{
		if ( Networking.IsHost && _think > 0.5f )
		{
			_think = 0;
			Regenerate();
			ActiveSignal.Emit( this, Active );
			StrengthSignal.Emit( this, MathF.Floor( Strength ) );
		}

		var up = Up;
		if ( up && !_wasUp ) Capture();
		// shield_generator.lua: engage / disengage (every machine plays it from the synced state)
		if ( up != _wasUp && _sinceStart > 0.5f )
			CapFx.Sound( up ? "shields/shield_engage.mp3" : "shields/shield_disengage.mp3", WorldPosition, 1f, Game.Random.Float( 0.9f, 1.1f ) );
		_wasUp = up;
		if ( up ) Enforce();
	}

	// ---- Host: on/off, strength -------------------------------------------------------------------

	public void SetActive( bool on )
	{
		if ( !Networking.IsHost ) { RequestActive( on ); return; }
		if ( on && (Strength <= 0 || Depleted && Strength < RestoreThreshold) ) return; // CAP: fail to engage
		Active = on;
	}

	[Rpc.Host]
	void RequestActive( bool on ) => SetActive( on );

	// Strength level -> (damage multiplier, regen divisor): +n hits harder and regenerates slower.
	float StrengthMult() { var n = (float)StrengthLevel.Clamp( -5, 5 ); return n > 0 ? n + 1 : MathF.Pow( 1f / (1f - n), 1.5f ); }
	float RegenMult() { var n = (float)StrengthLevel.Clamp( -5, 5 ); return n > 0 ? MathF.Pow( n + 1, 1.5f ) : 1f / (1f - n); }

	void Regenerate()
	{
		var regen = RegenMult();
		if ( Strength < 100 )
		{
			var m = Active || Depleted ? 1f : 2.5f; // disabled shields regenerate faster
			m *= 2f;                                 // CAP: no resource distribution -> twice as fast
			Strength = (Strength + m / regen).Clamp( 0, 100 );
		}
		if ( Depleted && Strength >= (RestoreThreshold / regen).Clamp( 3, 40 ) ) Depleted = false;
	}

	/// <summary>Something hit the shield with <paramref name="strength"/> (CAP: Hit). Host only.</summary>
	public void Hit( float strength )
	{
		if ( !Networking.IsHost ) { RequestHit( strength ); return; }
		var mult = StrengthMult();
		var moving = GameObject.Root.Components.Get<Rigidbody>() is { } rb && rb.Velocity.Length >= 5;
		var divisor = moving ? 1f : 10f; // stationary_shield_multiplier
		Strength = (Strength - 2f * strength.Clamp( 1, 20 ) / (mult * divisor)).Clamp( 0, 100 );
		if ( Strength <= 0 ) Depleted = true;
		Flash();
	}

	[Rpc.Host]
	void RequestHit( float strength ) => Hit( strength );

	TimeSince _sinceStart;
	TimeSince _sinceHitSound = 1;

	[Rpc.Broadcast]
	void Flash()
	{
		_flash = 0;
		// shield/init.lua Hit: shield_hit at most every 0.2-0.3 s
		if ( _sinceHitSound < 0.25f ) return;
		_sinceHitSound = 0;
		CapFx.Sound( "shields/shield_hit.mp3", WorldPosition, Game.Random.Float( 0.7f, 1f ), Game.Random.Float( 0.9f, 1.1f ) );
	}

	// ---- Every machine: push out what it owns -----------------------------------------------------

	static Vector3 CenterOf( GameObject go ) => go.Components.Get<PlayerController>() is not null ? go.WorldPosition + Vector3.Up * 36 : go.WorldPosition;

	IEnumerable<GameObject> Nearby() =>
		Scene.FindInPhysics( new Sphere( WorldPosition, MaxExtent * 1.25f + 128 ) ).Select( x => x.Root ).Distinct()
			.Where( go => go.IsValid() && go != GameObject.Root );

	void Capture()
	{
		_inside.Clear();
		_outside.Clear();
		foreach ( var go in Nearby() )
			if ( Contains( CenterOf( go ) ) ) _inside.Add( go );
	}

	/// <summary>Owner immunity and shield identifiers.</summary>
	public bool IsAllowed( GameObject go )
	{
		if ( ImmuneOwner && go.Components.Get<PlayerController>() is not null )
		{
			var owner = GameObject.Root.Components.Get<Ownable>()?.Owner;
			if ( owner is not null && go.Network.Owner == owner ) return true;
		}
		return ShieldIdentifier.Identifies( Scene, go, Frequency );
	}

	static bool Movable( GameObject go ) =>
		go.Components.Get<PlayerController>() is not null || go.Components.Get<Rigidbody>() is { MotionEnabled: true };

	void Enforce()
	{
		if ( Containment )
		{
			foreach ( var go in Nearby() )
				if ( !go.IsProxy && Contains( CenterOf( go ) ) && Movable( go ) && !IsAllowed( go ) ) _inside.Add( go );
			foreach ( var go in _inside.ToList() )
			{
				if ( !go.IsValid() ) { _inside.Remove( go ); continue; }
				if ( go.IsProxy || Contains( CenterOf( go ) ) || IsAllowed( go ) ) continue;
				Push( go, -32 );
			}
			return;
		}

		// Things that were inside may leave; once out, they are blocked like anything else (CAP EndTouch).
		_inside.RemoveWhere( go => !go.IsValid() || Depth( CenterOf( go ) ) > 1.1f );
		_outside.RemoveWhere( go => !go.IsValid() || Depth( CenterOf( go ) ) > 2.5f );

		foreach ( var go in Nearby() )
		{
			if ( go.IsProxy || _inside.Contains( go ) ) continue;
			var depth = Depth( CenterOf( go ) );
			if ( depth >= 1f ) { _outside.Add( go ); continue; }
			// Only crossing the bubble is blocked: something that first shows up well inside (spawned there,
			// respawned, arrived by gate, a defender's own rocket) belongs inside.
			if ( IsAllowed( go ) || (!_outside.Contains( go ) && depth < 0.85f) ) { _inside.Add( go ); continue; }

			if ( go.Tags.Has( "projectile" ) )
			{
				Hit( 10 );
				go.Destroy();
				continue;
			}
			if ( !Movable( go ) ) { _inside.Add( go ); continue; } // static things can't be pushed: let them be

			var speed = Push( go, 32 );
			if ( speed > 200 ) Hit( speed / 100f );
		}
	}

	/// <summary>Moves <paramref name="go"/> to <paramref name="margin"/> units off the bubble and bounces its velocity. Returns its speed.</summary>
	float Push( GameObject go, float margin )
	{
		var center = CenterOf( go );
		var target = SurfacePoint( center, margin, out var normal );
		if ( margin < 0 ) normal = -normal;
		go.WorldPosition += target - center;
		go.Transform.ClearInterpolation();

		static Vector3 Bounce( Vector3 v, Vector3 n ) => v.Dot( n ) < 0 ? (v - 2f * v.Dot( n ) * n) * 0.5f : v;

		if ( go.Components.Get<PlayerController>() is { } player )
		{
			var speed = player.Velocity.Length;
			if ( player.Body is { } pb ) pb.Velocity = Bounce( pb.Velocity, normal );
			return speed;
		}
		if ( go.Components.Get<Rigidbody>() is { } body )
		{
			var speed = body.Velocity.Length;
			body.Velocity = Bounce( body.Velocity, normal );
			return speed;
		}
		return 0;
	}

	// ---- Host: bullets and blasts crossing the bubble ---------------------------------------------

	void Component.IDamageable.IEvents.OnDamaging( Component.IDamageable.DamageEvent e )
	{
		if ( !Networking.IsHost || !Up || e.Cancelled || !e.Victim.IsValid() ) return;
		var info = e.DamageInfo;
		var from = info.Origin != Vector3.Zero ? info.Origin
			: e.Instigator.IsValid() ? e.Instigator.WorldPosition
			: info.Attacker.IsValid() ? info.Attacker.WorldPosition : info.Position;

		var victimIn = Contains( CenterOf( e.Victim.Root ) );
		var fromIn = Contains( from );
		var blocked = Containment ? victimIn != fromIn : victimIn && !fromIn;
		if ( !blocked ) return;

		e.Cancelled = true;
		Hit( e.AcceptedDamage / 5f );
	}

	// ---- Use --------------------------------------------------------------------------------------

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e )
	{
		if ( DisableUse ) return null;
		var state = Depleted ? "depleted" : $"{MathF.Floor( Strength )}%";
		return new IPressable.Tooltip( Active ? $"Disengage shield ({state})" : $"Engage shield ({state})", "shield", null );
	}

	bool IPressable.CanPress( IPressable.Event e ) => !DisableUse;

	bool IPressable.Press( IPressable.Event e )
	{
		SetActive( !Active );
		return true;
	}
}
