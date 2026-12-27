// Port of reference/cap_lua/lua/entities/energy_beam2.lua (Madman07) and energy_laser.lua: the big beam the Ori
// cannon and satellite, the Asgard weapons, the Daedalus and the Tel'tak's ring laser fire. CC BY-NC-SA 4.0 / GPL,
// see LICENSE.md.
//
// It shoots out of the muzzle, kills what it touches (10000 damage) and blasts the point it ends at (250 units, 50
// damage), goes through open stargates and out of the other one, and is stopped by shields and closed irises.
// energy_beam2's is a shot (Speed): it flies to where it was fired at, whatever its gun does, and a second and a half
// later the end of it leaves the muzzle too. energy_laser's stays on its muzzle.

/// <summary>One beam: from this object along its forward axis. Lives <c>seconds</c>, or until destroyed; parented to a
/// ship or a gun it moves with it. Made by <see cref="Fire"/> on the host, drawn on every machine.</summary>
[Hide]
public sealed class CapEnergyBeam : Component
{
	/// <summary>How fast one that stays grows out of the muzzle, units/s.</summary>
	const float GrowSpeed = 60000f;
	/// <summary>How fast a shot flies: CAP's 1200 and 400 units ten times a second.</summary>
	public const float CannonSpeed = 12000f, SatelliteSpeed = 4000f;

	[Sync( SyncFlags.FromHost )] public Color BeamColor { get; set; } = Color.White;
	[Sync( SyncFlags.FromHost )] public float Width { get; set; } = 24f;
	/// <summary>The length to its end, or to the gate it goes into.</summary>
	[Sync( SyncFlags.FromHost )] public float Reach { get; set; }
	[Sync( SyncFlags.FromHost )] public bool Hitting { get; set; }
	/// <summary>The part of it that comes out of another gate.</summary>
	[Sync( SyncFlags.FromHost )] public bool Beyond { get; set; }
	[Sync( SyncFlags.FromHost )] public Vector3 BeyondFrom { get; set; }
	[Sync( SyncFlags.FromHost )] public Vector3 BeyondTo { get; set; }
	/// <summary>Units/s of a shot, 0 for a beam that stays on its muzzle.</summary>
	[Sync( SyncFlags.FromHost )] public float Speed { get; set; }
	/// <summary>Where a shot starts and ends, along its way from the muzzle (through a gate too).</summary>
	[Sync( SyncFlags.FromHost )] public float Tail { get; set; }
	[Sync( SyncFlags.FromHost )] public float Head { get; set; }

	/// <summary>How wide it is out of the other gate, 0: as before it (the Asuran gate weapon's is far wider there).</summary>
	[Sync( SyncFlags.FromHost )] public float FarWidth { get; set; }
	/// <summary>energy_laser's hum, at its muzzle or at the gate it comes out of.</summary>
	[Sync( SyncFlags.FromHost )] public bool Hums { get; set; }

	/// <summary>Host: it sets off an AG-3's shock wave where it hits (300 units above it).</summary>
	public bool ShockWave { get; set; }

	// host
	GameObject _source, _attacker;
	float _seconds, _range, _again;
	TimeSince _age, _step, _blast, _rippled;
	readonly Dictionary<GameObject, TimeSince> _struck = new();
	CapGateShot _through;

	// every machine
	readonly CapBeamVisual _first = new(), _second = new();
	float _tail, _head;
	TimeSince _sparks;
	SoundHandle _hum;

	/// <summary>Host. <paramref name="again"/>: seconds between two hits on the same thing, 0: each thing once.
	/// <paramref name="speed"/>: see <see cref="Speed"/>.</summary>
	public static CapEnergyBeam Fire( GameObject source, GameObject attacker, Vector3 from, Vector3 direction, float seconds, float width, Color color,
		float range = 30000f, float again = 0f, bool follow = false, float speed = 0f, bool hums = false, float farWidth = 0f )
	{
		if ( !Networking.IsHost || !source.IsValid() ) return null;
		var go = source.Scene.CreateObject();
		go.Name = "energy_beam";
		if ( follow ) go.SetParent( source.Root );
		go.WorldPosition = from;
		go.WorldRotation = Rotation.LookAt( direction );
		var beam = go.Components.Create<CapEnergyBeam>();
		beam.BeamColor = color;
		beam.Width = width;
		beam._source = source;
		beam._attacker = attacker.IsValid() ? attacker : source;
		beam._seconds = seconds;
		beam._range = range;
		beam._again = again;
		beam.Speed = speed;
		beam.Hums = hums;
		beam.FarWidth = farWidth;
		go.NetworkSpawn();
		return beam;
	}

	protected override void OnStart() { _age = 0; _step = 1; _blast = 1; }

	protected override void OnFixedUpdate()
	{
		if ( IsProxy ) return;
		if ( _age > _seconds && Speed <= 0f || !_source.IsValid() ) { GameObject.Destroy(); return; }
		if ( _step < 0.05f ) return;
		if ( Speed > 0f ) { Fly( Speed * MathF.Min( _step, 0.1f ) ); return; }
		_step = 0;

		var from = WorldPosition;
		var length = MathF.Min( _range, 500f + _age * GrowSpeed );
		var to = from + WorldRotation.Forward * length;
		var gate = CapGateShot.Find( Scene, from, to );
		// s&box wants the types of the arguments beside an out: no ?. or ?? in the call itself
		Vector3 enter = to;
		if ( gate is not null ) enter = gate.At;
		var hit = Strike( from, enter, out var end );
		Reach = from.Distance( end );
		Beyond = !hit && gate is not null && !gate.Lost;
		if ( !hit && gate is not null && _rippled > 0.35f )
		{
			_rippled = 0;
			gate.Ripple();
		}
		if ( Beyond )
		{
			BeyondFrom = gate.Exit;
			Vector3 far = gate.Exit + gate.Turn * WorldRotation.Forward * MathF.Max( 0f, length - Reach );
			hit = Strike( BeyondFrom, far, out end );
			BeyondTo = end;
		}
		Hitting = hit;
	}

	/// <summary>energy_beam2.lua UpdateEndPos and UpdateStartPos: a shot goes on by <paramref name="far"/>. What stands in its
	/// way holds its head back until its tail is there; once in a gate it is through, even if the gate shuts.</summary>
	void Fly( float far )
	{
		_step = 0;
		if ( _age > _seconds ) Tail += far;
		if ( Tail > Head ) { GameObject.Destroy(); return; } // all of it has come to where it was stopped
		Head = MathF.Min( Head + far, _range );
		Vector3 from = WorldPosition, way = WorldRotation.Forward;
		var gate = _through;
		if ( gate is null ) gate = CapGateShot.Find( Scene, from + way * Tail, from + way * Head );
		var first = Head;
		if ( gate is not null ) first = from.Distance( gate.At );
		var hit = false;
		if ( Tail < first )
		{
			Vector3 a = from + way * Tail, b = from + way * first; // typed, for the script compiler
			hit = Strike( a, b, out var end );
			if ( hit )
			{
				first = from.Distance( end );
				Head = first;
			}
			else if ( gate is not null && _rippled > 0.35f )
			{
				_rippled = 0;
				gate.Ripple();
			}
		}
		if ( !hit && gate is not null )
		{
			_through = gate;
			if ( gate.Lost ) Head = first;
			else
			{
				Vector3 exit = gate.Exit, on = gate.Turn * way;
				Vector3 c = exit + on * MathF.Max( Tail - first, 0f ), d = exit + on * MathF.Max( Head - first, 1f );
				BeyondFrom = exit;
				BeyondTo = d;
				hit = Strike( c, d, out var last );
				if ( hit ) Head = first + exit.Distance( last );
				Beyond = true;
			}
		}
		Reach = first;
		Hitting = hit;
	}

	/// <summary>One leg of the beam: hurts what it touches. False when it ends in the open.</summary>
	bool Strike( Vector3 from, Vector3 to, out Vector3 end )
	{
		var tr = Scene.Trace.Ray( from, to ).IgnoreGameObjectHierarchy( _source.Root ).WithoutTags( "trigger", "projectile" ).Run();
		end = tr.EndPosition;
		var shield = CapShield.Stop( Scene, from, ref end, 1f, _source );
		if ( shield is null && !tr.Hit ) return false;
		if ( ShockWave )
		{
			ShockWave = false;
			CapSatelliteBlast.At( Scene, end + Vector3.Up * 300f, _attacker );
		}
		if ( shield is not null ) return true;
		if ( CapCombat.UnitOf( tr.GameObject ) is { } unit && (!_struck.TryGetValue( unit, out var since ) || _again > 0f && since > _again) )
		{
			_struck[unit] = 0;
			CapDeviceParts.Kill( unit, new DamageInfo( 10000, _attacker, null ) { Origin = from, Position = end } );
		}
		if ( _blast > 0.25f )
		{
			_blast = 0;
			// util.BlastDamage: it hurts, there is nothing to see but its sparks
			CapCombat.EnergyBlast( Scene, end, 250f, 50f, _attacker, _source.Root );
		}
		return true;
	}

	protected override void OnUpdate()
	{
		var from = WorldPosition;
		var to = from + WorldRotation.Forward * Reach;
		Vector3 start = BeyondFrom, stop = BeyondTo;
		var first = Reach > 0f;
		var second = Beyond;
		if ( Speed > 0f )
		{
			// Smooth between two steps of the host
			_head = Shown( _head, Head );
			_tail = Shown( _tail, Tail );
			var gate = Beyond ? Reach : _head;
			Vector3 way = WorldRotation.Forward, on = (BeyondTo - BeyondFrom).Normal;
			first = _tail < MathF.Min( _head, gate );
			second = Beyond && _head > MathF.Max( _tail, gate );
			to = from + way * MathF.Min( _head, gate );
			from += way * _tail;
			start = BeyondFrom + on * MathF.Max( _tail - gate, 0f );
			stop = BeyondFrom + on * (_head - gate);
		}
		if ( first ) _first.Set( from, to, Width, BeamColor, Speed > 0f, Speed > 0f && !Beyond && !Hitting );
		else _first.Destroy();
		var far = FarWidth > 0f ? FarWidth : Width;
		if ( second ) _second.Set( start, stop, far, BeamColor, Speed > 0f, Speed > 0f && !Hitting, FarWidth > 0f ? 2f : 1f );
		else _second.Destroy();
		Hum();
		if ( !Hitting || _sparks < 0.12f ) return;
		_sparks = 0;
		var end = Beyond ? stop : to;
		CapFx.EnergyImpact( end, ((Beyond ? BeyondFrom : WorldPosition) - end).Normal, BeamColor, (Beyond ? far : Width) / 8f );
		CapFx.Shake( end, 3f, 0.3f, 1500f );
	}

	/// <summary>Follows <paramref name="real"/> at the shot's speed.</summary>
	float Shown( float shown, float real ) => (shown + Speed * Time.Delta).Clamp( real - Speed * 0.2f, real );

	void Hum()
	{
		var on = Hums && (Beyond || FarWidth <= 0f);
		if ( on && (!_hum.IsValid() || !_hum.IsPlaying) ) _hum = Sound.PlayFile( SoundFile.Load( "sounds/weapons/asuran_beam.vsnd" ), 1f, 1f );
		else if ( !on && _hum.IsValid() ) _hum.Stop( 0.5f );
		if ( _hum.IsValid() ) _hum.Position = Beyond ? BeyondFrom : WorldPosition;
	}

	protected override void OnDestroy()
	{
		_first.Destroy();
		_second.Destroy();
		if ( _hum.IsValid() ) _hum.Stop( 0.5f );
	}
}

/// <summary>What happens to a shot that flies into an open stargate: where it goes in and where it comes out.</summary>
public sealed class CapGateShot
{
	public CapStargate Gate { get; set; }
	/// <summary>Where it touches the event horizon.</summary>
	public Vector3 At { get; set; }
	/// <summary>Where it comes out, and how its direction turns.</summary>
	public Vector3 Exit { get; set; }
	public Rotation Turn { get; set; }
	/// <summary>The other gate's iris is shut: nothing comes out.</summary>
	public bool Lost { get; set; }
	Vector3 _front;

	/// <summary>Host: the ripples it leaves in both horizons, and its bang on the iris.</summary>
	public void Ripple()
	{
		if ( !Gate.IsValid() || !Gate.Target.IsValid() ) return;
		Gate.Splash( At );
		if ( !Lost ) Gate.Target.Splash( Exit );
		else CapFx.BroadcastSound( CapStargateSounds.For( Gate.Target.Type, "iris_hit" ), Gate.Target.WorldCenter, 1f, Game.Random.Float( 0.98f, 1.03f ) );
	}

	/// <summary>Where something that came through goes to reach <paramref name="target"/>: what lies behind the first gate, as
	/// seen through it, lies in front of the other, unless the real place is nearer to <paramref name="now"/>.</summary>
	public Vector3 Beyond( Vector3 target, Vector3 now )
	{
		if ( Vector3.Dot( target - At, _front ) > 0f ) return target;
		var seen = Exit + Turn * (target - At);
		return seen.DistanceSquared( now ) < target.DistanceSquared( now ) ? seen : target;
	}

	/// <summary>The first wormhole a shot from <paramref name="from"/> to <paramref name="to"/> flies into from the front, or null.</summary>
	public static CapGateShot Find( Scene scene, Vector3 from, Vector3 to )
	{
		CapGateShot best = null;
		foreach ( var gate in CapStargate.FindAll( scene ) )
		{
			if ( gate.State != CapGateState.Open || !gate.Outbound || gate.IrisClosed || !gate.Target.IsValid() ) continue;
			var a = gate.WorldTransform.PointToLocal( from );
			var b = gate.WorldTransform.PointToLocal( to );
			if ( a.x <= 0f || b.x > 0f ) continue;
			var local = Vector3.Lerp( a, b, a.x / (a.x - b.x) );
			if ( local.Distance( gate.LocalCenter ) > gate.InnerRadius ) continue;
			var at = gate.WorldTransform.PointToWorld( local );
			if ( best is not null && best.At.DistanceSquared( from ) < at.DistanceSquared( from ) ) continue;
			var other = gate.Target;
			var flip = Rotation.FromYaw( 180 );
			best = new CapGateShot
			{
				Gate = gate,
				At = at,
				Exit = other.WorldTransform.PointToWorld( flip * local ) + other.WorldRotation.Forward * 6f,
				Turn = other.WorldRotation * flip * gate.WorldRotation.Inverse,
				Lost = other.IrisClosed,
				_front = gate.WorldRotation.Forward,
			};
		}
		return best;
	}
}
