// Port of CAP's big beam weapons:
//  - ori_beam_cannon.lua and ori_satellite.lua (Madman07), firing energy_beam2.lua;
//  - asuran_gate_weapon.lua and gate_overloader.lua, which fire into an open outbound stargate;
//  - dakara_building.lua + dakara_wave.lua (+ dakara_button / dakara_door, parts of the building).
// What each one ports and leaves out is listed on its class.

/// <summary>
/// Ori beam cannon / Ori satellite. Charges, then fires a beam that kills what it hits and blasts the end point
/// (CAP energy_beam2: 10000 damage on contact, 250/50 blast). Aimed at X/Y/Z when locked, else by a nearby
/// seat's driver, else straight ahead. Use fires where you look.
/// The satellite also carries a <see cref="CapShield"/> on its prefab, switched by the Shield signal.
/// Shots play ori_beam.wav with a muzzle glow, impact sparks and a shake.
/// Not ported: health and the satellite's hover physics, energy, the "Entity" target input.
/// </summary>
[Title( "CAP Beam Weapon" ), Icon( "flare" ), Pip( PipCategory.Device )]
public class CapBeamWeapon : Component, Component.IPressable, IPlayerControllable
{
	/// <summary>Seconds to recharge after a shot (cannon: 8 s ± 2, satellite: 60 s).</summary>
	[Property, Group( "Beam" )] public float ChargeTime { get; set; } = 8f;
	[Property, Group( "Beam" )] public float Range { get; set; } = 30000f;
	[Property, Group( "Beam" )] public float Width { get; set; } = 24f;
	[Property, Group( "Beam" )] public Color BeamColor { get; set; } = new( 1f, 0.9f, 0.6f );
	[Property, Group( "Beam" )] public float Scale { get; set; } = 1f;
	[Property, Group( "Beam" )] public float SeatRange { get; set; } = 1500f;

	[Property, ClientEditable, Group( "Input" )] public ClientInput FireInput { get; set; } = new() { Action = "attack1" };

	[Sync( SyncFlags.FromHost )] public float Power { get; private set; }
	[Sync( SyncFlags.FromHost )] public Vector3 Target { get; set; }
	[Sync( SyncFlags.FromHost )] public bool Track { get; set; }
	[Sync( SyncFlags.FromHost )] public bool Firing { get; set; }

	[SignalInput( Id = nameof( FireSignal ), Default = true ), Title( "Fire" )]
	public void FireSignal( bool on ) { if ( Networking.IsHost ) Firing = on; }
	[SignalInput( Id = nameof( LockInput ) ), Title( "Lock" )]
	public void LockInput( bool on ) { if ( Networking.IsHost ) Track = on; }
	[SignalInput( Id = nameof( XInput ) ), Title( "X" )]
	public void XInput( float v ) { if ( Networking.IsHost ) Target = Target.WithX( v ); }
	[SignalInput( Id = nameof( YInput ) ), Title( "Y" )]
	public void YInput( float v ) { if ( Networking.IsHost ) Target = Target.WithY( v ); }
	[SignalInput( Id = nameof( ZInput ) ), Title( "Z" )]
	public void ZInput( float v ) { if ( Networking.IsHost ) Target = Target.WithZ( v ); }
	[SignalInput( Id = nameof( ShieldInput ) ), Title( "Shield" )]
	public void ShieldInput( bool on ) => Components.Get<CapShield>()?.SetActive( on );

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog( Default = true ), Title( "Charged %" )]
	public SignalOutput ChargedSignal { get; set; } = new();

	readonly BeamVisual _beam = new();
	TimeSince _beamTime = 10;
	bool _driverFiring;

	Vector3 Muzzle => WorldPosition + WorldRotation.Up * 30 * Scale;

	protected override void OnStart()
	{
		if ( DeviceParts.HasModel( this ) ) return;
		var s = Scale;
		DeviceParts.Part( GameObject, "body", DeviceParts.Box, new Vector3( 0, 0, 12 ) * s, new Vector3( 50, 50, 24 ) * s, new Color( 0.75f, 0.7f, 0.6f ) );
		DeviceParts.Part( GameObject, "lens", DeviceParts.Sphere, new Vector3( 0, 0, 30 ) * s, new Vector3( 16, 16, 16 ) * s, BeamColor, false );
	}

	protected override void OnUpdate()
	{
		if ( _beamTime > 1.5f ) _beam.Destroy();
	}

	protected override void OnDestroy() => _beam.Destroy();

	void IPlayerControllable.OnControl() => _driverFiring = FireInput.Down();

	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost ) return;
		Power = (Power + 100f / ChargeTime * Time.Delta).Clamp( 0, 100 );
		ChargedSignal.Emit( this, MathF.Floor( Power ) );

		var seatAim = DeviceParts.SeatAim( this, SeatRange, Range );
		if ( seatAim is null ) _driverFiring = false;
		if ( Power < 100 || !(Firing || _driverFiring) ) return;

		var aim = Track ? Target : seatAim ?? Muzzle + WorldRotation.Forward * Range;
		Shoot( aim );
	}

	/// <summary>Fires at <paramref name="at"/> if charged. Host only.</summary>
	public void Shoot( Vector3 at )
	{
		if ( !Networking.IsHost || Power < 100 ) return;
		Power = 0f;
		var from = Muzzle;
		var dir = (at - from).Normal;
		var tr = Scene.Trace.Ray( from, from + dir * Range ).IgnoreGameObjectHierarchy( GameObject.Root ).WithoutTags( "trigger" ).Run();
		var end = tr.EndPosition;

		var shield = CapShield.Blocking( Scene, end, from );
		if ( shield is not null )
		{
			shield.Hit( 20 );
			end = from + dir * MathF.Max( 0, from.Distance( shield.WorldPosition ) - shield.MaxExtent );
		}
		else if ( tr.Hit && tr.GameObject.IsValid() )
		{
			DeviceParts.Kill( tr.GameObject.Root, new DamageInfo( 10000, GameObject, null ) { Origin = from, Position = end } );
		}
		DeviceParts.Explode( GameObject, end, 250, 50 );
		ShowBeam( from, end );
	}

	[Rpc.Broadcast( NetFlags.HostOnly )]
	void ShowBeam( Vector3 from, Vector3 to )
	{
		_beam.Set( from, to, Width * Scale, BeamColor );
		_beamTime = 0;
		// ori_beam_cannon Shoot: weapons/ori_beam.wav; energy_beam2's muzzle and impact glows
		CapFx.Sound( "weapons/ori_beam.wav", from, 1f, Game.Random.Float( 0.98f, 1.02f ) );
		CapFx.Glow( from, BeamColor, 40f * Scale, 0.8f );
		CapFx.EnergyImpact( to, (from - to).Normal, BeamColor, 3f * Scale );
		CapFx.Shake( to, 4f, 1f, 1500f );
	}

	[Rpc.Host]
	void RequestShot( Vector3 at ) => Shoot( at );

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) =>
		new IPressable.Tooltip( Power >= 100 ? "Fire where you look" : $"Charging {MathF.Floor( Power )}%", "flare", null );
	bool IPressable.CanPress( IPressable.Event e ) => Power >= 100;

	bool IPressable.Press( IPressable.Event e )
	{
		if ( DeviceParts.PresserAim( this, e, Range ) is not { } at ) return false;
		RequestShot( at );
		return true;
	}
}

/// <summary>
/// Asuran gate weapon and gate overloader: set it facing a stargate, arm it, dial out, and it fires into the
/// open wormhole. The Asuran weapon's beam comes out of the remote gate and destroys what is in front of it;
/// the overloader pumps energy in until the remote gate blows up (CAP: StarGate.DestroyStargate).
/// Ported: arming (Use / Fire signal), targeting the gate it faces within LinkRange, stopping on a closed
/// iris at either end or when the wormhole is inbound, Active / Percent / Time outputs.
/// Not ported: energy cost and the remote gate's energy capacity (overload is a fixed time, OverloadTime is a
/// guess; CAP destroys the gate 30 s after it starts overloading), jamming the
/// remote DHD, the sub-beam effects and animations. (The charge sound and the beam loop are ported.)
/// </summary>
[Title( "Gate Beam Weapon" ), Icon( "bolt" ), Pip( PipCategory.Device )]
public class GateBeamWeapon : Component, Component.IPressable
{
	/// <summary>True: overloader (destroys the remote gate). False: Asuran gate weapon (beam out of the remote gate).</summary>
	[Property] public bool Overloader { get; set; }
	[Property] public float LinkRange { get; set; } = 1500f;
	/// <summary>Seconds of beam before the remote gate overloads.</summary>
	[Property] public float OverloadTime { get; set; } = 45f;
	/// <summary>How far the Asuran beam reaches out of the remote gate.</summary>
	[Property] public float BeamLength { get; set; } = 20000f;
	[Property] public Color BeamColor { get; set; } = new( 0.4f, 0.8f, 1f );

	[Sync( SyncFlags.FromHost )] public bool Armed { get; set; }
	[Sync( SyncFlags.FromHost )] public bool Firing { get; private set; }
	[Sync( SyncFlags.FromHost )] public Stargate LocalGate { get; private set; }
	[Sync( SyncFlags.FromHost )] public float Overload { get; private set; }

	[SignalInput( Id = nameof( FireInput ), Default = true ), Title( "Fire" )]
	public void FireInput( bool on ) { if ( Networking.IsHost ) Armed = on; }

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool( Default = true ), Title( "Active" )]
	public SignalOutput ActiveSignal { get; set; } = new();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog, Title( "Percent" )]
	public SignalOutput PercentSignal { get; set; } = new();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog, Title( "Time" )]
	public SignalOutput TimeSignal { get; set; } = new();

	readonly BeamVisual _in = new();
	readonly BeamVisual _out = new();

	Vector3 Emitter => WorldPosition + WorldRotation.Up * 40 + WorldRotation.Forward * 20;

	protected override void OnStart()
	{
		if ( DeviceParts.HasModel( this ) ) return;
		DeviceParts.Part( GameObject, "base", DeviceParts.Box, new Vector3( 0, 0, 15 ), new Vector3( 40, 40, 30 ), new Color( 0.4f, 0.42f, 0.45f ) );
		DeviceParts.Part( GameObject, "emitter", DeviceParts.Box, new Vector3( 15, 0, 40 ), new Vector3( 30, 10, 10 ), BeamColor, false );
	}

	/// <summary>The gate this weapon faces (CAP IsAimedAtGate), or null.</summary>
	Stargate FindGate() => Stargate.FindAll( Scene )
		.Where( g => g.WorldCenter.Distance( Emitter ) <= LinkRange && WorldRotation.Forward.Dot( (g.WorldCenter - Emitter).Normal ) > 0.8f )
		.OrderBy( g => g.WorldCenter.DistanceSquared( Emitter ) ).FirstOrDefault();

	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost ) return;

		LocalGate = FindGate();
		var gate = LocalGate;
		var remote = gate?.Target;
		Firing = Armed && gate.IsValid() && gate.State == GateState.Open && gate.Outbound && !gate.IrisClosed
			&& remote.IsValid() && (Overloader || !remote.IrisClosed);

		if ( Firing )
		{
			if ( Overloader )
			{
				Overload += Time.Delta;
				if ( Overload >= OverloadTime ) BlowUp( remote );
			}
			else Sweep( remote );
		}
		else if ( !Armed ) Overload = 0f;

		ActiveSignal.Emit( this, Firing );
		PercentSignal.Emit( this, Overloader ? MathF.Floor( 100 * Overload / OverloadTime ) : 0f );
		TimeSignal.Emit( this, Overloader ? MathF.Max( 0, OverloadTime - Overload ) : 0f );
	}

	/// <summary>The Asuran beam: everything in front of the remote gate along the beam is destroyed.</summary>
	void Sweep( Stargate remote )
	{
		var from = remote.WorldCenter + remote.WorldRotation.Forward * 20;
		var to = from + remote.WorldRotation.Forward * BeamLength;
		var dmg = new DamageInfo( 10000, GameObject, null ) { Origin = from };
		foreach ( var hit in Scene.Trace.Ray( from, to ).Radius( 30 ).WithoutTags( "trigger" ).RunAll() )
		{
			if ( !hit.GameObject.IsValid() ) continue;
			var go = hit.GameObject.Root;
			if ( go == remote.GameObject.Root ) continue;
			if ( CapShield.Blocking( Scene, hit.HitPosition, from ) is { } shield ) { shield.Hit( 20 ); break; }
			DeviceParts.Kill( go, dmg );
		}
	}

	void BlowUp( Stargate remote )
	{
		var pos = remote.WorldCenter;
		Armed = false;
		Overload = 0f;
		DeviceParts.Explode( GameObject, pos, 1000, 500 );
		DeviceParts.Obliterate( Scene, GameObject, pos, 600, go => go != GameObject.Root );
		remote.GameObject.Destroy();
	}

	SoundHandle _loop;
	bool _wasFiring;

	protected override void OnUpdate()
	{
		// overloader_charge on firing, then the beam loop (asuran_beam / overloader_loop) while it lasts
		if ( Firing && !_wasFiring )
		{
			CapFx.Sound( "weapons/overloader_charge.wav", Emitter );
			_loop = Sound.PlayFile( SoundFile.Load( Overloader ? "sounds/weapons/overloader_loop.vsnd" : "sounds/weapons/asuran_beam.vsnd" ), 1f, 1f );
		}
		if ( !Firing && _loop.IsValid() ) _loop.Stop( 0.5f );
		if ( _loop.IsValid() ) _loop.Position = Emitter;
		_wasFiring = Firing;

		var gate = LocalGate;
		if ( !Firing || !gate.IsValid() ) { _in.Destroy(); _out.Destroy(); return; }
		_in.Set( Emitter, gate.WorldCenter, 10, BeamColor );
		var remote = gate.Target;
		if ( !Overloader && remote.IsValid() )
		{
			var from = remote.WorldCenter;
			var tr = Scene.Trace.Ray( from + remote.WorldRotation.Forward * 20, from + remote.WorldRotation.Forward * BeamLength ).WithoutTags( "trigger" ).Run();
			_out.Set( from, tr.EndPosition, 30, BeamColor );
		}
		else _out.Destroy();
	}

	protected override void OnDestroy() { _in.Destroy(); _out.Destroy(); if ( _loop.IsValid() ) _loop.Stop( 0f ); }

	[Rpc.Host]
	void Toggle() => Armed = !Armed;

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) =>
		new IPressable.Tooltip( Armed ? "Disarm" : LocalGate.IsValid() ? "Arm (dial out to fire)" : "Arm (face it at a stargate)", "bolt", null );
	bool IPressable.CanPress( IPressable.Event e ) => true;
	bool IPressable.Press( IPressable.Event e ) { Toggle(); return true; }
}

/// <summary>
/// The Dakara superweapon. Press (or Fire) to charge it; it then releases a wave that grows to MaxRadius,
/// destroying the chosen kinds of targets, from the building and out of every stargate (CAP FindAllGate).
/// Shields protect what they cover. Ported: the 8 s charge, max radius (15000 + 1000 per power level), the
/// 2000-unit safe zone around the building, target choice (players / props / NPCs). The wave grows 1000 u/s
/// (CAP: 100 units every 0.1 s). The control panel window opens from the weapon or from an Ancient Control
/// Panel. Not ported: doors and buttons of the building, replicator targeting (no replicators yet), the charging effect. (The charge and release sounds and a shake are ported.)
/// </summary>
[Title( "Dakara Weapon" ), Icon( "waves" ), Pip( PipCategory.Device )]
public class DakaraWeapon : Component, Component.IPressable
{
	[Property, ClientEditable, Range( 0, 10 )] public float PowerLevel { get; set; }
	[Property, ClientEditable] public bool HitPlayers { get; set; } = true;
	[Property, ClientEditable] public bool HitProps { get; set; } = true;
	[Property, ClientEditable] public bool HitNpcs { get; set; } = true;
	[Property] public float ChargeTime { get; set; } = 8f;
	/// <summary>CAP dakara_wave SafeZoneRadius: nothing this close to the building is hit.</summary>
	[Property] public float SafeZone { get; set; } = 2000f;
	[Property] public float WaveSpeed { get; set; } = 1000f;

	public float MaxRadius => 15000 + PowerLevel * 1000;

	[Sync( SyncFlags.FromHost )] public bool Charging { get; private set; }
	[Sync( SyncFlags.FromHost )] public float WaveRadius { get; private set; }

	[SignalInput( Id = nameof( FireInput ), Default = true ), Title( "Fire" )]
	public void FireInput() => Fire();

	TimeSince _charge;
	List<Vector3> _centers = new();
	GameObject _wave;

	protected override void OnStart()
	{
		if ( !DeviceParts.HasModel( this ) )
		{
			var stone = new Color( 0.7f, 0.65f, 0.55f );
			DeviceParts.Part( GameObject, "building", DeviceParts.Box, new Vector3( 0, 0, 150 ), new Vector3( 400, 400, 300 ), stone );
			DeviceParts.Part( GameObject, "spire", DeviceParts.Box, new Vector3( 0, 0, 400 ), new Vector3( 60, 60, 200 ), stone );
		}
		_wave = DeviceParts.Part( GameObject, "wave", DeviceParts.Sphere, Vector3.Zero, Vector3.One, new Color( 0.7f, 0.9f, 1f, 0.25f ), false );
		_wave.Enabled = false;
	}

	public void Fire()
	{
		if ( !Networking.IsHost ) { RequestFire(); return; }
		if ( Charging || WaveRadius > 0 ) return;
		Charging = true;
		_charge = 0;
		CapFx.BroadcastSound( "dakara/dakara_charge.wav", WorldPosition, 1f, 1f );
	}

	[Rpc.Host]
	void RequestFire() => Fire();

	bool IsTarget( GameObject go )
	{
		if ( go == GameObject.Root || go.WorldPosition.Distance( WorldPosition ) < SafeZone ) return false;
		if ( go.Components.Get<Stargate>( FindMode.EverythingInSelfAndDescendants ) is not null ) return false;
		if ( go.Components.Get<PlayerController>() is not null ) return HitPlayers;
		if ( go.Components.Get<Sandbox.Npcs.BaseNpc>( FindMode.EverythingInSelfAndDescendants ) is not null ) return HitNpcs;
		return HitProps;
	}

	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost ) return;
		if ( Charging && _charge > ChargeTime )
		{
			Charging = false;
			CapFx.BroadcastSound( "dakara/dakara_release_energy.wav", WorldPosition, 1f, Game.Random.Float( 0.98f, 1.02f ) );
			CapFx.BroadcastShake( WorldPosition, 6f, 3f, 20000f );
			WaveRadius = 1f;
			_centers = Stargate.FindAll( Scene ).Select( g => g.WorldCenter ).Prepend( WorldPosition + Vector3.Up * 300 ).ToList();
		}
		if ( WaveRadius <= 0 ) return;

		var inner = WaveRadius;
		WaveRadius += WaveSpeed * Time.Delta;
		foreach ( var c in _centers )
			DeviceParts.Obliterate( Scene, GameObject, c, WaveRadius, go => IsTarget( go ) && go.WorldPosition.Distance( c ) >= inner - 50 );

		if ( WaveRadius >= MaxRadius ) WaveRadius = 0f;
	}

	protected override void OnUpdate()
	{
		if ( !_wave.IsValid() ) return;
		_wave.Enabled = WaveRadius > 0;
		if ( _wave.Enabled ) _wave.WorldScale = Vector3.One * WaveRadius * 2 / DeviceParts.Sphere.Bounds.Size;
	}

	/// <summary>ancient_control_panel.lua's window (AncientPanel): power (Faster - Stronger) and what to disintegrate,
	/// then Launch. Opened on the presser's screen; <paramref name="panel"/> is the console it was opened from.</summary>
	public void OpenMenu( GameObject panel )
	{
		var power = PowerLevel - 5;
		var players = HitPlayers;
		var props = HitProps;
		var npcs = HitNpcs;
		var menu = CapWindow.Open( "Dakara Device Control Panel", panel ?? GameObject );
		menu.Info( "Set the power of the device, which affects its radius and charging time." );
		menu.Slider( "Faster - Stronger", -5, 5, power, 0.5f, v => { power = v; } );
		menu.Check( "Disintegrate players", players, v => { players = v; } );
		menu.Check( "Disintegrate props and vehicles", props, v => { props = v; } );
		menu.Check( "Disintegrate NPCs", npcs, v => { npcs = v; } );
		menu.AddCommand( "Close", () => { } );
		menu.AddCommand( "Launch", () => { Launch( power + 5, players, props, npcs ); } );
	}

	/// <summary>The panel's Launch: sets the options and charges.</summary>
	[Rpc.Host]
	public void Launch( float power, bool players, bool props, bool npcs )
	{
		PowerLevel = Math.Clamp( power, 0, 10 );
		HitPlayers = players;
		HitProps = props;
		HitNpcs = npcs;
		Fire();
	}

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) =>
		Charging ? new IPressable.Tooltip( "Charging...", "waves", null ) : WaveRadius > 0 ? null : new IPressable.Tooltip( "Dakara weapon", "waves", "Open the control panel" );
	bool IPressable.CanPress( IPressable.Event e ) => !Charging && WaveRadius <= 0;
	bool IPressable.Press( IPressable.Event e ) { OpenMenu( null ); return true; }
}

/// <summary>reference/cap_lua/lua/entities/ancient_control_panel.lua: the Dakara console. Use opens the Dakara
/// panel of the nearest Dakara weapon; Launch plays the console's button sounds. Not ported: the push animations,
/// dialling every gate from Dakara's (the wave already leaves from every gate).</summary>
[Title( "Ancient Control Panel" ), Icon( "tune" ), Pip( PipCategory.Control )]
public sealed class AncientControlPanel : Component, Component.IPressable
{
	DakaraWeapon Dakara => Scene.GetAllComponents<DakaraWeapon>().OrderBy( d => d.WorldPosition.Distance( WorldPosition ) ).FirstOrDefault();

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) => Dakara is null
		? new IPressable.Tooltip( "Ancient Control Panel", "tune", "Spawn a Dakara weapon to control it from here" )
		: new IPressable.Tooltip( "Dakara Device Control Panel", "tune", null );

	bool IPressable.CanPress( IPressable.Event e ) => Dakara is { Charging: false, WaveRadius: <= 0 };

	bool IPressable.Press( IPressable.Event e )
	{
		Clicked();
		Dakara?.OpenMenu( GameObject );
		return true;
	}

	[Rpc.Host]
	public void Clicked() => CapFx.BroadcastSound( "dakara/dakara_control_panel.wav", WorldPosition, 0.8f, Game.Random.Float( 0.9f, 1.1f ) );
}
