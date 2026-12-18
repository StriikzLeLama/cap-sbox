// Port of reference/cap_lua/lua/entities/energy_pulse.lua and energy_pulse_stun.lua (aVoN, rewritten by Madman07).
// The staff/blaster/asuran/dexgun bolt: flies straight with no gravity, explodes on contact with
// damage 30 + 40*Size in a radius of 20 + 30*Size (size 1: 70/50, size 2: 110/80). The stun variant does no damage
// and stuns the player it hits for 10 s instead.
//
// Moved by a trace each tick on the host instead of physics, so 8000 u/s shots can't tunnel through walls.
// Not ported: passing through stargates, shield hits (devices session), screen shake, smoke.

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
		if ( Application.IsDedicatedServer ) return;

		// ponytail: placeholder glow, replace with the CAP staff sprite/trail once converted.
		var visual = new GameObject( GameObject, true, "visual" ) { NetworkMode = NetworkMode.Never };
		visual.LocalScale = new Vector3( 2f, 0.6f, 0.6f ) * (0.15f + 0.1f * Size);
		var mr = visual.Components.Create<ModelRenderer>();
		mr.Model = Model.Sphere;
		mr.Tint = PulseColor;
		mr.RenderType = ModelRenderer.ShadowRenderType.Off;
		var light = visual.Components.Create<PointLight>();
		light.LightColor = PulseColor;
		light.Radius = 150f;
	}

	protected override void OnFixedUpdate()
	{
		if ( IsProxy ) return;

		if ( _alive > 5f ) { GameObject.Destroy(); return; }

		var from = WorldPosition;
		var to = from + _velocity * Time.Delta;
		var trace = Scene.Trace.Ray( from, to ).WithoutTags( "trigger", "projectile", "playercontroller" ).UseHitboxes();
		if ( _attacker.IsValid() ) trace = trace.IgnoreGameObjectHierarchy( _attacker );
		var tr = trace.Run();

		if ( !tr.Hit ) { WorldPosition = to; return; }

		Impact( tr );
	}

	void Impact( SceneTraceResult tr )
	{
		var pos = tr.HitPosition + tr.Normal * 4f;

		if ( Stunner )
		{
			if ( CapCombat.PlayerOf( tr.GameObject ) is { } player ) CapPlayerEffects.Stun( player, StunSeconds );
		}
		else
		{
			CapCombat.Blast( Scene, pos, Radius, Damage, _attacker, GameObject );
		}

		CapFx.BroadcastGlow( pos, PulseColor, 20 + 15 * Size, 0.25f );
		GameObject.Destroy();
	}
}
