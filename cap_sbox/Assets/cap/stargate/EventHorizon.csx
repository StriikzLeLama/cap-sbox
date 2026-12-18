// Port of CAP's event_horizon travel (reference/cap_lua/lua/entities/event_horizon/init.lua and
// modules/teleport.lua TeleportEntity): one-way travel from the outbound gate, position, facing and
// velocity carried over mirrored through the gate, death on a closed iris.

/// <summary>
/// The trigger on a gate's horizon. Every machine runs it, and each one moves the objects it owns
/// (players move themselves, the host moves props), as the Sandbox TriggerTeleport does.
/// </summary>
[Hide]
public sealed class EventHorizon : Component, Component.ITriggerListener
{
	/// <summary>How far in front of the destination horizon travellers come out.</summary>
	const float ExitDistance = 40f;

	/// <summary>Travellers turn around as they pass through: what went in going "back" comes out going "forward".</summary>
	static readonly Rotation Flip = Rotation.FromYaw( 180 );

	public Stargate Gate { get; set; }

	void ITriggerListener.OnTriggerEnter( Collider other )
	{
		var go = other.GameObject.Root;
		if ( go.IsProxy || !Gate.IsValid() ) return;
		if ( go.Components.Get<Stargate>( FindMode.EverythingInSelfAndDescendants ) is not null ) return;

		// Only an open, outbound gate carries travellers. The kawoosh phase is handled by the gate.
		if ( Gate.State != GateState.Open || !Gate.Outbound ) return;

		var target = Gate.Target;
		if ( !target.IsValid() || target.State != GateState.Open ) return;

		// Only from the front (CAP checks the direction of travel against the gate's forward).
		if ( Gate.WorldTransform.PointToLocal( go.WorldPosition ).x < -4 ) return;

		if ( target.IrisClosed )
		{
			target.Vaporize( go );
			return;
		}

		Travel( go, Gate, target );
		Gate.NotifyTravel(); // arms the autoclose on the host
	}

	/// <summary>Moves <paramref name="go"/> from <paramref name="from"/>'s horizon to <paramref name="to"/>'s.</summary>
	public static void Travel( GameObject go, Stargate from, Stargate to )
	{
		var relative = to.WorldRotation * Flip * from.WorldRotation.Inverse;

		var local = from.WorldTransform.PointToLocal( go.WorldPosition );
		local.x = 0; // land on the horizon plane, then step out of it
		var exit = to.WorldTransform.PointToWorld( Flip * local ) + to.WorldRotation.Forward * ExitDistance;

		var player = go.Components.Get<PlayerController>( FindMode.EverythingInSelfAndDescendants );
		if ( player is not null )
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
		}

		go.Transform.ClearInterpolation();
	}
}
