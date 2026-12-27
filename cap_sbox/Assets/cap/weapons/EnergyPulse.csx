// Port of reference/cap_lua/lua/entities/energy_pulse.lua and energy_pulse_stun.lua (aVoN, rewritten by Madman07).
// The staff/blaster/asuran/dexgun bolt: flies straight with no gravity, explodes on contact with
// damage 30 + 40*Size in a radius of 20 + 30*Size (size 1: 70/50, size 2: 110/80). The stun variant does no damage
// and stuns the player it hits for 10 s instead.
//
// Moved by a trace each tick on the host instead of physics, so 8000 u/s shots can't tunnel through walls.
// It whistles and shakes the screen of whoever it flies past (energy_pulse.lua Think).
// It flies into an open stargate and out of the other one (its Touch on an event_horizon). Not ported: smoke.

[Title( "Energy Pulse" ), Icon( "flare" )]
public sealed class CapEnergyPulse : Component
{
	[Sync( SyncFlags.FromHost )] public float Size { get; set; } = 2f;
	[Sync( SyncFlags.FromHost )] public Color PulseColor { get; set; } = CapFx.Staff;
	[Sync( SyncFlags.FromHost )] public bool Stunner { get; set; }

	/// <summary>Seconds a stun shot freezes its target (energy_pulse_stun.lua: 10).</summary>
	public const float StunSeconds = 10f;

	// Host only.
	Vector3 _velocity;
	GameObject _attacker, _gun;
	/// <summary>Host: it ends in a fireball that hurts again (energy_pulse.lua Explosion).</summary>
	public bool Fireball { get; set; }
	TimeSince _alive;

	// every machine
	LineRenderer _line;
	Vector3 _start;

	TimeSince _born;
	TimeSince _whistled;
	Vector3 _last;

	protected override void OnUpdate()
	{
		// The shaft, no longer than the way it has come since the gun or the gate it left
		if ( WorldPosition.Distance( _last ) > 1000f ) _start = WorldPosition;
		var shaft = MathF.Min( WorldPosition.Distance( _start ), 180f + 10f * Size );
		_line.VectorPoints = Shaft( MathF.Max( shaft, 1f ) );

		// Level with the camera (within 30 degrees of straight across): heard and felt, fading over 2500 units
		var way = (WorldPosition - _last).Normal;
		_last = WorldPosition;
		if ( _born < 0.1f || _whistled < 0.3f || way.IsNearZeroLength || !Scene.Camera.IsValid() ) return;
		var gap = Scene.Camera.WorldPosition - WorldPosition;
		var along = Vector3.Dot( gap.Normal, way );
		if ( MathF.Abs( along ) > 0.5f ) return;
		var across = MathF.Sqrt( 1f - along * along ) * gap.Length;
		if ( across > 2500f ) return;
		_whistled = 0;
		CapFx.Sound( "pulse_weapon/staff_flyby1.mp3|pulse_weapon/staff_flyby2.mp3", WorldPosition, 1f - across / 2500f, Game.Random.Float( 0.8f, 1.2f ) );
		CapFx.Shake( WorldPosition, 2f, 1f, 700f );
	}

	/// <summary>In short steps, or its soft edges tear where it thins out.</summary>
	List<Vector3> Shaft( float length )
	{
		var points = new List<Vector3>();
		var back = WorldRotation.Backward * length;
		for ( var i = 0; i <= 16; i++ ) points.Add( WorldPosition + back * (i / 16f) );
		return points;
	}

	public float Damage => 30 + 40 * Size;
	public float Radius => 20 + 30 * Size;

	/// <summary>Fire a pulse. Host only. <paramref name="spread"/> is CAP's random velocity added to the aim.</summary>
	public static CapEnergyPulse Fire( Scene scene, Vector3 from, Vector3 direction, GameObject attacker,
		float size = 2f, float speed = 8000f, float spread = 0f, Color? color = null, bool stunner = false, GameObject gun = null )
	{
		if ( !Networking.IsHost ) return null;

		var velocity = direction.Normal * speed + Vector3.Random * spread;

		var go = scene.CreateObject();
		go.Name = stunner ? "energy_pulse_stun" : "energy_pulse";
		go.WorldPosition = from;
		go.WorldRotation = Rotation.LookAt( velocity );
		go.Tags.Add( "projectile" );

		var pulse = go.Components.Create<CapEnergyPulse>();
		pulse.Size = size;
		pulse.PulseColor = color ?? CapFx.Staff;
		pulse.Stunner = stunner;
		pulse._velocity = velocity;
		pulse._attacker = attacker;
		pulse._gun = gun;

		go.NetworkSpawn();
		return pulse;
	}

	protected override void OnStart()
	{
		_alive = _born = 0; // a TimeSince starts at game start, not at creation
		_whistled = 1f;
		_last = WorldPosition;

		// CAP's look (Draw): a glowing head and a shaft that thins out behind it, both from its size.
		var line = CapFx.Streak( GameObject );
		var thick = (20f + 3f * Size) * 0.6f;
		line.Color = new Gradient( new Gradient.ColorFrame( 0f, PulseColor ), new Gradient.ColorFrame( 0.5f, PulseColor * 0.8f ), new Gradient.ColorFrame( 1f, PulseColor * 0.2f ) );
		line.Width = new Curve( new Curve.Frame( 0f, thick * 0.75f ), new Curve.Frame( 0.25f, thick ), new Curve.Frame( 1f, 1f ) );
		line.VectorPoints = Shaft( 1f );
		_line = line;
		_start = WorldPosition;

		var sprite = Components.Create<SpriteRenderer>();
		sprite.Sprite = CapFx.GlowSprite();
		sprite.Size = new Vector2( 1f, 1f ) * (20f + 3f * Size) * 2f; // the texture's glow fills half of it
		sprite.Color = PulseColor * 2f;
		sprite.Additive = true;
		sprite.Lighting = false;
		sprite.Shadows = false;
		sprite.Billboard = SpriteRenderer.BillboardMode.Always;

		var light = Components.Create<PointLight>();
		light.LightColor = PulseColor * 2f;
		light.Radius = 200f;
	}

	protected override void OnFixedUpdate()
	{
		if ( IsProxy ) return;

		if ( _alive > 5f ) { GameObject.Destroy(); return; }

		var from = WorldPosition;
		var to = from + _velocity * Time.Delta;
		var gate = CapGateShot.Find( Scene, from, to );
		if ( gate is not null ) to = gate.At;
		var trace = Scene.Trace.Ray( from, to ).WithoutTags( "trigger", "projectile", "playercontroller", "debris" ).UseHitboxes();
		foreach ( var fx in Scene.GetAllComponents<CapPlayerEffects>() ) if ( fx.OutOfPhase && fx.Target.IsValid() ) trace = trace.IgnoreGameObjectHierarchy( fx.Target.GameObject );
		if ( _attacker.IsValid() ) trace = trace.IgnoreGameObjectHierarchy( _attacker );
		if ( _gun.IsValid() ) trace = trace.IgnoreGameObjectHierarchy( _gun.Root );
		var tr = trace.Run();

		var end = tr.EndPosition;
		if ( CapShield.Stop( Scene, from, ref end, Damage / 20f, _attacker ) is not null ) { GameObject.Destroy(); return; }
		if ( !tr.Hit && gate is not null )
		{
			gate.Ripple();
			if ( gate.Lost ) { GameObject.Destroy(); return; }
			_velocity = gate.Turn * _velocity;
			WorldPosition = gate.Exit;
			WorldRotation = Rotation.LookAt( _velocity );
			Transform.ClearInterpolation();
			_attacker = _gun = null; // coming back out it can hit whoever fired it
			return;
		}
		if ( !tr.Hit ) { WorldPosition = to; return; }

		Impact( tr );
	}

	/// <summary>Host: it blows up where it is, in a fireball.</summary>
	public void Explode()
	{
		CapDeviceParts.Explode( _attacker.IsValid() ? _attacker : GameObject, WorldPosition, Radius, Damage );
		CapFx.BroadcastGlow( WorldPosition, PulseColor, 40f + 30f * Size, 0.6f );
		GameObject.Destroy();
	}

	void Impact( SceneTraceResult tr )
	{
		var pos = tr.HitPosition + tr.Normal * 4f;
		CapStargate.IrisStruck( tr.Collider?.GameObject, pos, tr.Normal );

		// energy_pulse_stun.lua: no blast, only electric arcs over whatever it hits
		if ( Stunner )
		{
			CapPlayerEffects.StunAny( tr.GameObject, StunSeconds );
			if ( CapCombat.UnitOf( tr.GameObject ) is { } hit ) CapFx.BroadcastZap( hit, pos, 0.4f );
			else CapFx.BroadcastGlow( pos, PulseColor, 20f, 0.15f );
			GameObject.Destroy();
			return;
		}
		CapCombat.EnergyBlast( Scene, pos, Radius, Damage, _attacker, GameObject );
		CapFx.BroadcastShake( pos, 2f, 1f, 700f ); // energy_pulse.lua Blast
		if ( Fireball ) CapDeviceParts.Explode( _attacker.IsValid() ? _attacker : GameObject, pos, Radius, Damage );
		CapFx.BroadcastEnergyImpact( pos, tr.Normal, PulseColor, Size );
		// CAP: Half-Life 2's mortar
		CapFx.BroadcastSound( "effects/explosion/explosion_small01.wav|effects/explosion/explosion_small02.wav|effects/explosion/explosion_small03.wav|effects/explosion/explosion_small04.wav",
			pos, 0.7f, Game.Random.Float( 0.8f, 1.2f ) );
		GameObject.Destroy();
	}
}
