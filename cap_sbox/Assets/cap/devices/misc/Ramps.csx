// CAP's gate ramps. Ports of reference/cap_lua/lua/entities/ ramp, ramp_2, future_ramp, goauld_ramp, icarus_ramp,
// sgc_ramp and sgu_ramp (Llapp, AlexALX, Madman07...; CC BY-NC-SA 4.0 / GPL, see LICENSE.md).
//   All of them: a gate or a DHD spawned on the ramp goes to its place.
//   2010, SGU and "Ramp 2": their lights follow the gate (another skin while it dials, comes in, goes out).
//   Goa'uld: two fires that grow while the gate is in use.   SGC: steam jets while it is, and an alarm on demand.
//   Icarus: lights, lightning and steam while a nine-chevron address is dialled, or as set.
// CAP finds the gate by its weld; here it is the nearest gate standing on the ramp.
// Not ported: the spark sound of the lightning (Half-Life 2's).

/// <summary>A ramp or other static CAP prop, shown as a placeholder slope until its model is converted.</summary>
[Title( "CAP Ramp" ), Icon( "stairs" )]
public class CapRamp : Component, Global.ISpawnEvents
{
	[Property] public Vector3 Size { get; set; } = new( 200, 120, 60 );
	[Property] public Color Color { get; set; } = new( 0.5f, 0.5f, 0.52f );

	// StarGate.RampOffset (stargate/shared/init.lua): where a gate / DHD spawned onto this ramp goes, in the ramp's frame.
	[Property] public bool HasGateSlot { get; set; }
	[Property] public Vector3 GateOffset { get; set; }
	[Property] public Angles GateAngles { get; set; }
	[Property] public bool HasDhdSlot { get; set; }
	[Property] public Vector3 DhdOffset { get; set; }
	[Property] public Angles DhdAngles { get; set; }
	[Property] public bool HasRingSlot { get; set; }
	[Property] public Vector3 RingOffset { get; set; }
	[Property] public bool HasPanelSlot { get; set; }
	[Property] public Vector3 PanelOffset { get; set; }
	[Property] public Angles PanelAngles { get; set; }
	/// <summary>The Midway station takes a second gate, back to back with the first.</summary>
	[Property] public bool HasSecondGate { get; set; }
	[Property] public Vector3 SecondGateOffset { get; set; }

	void Global.ISpawnEvents.OnSpawn( Global.ISpawnEvents.SpawnData e ) { }

	/// <summary>CartersRamps: a gate (or DHD) spawned while looking at this ramp snaps into its slot.</summary>
	void Global.ISpawnEvents.OnPostSpawn( Global.ISpawnEvents.PostSpawnData e )
	{
		if ( !Networking.IsHost || e.Objects is null ) return;
		var box = GameObject.GetBounds();
		if ( !new BBox( box.Mins - 8, box.Maxs + 8 ).Contains( e.Transform.Position ) ) return;
		foreach ( var go in e.Objects )
		{
			if ( !go.IsValid() ) continue;
			if ( HasGateSlot && go.Components.Get<CapStargate>() is { } gate && gate.Type != CapGateType.Supergate && gate.Type != CapGateType.Orlin )
			{
				// CAP's gate origin is its centre, ours its bottom
				if ( !Place( go, GateOffset, GateAngles, gate.LocalCenter ) && HasSecondGate ) Place( go, SecondGateOffset, default, gate.LocalCenter );
			}
			else if ( HasRingSlot && go.Components.Get<CapRingTransporter>() is not null )
				Place( go, RingOffset, default, Vector3.Zero );
			else if ( HasPanelSlot && go.Components.Get<CapRingPanel>() is not null )
				Place( go, PanelOffset, PanelAngles, Vector3.Zero );
			else if ( HasDhdSlot && go.Components.Get<CapDhd>() is not null )
				Place( go, DhdOffset, DhdAngles, Vector3.Zero );
		}
	}

	bool Place( GameObject go, Vector3 offset, Angles angles, Vector3 centre )
	{
		var rot = WorldRotation * angles.ToRotation();
		var pos = WorldTransform.PointToWorld( offset ) - rot * centre;
		// one per slot ("Check, if there is already a gate snapped to it")
		if ( go.Components.Get<CapStargate>() is not null
			? Scene.GetAllComponents<CapStargate>().Any( g => g.GameObject != go && g.WorldPosition.Distance( pos ) < 40 )
			: go.Components.Get<CapRingTransporter>() is not null ? Scene.GetAllComponents<CapRingTransporter>().Any( r => r.GameObject != go && r.WorldPosition.Distance( pos ) < 40 )
			: go.Components.Get<CapRingPanel>() is not null ? Scene.GetAllComponents<CapRingPanel>().Any( r => r.GameObject != go && r.WorldPosition.Distance( pos ) < 20 )
			: Scene.GetAllComponents<CapDhd>().Any( d => d.GameObject != go && d.WorldPosition.Distance( pos ) < 40 ) ) return false;
		go.WorldPosition = pos;
		go.WorldRotation = rot;
		go.Transform.ClearInterpolation();
		Weld( go );
		return true;
	}

	/// <summary>Host: holds <paramref name="go"/> to the ramp: they are carried and copied together.</summary>
	void Weld( GameObject go )
	{
		if ( go.Components.Get<Rigidbody>() is null || Components.Get<Rigidbody>() is null ) return;
		var joint = go.Components.Create<FixedJoint>();
		joint.Attachment = Joint.AttachmentMode.LocalFrames;
		joint.LocalFrame1 = new Transform( Vector3.Zero );
		joint.LocalFrame2 = WorldTransform.ToLocal( go.WorldTransform ).WithScale( 1f );
		joint.AngularFrequency = 0;
		joint.LinearFrequency = 0;
		joint.Body = GameObject;
		joint.EnableCollision = false;
		go.Network.Refresh();
	}

	protected override void OnStart()
	{
		if ( CapDeviceParts.HasModel( this ) ) return;
		// ponytail: a tilted slab, not the real ramp shape; collision follows it
		var slope = MathF.Atan2( Size.z, Size.x ).RadianToDegree();
		var length = MathF.Sqrt( Size.x * Size.x + Size.z * Size.z );
		CapDeviceParts.Part( GameObject, "slope", CapDeviceParts.Box, new Vector3( 0, 0, Size.z * 0.5f ), new Vector3( length, Size.y, 6 ), Color, true, Rotation.FromPitch( -slope ) );
		CapDeviceParts.Part( GameObject, "deck", CapDeviceParts.Box, new Vector3( Size.x * 0.5f + 40, 0, Size.z - 3 ), new Vector3( 80, Size.y, 6 ), Color );
	}
}

/// <summary>What a ramp does while its gate is in use. One of the classes below sits beside <see cref="CapRamp"/>.</summary>
[Hide]
public class CapRampEffects : CapDevice
{
	/// <summary>The gate on the ramp, looked for twice a second.</summary>
	public CapStargate Gate { get; private set; }
	TimeSince _looked;

	/// <summary>The gate has been called or dials (CAP: NewActive).</summary>
	public bool InUse => Gate.IsValid() && (Gate.State is CapGateState.Opening or CapGateState.Open || Gate.State == CapGateState.Dialling && (Gate.Outbound || Gate.LockedChevrons > 0));

	protected override void OnAwake() => _looked = 1f;

	/// <summary>To call every frame.</summary>
	public void Look()
	{
		if ( _looked < 0.5f ) return;
		_looked = 0;
		var box = GameObject.GetBounds();
		box = new BBox( box.Mins - 60f, box.Maxs + 160f );
		Gate = CapStargate.FindAll( Scene ).Where( g => box.Contains( g.WorldPosition ) || box.Contains( g.WorldCenter ) )
			.OrderBy( g => g.WorldCenter.DistanceSquared( box.Center ) ).FirstOrDefault();
	}

	/// <summary>A point given in CAP's terms: forward, right, up of the ramp.</summary>
	public Vector3 At( float forward, float right, float up ) => WorldTransform.PointToWorld( new Vector3( forward, -right, up ) );

	/// <summary>One puff of a steam jet; the speed is in the same terms.</summary>
	public void Jet( Vector3 from, float forward, float right, float up, float start, float end )
	{
		var grey = Game.Random.Float( 0.9f, 1f );
		var speed = WorldRotation * new Vector3( forward, -right, up );
		// a Source particle's size is its radius
		CapFx.Puff( from, speed, new Color( grey, grey, grey, 0.4f ), (start + Game.Random.Float( 0f, 2f )) * 2f, (end + Game.Random.Float( 0f, 5f )) * 2.5f, Game.Random.Float( 0.4f, 0.6f ) );
	}
}

/// <summary>Another skin for each state of the gate (2010 ramp, "Ramp 2", SGU ramp).</summary>
[Title( "Ramp Lights" ), Icon( "stairs" )]
public sealed class CapRampSkins : CapRampEffects
{
	[Property] public string Idle { get; set; } = "default";
	[Property] public string Dialling { get; set; } = "skin1";
	[Property] public string Incoming { get; set; } = "skin2";
	[Property] public string Outgoing { get; set; } = "skin3";

	ModelRenderer _model;

	protected override void OnUpdate()
	{
		Look();
		_model ??= Components.Get<ModelRenderer>( FindMode.EverythingInSelfAndDescendants );
		if ( !_model.IsValid() ) return;
		var want = !InUse ? Idle : Gate.State != CapGateState.Open ? Dialling : Gate.Outbound ? Outgoing : Incoming;
		if ( _model.MaterialGroup != want ) _model.MaterialGroup = want;
	}
}

/// <summary>The two fires of the Goa'uld ramp, bigger while its gate is in use.</summary>
[Title( "Ramp Fires" ), Icon( "local_fire_department" )]
public sealed class CapRampFires : CapRampEffects
{
	[Property] public GameObject FirePrefab { get; set; }

	readonly List<GameObject> _fires = new();
	readonly List<PointLight> _lights = new();
	float _size;

	protected override void OnStart()
	{
		if ( !FirePrefab.IsValid() ) return;
		foreach ( var side in new[] { 1f, -1f } )
		{
			var fire = FirePrefab.Clone( new CloneConfig { Parent = GameObject, Transform = new Transform( new Vector3( 0, 200f * side, 176f ) ), StartEnabled = true } );
			fire.NetworkMode = NetworkMode.Never;
			_fires.Add( fire );
			var light = new GameObject( GameObject, true, "firelight" ) { NetworkMode = NetworkMode.Never, LocalPosition = new Vector3( 0, 200f * side, 200f ) };
			_lights.Add( light.Components.Create<PointLight>() );
		}
	}

	protected override void OnUpdate()
	{
		Look();
		_size = _size.Approach( InUse ? 1f : 0f, Time.Delta * 1.5f );
		var flicker = 0.85f + 0.15f * MathF.Sin( Time.Now * 17f ) * MathF.Sin( Time.Now * 7f );
		foreach ( var f in _fires ) if ( f.IsValid() ) f.LocalScale = MathX.Lerp( 0.35f, 1.1f, _size );
		foreach ( var l in _lights )
		{
			if ( !l.IsValid() ) continue;
			l.LightColor = new Color( 1f, 0.5f, 0.18f ) * MathX.Lerp( 1f, 3f, _size ) * flicker;
			l.Radius = MathX.Lerp( 250f, 500f, _size );
		}
	}
}

/// <summary>The alarm of the SGC and Icarus ramps: off, while the gate is in use, or all the time.</summary>
public enum CapRampAlarm { Off, WithGate, Always }

/// <summary>The SGC ramp: steam from its four corners while the gate is in use and three seconds more, and its alarm.</summary>
[Title( "SGC Ramp Effects" ), Icon( "stairs" ), Pip( PipCategory.Device )]
public class CapSgcRampEffects : CapRampEffects, Component.IPressable
{
	[Property, Sync( SyncFlags.FromHost ), ClientEditable] public CapRampAlarm Alarm { get; set; }
	/// <summary>Steam all the time, even without a gate.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable] public bool AlwaysSmoke { get; set; }
	[Property, Sync( SyncFlags.FromHost ), ClientEditable] public bool NoSmoke { get; set; }

	[SignalInput( Id = nameof( AlarmInput ), Default = true ), Title( "Activation Alarm" )]
	public void AlarmInput( float mode ) { if ( Networking.IsHost ) Alarm = mode > 1f ? CapRampAlarm.Always : mode > 0f ? CapRampAlarm.WithGate : CapRampAlarm.Off; }

	[SignalInput( Id = nameof( SmokeInput ) ), Title( "Smoke" )]
	public void SmokeInput( float mode ) { if ( Networking.IsHost ) { AlwaysSmoke = mode > 0f; NoSmoke = mode < 0f; } }

	// Alt + Use, or the owner's Use: a ramp has nothing else to do when pressed
	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) => CapFind.OwnedBy( GameObject, Connection.Local ) ? new IPressable.Tooltip( "Alarm and steam", "stairs", null ) : null;
	bool IPressable.CanPress( IPressable.Event e ) => CapFind.OwnedBy( GameObject, Connection.Local );
	bool IPressable.Press( IPressable.Event e )
	{
		OpenSettings( "Ramp" );
		return true;
	}

	public override void Settings( CapSettings s )
	{
		s.Pick( "Activation alarm", new List<string> { "Off", "With the gate", "Always" }, (int)Alarm, v => { Alarm = (CapRampAlarm)v; } );
		s.Pick( "Steam", new List<string> { "With the gate", "Always", "Never" }, NoSmoke ? 2 : AlwaysSmoke ? 1 : 0, v => { AlwaysSmoke = v == 1; NoSmoke = v == 2; } );
	}

	SoundHandle _alarm;
	TimeSince _used;
	TimeSince _puff;

	protected override void OnStart() => _used = 100f;

	protected override void OnUpdate()
	{
		Look();
		if ( InUse ) _used = 0;
		SoundAlarm( Alarm == CapRampAlarm.Always || Alarm == CapRampAlarm.WithGate && InUse );
		if ( _puff < 0.05f || !Smokes() ) return;
		_puff = 0;
		Smoke();
	}

	public virtual bool Smokes() => !NoSmoke && (AlwaysSmoke || _used < 3f);

	/// <summary>One puff of each jet.</summary>
	public virtual void Smoke()
	{
		foreach ( var side in new[] { 1f, -1f } )
		{
			var r = Game.Random.Float( -15f, 15f );
			Jet( At( 0, 120f * side, 75f ), r, 50f * side + r, -120f, 7f, 11f );
			Jet( At( 0, 140f * side, -20f ), r, -10f * side + r, -150f, 7f, 11f );
		}
	}

	void SoundAlarm( bool on )
	{
		if ( on && (!_alarm.IsValid() || !_alarm.IsPlaying) ) _alarm = Sound.PlayFile( SoundFile.Load( "sounds/alarm/sgc_alarm.vsnd" ), 1f, 1f );
		else if ( !on && _alarm.IsValid() && _alarm.IsPlaying ) _alarm.Stop( 0.2f );
		if ( _alarm.IsValid() ) _alarm.Position = WorldPosition + Vector3.Up * 100f;
	}

	protected override void OnDestroy()
	{
		if ( _alarm.IsValid() ) _alarm.Stop( 0f );
	}
}

/// <summary>When the Icarus ramp throws lightning.</summary>
public enum CapRampLightning { NineChevrons, WithGate, Always, Never }

/// <summary>The Icarus ramp: its lamps, lightning between its pillars and their steam.</summary>
[Title( "Icarus Ramp Effects" ), Icon( "bolt" ), Pip( PipCategory.Device )]
public sealed class CapIcarusRampEffects : CapSgcRampEffects
{
	[Property, Sync( SyncFlags.FromHost ), ClientEditable] public CapRampLightning Lightning { get; set; }

	public override void Settings( CapSettings s )
	{
		base.Settings( s );
		s.Pick( "Lightning", new List<string> { "For nine chevrons", "With the gate", "Always", "Never" }, (int)Lightning, v => { Lightning = (CapRampLightning)v; } );
	}

	[SignalInput( Id = nameof( LightningInput ) ), Title( "Lightning Mode" )]
	public void LightningInput( float mode ) { if ( Networking.IsHost ) Lightning = mode >= 2f ? CapRampLightning.Always : mode >= 1f ? CapRampLightning.WithGate : mode < 0f ? CapRampLightning.Never : CapRampLightning.NineChevrons; }

	[SignalInput( Id = nameof( MakeLightning ) ), Title( "Make Lightning" )]
	public void MakeLightning() { if ( Networking.IsHost ) BroadcastBolt( Game.Random.Int( 0, 1 ) == 0 ); }

	/// <summary>Along the pillar: how far right it starts, its height there, how far in and its height at the other end.</summary>
	static readonly float[] Heights = { 247, 247, 243, 243, 242, 238, 235, 230, 225, 220, 215, 210, 205, 205 };

	ModelRenderer _model;
	TimeSince _bolt;
	TimeSince _storm;
	bool _stormy;

	bool Storm => Lightning switch
	{
		CapRampLightning.Never => false,
		CapRampLightning.Always => true,
		CapRampLightning.WithGate => InUse && Gate.LockedChevrons > 0,
		_ => InUse && Gate.DialChevrons == 9 && Gate.LockedChevrons >= 8,
	};

	// the steam comes 1.5 s after the lightning
	public override bool Smokes() => !NoSmoke && (AlwaysSmoke || _stormy && _storm > 1.5f);

	public override void Smoke()
	{
		foreach ( var side in new[] { 1f, -1f } )
		{
			var r = Game.Random.Float( -15f, 15f );
			Jet( At( -190f, 90f * side, 260f ), r, 40f * side + r, -20f, 20f, 24f );
		}
	}

	protected override void OnUpdate()
	{
		base.OnUpdate();
		_model ??= Components.Get<ModelRenderer>( FindMode.EverythingInSelfAndDescendants );
		var skin = InUse || Lightning == CapRampLightning.Always ? "skin1" : "default";
		if ( _model.IsValid() && _model.MaterialGroup != skin ) _model.MaterialGroup = skin;

		var storm = Storm;
		if ( storm != _stormy ) { _stormy = storm; _storm = 0; }
		if ( !storm || _bolt < 0.1f ) return;
		_bolt = 0;
		var chance = _storm < 1.5f ? 0.5f : Gate.IsValid() && Gate.IsActive ? 1.2f : 0.9f;
		while ( Game.Random.Float() < chance ) { chance -= 0.5f; Bolt( Game.Random.Int( 0, 1 ) == 0 ); }
	}

	[Rpc.Broadcast( NetFlags.HostOnly )]
	void BroadcastBolt( bool right ) => Bolt( right );

	/// <summary>CAP's icarus_zap: a short arc that climbs one of the two pillars.</summary>
	void Bolt( bool right )
	{
		var side = right ? -1f : 1f;
		var across = Game.Random.Float( 50f, 115f );
		var top = Heights[Math.Clamp( (int)((across - 50f) / 5f), 0, Heights.Length - 1 )];
		var from = At( Game.Random.Float( -200f, -180f ), across * side, top );
		var to = At( Game.Random.Float( -195f, -185f ), (across - 10f) * side, top - 18f );
		var jag = Vector3.Random * 4f;
		var points = new List<Vector3> { from, Vector3.Lerp( from, to, 0.33f ) + jag, Vector3.Lerp( from, to, 0.66f ) - jag, to };
		CapFx.Arc( points, new Color( 0.25f, 0.25f, 1f ) * 4f, 7f, 0.15f );
		CapFx.Glow( to, new Color( 0.3f, 0.35f, 1f ), 14f, 0.15f );
	}
}
