// Port of reference/cap_lua/lua/entities/energy_pulse.lua and energy_pulse_stun.lua (aVoN, rewritten by Madman07).
// The staff/blaster/asuran/dexgun bolt: flies straight with no gravity, explodes on contact with
// damage 30 + 40*Size in a radius of 20 + 30*Size (size 1: 70/50, size 2: 110/80). The stun variant does no damage
// and stuns the player it hits for 10 s instead.
//
// Moved by a trace each tick on the host instead of physics, so 8000 u/s shots can't tunnel through walls.
// It whistles and shakes the screen of whoever it flies past (energy_pulse.lua Think).
// It flies into an open stargate and out of the other one (its Touch on an event_horizon). Not ported: smoke.

[Title( "Energy Pulse" ), Icon( "flare" )]
public sealed class EnergyPulse : Component
{
	[Sync( SyncFlags.FromHost )] public float Size { get; set; } = 2f;
	[Sync( SyncFlags.FromHost )] public Color PulseColor { get; set; } = CapFx.Staff;
	[Sync( SyncFlags.FromHost )] public bool Stunner { get; set; }

	/// <summary>Seconds a stun shot freezes its target (energy_pulse_stun.lua: 10).</summary>
	public const float StunSeconds = 10f;

	// Host only.
	Vector3 _velocity;
	GameObject _attacker;
	TimeSince _alive;

	// every machine
	LineRenderer _line;
	Vector3 _start;

	TimeSince _born;
	TimeSince _whistled;
	Vector3 _last;

	protected override void OnUpdate()
	{
		if ( _line.IsValid() && !_line.Enabled && WorldPosition.Distance( _start ) > 250f ) _line.Enabled = true;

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

	public float Damage => 30 + 40 * Size;
	public float Radius => 20 + 30 * Size;

	/// <summary>Fire a pulse. Host only. <paramref name="spread"/> is CAP's random velocity added to the aim.</summary>
	public static EnergyPulse Fire( Scene scene, Vector3 from, Vector3 direction, GameObject attacker,
		float size = 2f, float speed = 8000f, float spread = 0f, Color? color = null, bool stunner = false )
	{
		if ( !Networking.IsHost ) return null;

		var velocity = direction.Normal * speed + Vector3.Random * spread;

		var go = scene.CreateObject();
		go.Name = stunner ? "energy_pulse_stun" : "energy_pulse";
		go.WorldPosition = from;
		go.WorldRotation = Rotation.LookAt( velocity );
		go.Tags.Add( "projectile" );

		var pulse = go.Components.Create<EnergyPulse>();
		pulse.Size = size;
		pulse.PulseColor = color ?? CapFx.Staff;
		pulse.Stunner = stunner;
		pulse._velocity = velocity;
		pulse._attacker = attacker;

		go.NetworkSpawn();
		return pulse;
	}

	protected override void OnStart()
	{
		_alive = _born = 0; // a TimeSince starts at game start, not at creation
		_whistled = 1f;
		_last = WorldPosition;

		// CAP's look: a glowing head (materials/effects sprite) and a streak behind it.
		var length = 40f + 30f * Size;
		var tail = new GameObject( GameObject, true, "tail" ) { NetworkMode = NetworkMode.Never, LocalPosition = Vector3.Backward * length };
		var line = Components.Create<LineRenderer>();
		line.Points = new List<GameObject> { GameObject, tail };
		line.Color = PulseColor * 1.5f;
		line.Width = 3f + 2f * Size;
		line.Additive = true;
		line.Lighting = false;
		line.CastShadows = false;
		line.Face = SceneLineObject.FaceMode.Camera;
		// Seen from right behind, a streak starting at the shooter's eye fans out over the screen: show it once clear.
		line.Enabled = false;
		_line = line;
		_start = WorldPosition;

		var sprite = Components.Create<SpriteRenderer>();
		sprite.Sprite = CapFx.GlowSprite();
		sprite.Size = new Vector2( 14f + 8f * Size, 14f + 8f * Size );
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
		var gate = GateShot.Find( Scene, from, to );
		if ( gate is not null ) to = gate.At;
		var trace = Scene.Trace.Ray( from, to ).WithoutTags( "trigger", "projectile", "playercontroller" ).UseHitboxes();
		if ( _attacker.IsValid() ) trace = trace.IgnoreGameObjectHierarchy( _attacker );
		var tr = trace.Run();

		var end = tr.EndPosition;
		if ( CapShield.Stop( Scene, from, ref end, Damage / 20f, _attacker ) is not null ) { GameObject.Destroy(); return; }
		if ( !tr.Hit && gate is not null )
		{
			if ( gate.Lost ) { GameObject.Destroy(); return; }
			_velocity = gate.Turn * _velocity;
			WorldPosition = gate.Exit;
			WorldRotation = Rotation.LookAt( _velocity );
			Transform.ClearInterpolation();
			_attacker = null; // coming back out it can hit whoever fired it
			return;
		}
		if ( !tr.Hit ) { WorldPosition = to; return; }

		Impact( tr );
	}

	void Impact( SceneTraceResult tr )
	{
		var pos = tr.HitPosition + tr.Normal * 4f;

		if ( Stunner )
		{
			CapPlayerEffects.StunAny( tr.GameObject, StunSeconds );
		}
		else
		{
			CapCombat.EnergyBlast( Scene, pos, Radius, Damage, _attacker, GameObject );
			CapFx.BroadcastShake( pos, 2f, 1f, 700f ); // energy_pulse.lua Blast
		}

		CapFx.BroadcastGlow( pos, PulseColor, 20 + 15 * Size, 0.4f );
		CapFx.BroadcastEnergyImpact( pos, tr.Normal, PulseColor, 1f + Size );
		CapFx.BroadcastSound( "pulse_weapon/staff_flyby1.mp3|pulse_weapon/staff_flyby2.mp3", pos, 0.6f, 0.7f );
		GameObject.Destroy();
	}
}
