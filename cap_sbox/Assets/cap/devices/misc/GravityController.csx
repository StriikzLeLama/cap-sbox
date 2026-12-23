// reference/cap_lua/lua/entities/gravitycontroller.lua (WeltEnSTurm) and its tool's defaults
// (weapons/gmod_tool/stools/gravitycontroller.lua convtable).
// Its keys work from a seat of the contraption (Hover Up, Hover Down, Hovermode, Activate), or by wire.
// Not ported: the loop sound (an HL2 sound CAP does not ship).

/// <summary>
/// Weld it to a contraption and press it: while active, gravity is off for every body welded to it and its
/// velocity is braked, so the contraption floats in place. Hover mode holds the controller at a height, or above
/// the ground.
/// </summary>
[Title( "Gravity Controller" ), Icon( "flight" ), Pip( PipCategory.Device )]
public class GravityController : CapDevice, Component.IPressable, IPlayerControllable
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
	/// <summary>bRelativeToGrnd: hover mode keeps off the ground instead of at a height.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Group( "Hover" )] public bool RelativeToGround { get; set; }
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Range( 1, 100 ), Group( "Hover" )] public float HeightAboveGround { get; set; } = 30f;
	/// <summary>bSGAPowerNode: holds the exact spot where it was switched on, as the nodes of a space gate.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Group( "Hover" )] public bool PowerNode { get; set; }
	/// <summary>Its own mass; 0 keeps the model's.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Range( 0, 500 )] public float Weight { get; set; }

	/// <summary>CAP's "Disable Use" input.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, SignalInput, Title( "Disable Use" )] public bool DisableUse { get; set; }

	[Property, ClientEditable, Group( "Input" )] public ClientInput ActivateKey { get; set; }
	[Property, ClientEditable, Group( "Input" )] public ClientInput HoverKey { get; set; }
	[Property, ClientEditable, Group( "Input" )] public ClientInput HoverUp { get; set; }
	[Property, ClientEditable, Group( "Input" )] public ClientInput HoverDown { get; set; }

	public bool HasCreatorInput => ActivateKey.UsesCreator || HoverKey.UsesCreator || HoverUp.UsesCreator || HoverDown.UsesCreator;

	void IPlayerControllable.OnControl()
	{
		if ( !Networking.IsHost ) return;
		if ( ActivateKey.Pressed() ) SetActive( !Active );
		if ( HoverKey.Pressed() ) SetHover( !HoverMode );
		_zKey = ((HoverUp.Down() ? 1f : 0f) - (HoverDown.Down() ? 1f : 0f)) * HoverSpeed;
	}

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
	float _zKey;
	Vector3 _hold;

	TimeSince _sinceGravityCheck;
	readonly HashSet<Rigidbody> _weightless = new();
	GameObject _glow;
	SpriteRenderer _glowSprite;

	public override void Settings( CapSettings s )
	{
		s.Window?.Tab( "Brakes" );
		s.Flag( "Same brake on every axis", GlobalBrake, v => { GlobalBrake = v; } );
		s.Number( "Brake %", BrakePercent, 0f, 100f, v => { BrakePercent = v; } );
		s.Number( "Brake forward %", Airbrake.x, 0f, 100f, v => { Airbrake = Airbrake.WithX( v ); } );
		s.Number( "Brake sideways %", Airbrake.y, 0f, 100f, v => { Airbrake = Airbrake.WithY( v ); } );
		s.Number( "Brake up/down %", Airbrake.z, 0f, 100f, v => { Airbrake = Airbrake.WithZ( v ); } );
		s.Flag( "Brake its rotation", AngularBrake, v => { AngularBrake = v; } );
		s.Number( "Rotation brake %", AngularBrakePercent, 0f, 100f, v => { AngularBrakePercent = v; } );
		s.Flag( "Brake even when off", AlwaysBrake, v => { AlwaysBrake = v; } );
		s.Flag( "Only brake: keep the gravity", BrakeOnly, v => { BrakeOnly = v; } );
		s.Window?.Tab( "Hover" );
		s.Flag( "Hover mode", HoverMode, v => { SetHover( v ); } );
		s.Number( "Hover speed", HoverSpeed, 0.1f, 10f, v => { HoverSpeed = v; }, 0.1f );
		s.Flag( "Hover relative to the ground", RelativeToGround, v => { RelativeToGround = v; } );
		s.Number( "Height above ground", HeightAboveGround, 1f, 100f, v => { HeightAboveGround = v; } );
		s.Flag( "Power node: hold this exact spot", PowerNode, v => { PowerNode = v; } );
		s.Number( "Weight (0: its own)", Weight, 0f, 500f, v => { Weight = v; } );
		s.Flag( "Only keys and signals switch it", DisableUse, v => { DisableUse = v; } );
	}

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) =>
		new IPressable.Tooltip( DisableUse ? "Gravity Controller" : Active ? "Deactivate" : "Activate", "flight", Hint ?? "Gravity controller" );
	bool IPressable.CanPress( IPressable.Event e ) => !DisableUse || Hint is not null;

	bool IPressable.Press( IPressable.Event e )
	{
		if ( !Asked( "Gravity Controller" ) && !DisableUse ) Toggle();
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
		_hold = WorldPosition;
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
			// unless another controller of the contraption is still on: it takes them over
			var other = Connected().Select( b => b.Components.Get<GravityController>() ).FirstOrDefault( g => g.IsValid() && g != this && g.Active && !g.BrakeOnly );
			foreach ( var b in _weightless )
			{
				if ( !b.IsValid() ) continue;
				if ( other.IsValid() ) other._weightless.Add( b ); else b.Gravity = true;
			}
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
		var mass = Weight > 0f ? Weight : 0f;
		if ( body.MassOverride != mass ) body.MassOverride = mass;
		if ( PowerNode )
		{
			if ( Active ) body.Velocity = _hold - WorldPosition - body.Velocity * 0.5f;
			return;
		}
		var braking = Active || AlwaysBrake;
		if ( HoverMode && !RelativeToGround ) ZPos += _zAdd + _zKey;
		if ( braking && GlobalBrake ) vel += body.Velocity * ((100f - BrakePercent) / 100f);
		else if ( braking )
		{
			var local = WorldRotation.Inverse * body.Velocity;
			local -= local * (Airbrake / 100f);
			vel += WorldRotation * local;
		}
		if ( HoverMode && RelativeToGround )
		{
			var foot = WorldPosition - WorldRotation.Up * HeightAboveGround;
			var tr = Scene.Trace.Ray( WorldPosition, foot ).IgnoreGameObjectHierarchy( GameObject.Root ).Run();
			if ( tr.Hit ) vel += (tr.EndPosition - foot) * HoverSpeed;
		}
		else if ( HoverMode ) vel += new Vector3( 0, 0, ZPos - WorldPosition.z ) * HoverSpeed / 3f;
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
