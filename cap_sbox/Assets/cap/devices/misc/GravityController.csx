// reference/cap_lua/lua/entities/gravitycontroller.lua (WeltEnSTurm) and its tool's defaults
// (weapons/gmod_tool/stools/gravitycontroller.lua convtable).
// Not ported: the SGA power node mode, height above ground, key binds (Wire covers them), the loop sound
// (an HL2 sound CAP does not ship).

/// <summary>
/// Weld it to a contraption and press it: while active, gravity is off for every body welded to it and its
/// velocity is braked, so the contraption floats in place. Hover mode holds the controller at a height.
/// </summary>
[Title( "Gravity Controller" ), Icon( "flight" ), Pip( PipCategory.Device )]
public class GravityController : Component, Component.IPressable
{
	[Sync( SyncFlags.FromHost )] public bool Active { get; private set; }
	[Sync( SyncFlags.FromHost )] public bool HoverMode { get; private set; }
	[Sync( SyncFlags.FromHost )] public float ZPos { get; private set; }

	/// <summary>bGlobalBrake: keep (100 - BrakePercent) % of the velocity each tick; otherwise brake per axis.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Group( "Brake" )] public bool GlobalBrake { get; set; } = true;
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Range( 0, 100 ), Group( "Brake" )] public float BrakePercent { get; set; } = 10f;
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Range( 0, 100 ), Group( "Brake" )] public Vector3 Airbrake { get; set; } = new( 15, 15, 15 );
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Group( "Brake" )] public bool AngularBrake { get; set; }
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Range( 0, 100 ), Group( "Brake" )] public float AngularBrakePercent { get; set; } = 20f;
	/// <summary>bAlwaysBrake: brake even while off.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Group( "Brake" )] public bool AlwaysBrake { get; set; }
	/// <summary>bBrakeOnly: leave gravity alone.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Group( "Brake" )] public bool BrakeOnly { get; set; }
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Range( 0.1f, 10 ), Group( "Hover" )] public float HoverSpeed { get; set; } = 1f;

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool, Title( "Activated" )]
	public SignalOutput ActiveSignal { get; set; } = new();

	[SignalInput( Id = nameof( ActivateInput ), Default = true ), Title( "Activate" )]
	public void ActivateInput( bool on ) { if ( Networking.IsHost ) SetActive( on ); }

	[SignalInput( Id = nameof( HovermodeInput ) ), Title( "Hovermode" )]
	public void HovermodeInput( bool on ) { if ( Networking.IsHost ) SetHover( on ); }

	[SignalInput( Id = nameof( ZPosInput ) ), Title( "ZPos" )]
	public void ZPosInput( float z ) { if ( Networking.IsHost ) ZPos = z; }

	/// <summary>"Add to Z": added to the hover height every tick while non-zero.</summary>
	[SignalInput( Id = nameof( AddToZInput ) ), Title( "Add to Z" )]
	public void AddToZInput( float dz ) { if ( Networking.IsHost ) _zAdd = dz; }

	float _zAdd;
	TimeSince _sinceGravityCheck;
	readonly HashSet<Rigidbody> _weightless = new();
	GameObject _glow;
	SpriteRenderer _glowSprite;

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) =>
		new IPressable.Tooltip( Active ? "Deactivate" : "Activate", "flight", "Gravity controller" );

	bool IPressable.Press( IPressable.Event e )
	{
		Toggle();
		return true;
	}

	[Rpc.Host]
	void Toggle()
	{
		if ( !CapFind.OwnedBy( GameObject, Rpc.Caller ) ) return; // CAP: only the owner uses it
		SetActive( !Active );
	}

	public void SetActive( bool on )
	{
		if ( on == Active ) return;
		Active = on;
		ApplyGravity();
	}

	/// <summary>SetHoverMode: every controller welded to this one hovers at their average height.</summary>
	public void SetHover( bool on )
	{
		var mine = Connected().Select( b => b.Components.Get<GravityController>() ).Where( g => g.IsValid() ).Distinct().ToList();
		if ( mine.Count == 0 ) mine.Add( this );
		var z = mine.Average( g => g.WorldPosition.z );
		foreach ( var g in mine ) { g.ZPos = z; g.HoverMode = on; }
	}

	HashSet<Rigidbody> Connected()
	{
		var set = new HashSet<Rigidbody>();
		PhysicsHold.GetConnectedBodies( GameObject, set );
		return set;
	}

	// SetEntGravity on everything constrained to it; restores the bodies it turned off when it switches off.
	void ApplyGravity()
	{
		if ( !Active || BrakeOnly )
		{
			foreach ( var b in _weightless ) if ( b.IsValid() ) b.Gravity = true;
			_weightless.Clear();
			return;
		}
		foreach ( var b in Connected() )
		{
			if ( !b.Gravity ) continue;
			b.Gravity = false;
			_weightless.Add( b );
		}
	}

	protected override void OnStart()
	{
		ZPos = WorldPosition.z;
		if ( !DeviceParts.HasModel( this ) )
			DeviceParts.Part( GameObject, "body", DeviceParts.Box, new Vector3( 0, 0, 8 ), new Vector3( 12, 12, 16 ), new Color( 0.35f, 0.37f, 0.4f ) );
		// cl Draw: three glow sprites (rad*2..4), brighter with speed.
		_glow = new GameObject( GameObject, true, "glow" ) { NetworkMode = NetworkMode.Never };
		_glowSprite = _glow.Components.Create<SpriteRenderer>();
		_glowSprite.Sprite = CapFx.GlowSprite();
		_glowSprite.Additive = true;
		_glowSprite.Lighting = false;
		_glowSprite.Shadows = false;
		_glowSprite.Billboard = SpriteRenderer.BillboardMode.Always;
	}

	protected override void OnUpdate()
	{
		if ( !_glowSprite.IsValid() ) return;
		_glowSprite.Enabled = Active;
		if ( !Active ) return;
		var body = Components.Get<Rigidbody>();
		var speed = Math.Min( (body.IsValid() ? body.Velocity.Length : 0f) / 700f + 0.2f, 1f );
		_glowSprite.Color = new Color( 70 / 255f * speed, 180 / 255f * speed, speed ) * 3f; // CAP stacks three sprites
		var size = GameObject.GetBounds().Size.Length * 1.5f;
		_glowSprite.Size = new Vector2( size, size );
	}

	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost ) return;
		ActiveSignal.Emit( this, Active );
		var body = Components.Get<Rigidbody>();
		if ( !body.IsValid() ) return;

		// bLiveGravity: pick up bodies welded on since it was switched on.
		if ( Active && _sinceGravityCheck > 1f ) { _sinceGravityCheck = 0; ApplyGravity(); }

		// PhysicsUpdate
		var vel = Vector3.Zero;
		var braking = Active || AlwaysBrake;
		if ( HoverMode && _zAdd != 0 ) ZPos += _zAdd;
		if ( braking && GlobalBrake ) vel += body.Velocity * ((100f - BrakePercent) / 100f);
		else if ( braking )
		{
			var local = WorldRotation.Inverse * body.Velocity;
			local -= local * (Airbrake / 100f);
			vel += WorldRotation * local;
		}
		if ( HoverMode ) vel += new Vector3( 0, 0, ZPos - WorldPosition.z ) * HoverSpeed / 3f;
		if ( braking && AngularBrake ) body.AngularVelocity *= 1f - AngularBrakePercent / 100f;
		if ( vel != Vector3.Zero ) body.Velocity = vel;
	}

	protected override void OnDestroy()
	{
		if ( !Networking.IsHost ) return;
		Active = false;
		ApplyGravity();
	}
}
