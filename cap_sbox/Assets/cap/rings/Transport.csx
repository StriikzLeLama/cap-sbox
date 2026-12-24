// Shared "move what is in this volume" code of the rings and the Atlantis/Asgard transporters
// (CAP: ring_base DoTeleport, atlantis_transporter DoTeleport, transporter Teleport). Every machine runs
// it from a broadcast and moves only the objects it owns, as CapEventHorizon does: players move themselves,
// the host moves props.

public static class CapTransport
{
	/// <summary>Players and loose physics objects touching <paramref name="sphere"/>. Frozen props, map geometry,
	/// gates and transporters stay (CAP: protected classes, constrained to the world, GateSpawnerProtected).</summary>
	public static List<GameObject> Movables( Scene scene, Sphere sphere ) =>
		scene.FindInPhysics( sphere ).Select( o => o.Root ).Distinct().Where( go => IsMovable( go ) ).ToList();

	public static bool IsMovable( GameObject go )
	{
		if ( !go.IsValid() ) return false;
		if ( go.Components.Get<CapRingTransporter>() is not null || go.Components.Get<CapStargate>() is not null ) return false;
		if ( IsPerson( go ) ) return true;
		return go.Components.Get<Rigidbody>() is { MotionEnabled: true };
	}

	/// <summary>A player (or what they are sitting in), or an NPC.</summary>
	public static bool IsPerson( GameObject go ) => go.Components.Get<PlayerController>( FindMode.EverythingInSelfAndDescendants ) is not null || Npc( go ) is not null;

	public static Sandbox.Npcs.BaseNpc Npc( GameObject go ) => go.Components.Get<Sandbox.Npcs.BaseNpc>( FindMode.EverythingInSelfAndDescendants );

	/// <summary>An NPC walks on from where it has been put, instead of going back.</summary>
	public static void Settle( GameObject go )
	{
		var agent = go.Components.Get<NavMeshAgent>( FindMode.EverythingInSelfAndDescendants );
		if ( agent.IsValid() ) agent.SetAgentPosition( go.WorldPosition );
	}

	/// <summary>Moves <paramref name="go"/> so it keeps its place relative to <paramref name="from"/>, but around
	/// <paramref name="to"/>. Does nothing on machines that don't own it.</summary>
	public static void Move( GameObject go, Transform from, Transform to )
	{
		if ( !go.IsValid() || go.IsProxy ) return;
		var turn = to.Rotation * from.Rotation.Inverse;
		go.WorldPosition = to.PointToWorld( from.PointToLocal( go.WorldPosition ) ) + Vector3.Up; // never stuck in the floor

		var player = go.Components.Get<PlayerController>( FindMode.EverythingInSelfAndDescendants );
		if ( player is not null )
		{
			player.EyeAngles = (turn * player.EyeAngles.ToRotation()).Angles().WithRoll( 0 );
			if ( player.Body is { } pb ) pb.Velocity = turn * pb.Velocity;
			if ( !player.IsProxy ) CapScreenFlash.White( 0.25f ); // ring_base, atlantis_transporter cl_init.lua
		}
		else
		{
			go.WorldRotation = turn * go.WorldRotation;
			if ( go.Components.Get<Rigidbody>() is { } body ) body.Velocity = turn * body.Velocity;
			Settle( go );
		}
		go.Transform.ClearInterpolation();
	}

	/// <summary>Swaps what is in two volumes: both lists are taken before anything moves.</summary>
	public static void Swap( List<GameObject> a, Transform aFrame, List<GameObject> b, Transform bFrame )
	{
		foreach ( var go in a.Except( b ) ) Move( go, aFrame, bFrame );
		foreach ( var go in b.Except( a ) ) Move( go, bFrame, aFrame );
	}
}
