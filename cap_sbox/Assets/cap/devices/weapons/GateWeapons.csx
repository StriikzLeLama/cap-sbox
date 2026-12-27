// Port of asuran_gate_weapon.lua and gate_overloader.lua (PyroSpirit, Madman07): weapons that fire into an open
// stargate, and of effects/unstable.lua for the gate they overload. CC BY-NC-SA 4.0 / GPL, see LICENSE.md.
//
// Set it upright, facing the front of a gate less than 2000 units away, arm it and dial out. The Asuran beam comes out
// of the other gate and kills what it touches; the overloader pumps energy into the other gate until it can't hold any
// more: half a minute later it goes up like a naquadah bomb. Both gates are held open meanwhile, whatever anyone does at
// the DHDs, and close when the weapon stops.
// Not ported: the energy it needs with Resource Distribution.

/// <summary>Asuran gate weapon and gate overloader.</summary>
[Title( "Gate Beam Weapon" ), Icon( "bolt" ), Pip( PipCategory.Device )]
public class CapGateBeamWeapon : CapDevice, Component.IPressable
{
	/// <summary>True: overloader (destroys the remote gate). False: Asuran gate weapon (beam out of the remote gate).</summary>
	[Property] public bool Overloader { get; set; }
	[Property] public float LinkRange { get; set; } = 2000f;
	/// <summary>What the overloader pumps into the gate each second, of the 2,900,000 it holds: 19 minutes at CAP's 2500.</summary>
	[Property, ClientEditable, Range( 400, 4000 ), Title( "Energy per second" )] public float EnergyPerSecond { get; set; } = 2500f;
	/// <summary>Improvement on CAP: overloads this many times faster.</summary>
	[Property, ClientEditable, Range( 1, 60 ), Title( "Overload speed" )] public float Speed { get; set; } = 1f;
	/// <summary>How far the Asuran beam reaches, out of the remote gate too.</summary>
	[Property] public float BeamLength { get; set; } = 30000f;
	[Property] public Color BeamColor { get; set; } = new( 1f, 0.2f, 0.2f );
	/// <summary>Where the beam leaves the gun and where its sub-beams start (attachments, Source frame).</summary>
	[Property] public Vector3 Emitter { get; set; } = new( -40f, 0f, 89f );
	[Property] public List<Vector3> SubEmitters { get; set; } = new();

	[Sync( SyncFlags.FromHost )] public bool Armed { get; set; }
	/// <summary>It faces a gate and is ready to fire.</summary>
	[Sync( SyncFlags.FromHost )] public bool Deployed { get; private set; }
	[Sync( SyncFlags.FromHost )] public bool Firing { get; private set; }
	[Sync( SyncFlags.FromHost )] public CapStargate LocalGate { get; private set; }
	[Sync( SyncFlags.FromHost )] public float Percent { get; private set; }
	[Sync( SyncFlags.FromHost )] public float TimeLeft { get; private set; }

	[SignalInput( Id = nameof( FireInput ), Default = true ), Title( "Fire" )]
	public void FireInput( bool on ) { if ( Networking.IsHost ) Armed = on; }

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool( Default = true ), Title( "Active" )]
	public SignalOutput ActiveSignal { get; set; } = new();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog, Title( "Percent" )]
	public SignalOutput PercentSignal { get; set; } = new();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog, Title( "Energy" )]
	public SignalOutput EnergySignal { get; set; } = new();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog, Title( "Time" )]
	public SignalOutput TimeSignal { get; set; } = new();

	CapEnergyBeam _beam;
	CapStargate _remote;
	TimeSince _step = 1, _used = 10;
	SkinnedModelRenderer _model;
	readonly List<CapBeamVisual> _subs = new();
	readonly CapOverloadLook _look = new();
	TimeSince _fired, _seenFiring;

	/// <summary>How long it charges before its beam leaves: the overloader's comes together out of many thin ones.</summary>
	float StartUp => Overloader ? 5f : 1.5f;
	SoundHandle _loop;
	bool _shownFiring, _shownDeployed;

	Vector3 EmitterPos => WorldTransform.PointToWorld( Emitter );

	protected override void OnStart()
	{
		_model = Components.Get<SkinnedModelRenderer>( FindMode.EverythingInDescendants );
		if ( _model is not null ) _model.UseAnimGraph = false;
		if ( CapDeviceParts.HasModel( this ) ) return;
		CapDeviceParts.Part( GameObject, "base", CapDeviceParts.Box, new Vector3( 0, 0, 15 ), new Vector3( 40, 40, 30 ), new Color( 0.4f, 0.42f, 0.45f ) );
		CapDeviceParts.Part( GameObject, "emitter", CapDeviceParts.Box, new Vector3( 15, 0, 40 ), new Vector3( 30, 10, 10 ), BeamColor, false );
	}

	/// <summary>IsAimedAtGate: gun and gate face each other, with nothing solid in between. Within 20 degrees and not CAP's
	/// 11, which on flat ground refused a gun set down close to its gate.</summary>
	bool AimedAt( CapStargate g )
	{
		if ( !g.IsValid() || g.Type == CapGateType.Orlin ) return false;
		Vector3 from = EmitterPos;
		Vector3 to = g.WorldCenter;
		if ( from.Distance( to ) > LinkRange ) return false;
		var dir = (to - from).Normal;
		if ( WorldRotation.Forward.Dot( dir ) < 0.94f || g.WorldRotation.Forward.Dot( -dir ) < 0.94f ) return false;
		var tr = Scene.Trace.Ray( from, to ).IgnoreGameObjectHierarchy( GameObject.Root ).WithoutTags( "trigger", "player", "npc" ).Run();
		return !tr.Hit || !tr.GameObject.IsValid() || tr.GameObject.Root == g.GameObject.Root;
	}

	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost || _step < 0.2f ) return;
		float delta = MathF.Min( _step, 0.5f );
		_step = 0;

		if ( !Armed || WorldRotation.Up.z < 0.8f ) LocalGate = null;
		else if ( !AimedAt( LocalGate ) ) LocalGate = CapStargate.FindAll( Scene ).Where( g => AimedAt( g ) ).OrderBy( g => g.WorldCenter.DistanceSquared( EmitterPos ) ).FirstOrDefault();
		Deployed = LocalGate.IsValid();

		var gate = LocalGate;
		var remote = gate?.Target;
		var fire = gate.IsValid() && gate.State == CapGateState.Open && gate.Outbound && !gate.IrisClosed && remote.IsValid();
		if ( !fire ) StopFiring();
		else
		{
			if ( !Firing ) _fired = 0;
			Firing = true;
			_remote = remote;
			gate.HoldOpen( 0.6f );
			remote.HoldOpen( 0.6f );
			if ( !_beam.IsValid() && _fired > StartUp )
			{
				Vector3 to = gate.WorldCenter - EmitterPos;
				var owner = CapCombat.PlayerOf( Scene, CapDeviceParts.OwnerOf( GameObject ) );
				_beam = CapEnergyBeam.Fire( GameObject, owner.IsValid() ? owner.GameObject : null, EmitterPos, to.Normal, 1e6f, Overloader ? 8f : 16f, BeamColor,
					Overloader ? to.Length + 5f : BeamLength, 0.5f, true, hums: !Overloader, farWidth: Overloader ? 0f : 50f );
			}
			if ( Overloader ) remote.Overcharge( EnergyPerSecond * Speed * delta * (remote.IrisClosed ? 0.5f : 1f) );
		}
		var left = Overloader && Firing ? CapStargate.OverchargeLimit - _remote.ExcessPower : 0f;
		Percent = Overloader && Firing ? 100f * _remote.ExcessPower / CapStargate.OverchargeLimit : 0f;
		TimeLeft = Overloader && Firing ? left / (EnergyPerSecond * Speed * (_remote.IrisClosed ? 0.5f : 1f)) : -1f;
		ActiveSignal.Emit( this, Firing );
		PercentSignal.Emit( this, MathF.Floor( Percent ) );
		EnergySignal.Emit( this, left );
		TimeSignal.Emit( this, TimeLeft );
	}

	/// <summary>Both gates close when the beam goes out.</summary>
	void StopFiring()
	{
		if ( _beam.IsValid() ) _beam.GameObject.Destroy();
		_beam = null;
		if ( !Firing ) return;
		Firing = false;
		if ( !_remote.IsValid() ) return;
		var here = _remote.Target;
		_remote.HoldOpen( 0f );
		if ( here.IsValid() ) { here.HoldOpen( 0f ); here.Close(); }
		else _remote.Close();
		_remote = null;
	}

	protected override void OnUpdate()
	{
		if ( Deployed != _shownDeployed )
		{
			_shownDeployed = Deployed;
			if ( !Overloader ) CapFlightVehicle.PlayOnce( _model, Deployed ? "open" : "close" );
			CapFx.Sound( Deployed ? "button/ancient_button1.wav" : "button/ancient_button2.wav", WorldPosition, 0.8f, 0.8f );
		}
		if ( Firing && !_shownFiring )
		{
			_seenFiring = 0;
			CapFx.Sound( "weapons/overloader_charge.wav", EmitterPos );
			_loop = Sound.PlayFile( SoundFile.Load( Overloader ? "sounds/weapons/overloader_loop.vsnd" : "sounds/weapons/asuran_beam.vsnd" ), 1f, 1f );
		}
		if ( !Firing && _loop.IsValid() ) _loop.Stop( 0.5f );
		if ( _loop.IsValid() ) _loop.Position = EmitterPos;
		_shownFiring = Firing;

		// The thin beams: the overloader's meet at its emitter, the Asuran weapon's in the gate
		var lit = Firing && (Overloader || _seenFiring > StartUp) && LocalGate.IsValid();
		if ( lit ) while ( _subs.Count < SubEmitters.Count ) _subs.Add( new CapBeamVisual() );
		for ( var i = 0; i < _subs.Count; i++ )
		{
			if ( lit ) _subs[i].Set( WorldTransform.PointToWorld( SubEmitters[i] ), Overloader ? EmitterPos : LocalGate.WorldCenter, Overloader ? 2.5f : 4f, BeamColor );
			else _subs[i].Destroy();
		}
		if ( Overloader ) _look.Update( lit, _seenFiring, StartUp, EmitterPos, lit ? LocalGate.WorldCenter : Vector3.Zero, BeamColor );
	}

	protected override void OnDestroy()
	{
		if ( Networking.IsHost ) StopFiring();
		foreach ( var b in _subs ) b.Destroy();
		_look.Destroy();
		if ( _loop.IsValid() ) _loop.Stop( 0f );
	}

	[Rpc.Host]
	void Toggle()
	{
		if ( _used < 3f ) return; // gate_overloader.lua Use
		_used = 0;
		Armed = !Armed;
	}

	static string Clock( float seconds ) => $"{(int)seconds / 60}:{(int)seconds % 60:00}";

	public override void Settings( CapSettings s )
	{
		if ( !Overloader ) return;
		s.Number( "Energy per second", EnergyPerSecond, 400f, 4000f, v => { EnergyPerSecond = v; } );
		s.Number( "Overload speed", Speed, 1f, 60f, v => { Speed = v; } );
	}

	string Status => Firing && Overloader ? Percent >= 100f ? "The other gate is about to explode" : $"Overloading the other gate: {Percent:0.0}%, {Clock( TimeLeft )} left"
		: Firing ? "Firing through the gate"
		: Deployed ? "Aimed at the gate: dial out to fire"
		: Armed ? "Armed: face it at the front of a stargate" : "Face it at a stargate, then dial out";

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) => new IPressable.Tooltip( Armed ? "Disarm" : "Arm", "bolt", Status );
	bool IPressable.CanPress( IPressable.Event e ) => true;
	bool IPressable.Press( IPressable.Event e )
	{
		if ( !Asked( "Gate Weapon" ) ) Toggle();
		return true;
	}
}

/// <summary>effects/inbeam.lua, the overloader's light show: for five seconds thin beams flicker out to the gate, closer and
/// closer, and blue sparks fall into the emitter; then, every three seconds, a ring of bent air with sparks around it runs
/// along the beam; a shower of sparks when it stops. Local.</summary>
public sealed class CapOverloadLook
{
	const int Thin = 10;
	GameObject _go;
	readonly List<LineRenderer> _lines = new();
	TimeSince _spark, _ring, _turned;
	bool _on, _burst;
	Vector3 _from, _to;

	public void Update( bool on, float age, float startUp, Vector3 from, Vector3 to, Color color )
	{
		if ( !on )
		{
			if ( _on && _burst ) Shower( color );
			_on = false;
			Destroy();
			return;
		}
		if ( !_on ) { _on = true; _burst = false; }
		_from = from;
		_to = to;
		var way = (to - from).Normal;
		var turn = Rotation.LookAt( way );
		if ( age < startUp ) Gather( startUp - age, turn, color );
		else
		{
			if ( !_burst )
			{
				_burst = true;
				_ring = 3f;
				Destroy();
				for ( var i = 0; i < 24; i++ ) CapFx.Spark( from, way * 300f + turn * Round( Game.Random.Float( 0f, 150f ) ), Color.White * 1.6f, 22f, 0f, Game.Random.Float( 1f, 2.5f ) );
			}
			Run( age - startUp, way, turn, color );
		}
	}

	static Vector3 Round( float radius )
	{
		var a = Game.Random.Float( 0f, MathF.Tau );
		return new Vector3( 0f, MathF.Cos( a ), MathF.Sin( a ) ) * radius;
	}

	void Gather( float left, Rotation turn, Color color )
	{
		if ( !_go.IsValid() )
		{
			_go = new GameObject( true, "overload" ) { NetworkMode = NetworkMode.Never, Flags = GameObjectFlags.NotSaved };
			_lines.Clear();
			for ( var i = 0; i < Thin; i++ ) _lines.Add( CapFx.Streak( _go ) );
		}
		if ( _turned > 0.04f )
		{
			_turned = 0;
			foreach ( var line in _lines )
			{
				line.VectorPoints = new List<Vector3> { _from, _to + turn * Round( Game.Random.Float( 0f, left * 125f ) ) };
				line.Width = new Curve( new Curve.Frame( 0f, 4f ), new Curve.Frame( 1f, 12f ) );
				line.Color = color * Game.Random.Float( 0.5f, 1.3f );
			}
		}
		if ( _spark < 0.05f ) return;
		_spark = 0;
		var beside = turn * Round( Game.Random.Float( 40f, 300f ) );
		CapFx.Spark( _from + beside, beside * -2.3f, color * 1.8f, 22f, 2f, 1f );
	}

	void Run( float age, Vector3 way, Rotation turn, Color color )
	{
		var length = _from.Distance( _to );
		if ( _ring >= 3f )
		{
			_ring = 0;
			CapFx.Ripple( _from, way, way * length / 3f, new Vector2( 10f, 10f ), new Vector2( 300f, 300f ), 3f, 0.25f );
		}
		if ( _spark < 0.09f ) return;
		_spark = 0;
		var part = (_ring / 3f).Clamp( 0f, 1f );
		var at = _from + way * length * part;
		for ( var i = 0; i < 4; i++ )
		{
			var a = age * 2f + i * MathF.PI / 2f;
			CapFx.Spark( at + turn * new Vector3( 0f, MathF.Cos( a ), MathF.Sin( a ) ) * part * 110f, Vector3.Zero, color * 1.5f, 26f, 14f, 1.2f );
		}
		CapFx.Spark( _from + way * length * Game.Random.Float( 0f, part ), Vector3.Down * 120f, color * 1.5f, 12f, 7f, 1.2f );
	}

	void Shower( Color color )
	{
		for ( var i = 0; i < 48; i++ )
			CapFx.Spark( Vector3.Lerp( _from, _to, i / 47f ), Vector3.Random * 60f + Vector3.Down * 90f, color * 1.8f, 16f, 4f, Game.Random.Float( 0.8f, 2f ) );
	}

	public void Destroy()
	{
		_go?.Destroy();
		_go = null;
	}
}

/// <summary>effects/unstable.lua: a gate about to blow up. For half a minute light swells at its centre, lightning
/// strikes all around and it shakes more and more. Local, on the gate.</summary>
[Hide]
public sealed class CapUnstableGate : Component
{
	TimeSince _age, _zap;
	float _next;
	SpriteRenderer _white, _red;
	PointLight _light;

	public static CapUnstableGate On( CapStargate gate )
	{
		var go = new GameObject( gate.GameObject, true, "unstable" ) { NetworkMode = NetworkMode.Never, Flags = GameObjectFlags.NotSaved };
		go.WorldPosition = gate.WorldCenter;
		return go.Components.Create<CapUnstableGate>();
	}

	SpriteRenderer Glow( Color color )
	{
		var r = GameObject.Components.Create<SpriteRenderer>();
		r.Sprite = CapFx.GlowSprite();
		r.Color = color;
		r.Additive = true;
		r.Lighting = false;
		r.Shadows = false;
		r.DepthFeather = 60f;
		r.Billboard = SpriteRenderer.BillboardMode.Always;
		return r;
	}

	protected override void OnStart()
	{
		_age = 0;
		_white = Glow( new Color( 0.9f, 0.95f, 1f ) * 2f );
		_red = Glow( new Color( 1f, 0.25f, 0.15f ) * 2f );
		_light = Components.Create<PointLight>();
		_light.Shadows = false;
	}

	protected override void OnUpdate()
	{
		float t = MathF.Min( _age, 30f );
		var pulse = 1f + 0.15f * MathF.Sin( RealTime.Now * 9f );
		_white.Size = new Vector2( 80f, 96f ) * t * 0.7f * pulse;
		_red.Size = new Vector2( 96f, 48f ) * t * pulse;
		_light.LightColor = Color.Lerp( new Color( 0.7f, 0.8f, 1f ), new Color( 1f, 0.3f, 0.2f ), t / 30f ) * (2f + t * 0.4f);
		_light.Radius = 300f + t * 60f;
		if ( _zap < _next ) return;
		_zap = 0;
		_next = Game.Random.Float( 0.7f, 1.3f ) * (1f - t / 45f);
		Zap( t );
	}

	static Curve Taper( float width ) => new( new Curve.Frame( 0f, width ), new Curve.Frame( 1f, 2f ) );

	/// <summary>From one point to the other by <paramref name="steps"/> kinks of about <paramref name="bend"/> units.</summary>
	static List<Vector3> Crooked( Vector3 from, Vector3 to, int steps, float bend )
	{
		var points = new List<Vector3>();
		for ( var i = 0; i <= steps; i++ )
			points.Add( Vector3.Lerp( from, to, (float)i / steps ) + Vector3.Random * bend * MathF.Sin( MathF.PI * i / steps ) );
		return points;
	}

	/// <summary>effects/unstable_zap.lua: a crooked bolt to something within 2000 units.</summary>
	void Zap( float t )
	{
		var from = WorldPosition;
		var end = Scene.Trace.Ray( from, from + Vector3.Random.Normal * 2000f ).IgnoreGameObjectHierarchy( GameObject.Root ).WithoutTags( "trigger" ).Run().EndPosition;
		var length = from.Distance( end );
		var points = Crooked( from, end, 12, length * 0.05f );
		CapFx.Arc( points, new Color( 1f, 0.55f, 0.5f ) * 2f, Taper( 40f ), 0.4f );
		// Branches
		for ( var i = Game.Random.Int( 1, 3 ); i < 11; i += Game.Random.Int( 2, 5 ) )
			CapFx.Arc( Crooked( points[i], points[i] + ((end - from).Normal + Vector3.Random).Normal * length * Game.Random.Float( 0.1f, 0.25f ), 6, length * 0.02f ), new Color( 1f, 0.4f, 0.35f ), Taper( 24f - 1.5f * i ), 0.3f );
		CapFx.EnergyImpact( end, (from - end).Normal, new Color( 1f, 0.5f, 0.4f ), 2f );
		for ( var i = 0; i < 2; i++ ) CapFx.Puff( end + Vector3.Random * 40f, Vector3.Random * 60f + Vector3.Up * 30f, new Color( 0.59f, 0.59f, 0.55f, 0.6f ), 110f, 230f, 5f );
		CapFx.Shake( from, 1f + t * 0.15f, 1f, 2500f );
	}
}
