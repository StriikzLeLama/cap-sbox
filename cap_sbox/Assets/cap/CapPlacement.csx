// Where a CAP object goes when it is spawned: the SpawnFunction of every CAP entity (reference/cap_lua/lua/entities), in
// one place. Sandbox puts an object where the player looks, wherever that is: with nothing in sight that is in mid-air,
// 2048 units away, and what CAP spawns frozen stays there. CAP then spawned nothing; here it comes to stand on the ground.
// A ramp that has a place for it comes first (CartersRamps).

/// <summary>Host: puts what has just been spawned from the menu or with the toolgun in its place.</summary>
public sealed class CapPlacement : GameObjectSystem, Global.ISpawnEvents, Global.ISaveEvents
{
	/// <summary>How far in front of the player something goes when nothing is in sight.</summary>
	const float Ahead = 200f;
	const float Deepest = 20000f;

	public CapPlacement( Scene scene ) : base( scene ) { }

	void Global.ISpawnEvents.OnSpawn( Global.ISpawnEvents.SpawnData e ) { }

	void Global.ISpawnEvents.OnPostSpawn( Global.ISpawnEvents.PostSpawnData e )
	{
		if ( !Networking.IsHost || e.Objects is null ) return;
		// A copy or a saved game keeps its places
		if ( e.Spawner is not EntitySpawner spawner ) { CapRestored.Watch( e.Objects ); return; }
		var path = spawner.Path.ToLowerInvariant();
		if ( !path.StartsWith( "cap/" ) || path.StartsWith( "cap/weapons/" ) || path.StartsWith( "cap/npcs/" ) ) return;
		var player = Player.FindForConnection( e.Player );
		if ( !player.IsValid() ) return;

		var name = path.Substring( path.LastIndexOf( '/' ) + 1 );
		name = name.Substring( 0, name.LastIndexOf( '.' ) );
		// The toolgun shows how the object will be turned, and lifts it by its bounds before the spawner does it again
		var byTool = Scene.GetAllComponents<SpawnerTool>().Any( t => t.Spawner == e.Spawner );
		var aimed = e.Transform.Position;
		if ( byTool ) aimed += e.Transform.Rotation.Up * spawner.Bounds.Mins.z;

		foreach ( var go in e.Objects )
		{
			if ( !go.IsValid() || Scene.GetAllComponents<CapRamp>().Any( r => r.GameObject != go && r.Take( go, aimed ) ) ) continue;
			Settle( go, name, path.StartsWith( "cap/vehicles/" ) ? 0f : Turn( name ), aimed, player, byTool );
		}
	}

	void Global.ISaveEvents.AfterLoad( string filename ) { if ( Networking.IsHost ) CapRestored.Watch( Scene.Children ); }

	/// <summary>The yaw CAP adds to the player's: nearly everything faces them.</summary>
	static float Turn( string name ) => name switch
	{
		"asuran_gate_weapon" or "gate_overloader" or "staff_stationary" or "stationary_railgun" or "malp" => 0f,
		"302missile" or "302turret" or "sg_turret_daedalus" or "sg_turret_destmain" or "sg_turret_destmed" => 0f,
		"sg_turret_destsmall" or "sg_turret_shiprail" or "sg_turret_tollan" => 0f,
		"asuran_zpm_hub" or "sgc_zpm_hub" or "zpmhub" or "molecular_construction_device" => 90f,
		"control_chair" => -90f,
		"apple_core" => -60f,
		"shield_core" => 135f,
		_ => 180f,
	};

	/// <summary>How far CAP sinks its base into the floor.</summary>
	static float Sunk( string name ) => name switch
	{
		"ramp" or "zpmhub" => 10f,
		"dakara_building" => 15f,
		"black_hole_power" or "ship_hangar" => -16f, // CAP puts these a little higher
		_ => 0f,
	};

	/// <summary>
	/// How far it goes on the player's side and across, for what builds its model when it starts, or adds to it: there is nothing
	/// to measure yet. Whoever stands in a turret when it does is thrown across the map.
	/// </summary>
	static float Size( string name ) => name switch
	{
		"sg_turret_tollan" => 290f,
		"horizon" => 246f,
		"sg_turret_destmain" => 165f,
		"sg_turret_destmed" or "ring_base_ori" => 112f,
		"stationary_railgun" => 106f,
		"dhd_concept" => 92f,
		"ring_base_ancient" or "ring_base_goauld" => 86f,
		"302missile" or "sg_turret_shiprail" => 64f,
		"sgc_monitor" or "sgc_server" or "sgc_keyboard" or "iris_computer" => 15f,
		_ => 0f,
	};

	/// <summary>Stays on the wall it is spawned on. CAP leaves it in front of it, for the physgun.</summary>
	static bool Hangs( string name ) => name is "ring_panel_ancient" or "ring_panel_goauld" or "ring_panel_ori" or "control_panel" or "atlantis_light";

	void Settle( GameObject go, string name, float turn, Vector3 aimed, Player player, bool byTool )
	{
		var eye = player.EyeTransform.Position;
		var way = (aimed - eye).WithZ( 0f );
		var ahead = way.Length > 1f ? way.Normal : Rotation.FromYaw( player.EyeTransform.Rotation.Yaw() ).Forward;
		var rot = byTool ? go.WorldRotation : Rotation.LookAt( ahead ) * Rotation.FromYaw( turn );
		var box = Extent( go, name );

		var look = Scene.Trace.Ray( eye, aimed + (aimed - eye).Normal * 8f ).IgnoreGameObjectHierarchy( go )
			.IgnoreGameObjectHierarchy( player.GameObject ).WithoutTags( "player", "trigger" ).Run();
		// Sandbox moves it aside when the spot is taken: a big one by its own size, and any way
		var at = go.WorldPosition.WithZ( aimed.z );
		if ( at.Distance( aimed.WithZ( at.z ) ) > 100f ) at = aimed;
		Vector3? foot = null;
		if ( !look.Hit )
			at = eye + ahead * (Ahead + Reach( box, rot, -ahead ));
		else if ( look.Normal.z < 0.7f )
		{
			// A wall, a ceiling or the side of something: in front of it, on the ground
			var thing = look.GameObject.IsValid() && look.GameObject.Components.Get<Rigidbody>( FindMode.EverythingInSelfAndAncestors ) is not null;
			if ( Hangs( name ) && !thing && MathF.Abs( look.Normal.z ) < 0.5f )
			{
				if ( !byTool ) rot = Rotation.LookAt( look.Normal.WithZ( 0f ).Normal );
				Put( go, aimed + look.Normal * Reach( box, rot, -look.Normal ) + Vector3.Down * box.Center.z, rot );
				return;
			}
			var outward = thing ? -ahead : look.Normal.WithZ( 0f ).Normal;
			var off = outward * (Reach( box, rot, -outward ) + 1f);
			// Along a wall seen at an angle, a hangar would go a thousand units aside
			if ( (off - ahead * Vector3.Dot( off, ahead )).Length > 300f )
			{
				off = Vector3.Zero;
				foot = aimed + outward * 2f;
			}
			at = aimed + off;
			// No room for it between the wall and the player: it goes into the wall, where CAP put it. The ground is the wall's foot
			var over = Reach( box, rot, -ahead ) + 40f - Vector3.Dot( at - eye, ahead );
			if ( over > 0f )
			{
				at += ahead * over;
				foot = aimed + outward * 2f;
			}
		}
		else
		{
			if ( name == "dakara_building" ) at -= rot.Forward * 2000f;
			// Not over the player: CAP's ramps and ships swallowed them
			var room = Reach( box, rot, -ahead ) + 40f - Vector3.Dot( at - eye, ahead );
			if ( room > 0f && !byTool ) at += ahead * room;
		}

		var from = foot ?? at;
		var ground = Scene.Trace.Ray( from + Vector3.Up * 8f, from + Vector3.Down * Deepest ).IgnoreGameObjectHierarchy( go )
			.WithoutTags( "player", "trigger" ).Run();
		if ( ground.Hit && !ground.StartedSolid ) at = at.WithZ( ground.EndPosition.z );

		if ( go.Components.Get<CapStargate>() is { } gate )
		{
			// Its centre is 90 above the ground: the ring is sunk, and what walks in doesn't step over it
			if ( gate.Type == CapGateType.Supergate ) at += Vector3.Down * box.Mins.z;
			else at += Vector3.Up * (gate.Type == CapGateType.Orlin ? 57f : 90f) - rot * gate.LocalCenter; // Orlin's stands in its cage
		}
		else if ( go.Components.Get<CapDhd>() is { } dhd && dhd.CapOrigin != Vector3.Zero )
		{
			if ( dhd.Type is not (CapDhdType.City or CapDhdType.Concept) )
			{
				rot *= Rotation.FromPitch( 15f );
				at += Vector3.Down * 14.8f;
			}
			at -= rot * dhd.CapOrigin;
		}
		else at += Vector3.Down * (box.Mins.z + Sunk( name ));
		Put( go, at, rot );
	}

	static void Put( GameObject go, Vector3 at, Rotation rot )
	{
		go.WorldPosition = at;
		go.WorldRotation = rot;
		go.Transform.ClearInterpolation();
	}

	/// <summary>How far a turned box goes in a direction.</summary>
	static float Reach( BBox box, Rotation rot, Vector3 way ) => box.Corners.Max( c => Vector3.Dot( rot * c, way ) );

	/// <summary>
	/// The size of an object, in its own frame. The bounds Sandbox gives of a prefab don't count the turn of its model.
	/// </summary>
	static BBox Extent( GameObject go, string name )
	{
		if ( go.Components.Get<CapStargate>() is { } gate )
			// The drawn ring of the Supergate is a little smaller than its size
			return new BBox( new Vector3( -20f, -gate.Radius, gate.Type == CapGateType.Supergate ? 102f : 0f ), new Vector3( 20f, gate.Radius, gate.Radius * 2f ) );
		BBox? all = null;
		foreach ( var r in go.Components.GetAll<ModelRenderer>( FindMode.EverythingInSelfAndDescendants ) )
		{
			if ( r.Model is not { IsError: false } model ) continue;
			var box = model.Bounds.Transform( go.WorldTransform.ToLocal( r.WorldTransform ) );
			all = all is { } sum ? sum.AddBBox( box ) : box;
		}
		// The cart comes under it when it starts: its wheels are at the origin
		if ( name == "naquadah_bomb" && all is { } bomb ) all = bomb.AddPoint( Vector3.Zero );
		var size = Size( name );
		if ( all is { } drawn ) return drawn.AddBBox( new BBox( new Vector3( -size, -size, drawn.Center.z ), new Vector3( size, size, drawn.Center.z ) ) );
		if ( size == 0f ) size = 57f;
		return new BBox( new Vector3( -size, -size, 0f ), new Vector3( size, size, 60f ) );
	}
}
