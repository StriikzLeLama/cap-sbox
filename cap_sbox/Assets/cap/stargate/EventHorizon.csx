// Port of CAP's event_horizon travel (reference/cap_lua/lua/entities/event_horizon/init.lua and
// modules/teleport.lua TeleportEntity): one-way travel from the outbound gate, position, facing and
// velocity carried over mirrored through the gate. Death on a closed iris, from behind, through an incoming
// wormhole or while it forms.

/// <summary>
/// The trigger on a gate's horizon. Every machine runs it, and each one moves the objects it owns
/// (players move themselves, the host moves props), as the Sandbox TriggerTeleport does.
/// </summary>
[Hide]
public sealed class CapEventHorizon : Component, Component.ITriggerListener
{
	/// <summary>How far in front of the destination horizon travellers come out, at least: a ship needs its length.</summary>
	const float ExitDistance = 40f, MaxExitDistance = 600f;

	/// <summary>Travellers turn around as they pass through: what went in going "back" comes out going "forward".</summary>
	static readonly Rotation Flip = Rotation.FromYaw( 180 );

	public CapStargate Gate { get; set; }

	/// <summary>
	/// When each traveller last went through. A ship has several colliders (hull, seat, pilot), each of
	/// which enters the trigger; only the first sends it, the others would see it already moved.
	/// </summary>
	static readonly Dictionary<GameObject, RealTimeSince> Recent = new();

	void ITriggerListener.OnTriggerEnter( Collider other )
	{
		if ( !Gate.IsValid() || other.IsTrigger ) return;
		var go = CapCombat.UnitOf( other.GameObject );
		if ( !go.IsValid() || go.IsProxy || go == Gate.GameObject.Root ) return;

		// Only what moves goes through (or dies): not the ramp the gate stands on, nor a frozen prop.
		var player = go.Components.Get<PlayerController>( FindMode.EverythingInSelfAndDescendants );
		var body = go.Components.Get<Rigidbody>();
		if ( player is null && body is not { MotionEnabled: true } && CapTransport.Npc( go ) is null ) return;
		if ( go.Components.Get<CapStargate>( FindMode.EverythingInSelfAndDescendants ) is not null ) return;

		// The trigger is square: past its corners is outside the gate
		if ( (Gate.WorldTransform.PointToLocal( go.GetBounds().Center ) - Gate.LocalCenter).WithX( 0f ).Length > Gate.Radius ) return;

		// Just came out of here, or went in with another of its colliders
		if ( Recent.TryGetValue( go, out var since ) && since < 0.5f ) return;
		foreach ( var old in Recent.Where( p => p.Value > 0.5f || !p.Key.IsValid() ).Select( p => p.Key ).ToList() ) Recent.Remove( old );

		// From the wrong side, judged by where it is heading (or where it is, when it barely moves)
		var heading = Vector3.Dot( player is not null && body is null ? player.Velocity : body.IsValid() ? body.Velocity : Vector3.Zero, Gate.WorldRotation.Forward );
		var fromBehind = MathF.Abs( heading ) > 5f ? heading > 0 : Gate.WorldTransform.PointToLocal( go.WorldPosition ).x < -4;

		// Our own iris stops what comes from the front
		if ( !fromBehind && Gate.IrisClosed ) return;

		Recent[go] = 0;
		// Nowhere: only someone on foot comes back from there (event_horizon DoSecret)
		if ( !fromBehind && Gate.State == CapGateState.Open && Gate.LeadsNowhere && go.Components.Get<Player>() is { } traveller )
		{
			Gate.Splash( go.GetBounds().Center );
			CapElsewhereTrip.Begin( Scene );
			Gate.TakeElsewhere( traveller );
			return;
		}
		var target = Gate.Target;
		if ( fromBehind || Gate.State != CapGateState.Open || !Gate.Outbound || !target.IsValid() || target.State != CapGateState.Open )
		{
			Gate.Vaporize( go ); // the vortex, the back of the horizon and incoming wormholes all kill
			return;
		}

		// call_forwarding_device: the living bounce back out of the gate they went into.
		var bounced = player is not null && CapCallForwardingDevice.Blocks( Scene, target );
		if ( target.IrisClosed && !bounced )
		{
			target.Vaporize( go );
			return;
		}

		Travel( go, Gate, bounced ? Gate : target );
		Gate.NotifyTravel( bounced ); // sounds, and arms the autoclose on the host
	}

	/// <summary>Moves <paramref name="go"/> from <paramref name="from"/>'s horizon to <paramref name="to"/>'s.</summary>
	public static void Travel( GameObject go, CapStargate from, CapStargate to )
	{
		var relative = to.WorldRotation * Flip * from.WorldRotation.Inverse;

		var local = from.WorldTransform.PointToLocal( go.WorldPosition );
		local.x = 0; // land on the horizon plane, then step out of it
		// A player seated in a ship is under the ship's root: the ship travels as a body, carrying them.
		var player = go.Components.Get<PlayerController>( FindMode.EverythingInSelfAndDescendants );
		var size = go.GetBounds().Size;
		var way = from.WorldRotation.Forward;
		var depth = (MathF.Abs( way.x ) * size.x + MathF.Abs( way.y ) * size.y + MathF.Abs( way.z ) * size.z) * 0.5f;
		var exit = to.WorldTransform.PointToWorld( Flip * local ) + to.WorldRotation.Forward * Math.Clamp( depth + 10f, ExitDistance, MaxExitDistance );
		if ( player is not null && !player.IsProxy ) CapScreenFlash.White( 0.25f );
		var middle = go.GetBounds().Center;
		from.Splash( middle );
		to.Splash( to.WorldTransform.PointToWorld( Flip * from.WorldTransform.PointToLocal( middle ) ) );

		if ( player is not null && player.GetComponentInParent<BaseChair>() is null )
		{
			go.WorldPosition = exit;
			player.EyeAngles = (relative * player.EyeAngles.ToRotation()).Angles().WithRoll( 0 );
			if ( player.Body is { } pb ) pb.Velocity = relative * pb.Velocity;
		}
		else
		{
			go.WorldPosition = exit;
			go.WorldRotation = relative * go.WorldRotation;
			if ( go.Components.Get<Rigidbody>() is { } body )
			{
				body.Velocity = relative * body.Velocity;
				body.AngularVelocity = relative * body.AngularVelocity;
			}
			go.Components.Get<CapRemoteVehicle>()?.Turned( relative );
			CapTransport.Settle( go );
		}

		go.Transform.ClearInterpolation();
	}
}

/// <summary>The white flash of someone who goes through a horizon (event_horizon/cl_init.lua). Local.</summary>
[Hide]
public sealed class CapScreenFlash : PanelComponent
{
	public float Life = 0.25f;
	/// <summary>Above 0: it doesn't start white but swells up to this, halfway, and goes again.</summary>
	public float Peak;
	TimeSince _age;

	public static void White( float seconds ) => Show( seconds, 0f );

	/// <summary>A white veil that rises and goes over <paramref name="seconds"/>.</summary>
	public static void Swell( float seconds, float peak ) => Show( seconds, peak );

	static void Show( float seconds, float peak )
	{
		var go = new GameObject( true, "cap_flash" ) { NetworkMode = NetworkMode.Never, Flags = GameObjectFlags.NotSaved };
		go.Components.Create<ScreenPanel>().ZIndex = 100;
		var flash = go.Components.Create<CapScreenFlash>();
		flash.Life = seconds;
		flash.Peak = peak;
	}

	protected override void OnStart() => _age = 0;

	protected override void OnUpdate()
	{
		if ( _age > Life ) { DestroyGameObject(); return; }
		if ( Panel is null ) return;
		Panel.Style.Position = Sandbox.UI.PositionMode.Absolute;
		Panel.Style.Width = Sandbox.UI.Length.Percent( 100 );
		Panel.Style.Height = Sandbox.UI.Length.Percent( 100 );
		Panel.Style.BackgroundColor = Color.White;
		Panel.Style.Opacity = Peak > 0f ? Peak * MathF.Sin( _age / Life * MathF.PI ) : MathF.Cos( _age / Life * MathF.PI / 2f );
	}
}
