// Port of CAP's bombs: naquadah_bomb.lua + gate_nuke.lua + gate_nuke_rings.lua (the nuke blast),
// directional_nuke.lua (shaped charge), wraith_bomb.lua (Wraith stun bomb), tac_bomb.lua (Ancient tac device).
//
// Ported: arm with Use or the Detonate signal, a countdown (Charging / Countdown outputs), abort, then:
//  - Nuke (naquadah bomb): everything within Yield not behind a shield is destroyed, plus a big blast;
//  - Explosive (shaped charge): a 250/250 blast in front of the charge;
//  - Stun (Wraith bomb): Yield 100..1000, Timer 5..60; living things in range take light damage and are knocked back;
//  - Tac: once armed it shoots up to 5 nearby players every 0.5 s, 50 shots, then is spent.
// Not ported: detonation/abort codes (Signals carry no strings yet), the HUD and timer menus, ragdoll stun
// (no ragdolling of other players from the host: a knockback stands in), the arm/abort code sounds (HL2). The nuke blast effect, its shake and the charge sound are ported.

public enum BombKind
{
	Nuke,
	Explosive,
	Stun,
	Tac,
}

/// <summary>A timed CAP bomb. Host-authoritative countdown.</summary>
[Title( "CAP Bomb" ), Icon( "brightness_high" ), Pip( PipCategory.Device )]
public class DeviceBomb : Component, Component.IPressable
{
	[Property, Group( "Bomb" )] public BombKind Kind { get; set; } = BombKind.Nuke;

	/// <summary>Blast / effect radius in units.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Group( "Bomb" )]
	public float Yield { get; set; } = 1500f;

	[Property, Group( "Bomb" )] public float Damage { get; set; } = 250f;

	/// <summary>Countdown in seconds once armed.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Range( 0, 600 ), Group( "Bomb" )]
	public float Timer { get; set; } = 10f;

	[Property, Group( "Bomb" )] public Color Color { get; set; } = new( 0.6f, 0.6f, 0.65f );

	[Sync( SyncFlags.FromHost )] public bool Armed { get; private set; }
	[Sync( SyncFlags.FromHost )] public float TimeLeft { get; private set; }

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool( Default = true ), Title( "Charging" )]
	public SignalOutput ChargingSignal { get; set; } = new();

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog, Title( "Countdown Timer" )]
	public SignalOutput CountdownSignal { get; set; } = new();

	[SignalInput( Id = nameof( DetonateInput ), Default = true ), Title( "Detonate" )]
	public void DetonateInput() => Arm();

	[SignalInput( Id = nameof( AbortInput ) ), Title( "Abort" )]
	public void AbortInput() => Abort();

	[SignalInput( Id = nameof( TimerInput ) ), Title( "Time to Destruct" )]
	public void TimerInput( float t ) { if ( Networking.IsHost && !Armed ) Timer = MathF.Max( 0, t ); }

	[SignalInput( Id = nameof( YieldInput ) ), Title( "Yield" )]
	public void YieldInput( float y ) { if ( Networking.IsHost ) Yield = Kind == BombKind.Stun ? y.Clamp( 100, 1000 ) : MathF.Max( 1, y ); }

	ModelRenderer _light;
	int _shots = 50;
	TimeSince _lastShot;

	protected override void OnStart()
	{
		if ( DeviceParts.HasModel( this ) ) return;
		var size = Kind switch { BombKind.Nuke => new Vector3( 40, 24, 24 ), BombKind.Tac => new Vector3( 10, 10, 10 ), _ => new Vector3( 20, 14, 10 ) };
		var model = Kind == BombKind.Tac ? DeviceParts.Sphere : DeviceParts.Box;
		DeviceParts.Part( GameObject, "casing", model, Vector3.Up * size.z * 0.5f, size, Color );
		_light = DeviceParts.Part( GameObject, "light", DeviceParts.Sphere, Vector3.Up * (size.z + 2), new Vector3( 4, 4, 4 ), Color.Green, false ).Components.Get<ModelRenderer>();
	}

	protected override void OnUpdate()
	{
		if ( !_light.IsValid() ) return;
		var blink = Armed && (Time.Now * (TimeLeft < 3 ? 8 : 2)) % 1 < 0.5f;
		_light.Tint = !Armed ? Color.Green : blink ? Color.Red : new Color( 0.2f, 0, 0 );
	}

	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost ) return;
		ChargingSignal.Emit( this, Armed );
		CountdownSignal.Emit( this, MathF.Ceiling( TimeLeft ) );
		if ( !Armed ) return;

		if ( Kind == BombKind.Tac ) { TacThink(); return; }

		TimeLeft -= Time.Delta;
		if ( TimeLeft <= 0 ) Detonate();
	}

	public void Arm()
	{
		if ( !Networking.IsHost ) { RequestArm( true ); return; }
		if ( Armed ) return;
		Armed = true;
		TimeLeft = Timer;
		if ( Kind == BombKind.Nuke ) CapFx.BroadcastSound( "weapons/overloader_charge.wav", WorldPosition, 1f, 1f ); // naquadah_bomb charge_start
	}

	public void Abort()
	{
		if ( !Networking.IsHost ) { RequestArm( false ); return; }
		Armed = false;
		TimeLeft = 0f;
	}

	[Rpc.Host]
	void RequestArm( bool arm ) { if ( arm ) Arm(); else Abort(); }

	/// <summary>Goes off now. Host only.</summary>
	public void Detonate()
	{
		if ( !Networking.IsHost ) return;
		var pos = WorldPosition + Vector3.Up * 10;
		switch ( Kind )
		{
			case BombKind.Nuke:
				// CAP gate_nuke: lethal core, falloff damage further out; shields protect what they cover
				DeviceParts.Explode( GameObject, pos, MathF.Min( Yield, 1000 ), Damage );
				CapFx.BroadcastNuke( pos, Yield );
				DeviceParts.Obliterate( Scene, GameObject, pos, Yield );
				DeviceParts.Damage( Scene, GameObject, pos, Yield * 2, 300 );
				break;
			case BombKind.Explosive:
				DeviceParts.Explode( GameObject, pos + WorldRotation.Forward * 60, 250, 250 );
				break;
			case BombKind.Stun:
				Stun( pos );
				break;
		}
		GameObject.Destroy();
	}

	void Stun( Vector3 pos )
	{
		foreach ( var go in Scene.FindInPhysics( new Sphere( pos, Yield ) ).Select( x => x.Root ).Distinct().ToList() )
		{
			if ( CapShield.IsProtected( Scene, go.WorldPosition, pos ) ) continue;
			var dmg = new DamageInfo( 5, GameObject, null ) { Origin = pos, Position = go.WorldPosition };
			foreach ( var d in go.Components.GetAll<Component.IDamageable>( FindMode.EnabledInSelfAndDescendants ) ) d.OnDamage( dmg );
			KnockBack( go, (go.WorldPosition - pos).Normal * 400 + Vector3.Up * 200 );
		}
	}

	/// <summary>Pushes a player (on their own machine) or a prop.</summary>
	static void KnockBack( GameObject go, Vector3 velocity )
	{
		if ( go.Components.Get<PlayerController>() is not null ) KnockPlayer( go, velocity ); // players move themselves
		else if ( go.Components.Get<Rigidbody>() is { } rb ) rb.Velocity += velocity;
	}

	[Rpc.Broadcast( NetFlags.HostOnly )]
	static void KnockPlayer( GameObject go, Vector3 velocity )
	{
		if ( !go.IsValid() || go.IsProxy ) return;
		if ( go.Components.Get<PlayerController>() is { Body: { } body } ) body.Velocity += velocity;
	}

	void TacThink()
	{
		if ( _lastShot < 0.5f ) return;
		_lastShot = 0;
		var owner = DeviceParts.OwnerOf( GameObject );
		var targets = Scene.GetAllComponents<PlayerController>()
			.Where( p => p.WorldPosition.Distance( WorldPosition ) < 800 && (owner is null || p.Network.Owner != owner) )
			.OrderBy( p => p.WorldPosition.DistanceSquared( WorldPosition ) ).Take( 5 ).ToList();
		foreach ( var p in targets )
		{
			var at = p.WorldPosition + Vector3.Up * 40;
			if ( CapShield.IsProtected( Scene, at, WorldPosition ) ) continue;
			var dmg = new DamageInfo( 200, GameObject, null ) { Origin = WorldPosition, Position = at }; // CAP tac bullet damage
			foreach ( var d in p.GameObject.Components.GetAll<Component.IDamageable>( FindMode.EnabledInSelfAndDescendants ) ) d.OnDamage( dmg );
			if ( --_shots <= 0 ) { GameObject.Destroy(); return; }
		}
	}

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) =>
		Armed ? new IPressable.Tooltip( Kind == BombKind.Tac ? "Disarm" : $"Abort ({MathF.Ceiling( TimeLeft )} s)", "cancel", null )
			: new IPressable.Tooltip( Kind == BombKind.Tac ? "Activate" : $"Arm ({Timer} s)", "timer", null );

	bool IPressable.CanPress( IPressable.Event e ) => true;

	bool IPressable.Press( IPressable.Event e )
	{
		if ( Armed ) Abort(); else Arm();
		return true;
	}
}
