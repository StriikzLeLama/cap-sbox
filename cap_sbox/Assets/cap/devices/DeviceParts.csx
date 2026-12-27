// Shared helpers for the CAP devices (cap/devices/). Placeholder geometry and common host actions.

/// <summary>
/// Builds placeholder parts for devices and gives them common host-side actions (explosions, kills).
/// </summary>
public static class CapDeviceParts
{
	public static readonly Model Box = Model.Load( "models/dev/box.vmdl" );
	public static readonly Model Sphere = Model.Load( "models/dev/sphere.vmdl" );

	// ponytail: placeholder parts from dev models; a device skips them once its prefab has a "model" child.
	/// <summary>
	/// Adds a local (not networked) child made of a dev model scaled to <paramref name="size"/>.
	/// <paramref name="solid"/> gives it a collider.
	/// </summary>
	public static GameObject Part( GameObject parent, string name, Model model, Vector3 pos, Vector3 size, Color tint, bool solid = true, Rotation? rot = null )
	{
		var go = new GameObject( parent, true, name ) { NetworkMode = NetworkMode.Never, Flags = GameObjectFlags.NotSaved, LocalPosition = pos, LocalRotation = rot ?? Rotation.Identity };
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

	/// <summary>True when the prefab carries CAP's real model (the "model" child tools/attach_models.py adds), so no
	/// placeholder is needed.</summary>
	public static bool HasModel( Component c ) => c.GameObject.Children.Any( x => x.Name == "model" );

	/// <summary>The converted CAP models come out of the FBX import turned 90 degrees from the Source entity frame
	/// their Lua offsets use; a child turned by this puts them back (tools/attach_models.py does the same).</summary>
	public static readonly Rotation ModelToSource = Rotation.FromYaw( -90 );

	/// <summary>
	/// Adds a local child showing a converted CAP model at <paramref name="pos"/> (Source frame), with its collision
	/// when <paramref name="solid"/>.
	/// </summary>
	public static ModelRenderer CapModel( GameObject parent, string name, string path, Vector3 pos, bool solid = true )
	{
		var go = new GameObject( parent, true, name ) { NetworkMode = NetworkMode.Never, Flags = GameObjectFlags.NotSaved, LocalPosition = pos, LocalRotation = ModelToSource };
		var mr = go.Components.Create<ModelRenderer>();
		mr.Model = Model.Load( path );
		if ( solid && mr.Model.Physics is not null ) go.Components.Create<ModelCollider>().Model = mr.Model;
		return mr;
	}

	/// <summary>Gives a device another of its models, body included. The child that wears it, or null.</summary>
	public static GameObject Wear( Component device, string path )
	{
		var part = device.GameObject.Children.FirstOrDefault( c => c.Name == "model" );
		if ( part is null || part.Components.Get<ModelRenderer>( true ) is not { } skin ) return null;
		if ( skin.Model?.ResourcePath == path ) return part;
		var model = Model.Load( path );
		skin.Model = model;
		if ( part.Components.Get<ModelCollider>( true ) is { } body ) body.Model = model;
		return part;
	}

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
		foreach ( var go in CapCombat.UnitsIn( scene, center, radius ) )
		{
			if ( !go.IsValid() || go == source ) continue;
			if ( CapShield.IsProtected( scene, go.WorldPosition, center ) ) continue;
			if ( filter is not null && !filter( go ) ) continue;
			Kill( go, dmg );
		}
	}

	/// <summary>Deals lethal damage, or destroys a loose physics prop that can't take damage.</summary>
	public static void Kill( GameObject go, DamageInfo dmg )
	{
		var damageable = CapCombat.DamageablesIn( go );
		if ( CapCombat.HurtMachine( go, dmg.Damage, dmg.Attacker ) ) return;
		if ( damageable.Count > 0 ) { foreach ( var d in damageable ) d.OnDamage( dmg ); return; }
		if ( go.Components.Get<Rigidbody>() is { MotionEnabled: true } ) go.Destroy();
	}

	/// <summary>Damages every damageable in a sphere, falling off with distance. Host only.</summary>
	public static void Damage( Scene scene, GameObject source, Vector3 center, float radius, float damage )
	{
		if ( !Networking.IsHost ) return;
		foreach ( var go in CapCombat.UnitsIn( scene, center, radius ) )
		{
			if ( !go.IsValid() || go == source ) continue;
			var falloff = 1f - (go.WorldPosition.Distance( center ) / radius).Clamp( 0, 1 );
			var dmg = new DamageInfo( damage * falloff, source, null ) { Origin = center, Position = go.WorldPosition };
			foreach ( var d in go.Components.GetAll<Component.IDamageable>( FindMode.EnabledInSelfAndDescendants ).ToList() ) d.OnDamage( dmg ); // CapShield cancels it
		}
	}

	/// <summary>Where <paramref name="e"/>'s presser is looking (for "Use to fire here"), or null.</summary>
	public static Vector3? PresserAim( Component c, Component.IPressable.Event e, float range )
	{
		var player = e.Source?.GameObject?.Root.Components.Get<PlayerController>( FindMode.EverythingInSelfAndDescendants );
		if ( player is null ) return null;
		var eye = player.EyeTransform;
		return c.Scene.Trace.Ray( eye.Position, eye.Position + eye.Rotation.Forward * range )
			.IgnoreGameObjectHierarchy( player.GameObject.Root ).IgnoreGameObjectHierarchy( c.GameObject.Root ).Run().EndPosition;
	}

	/// <summary>Owner of a spawned object (Sandbox prop protection), or null.</summary>
	public static Connection OwnerOf( GameObject go ) => go.Root.Components.Get<Ownable>()?.Owner;

	/// <summary>Host: puts a cloned <paramref name="go"/> on the network as <paramref name="who"/>'s: their cleanup removes it.
	/// (Sandbox keeps its undo history out of reach of scripts.)</summary>
	public static void SpawnFor( GameObject go, Connection who )
	{
		if ( who is not null ) Ownable.Set( go, who );
		go.NetworkSpawn();
	}

	/// <summary>The player standing nearest <paramref name="pos"/> within <paramref name="range"/>, or null.</summary>
	public static PlayerController NearestPlayer( Scene scene, Vector3 pos, float range ) =>
		scene.GetAllComponents<PlayerController>()
			.Where( p => p.WorldPosition.Distance( pos ) <= range )
			.OrderBy( p => p.WorldPosition.DistanceSquared( pos ) )
			.FirstOrDefault();
}

/// <summary>
/// A straight beam of light drawn locally (not networked) between two world points: a white-hot core in a coloured
/// glow, lit at the far end.
/// Owners call <see cref="Set"/> every frame from synced state and <see cref="Destroy"/> when done.
/// </summary>
public sealed class CapBeamVisual
{
	GameObject _go;
	LineRenderer _core;
	LineRenderer _halo;
	SpriteRenderer _end, _start;
	PointLight _light;

	static SpriteRenderer Glow( GameObject go )
	{
		var glow = go.Components.Create<SpriteRenderer>();
		glow.Sprite = CapFx.GlowSprite();
		glow.Additive = true;
		glow.Lighting = false;
		glow.Shadows = false;
		glow.Billboard = SpriteRenderer.BillboardMode.Always;
		return glow;
	}

	/// <summary><paramref name="shot"/>: it flies on its own, long and thin at its start; <paramref name="tip"/>: at its end too.
	/// <paramref name="glow"/>: how big the glows at its ends are.</summary>
	public void Set( Vector3 from, Vector3 to, float width, Color color, bool shot = false, bool tip = false, float glow = 1f )
	{
		if ( !_go.IsValid() )
		{
			_go = new GameObject( true, "beam" ) { NetworkMode = NetworkMode.Never, Flags = GameObjectFlags.NotSaved };
			_halo = CapFx.Streak( _go );
			_core = CapFx.Streak( _go );
			var end = new GameObject( _go, true, "end" );
			_end = Glow( end );
			_start = Glow( new GameObject( _go, true, "start" ) );
			_light = end.Components.Create<PointLight>();
			_light.Shadows = false;
		}
		// It flickers a little, as CAP's beam sprites do
		var flicker = 1f + 0.12f * MathF.Sin( RealTime.Now * 47f );
		// It swells out of its muzzle over a few widths, in short steps or its soft edges tear there
		var length = MathF.Max( from.Distance( to ), 1f );
		var swell = MathF.Min( 0.5f, width * (shot ? 16f : 5f) / length );
		var points = new List<Vector3>();
		var steps = shot ? 24 : 12;
		for ( var i = 0; i <= steps; i++ ) points.Add( Vector3.Lerp( from, to, swell * i / steps ) );
		var close = tip ? swell : MathF.Min( 0.5f, width * 2.5f / length ); // where it hits it only rounds off
		for ( var i = steps; i > 0; i-- ) points.Add( Vector3.Lerp( from, to, 1f - close * i / steps ) );
		points.Add( to );
		_halo.VectorPoints = points;
		_core.VectorPoints = points;
		var over = steps / (points.Count - 1f); // a line spreads its widths over its points, however far apart they are
		_halo.Width = Swelling( width * 3.6f * flicker, over, tip );
		_core.Width = Swelling( width * 1.5f, over, tip );
		_start.WorldPosition = from;
		_start.Size = new Vector2( 1f, 1f ) * width * 4f * flicker * glow;
		_start.Color = color.WithAlpha( 1f ) * 1.4f;
		_halo.Color = color.WithAlpha( 1f ) * 1.4f;
		_core.Color = Color.Lerp( color.WithAlpha( 1f ), Color.White, 0.6f ) * 2f;
		_end.WorldPosition = to;
		_end.Size = new Vector2( width * 6f, width * 6f ) * flicker * glow;
		_end.Color = color.WithAlpha( 1f ) * 1.6f;
		_light.LightColor = color.WithAlpha( 1f ) * 3f;
		_light.Radius = 100f + width * 12f;
	}

	static Curve Swelling( float width, float over, bool tip ) =>
		new( new Curve.Frame( 0f, width * 0.05f ), new Curve.Frame( over * 0.3f, width * 0.65f ), new Curve.Frame( over, width ),
			new Curve.Frame( 1f - over, width ), new Curve.Frame( 1f - over * 0.3f, width * (tip ? 0.65f : 0.8f) ), new Curve.Frame( 1f, width * (tip ? 0.05f : 0.3f) ) );

	public void Destroy()
	{
		_go?.Destroy();
		_go = null;
	}
}

/// <summary>
/// Who aims a mounted gun: whoever drives the contraption it is part of. A chair set against the gun is linked to it, as
/// in CAP (StartTouch), with the link Sandbox's own Linker tool makes, so that tool can undo it.
/// </summary>
public sealed class CapGunnerLink
{
	PlayerController _driver;
	TimeSince _drove = 10, _looked = 0;
	readonly List<GameObject> _linked = new();

	/// <summary>From the gun's IPlayerControllable.CanControl.</summary>
	public void Drives( Player player )
	{
		_driver = player?.Controller;
		_drove = 0;
	}

	public PlayerController Gunner => _drove < 0.2f && _driver.IsValid() ? _driver : null;

	/// <summary>What the gunner looks at, or null without one.</summary>
	public Vector3? Aim( Component gun, float range ) => Gunner is { } g ? LooksAt( g, gun, range ) : null;

	/// <summary>What a player looks at, past themselves, their ship and the gun: from <paramref name="camera"/> if they look through one.</summary>
	public static Vector3 LooksAt( PlayerController player, Component gun, float range, Vector3? camera = null )
	{
		var seat = player.GameObject.GetComponentInParent<BaseChair>( true );
		if ( seat.IsValid() && seat.GameObject.GetComponentInParent<CapFlightVehicle>( true ) is { } ship && ship.Pilot == player ) return ship.AimPoint();
		var eye = player.EyeTransform;
		var from = camera ?? eye.Position;
		var trace = gun.Scene.Trace.Ray( from, from + eye.Rotation.Forward * range )
			.IgnoreGameObjectHierarchy( player.GameObject.Root ).IgnoreGameObjectHierarchy( gun.GameObject.Root );
		if ( seat.IsValid() ) trace = trace.IgnoreGameObjectHierarchy( seat.GameObject.Root );
		return trace.Run().EndPosition;
	}

	/// <summary>Host, each physics step: links the chairs that touch the gun.</summary>
	public void Touch( Component gun )
	{
		if ( _looked < 0.5f ) return;
		_looked = 0;
		var root = gun.GameObject.Root;
		var box = root.GetBounds().Grow( 4f );
		foreach ( var chair in gun.Scene.GetAllComponents<BaseChair>() )
		{
			var other = chair.GameObject.Root;
			if ( other == root || _linked.Contains( other ) || !box.Overlaps( other.GetBounds() ) ) continue;
			// A chair, not a ship or another gun with a seat of its own
			if ( other.GetComponent<CapFlightVehicle>().IsValid() || other.GetComponent<CapTurret>().IsValid() ) continue;
			_linked.Add( other );
			Link( root, other );
			CapFx.BroadcastGlow( other.GetBounds().Center, new Color( 0.6f, 0.85f, 1f ), 40f, 0.5f );
		}
	}

	/// <summary>Sandbox's ManualLink.CreatePair, which scripts can't call.</summary>
	static void Link( GameObject first, GameObject second )
	{
		var a = new GameObject( first, false, "link" );
		var b = new GameObject( second, false, "link" );
		a.Components.Create<ManualLink>().Body = b;
		b.Components.Create<ManualLink>().Body = a;
		b.NetworkSpawn();
		a.NetworkSpawn();
	}
}

/// <summary>
/// Health of a machine that CAP lets you destroy. Scripts can't be IDamageable: CAP's weapons reach it through
/// <see cref="CapCombat.HurtMachine"/>, blasts and Sandbox's own guns through <see cref="CapHull.Add"/>.
/// </summary>
[Title( "CAP Health" ), Icon( "favorite" ), Hide]
public sealed class CapHealth : Component
{
	[Property] public float MaxHealth { get; set; } = 500f;
	/// <summary>The blast when it is destroyed.</summary>
	[Property] public float BlastRadius { get; set; } = 200f;
	[Property] public float BlastDamage { get; set; } = 50f;
	[Sync( SyncFlags.FromHost )] public float Health { get; private set; }

	/// <summary>Host: instead of blowing up.</summary>
	public Action Broken;
	/// <summary>Host: true while nothing hurts it.</summary>
	public Func<bool> Spared;

	protected override void OnAwake()
	{
		if ( IsProxy ) return;
		Health = MaxHealth;
		CapHull.Add( GameObject, d => TakeDamage( d.Damage, d.Attacker ) );
	}

	/// <summary>Host.</summary>
	public void TakeDamage( float amount, GameObject attacker )
	{
		if ( !Networking.IsHost || Health <= 0 || amount <= 0 || Spared is not null && Spared() ) return;
		Health = MathF.Max( 0f, Health - amount );
		if ( Health > 0 ) return;
		if ( Broken is not null ) { Broken(); return; }
		CapDeviceParts.Explode( GameObject, GameObject.GetBounds().Center, BlastRadius, BlastDamage );
		GameObject.Destroy();
	}
}
