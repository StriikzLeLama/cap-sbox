// Shared helpers for the CAP devices (cap/devices/). Placeholder geometry and common host actions.

/// <summary>
/// Builds placeholder parts for devices and gives them common host-side actions (explosions, kills).
/// </summary>
public static class DeviceParts
{
	public static readonly Model Box = Model.Load( "models/dev/box.vmdl" );
	public static readonly Model Sphere = Model.Load( "models/dev/sphere.vmdl" );

	// ponytail: placeholder parts from dev models; a device skips them once a real ModelRenderer is on its prefab.
	/// <summary>
	/// Adds a local (not networked) child made of a dev model scaled to <paramref name="size"/>.
	/// <paramref name="solid"/> gives it a collider.
	/// </summary>
	public static GameObject Part( GameObject parent, string name, Model model, Vector3 pos, Vector3 size, Color tint, bool solid = true, Rotation? rot = null )
	{
		var go = new GameObject( parent, true, name ) { NetworkMode = NetworkMode.Never, LocalPosition = pos, LocalRotation = rot ?? Rotation.Identity };
		var mr = go.Components.Create<ModelRenderer>();
		mr.Model = model;
		mr.Tint = tint;
		go.LocalScale = size / model.Bounds.Size;
		if ( solid )
		{
			if ( model == Sphere ) go.Components.Create<SphereCollider>().Radius = model.Bounds.Size.x * 0.5f;
			else go.Components.Create<BoxCollider>().Scale = model.Bounds.Size;
		}
		return go;
	}

	/// <summary>True when the prefab already carries a real model, so no placeholder is needed.</summary>
	public static bool HasModel( Component c ) => c.Components.Get<ModelRenderer>() is not null;

	/// <summary>Sets a tint on every renderer under <paramref name="go"/>.</summary>
	public static void Tint( GameObject go, Color tint )
	{
		foreach ( var mr in go.Components.GetAll<ModelRenderer>( FindMode.EverythingInSelfAndDescendants ) ) mr.Tint = tint;
	}

	/// <summary>
	/// A Sandbox explosion (effects, radius damage, physics push). Host only. Shields cancel the damage
	/// for what they protect through <see cref="CapShield"/>'s damage listener.
	/// </summary>
	public static void Explode( GameObject source, Vector3 pos, float radius, float damage, float force = 1f )
	{
		if ( !Networking.IsHost ) return;
		Explosion.Spawn( new ExplosionEvent
		{
			Source = source,
			Attacker = source,
			Position = pos,
			Rotation = Rotation.Identity,
			Radius = radius,
			Damage = damage,
			ForceScale = force,
		} );
	}

	/// <summary>
	/// Kills or destroys everything in a sphere that a shield doesn't protect (CAP's gate nuke,
	/// Dakara wave and Ori satellite all do this). Host only. <paramref name="filter"/> can spare things.
	/// </summary>
	public static void Obliterate( Scene scene, GameObject source, Vector3 center, float radius, Func<GameObject, bool> filter = null )
	{
		if ( !Networking.IsHost ) return;
		var dmg = new DamageInfo( 999999, source, null ) { Origin = center, Position = center };
		foreach ( var go in scene.FindInPhysics( new Sphere( center, radius ) ).Select( x => x.Root ).Distinct().ToList() )
		{
			if ( !go.IsValid() || go == source ) continue;
			if ( CapShield.IsProtected( scene, go.WorldPosition, center ) ) continue;
			if ( filter is not null && !filter( go ) ) continue;
			Kill( go, dmg );
		}
	}

	/// <summary>Deals lethal damage, or destroys a loose physics prop that can't take damage.</summary>
	public static void Kill( GameObject go, in DamageInfo dmg )
	{
		var damageable = go.Components.GetAll<Component.IDamageable>( FindMode.EnabledInSelfAndDescendants ).ToList();
		if ( damageable.Count > 0 ) { foreach ( var d in damageable ) d.OnDamage( dmg ); return; }
		if ( go.Components.Get<Rigidbody>() is { MotionEnabled: true } ) go.Destroy();
	}

	/// <summary>Damages every damageable in a sphere, falling off with distance. Host only.</summary>
	public static void Damage( Scene scene, GameObject source, Vector3 center, float radius, float damage )
	{
		if ( !Networking.IsHost ) return;
		foreach ( var go in scene.FindInPhysics( new Sphere( center, radius ) ).Select( x => x.Root ).Distinct().ToList() )
		{
			if ( !go.IsValid() || go == source ) continue;
			var falloff = 1f - (go.WorldPosition.Distance( center ) / radius).Clamp( 0, 1 );
			var dmg = new DamageInfo( damage * falloff, source, null ) { Origin = center, Position = go.WorldPosition };
			foreach ( var d in go.Components.GetAll<Component.IDamageable>( FindMode.EnabledInSelfAndDescendants ) ) d.OnDamage( dmg );
		}
	}

	/// <summary>The player standing nearest <paramref name="pos"/> within <paramref name="range"/>, or null.</summary>
	public static PlayerController NearestPlayer( Scene scene, Vector3 pos, float range ) =>
		scene.GetAllComponents<PlayerController>()
			.Where( p => p.WorldPosition.Distance( pos ) <= range )
			.OrderBy( p => p.WorldPosition.DistanceSquared( pos ) )
			.FirstOrDefault();
}
