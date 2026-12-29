// Port of CAP's shield system: shield_generator.lua + shield/init.lua + shield/modules/bullets.lua (aVoN),
// shield_core + shield_core_buble (ellipsoid city shield), ship_shield + ship_shield_generator.
// (reference/cap_lua/lua/entities/...)
//
// Ported: engage/disengage on Use or signal, strength that drains when hit and regenerates (faster when off, and
// with power near), depletion and the restore threshold, the -5..5 strength level (stronger = slower to
// regenerate, hungrier), stationary shields being 10x stronger, things inside when it engages may leave, owner
// immunity, shield identifiers (frequency), containment mode, blocking players/props/projectiles/bullets/blast
// damage; the bubble that shows for a second on engage, hits and collapse; the shield core's shapes, options window,
// opening emitter and Atlantis type (never weakens, drains a lot of power and stays off without any).
// Not ported: atmosphere, fire frequency, the "Allowed Players [ARRAY]" wire input (Signals carry no arrays),
// the "only one shield per place" rule, giving the engage energy back.

/// <summary>
/// A CAP energy shield: a bubble of semi-axes <see cref="Size"/> around the object.
/// Every machine pushes out the things it owns (players move themselves, the host moves props);
/// the host keeps the strength and cancels damage that crosses the bubble.
/// </summary>
[Title( "CAP Shield" ), Icon( "shield" ), Pip( PipCategory.Device )]
public class CapShield : CapDevice, Component.IPressable, Component.IDamageable.IEvents
{
	// ---- Settings ---------------------------------------------------------------------------------

	/// <summary>Semi-axes of the bubble in units (equal = sphere). CAP: Size, 1..2048.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Group( "Shield" )]
	public Vector3 Size { get; set; } = new( 150, 150, 150 );

	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Group( "Shield" )]
	public CapShieldShape Shape { get; set; }

	/// <summary>Centre of the bubble from the generator, in units.</summary>
	[Property, Sync( SyncFlags.FromHost ), Group( "Shield" )]
	public Vector3 Offset { get; set; }

	/// <summary>Pitch, yaw and roll of the bubble from the generator.</summary>
	[Property, Sync( SyncFlags.FromHost ), Group( "Shield" )]
	public Vector3 Tilt { get; set; }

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
	public bool ImmuneOwner { get; set; }

	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Group( "Shield" )]
	public bool DisableUse { get; set; }

	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Group( "Shield" )]
	public Color ShieldColor { get; set; } = new( 0.4f, 0.6f, 1f );

	/// <summary>Keeps the bubble visible, instead of only for a second when it goes up, is hit or goes down.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Group( "Shield" )]
	public bool AlwaysShow { get; set; }

	/// <summary>Shows the bubble for a second when it goes up, is hit or goes down.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Group( "Shield" )]
	public bool DrawBubble { get; set; } = true;

	/// <summary>What may go through makes the shield flash too (CAP: Show Effect when Passing Shield).</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Group( "Shield" )]
	public bool ShowPassing { get; set; }

	/// <summary>Stops people in noclip as well.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Group( "Shield" )]
	public bool AntiNoclip { get; set; }

	/// <summary>The shield never weakens, but only works with power in reach, and every hit and every second drains a lot of it.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Group( "Shield" )]
	public bool AtlantisType { get; set; }

	/// <summary>CAP's shield core: Use opens the options window (its owner's only), the emitter opens and closes.</summary>
	[Property, Group( "Shield" )] public bool IsCore { get; set; }

	/// <summary>Times the energy it uses when power sources are in reach (100 for the shield core).</summary>
	[Property, Group( "Shield" )] public float ConsumeMultiplier { get; set; } = 1f;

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
	public void StrengthInput( float level ) => SetLevel( level );

	[SignalInput( Id = nameof( FrequencyInput ) ), Title( "Frequency" )]
	public void FrequencyInput( float f ) { if ( Networking.IsHost ) Frequency = (int)f.Clamp( 0, 1500 ); }

	[SignalInput( Id = nameof( DisableUseInput ) ), Title( "Disable Use" )]
	public void DisableUseInput( bool off ) { if ( Networking.IsHost ) DisableUse = off; }

	// ---- Shape ------------------------------------------------------------------------------------

	public Vector3 BubblePosition => WorldPosition + WorldRotation * Offset;
	public Rotation BubbleRotation => WorldRotation * new Angles( Tilt.x, Tilt.y, Tilt.z ).ToRotation();
	public Vector3 BubbleCentre => BubblePosition + BubbleRotation * CapShieldRules.Centre( Shape, Size );
	public float MaxExtent => CapShieldRules.Extent( Shape, Size );

	Vector3 ToBubble( Vector3 world ) => BubbleRotation.Inverse * (world - BubblePosition);

	/// <summary>0 at the centre, 1 on the bubble.</summary>
	public float Depth( Vector3 world ) => CapShieldRules.Depth( Shape, ToBubble( world ), Size );

	public bool Contains( Vector3 world ) => Depth( world ) < 1f;

	/// <summary>The point <paramref name="margin"/> units outside (positive) or inside (negative) the bubble, in line with <paramref name="world"/>.</summary>
	Vector3 SurfacePoint( Vector3 world, float margin, out Vector3 normal )
	{
		var centre = CapShieldRules.Centre( Shape, Size );
		var dir = ToBubble( world ) - centre;
		if ( dir.LengthSquared < 0.0001f ) dir = Vector3.Up;
		var surface = centre + dir / CapShieldRules.Depth( Shape, centre + dir, Size );
		normal = BubbleRotation * CapShieldRules.Normal( Shape, surface, Size );
		return BubblePosition + BubbleRotation * surface + normal * margin;
	}

	/// <summary>Is <paramref name="point"/> shielded from something at <paramref name="from"/>? (CAP: StarGate.IsInShield.)
	/// <paramref name="ownRoot"/>'s own shield doesn't count.</summary>
	public static bool IsProtected( Scene scene, Vector3 point, Vector3 from, GameObject ownRoot = null ) =>
		scene.GetAllComponents<CapShield>().Any( s => s.Up && (ownRoot is null || s.GameObject.Root != ownRoot.Root) && s.Blocks( s.Contains( from ), s.Contains( point ) ) );

	/// <summary>Does it stop something going from outside (or inside) to inside (or outside)?</summary>
	bool Blocks( bool fromIn, bool toIn ) => Containment ? fromIn && !toIn : toIn && !fromIn;

	/// <summary>Is <paramref name="point"/> inside any working shield?</summary>
	public static bool IsInShield( Scene scene, Vector3 point ) => scene.GetAllComponents<CapShield>().Any( s => s.Up && s.Contains( point ) );

	/// <summary>
	/// The first shield a shot from <paramref name="from"/> to <paramref name="to"/> runs into, or null, and where
	/// (CAP: StarGate.Trace's shield entries). Shots leave a shield freely; a containment one keeps them in.
	/// <paramref name="shooter"/> goes through the shields that let them pass.
	/// </summary>
	public static CapShield Crossing( Scene scene, Vector3 from, Vector3 to, GameObject shooter, out Vector3 at, out Vector3 normal )
	{
		at = to;
		normal = Vector3.Zero;
		CapShield found = null;
		var best = 1f;
		foreach ( var s in scene.GetAllComponents<CapShield>() )
		{
			if ( !s.Up || !CapShieldRules.Cross( s.Shape, s.ToBubble( from ), s.ToBubble( to ), s.Size, out var enter, out var leave ) ) continue;
			var t = s.Containment ? leave : enter;
			if ( t < 0f || t >= best || s.Containment && enter > 0f ) continue;
			if ( shooter.IsValid() && s.IsAllowed( shooter.Root ) ) continue;
			best = t;
			found = s;
		}
		if ( found is null ) return null;
		at = from + (to - from) * best;
		normal = found.BubbleRotation * CapShieldRules.Normal( found.Shape, found.ToBubble( at ), found.Size );
		if ( found.Containment ) normal = -normal;
		return found;
	}

	/// <summary>
	/// Host: stops a shot at the first shield on its way, which takes <paramref name="strength"/>. Returns the shield
	/// or null, and moves <paramref name="to"/> to where the shot ends.
	/// </summary>
	public static CapShield Stop( Scene scene, Vector3 from, ref Vector3 to, float strength, GameObject shooter )
	{
		var shield = Crossing( scene, from, to, shooter, out var at, out var normal );
		if ( shield is null ) return null;
		to = at;
		shield.Hit( strength, at, normal );
		return shield;
	}

	// ---- Lifecycle --------------------------------------------------------------------------------

	readonly HashSet<GameObject> _inside = new();  // may be inside: there when it went up, allowed, or appeared inside
	readonly HashSet<GameObject> _outside = new(); // seen outside: blocked if it then turns up inside
	bool _wasUp;
	TimeSince _think;
	TimeUntil _regenAgain;
	ModelRenderer _bubbleA, _bubbleB;
	SkinnedModelRenderer _emitter;

	/// <summary>What the bubble is showing on this machine, since <see cref="_shown"/>.</summary>
	CapShieldFlash _flashing;
	TimeSince _shown = 10;
	CapWindow _window;

	protected override void OnStart()
	{
		_sinceStart = 0;
		if ( DrawGenerator && !CapDeviceParts.HasModel( this ) )
		{
			CapDeviceParts.Part( GameObject, "base", CapDeviceParts.Box, new Vector3( 0, 0, 6 ), new Vector3( 24, 24, 12 ), new Color( 0.3f, 0.3f, 0.32f ) );
			CapDeviceParts.Part( GameObject, "emitter", CapDeviceParts.Sphere, new Vector3( 0, 0, 16 ), new Vector3( 10, 10, 10 ), new Color( 0.5f, 0.7f, 1f ), false );
		}
		_bubbleA = MakeBubble( "materials/effects/shielda.vmat" );
		_bubbleB = MakeBubble( "materials/effects/shieldb.vmat" );
		if ( !IsCore ) return;
		_emitter = Components.Get<SkinnedModelRenderer>( FindMode.EverythingInDescendants );
		if ( Settled || !Networking.IsHost ) return;
		// Sandbox stands what it spawns on its lowest point: here the column under the emitter, which CAP sinks into the ground.
		Settled = true;
		if ( _emitter.IsValid() && _emitter.Model is { } model ) WorldPosition += WorldRotation.Up * model.RenderBounds.Mins.z * WorldScale.z;
	}

	/// <summary>The core has been let down onto its base: once, so that a copy or a saved one stays where it was.</summary>
	[Property, Hide] public bool Settled { get; set; }

	ModelRenderer MakeBubble( string material )
	{
		var go = new GameObject( GameObject, true, "bubble" ) { NetworkMode = NetworkMode.Never, Flags = GameObjectFlags.NotSaved };
		var r = go.Components.Create<ModelRenderer>();
		r.MaterialOverride = Material.Load( material );
		r.RenderType = ModelRenderer.ShadowRenderType.Off;
		go.Enabled = false;
		return r;
	}

	static readonly string[] BubbleModels = { "sphere", "box", "atlantis" };

	// effects/shield_engage.lua, shield_core_flash.lua: two copies of CAP's bubble with ripples scrolling opposite
	// ways, seen for a second: swelling and fading on engage, from full on a hit, shrinking away on collapse. A core
	// whose bubble always shows looks like Atlantis's: white, it rises from the ground for 5 s (shield_core_flash_atl.lua).
	protected override void OnUpdate()
	{
		if ( !_bubbleA.IsValid() || !_bubbleB.IsValid() ) return;
		var rises = IsCore && AlwaysShow;
		var t = (_shown / 1f).Clamp( 0, 1 );
		var alpha = 0f;
		var scale = Vector3.One;
		var risen = 1f;
		if ( _flashing == CapShieldFlash.Off && rises ) { risen = 1f - (_shown / 5f).Clamp( 0, 1 ); alpha = risen > 0 ? 0.5f : 0f; }
		else if ( _flashing == CapShieldFlash.Off ) { alpha = 140f * MathF.Pow( 1f - t, 10f ) / 255f; scale = Vector3.One * MathF.Pow( 1f - t, 5f ); }
		else if ( _flashing != CapShieldFlash.None && t < 1f )
			alpha = (MathF.Sin( (_flashing == CapShieldFlash.Hit ? 0.5f + t * 0.5f : t) * MathF.PI ) * 1.3f).Clamp( 0, 1 ) * (IsCore ? 140f : 70f) / 255f;
		if ( !DrawBubble && !IsCore ) alpha = 0f;
		if ( Up && AlwaysShow ) alpha = MathF.Max( alpha, rises ? 0.5f : 0.27f );
		if ( Up && rises && _flashing == CapShieldFlash.On ) risen = (_shown / 5f).Clamp( 0, 1 );
		if ( _window.IsValid() ) { alpha = 140f / 255f; scale = Vector3.One; risen = 1f; } // shield_core_preview.lua

		Show( _bubbleA, alpha, scale, risen );
		Show( _bubbleB, alpha, scale, risen );
	}

	/// <summary><paramref name="risen"/>: how much of it is out of the ground.</summary>
	void Show( ModelRenderer bubble, float alpha, Vector3 scale, float risen )
	{
		bubble.GameObject.Enabled = alpha > 0.004f;
		if ( alpha <= 0.004f ) return;
		var path = $"models/madman07/shields/{BubbleModels[(int)Shape]}.vmdl";
		if ( bubble.Model?.ResourcePath != path ) bubble.Model = Model.Load( path );
		bubble.WorldPosition = BubblePosition - BubbleRotation.Up * Size.z * (1f - risen);
		bubble.WorldRotation = BubbleRotation * CapDeviceParts.ModelToSource;
		// The model is 201 units per semi-axis, and turned: its x is the bubble's y.
		var s = Size * scale / 201f;
		bubble.WorldScale = new Vector3( s.y, s.x, s.z );
		bubble.Tint = (IsCore && AlwaysShow && !_window.IsValid() ? Color.White : ShieldColor).WithAlpha( alpha );
	}

	void Flash( CapShieldFlash kind )
	{
		if ( kind == CapShieldFlash.Hit && _flashing != CapShieldFlash.None && _shown < 0.04f ) return;
		_flashing = kind;
		_shown = 0;
	}

	protected override void OnFixedUpdate()
	{
		if ( Networking.IsHost && _think > 0.5f )
		{
			if ( Up ) CoverProps();
			_think = 0;
			Regenerate();
			ActiveSignal.Emit( this, Active );
			StrengthSignal.Emit( this, MathF.Floor( Strength ) );
		}

		var up = Up;
		if ( up && !_wasUp ) Capture();
		// shield_generator.lua: engage / disengage (every machine plays it from the synced state)
		if ( up != _wasUp && _sinceStart > 0.5f )
		{
			CapFx.Sound( up ? "shields/shield_engage.mp3" : "shields/shield_disengage.mp3", WorldPosition, 1f, Game.Random.Float( 0.9f, 1.1f ) );
			Flash( up ? CapShieldFlash.On : CapShieldFlash.Off );
		}
		_wasUp = up;
		if ( IsCore && Active != _emitterOpen ) MoveEmitter();
		if ( up ) Enforce();
	}

	bool _emitterOpen;

	/// <summary>The Destiny emitter opens or closes over 6 s and its lights change (shield_core EmmiterAnimation).</summary>
	void MoveEmitter()
	{
		_emitterOpen = Active;
		if ( !_emitter.IsValid() ) return;
		_emitter.Sequence.Looping = false;
		_emitter.Sequence.Name = Active ? "Open" : "Close";
		_emitter.Sequence.Time = _sinceStart > 0.5f ? 0 : 6f; // already open when it spawned: no show
		_emitter.MaterialGroup = Active ? "skin1" : "default";
		if ( _sinceStart > 0.5f ) CapFx.Sound( "shields/shield_core.wav", WorldPosition, 1f, 1f );
	}

	// ---- Host: on/off, strength -------------------------------------------------------------------

	public void SetActive( bool on )
	{
		if ( !Networking.IsHost ) { RequestActive( on ); return; }
		// CAP: fails to engage without strength, or with sources in reach that can't give the engage energy (500)
		if ( on && !Active && (Unpowered || Strength <= 0 || Depleted && Strength < RestoreThreshold || !CapEnergy.TryDraw( this, EngageEnergy )) )
		{
			CapFx.BroadcastSound( "button/ancient_button2.wav", WorldPosition, 0.8f, 0.6f );
			return;
		}
		Active = on;
	}

	[Rpc.Host]
	void RequestActive( bool on ) => SetActive( on );

	/// <summary>CAP's shield / engage_energy.</summary>
	const double EngageEnergy = 500;

	/// <summary>Changes the strength level; the current strength follows so switching back and forth gains nothing.</summary>
	void SetLevel( float level )
	{
		if ( !Networking.IsHost ) return;
		level = level.Clamp( -5, 5 );
		if ( level == StrengthLevel ) return;
		Strength = (Strength * CapShieldRules.StrengthMultiplier( StrengthLevel ) / CapShieldRules.StrengthMultiplier( level )).Clamp( 0, 100 );
		StrengthLevel = level;
	}

	/// <summary>shield_core Think: "minimal energy for making it work".</summary>
	const double LeastEnergy = 1000;

	/// <summary>An Atlantis type shield without enough power in reach. The one device that doesn't run for free when there is no
	/// source at all: drawing on them is what its type is.</summary>
	bool Unpowered => AtlantisType && CapEnergy.AvailableFor( this ) <= LeastEnergy;

	void Regenerate()
	{
		var powered = CapEnergy.SourcesFor( this ).Count > 0;
		var energy = powered ? CapEnergy.AvailableFor( this ) : 0;
		if ( AtlantisType && energy > LeastEnergy )
		{
			Strength = 100;
			Depleted = false;
		}
		else if ( AtlantisType && Active ) { SetActive( false ); return; }

		var regen = CapShieldRules.RegenDivisor( StrengthLevel );
		if ( Strength < 100 && _regenAgain <= 0 )
		{
			var m = Active || Depleted ? 1f : 2.5f; // disabled shields regenerate faster
			// CAP: with power, 1 to 4 times faster for 20 energy each; without any system for it, twice
			if ( powered ) m = MathF.Floor( m * (float)Math.Clamp( energy / 5000, 1, 4 ) );
			else m *= 2f;
			if ( !powered || CapEnergy.TryDraw( this, m * 20 ) ) Strength = (Strength + m / regen).Clamp( 0, 100 );
		}
		if ( Depleted && Strength >= (RestoreThreshold / regen).Clamp( 3, 40 ) ) Depleted = false;

		if ( !Up || !powered ) return;
		var upkeep = CapShieldRules.Upkeep( IsCore ? MaxExtent / 201f : MaxExtent, StrengthLevel ) * ConsumeMultiplier;
		if ( !CapEnergy.TryDraw( this, Math.Max( upkeep, 1 ) ) ) SetActive( false ); // no energy: it shuts down
	}

	/// <summary>Something hit the shield with <paramref name="strength"/> at <paramref name="at"/> (CAP: Hit).</summary>
	public void Hit( float strength, Vector3 at, Vector3 normal )
	{
		if ( !Networking.IsHost ) { RequestHit( strength, at, normal ); return; }
		var mult = CapShieldRules.StrengthMultiplier( StrengthLevel );
		var moving = GameObject.Root.Components.Get<Rigidbody>() is { } rb && rb.Velocity.Length >= 5;
		var divisor = moving ? 1f : 10f; // stationary_shield_multiplier
		if ( AtlantisType )
			CapEnergy.TryDraw( this, Math.Min( Math.Clamp( 200 * strength.Clamp( 1, 40 ) / (mult * divisor), 1, 10000 ) * 50, CapEnergy.AvailableFor( this ) ) );
		else Strength = (Strength - 2f * strength.Clamp( 1, 20 ) / (mult * divisor)).Clamp( 0, 100 );
		_regenAgain = 2.5f;
		if ( Strength < 1 ) { Strength = 0; Depleted = true; }
		ShowHit( strength, at, normal );
	}

	/// <summary>Host: leaves it this share of its strength (the Dakara wave), whatever its power.</summary>
	public void Weaken( float share, Vector3 from )
	{
		if ( !Networking.IsHost ) return;
		Strength *= share;
		_regenAgain = 2.5f;
		if ( Strength < 1 ) { Strength = 0; Depleted = true; }
		var at = SurfacePoint( from, 0, out var normal );
		ShowHit( 20f, at, normal );
	}

	/// <summary>Host: something wears it down all the time (water on the Jumper), <paramref name="amount"/> percent.</summary>
	public void Spend( float amount )
	{
		if ( !Networking.IsHost ) return;
		Strength = MathF.Max( 0f, Strength - amount );
		_regenAgain = 2.5f;
		if ( Strength < 1 ) { Strength = 0; Depleted = true; }
	}

	/// <summary>A hit coming from <paramref name="from"/>, shown on that side of the bubble.</summary>
	public void HitFrom( float strength, Vector3 from )
	{
		var at = SurfacePoint( from, 0, out var normal );
		Hit( strength, at, normal );
	}

	[Rpc.Host]
	void RequestHit( float strength, Vector3 at, Vector3 normal ) => Hit( strength, at, normal );

	TimeSince _sinceStart;
	TimeSince _sinceHitSound = 1;

	[Rpc.Broadcast]
	void ShowHit( float strength, Vector3 at, Vector3 normal )
	{
		Flash( CapShieldFlash.Hit );
		CapFx.ShieldHit( at, normal, ShieldColor, strength );
		// shield/init.lua Hit: shield_hit at most every 0.2-0.3 s
		if ( _sinceHitSound < 0.25f ) return;
		_sinceHitSound = 0;
		CapFx.Sound( "shields/shield_hit.mp3", at, Game.Random.Float( 0.7f, 1f ), Game.Random.Float( 0.9f, 1.1f ) );
	}

	// ---- Every machine: push out what it owns -----------------------------------------------------

	static Vector3 CenterOf( GameObject go ) => go.Components.Get<PlayerController>() is not null ? go.WorldPosition + Vector3.Up * 36 : go.WorldPosition;

	IEnumerable<GameObject> Nearby() =>
		CapCombat.UnitsIn( Scene, BubblePosition, MaxExtent * 1.25f + 128 )
			.Where( go => go.IsValid() && go != GameObject.Root );

	void Capture()
	{
		_inside.Clear();
		_outside.Clear();
		_touched.Clear();
		_passing.Clear();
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
		return CapShieldIdentifier.Identifies( Scene, go, Frequency );
	}

	bool Noclips( GameObject go ) => !AntiNoclip && go.Components.Get<PlayerController>() is not null
		&& go.Components.GetAll().OfType<NoclipMoveMode>().Any( m => m.Enabled );

	/// <summary>Which side of the bubble the things allowed through were on, to show them passing.</summary>
	readonly Dictionary<GameObject, bool> _passing = new();

	void WatchPassing( GameObject go, bool inside )
	{
		if ( _passing.TryGetValue( go, out var was ) && was == inside ) return;
		var known = _passing.ContainsKey( go );
		_passing[go] = inside;
		if ( !known ) return;
		var at = SurfacePoint( CenterOf( go ), 0, out var normal );
		ShowHit( 5f, at, normal );
	}

	static bool Movable( GameObject go ) =>
		go.Components.Get<PlayerController>() is not null || go.Components.Get<Rigidbody>() is { MotionEnabled: true };

	void Enforce()
	{
		if ( ShowPassing || ImmuneOwner )
			foreach ( var go in Nearby() )
				if ( !go.IsProxy && Movable( go ) && (ShowPassing && _inside.Contains( go ) || IsAllowed( go )) ) WatchPassing( go, Contains( CenterOf( go ) ) );
		if ( Containment )
		{
			foreach ( var go in Nearby() )
				if ( !go.IsProxy && Contains( CenterOf( go ) ) && Movable( go ) && !IsAllowed( go ) && !Noclips( go ) ) _inside.Add( go );
			foreach ( var go in _inside.ToList() )
			{
				// further out than the edge: it left by a gate, rings or a ship
				if ( !go.IsValid() || Depth( CenterOf( go ) ) > 1.3f ) { _inside.Remove( go ); continue; }
				if ( go.IsProxy || Contains( CenterOf( go ) ) || IsAllowed( go ) || Noclips( go ) ) continue;
				Push( go, -1f );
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
			if ( IsAllowed( go ) || Noclips( go ) || (!_outside.Contains( go ) && depth < 0.85f) ) { _inside.Add( go ); continue; }

			if ( go.Tags.Has( "projectile" ) )
			{
				HitFrom( 10, CenterOf( go ) );
				go.Destroy();
				continue;
			}
			if ( !Movable( go ) ) { _inside.Add( go ); continue; } // static things can't be pushed: let them be

			Push( go, 1f );
		}
	}

	/// <summary>Per object, the last time it touched the shield: one hit effect each half second.</summary>
	readonly Dictionary<GameObject, float> _touched = new();

	/// <summary>
	/// Stops <paramref name="go"/> at the bubble and throws it back (shield/init.lua Reflect): out, or in when
	/// <paramref name="side"/> is -1. Players leave at 600 u/s, props at 1000; props drain the shield by their
	/// momentum, players don't.
	/// </summary>
	void Push( GameObject go, float side )
	{
		var center = CenterOf( go );
		var edge = SurfacePoint( center, side, out var normal );
		normal *= side;
		// Back to the surface, but not into the floor or a wall behind it
		var tr = Scene.Trace.Ray( center, edge ).IgnoreGameObjectHierarchy( go ).IgnoreGameObjectHierarchy( GameObject.Root ).WithoutTags( "trigger", "player", "playercontroller" ).Run();
		go.WorldPosition += tr.EndPosition - center;
		go.Transform.ClearInterpolation();

		var strength = 5f;
		var player = go.Components.Get<PlayerController>();
		var body = player.IsValid() ? player.Body : go.Components.Get<Rigidbody>();
		if ( body.IsValid() )
		{
			if ( !player.IsValid() ) strength = MathF.Ceiling( body.Mass * body.Velocity.Length / (IsCore ? 10000f : 20000f) );
			body.Velocity = normal * (player.IsValid() ? 600f : 1000f);
		}

		if ( _touched.TryGetValue( go, out var last ) && Time.Now - last < 0.5f ) return;
		_touched[go] = Time.Now;
		if ( player.IsValid() ) ShowHit( strength, edge, normal );
		else Hit( strength, edge, normal );
	}

	// ---- Host: bullets and blasts crossing the bubble ---------------------------------------------

	void Component.IDamageable.IEvents.OnDamaging( Component.IDamageable.DamageEvent e )
	{
		if ( !Networking.IsHost || !Up || e.Cancelled || !e.Victim.IsValid() ) return;
		var from = StartOf( e.DamageInfo, e.Instigator );
		if ( !Blocks( Contains( from ), Contains( CenterOf( e.Victim.Root ) ) ) ) return;

		e.Cancelled = true;
		Absorb( e.Victim.Root, from, e.AcceptedDamage );
	}

	static Vector3 StartOf( DamageInfo info, GameObject instigator ) =>
		info.Origin != Vector3.Zero ? info.Origin
			: instigator.IsValid() ? instigator.WorldPosition
			: info.Attacker.IsValid() ? info.Attacker.WorldPosition : info.Position;

	/// <summary>Host: takes a hit meant for <paramref name="victim"/>, where it crosses the bubble.</summary>
	void Absorb( GameObject victim, Vector3 from, float damage )
	{
		var target = CenterOf( victim );
		var at = SurfacePoint( from, 0, out var normal );
		if ( CapShieldRules.Cross( Shape, ToBubble( from ), ToBubble( target ), Size, out var enter, out var leave ) )
		{
			at = from + (target - from) * (Contains( target ) ? enter : leave);
			SurfacePoint( at, 0, out normal );
		}
		Hit( damage / 20f, at, normal ); // shield/modules/bullets.lua
	}

	// Sandbox only asks before it hurts players and NPCs (OnDamaging). CAP's machines ask here (CapHull); a prop says it just
	// before it loses health, and gets as much back.

	/// <summary>Host: the shield that keeps <paramref name="info"/> from reaching <paramref name="victim"/>, or null. Not the
	/// victim's own: a ship takes its hits on it by itself.</summary>
	static CapShield Between( GameObject victim, DamageInfo info )
	{
		var from = StartOf( info, null );
		return victim.Scene.GetAllComponents<CapShield>().FirstOrDefault( s => s.Up && s.GameObject.Root != victim.Root && s.Blocks( s.Contains( from ), s.Contains( CenterOf( victim ) ) ) );
	}

	/// <summary>Host: true when a shield takes this hit instead of <paramref name="victim"/>.</summary>
	public static bool Stops( GameObject victim, DamageInfo info )
	{
		if ( Between( victim, info ) is not { } shield ) return false;
		shield.Absorb( victim, StartOf( info, null ), info.Damage );
		return true;
	}

	readonly HashSet<GameObject> _covered = new();

	void CoverProps()
	{
		_covered.RemoveWhere( go => !go.IsValid() );
		foreach ( var go in Nearby() )
		{
			if ( !_covered.Add( go ) ) continue;
			foreach ( var prop in go.Components.GetAll<Prop>( FindMode.EnabledInSelfAndDescendants ).ToList() )
				if ( !CapHull.Is( prop ) ) prop.OnPropTakeDamage += d => Spare( prop, d );
		}
	}

	void Spare( Prop prop, DamageInfo d )
	{
		// Several shields watch the same prop: only the one that stops the hit gives the health back
		if ( !this.IsValid() || !prop.IsValid() || Between( prop.GameObject, d ) != this ) return;
		prop.Health += d.Damage;
		Absorb( prop.GameObject, StartOf( d, null ), d.Damage );
	}

	// ---- Use --------------------------------------------------------------------------------------

	string State => Unpowered ? "no power in reach" : Depleted ? "depleted" : $"{(Active ? "on" : "off")}, {MathF.Floor( Strength )}%";

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e )
	{
		if ( DisableUse ) return null;
		if ( IsCore ) return new IPressable.Tooltip( $"Shield Core ({State})", "shield", CapFind.OwnedBy( GameObject, Connection.Local ) ? "Open its options" : null );
		return new IPressable.Tooltip( $"{(Active ? "Disengage" : "Engage")} shield ({State})", "shield", Hint );
	}

	bool IPressable.CanPress( IPressable.Event e ) => !DisableUse && (!IsCore || CapFind.OwnedBy( GameObject, Connection.Local ));

	bool IPressable.Press( IPressable.Event e )
	{
		if ( IsCore ) OpenOptions(); else if ( !Input.Down( "walk" ) || !OpenSettings() ) Work();
		return true;
	}

	/// <summary>By hand, on this player's machine.</summary>
	void Work()
	{
		if ( !Active && Unpowered ) Sandbox.UI.Notices.AddNotice( "error", new Color( 1f, 0.4f, 0.3f ), "An Atlantis type shield needs a ZPM or a generator that is on, within 1000", 5f );
		SetActive( !Active );
	}

	/// <summary>The options CAP's shield tool had, on Alt + Use.</summary>
	bool OpenSettings()
	{
		if ( !OpenSettings( "Shield Generator" ).IsValid() ) return false;
		return true;
	}

	static readonly Color[] Makes = { new Color( 1f, 128 / 255f, 59 / 255f ), new Color( 170 / 255f, 189 / 255f, 1f ), new Color( 124 / 255f, 1f, 189 / 255f ) };

	public override void Settings( CapSettings s )
	{
		s.Window?.Tab( "Shield" );
		s.Number( "Size", Size.x, 40f, 2048f, v => { Size = new Vector3( v, v, v ); if ( Up ) _wasUp = false; } );
		s.Number( "Faster - Stronger", StrengthLevel, -5f, 5f, v => { SetLevel( v ); }, 0.1f );
		s.Number( "Frequency", Frequency, 0f, 1500f, v => { Frequency = (int)v; } );
		s.Flag( "Immunity: you go through", ImmuneOwner, v => { ImmuneOwner = v; } );
		s.Flag( "Containment: keeps things in, not out", Containment, v => { Containment = v; if ( Up ) _wasUp = false; } );
		s.Flag( "Anti noclip", AntiNoclip, v => { AntiNoclip = v; } );
		s.Window?.Tab( "Looks" );
		s.Pick( "Colour of", new List<string> { "Goa'uld", "Asgard", "Alteran" }, Array.IndexOf( Makes, ShieldColor ), v => { ShieldColor = Makes[v]; } );
		s.Colour( "Colour", ShieldColor, v => { ShieldColor = v; } );
		s.Flag( "Draw the bubble", DrawBubble, v => { DrawBubble = v; } );
		s.Flag( "Always show the bubble", AlwaysShow, v => { AlwaysShow = v; } );
		s.Flag( "Show what passes through", ShowPassing, v => { ShowPassing = v; } );
	}

	/// <summary>
	/// CAP's "Shield Core Control Panel" (shield_core/cl_init.lua). The changes show and apply at once, with the
	/// bubble visible all along, where CAP moved the camera away and applied them on OK.
	/// </summary>
	void OpenOptions()
	{
		Vector3 size = Size, tilt = Tilt, offset = Offset;
		var color = ShieldColor;
		var level = StrengthLevel;
		var shape = (int)Shape;
		var immune = ImmuneOwner;
		var always = AlwaysShow;
		var atlantis = AtlantisType;
		void Send() => Configure( size, tilt, offset, color, shape, level, immune, always, atlantis );

		var w = CapWindow.Open( "Shield Core Control Panel", GameObject );
		w.Side = true;
		w.Tab( "Size" );
		w.Slider( "Size x", 40, 1600, size.x, 1, v => { size.x = v; Send(); } );
		w.Slider( "Size y", 40, 1600, size.y, 1, v => { size.y = v; Send(); } );
		w.Slider( "Size z", 40, 1600, size.z, 1, v => { size.z = v; Send(); } );
		w.Tab( "Angle" );
		w.Slider( "Pitch", -180, 180, tilt.x, 1, v => { tilt.x = v; Send(); } );
		w.Slider( "Yaw", -180, 180, tilt.y, 1, v => { tilt.y = v; Send(); } );
		w.Slider( "Roll", -180, 180, tilt.z, 1, v => { tilt.z = v; Send(); } );
		w.Tab( "Position" );
		w.Slider( "Position x", -512, 512, offset.x, 1, v => { offset.x = v; Send(); } );
		w.Slider( "Position y", -512, 512, offset.y, 1, v => { offset.y = v; Send(); } );
		w.Slider( "Position z", -512, 512, offset.z, 1, v => { offset.z = v; Send(); } );
		w.Tab( "Visual" );
		w.Choice( "Model", new List<string> { "Sphere", "Box", "Atlantis" }, shape, v => { shape = v; Send(); } );
		w.Slider( "Red", 0, 255, color.r * 255f, 1, v => { color.r = v / 255f; Send(); } );
		w.Slider( "Green", 0, 255, color.g * 255f, 1, v => { color.g = v / 255f; Send(); } );
		w.Slider( "Blue", 0, 255, color.b * 255f, 1, v => { color.b = v / 255f; Send(); } );
		w.Check( "Always show the bubble", always, v => { always = v; Send(); } );
		w.Tab( "Other" );
		w.Slider( "Faster - Stronger", -5, 5, level, 0.01f, v => { level = v; Send(); } );
		w.Info( "A stronger shield regenerates more slowly and uses more energy." );
		w.Check( "Immunity: you can always go and shoot through", immune, v => { immune = v; Send(); } );
		w.Check( "Atlantis type: up as long as it has power", atlantis, v => { atlantis = v; Send(); } );
		w.Info( "The Atlantis type never weakens. It needs a power source within 1000, and drains it fast." );
		w.AddCommand( Active ? "Disengage" : "Engage", () => { Work(); } );
		w.AddCommand( "Close", null );
		_window = w;
	}

	[Rpc.Host]
	void Configure( Vector3 size, Vector3 tilt, Vector3 offset, Color color, int shape, float level, bool immune, bool always, bool atlantis )
	{
		if ( !CapFind.OwnedBy( GameObject, Rpc.Caller ) ) return;
		Size = new Vector3( size.x.Clamp( 40, 1600 ), size.y.Clamp( 40, 1600 ), size.z.Clamp( 40, 1600 ) );
		Tilt = tilt;
		Offset = new Vector3( offset.x.Clamp( -512, 512 ), offset.y.Clamp( -512, 512 ), offset.z.Clamp( -512, 512 ) );
		ShieldColor = color.WithAlpha( 1f );
		Shape = (CapShieldShape)shape.Clamp( 0, 2 );
		SetLevel( level );
		ImmuneOwner = immune;
		AlwaysShow = always;
		AtlantisType = atlantis;
		if ( Up ) _wasUp = false; // the bubble moved: take note again of who is inside
	}
}
