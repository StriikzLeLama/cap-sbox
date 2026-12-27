// Port of CAP's bombs: naquadah_bomb.lua (PyroSpirit, Madman07) and gate_nuke.lua, the naquadah blast that the bomb, the
// Horizon's warheads, a tampered ZPM and an overloaded stargate share (Teta_Bonita, DrFattyJr); directional_nuke.lua,
// the shaped charge (Madman07); wraith_bomb.lua, the Wraith stun bomb (Madman07, RononDex). CC BY-NC-SA 4.0 / GPL, see
// LICENSE.md. The Ancient tac only comes out of its weapon in CAP: see weapons/ThrownWeapons.csx.

/// <summary>gate_nuke.lua: a shock wave of light that kills, breaks machines apart, blows gates up and wears shields down
/// for 20 seconds. Lives on the host; the light is broadcast.</summary>
[Hide]
public sealed class CapNaquadahBlast : Component
{
	/// <summary>What CAP calls its scale: 10 to 100 for the bomb, 200 for a tampered ZPM.</summary>
	public float Yield;
	public GameObject Attacker;
	TimeSince _age, _step, _shields;
	float _reach;
	/// <summary>How the second ring leans.</summary>
	public Rotation Tilt;
	/// <summary>How far the rings were at the last step.</summary>
	float _ring;
	readonly HashSet<GameObject> _met = new(), _gates = new();
	/// <summary>What the blast sees, that is hurt as long as it lasts.</summary>
	readonly List<GameObject> _seen = new();

	/// <summary>How far everything alive dies at once.</summary>
	public static float LethalRadius( float yield ) => 23f * yield;

	/// <summary>Host. <paramref name="source"/> is spared: it is about to go anyway.</summary>
	public static void At( Scene scene, GameObject source, Vector3 position, float yield, GameObject attacker = null )
	{
		if ( !Networking.IsHost ) return;
		var go = scene.CreateObject();
		go.Name = "naquadah_blast";
		go.NetworkMode = NetworkMode.Never;
		go.Flags |= GameObjectFlags.NotSaved;
		go.WorldPosition = position + Vector3.Up * 4f;
		var blast = go.Components.Create<CapNaquadahBlast>();
		blast.Yield = yield;
		blast.Attacker = attacker;
		if ( source.IsValid() ) { blast._met.Add( source.Root ); blast._gates.Add( source.Root ); }
		blast.Tilt = Rotation.From( Game.Random.Float( 25, 165 ), Game.Random.Float( 0, 360 ), 0 );
		CapFx.BroadcastNuke( position, LethalRadius( yield ), blast.Tilt );
		CapFx.BroadcastShake( position, MathF.Min( 0.16f * yield, 20f ), 6f, 163.84f * yield );
	}

	protected override void OnStart()
	{
		_age = 0;
		_step = 1;
		_shields = 1;
		foreach ( var go in CapCombat.UnitsIn( Scene, WorldPosition, LethalRadius( Yield ) ).ToList() )
			if ( go.IsValid() && !_met.Contains( go ) && CapCombat.IsLiving( CapCombat.DamageableOf( go ) as Component ) && !CapShield.IsProtected( Scene, go.WorldPosition, WorldPosition ) )
				CapCombat.Hurt( go, 999999f, Attacker, GameObject, go.GetBounds().Center, WorldPosition );
	}

	protected override void OnFixedUpdate()
	{
		float t = _age;
		if ( t > 20f ) { GameObject.Destroy(); return; }
		if ( _step < 0.2f ) return;
		_step = 0;
		if ( t < 10f ) Vaporise( 10f * Yield * t );
		_reach = MathF.Min( 40f * Yield * t, 120f * Yield );
		if ( _reach < 1f ) return;

		// 1.5e9 x yield, spread over the sphere it has reached: above 250 it takes stargates apart
		var strong = t < 5f && 1.5e9f * Yield / (4f * MathF.PI * _reach * _reach) >= 250f;
		if ( strong ) BreakGates();
		foreach ( var go in CapCombat.UnitsIn( Scene, WorldPosition, _reach ).ToList() )
		{
			if ( !go.IsValid() || go == GameObject || !_met.Add( go ) ) continue;
			var centre = go.GetBounds().Center;
			if ( !Sees( go, centre ) || CapShield.IsProtected( Scene, centre, WorldPosition ) ) continue;
			_seen.Add( go );
			if ( t < 5f ) Push( go, centre );
			if ( strong && go.Components.Get<CapBlackHolePower>( FindMode.EverythingInSelfAndDescendants ) is { } hole ) hole.Feed( 3000f * Yield / 100f );
		}
		foreach ( var go in _seen.ToList() )
		{
			if ( !go.IsValid() ) { _seen.Remove( go ); continue; }
			var centre = go.GetBounds().Center;
			var dist = MathF.Max( centre.Distance( WorldPosition ), 50f ) * 100f / Yield;
			if ( !CapShield.IsProtected( Scene, centre, WorldPosition ) )
				CapCombat.Hurt( go, 2e6f * (20f - t) / (dist * dist), Attacker, GameObject, centre, WorldPosition );
		}
		if ( _shields < 0.2f ) return;
		_shields = 0;
		foreach ( var shield in Scene.GetAllComponents<CapShield>().ToList() )
		{
			var dist = shield.BubbleCentre.Distance( WorldPosition );
			if ( !shield.Up || dist - shield.MaxExtent > _reach || shield.Contains( WorldPosition ) ) continue;
			dist = MathF.Max( dist, 50f ) * 50f / Yield;
			shield.HitFrom( 1e7f * (20f - t) / (dist * dist), WorldPosition );
		}
	}

	/// <summary>gate_nuke_rings.lua: the two rings go on for ten seconds, and nothing outlives them but behind a shield.</summary>
	void Vaporise( float radius )
	{
		var from = _ring - 150f;
		_ring = radius;
		foreach ( var go in CapCombat.UnitsIn( Scene, WorldPosition, radius + 150f ).ToList() )
		{
			if ( !go.IsValid() || go == GameObject ) continue;
			var away = go.WorldPosition - WorldPosition;
			if ( away.Length < from || away.Length > radius + 150f ) continue;
			if ( MathF.Abs( away.z ) > 2f * Yield && MathF.Abs( (Tilt.Inverse * away).z ) > 2f * Yield ) continue;
			var centre = go.GetBounds().Center;
			if ( !CapShield.IsProtected( Scene, centre, WorldPosition ) ) CapCombat.Hurt( go, 100000f, Attacker, GameObject, centre, WorldPosition );
		}
	}

	/// <summary>StarGate.LOS: nothing of the map in between.</summary>
	bool Sees( GameObject go, Vector3 centre )
	{
		var tr = Scene.Trace.Ray( WorldPosition, centre ).IgnoreGameObjectHierarchy( go ).IgnoreDynamic().IgnoreKeyframed().Run();
		return !tr.Hit;
	}

	/// <summary>Props come loose from where they are frozen and from each other, and everything flies away.</summary>
	void Push( GameObject go, Vector3 centre )
	{
		if ( CapCombat.HasProp( go ) )
		{
			foreach ( var joint in go.Components.GetAll<Joint>( FindMode.EverythingInSelfAndDescendants ).ToList() ) joint.Destroy();
			foreach ( var body in go.Components.GetAll<Rigidbody>( FindMode.EverythingInSelfAndDescendants ).ToList() ) body.MotionEnabled = true;
		}
		var away = centre - WorldPosition;
		var share = 1f - (away.Length / (120f * Yield)).Clamp( 0f, 1f );
		CapCombat.Push( go, away.Normal * (12f * Yield * share) + Vector3.Up * (3f * Yield * share) );
	}

	void BreakGates()
	{
		foreach ( var gate in CapStargate.FindAll( Scene ).ToList() )
		{
			if ( !gate.IsValid() || _gates.Contains( gate.GameObject.Root ) || gate.WorldCenter.Distance( WorldPosition ) > _reach ) continue;
			_gates.Add( gate.GameObject.Root );
			if ( CapShield.IsProtected( Scene, gate.WorldCenter, WorldPosition ) || !Sees( gate.GameObject, gate.WorldCenter ) ) continue;
			if ( gate.IsSupergate )
			{
				if ( Yield <= 80f ) continue;
				Segments( gate );
				gate.GameObject.Root.Destroy();
			}
			else if ( Yield > 30f ) gate.GameObject.Root.Destroy();
			else if ( Yield > 20f ) gate.WormholeJump();
		}
		if ( Yield <= 30f ) return;
		foreach ( var dhd in Scene.GetAllComponents<CapDhd>().ToList() )
			if ( dhd.IsValid() && dhd.WorldPosition.Distance( WorldPosition ) < _reach && !CapShield.IsProtected( Scene, dhd.WorldPosition, WorldPosition ) && Sees( dhd.GameObject, dhd.WorldPosition + Vector3.Up * 20f ) )
				dhd.GameObject.Root.Destroy();
	}

	/// <summary>ReSpawnSupergate: the blocks it was made of are left drifting.</summary>
	void Segments( CapStargate gate )
	{
		var model = Model.Load( "models/iziraider/supergate/segment.vmdl" );
		for ( var i = 1; i <= 72; i++ )
		{
			var angle = i * MathF.PI / 36f;
			var go = Scene.CreateObject();
			go.Name = "supergate_segment";
			go.WorldPosition = gate.WorldCenter + gate.WorldRotation.Forward * 10f + (gate.WorldRotation.Up * MathF.Cos( angle ) + gate.WorldRotation.Right * MathF.Sin( angle )) * 2375f;
			go.WorldRotation = gate.WorldRotation * Rotation.FromRoll( 5f * i );
			go.Tags.Add( "removable" );
			var part = new GameObject( go, true, "model" ) { LocalRotation = CapDeviceParts.ModelToSource };
			part.Components.Create<ModelRenderer>().Model = model;
			part.Components.Create<ModelCollider>().Model = model;
			var body = go.Components.Create<Rigidbody>();
			body.Gravity = false;
			body.LinearDamping = 0.4f;
			body.AngularDamping = 0.1f;
			go.NetworkSpawn();
			CapCombat.Push( go, (go.WorldPosition - WorldPosition).Normal * Game.Random.Float( 100f, 400f ) + Vector3.Random * 60f );
		}
	}
}

/// <summary>The three bombs of CAP's naquadah bomb tool.</summary>
public enum CapNaquadahBombModel
{
	[Title( "Gate buster" )] GateBuster,
	[Title( "Goa'uld bomb" )] Goauld,
	[Title( "Lucian Alliance bomb" )] Lucian,
}

public enum CapNaquadahBombState
{
	Armed,
	Charging,
	Gone,
}

/// <summary>naquadah_bomb.lua: give it its detonation code and it charges, shaking the ground more and more; the abort code
/// stops it. Shooting it may set it off.</summary>
[Title( "Naquadah Bomb" ), Icon( "brightness_high" ), Pip( PipCategory.Device )]
public class CapNaquadahBomb : Component, Component.IPressable
{
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Group( "Bomb" )] public CapNaquadahBombModel Kind { get; set; }
	/// <summary>Its power. At 100 everything alive dies within 2300 units and the blast is felt to 12000.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Range( 10, 100 ), Group( "Bomb" )] public float Yield { get; set; } = 100f;
	/// <summary>Seconds from the code to the blast.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Range( 10, 300 ), Title( "Charge time" ), Group( "Bomb" )] public float ChargeTime { get; set; } = 10f;
	/// <summary>Only on the host: nobody else can read the codes. Empty: no code needed.</summary>
	[Property, Group( "Bomb" )] public string DetonationCode { get; set; } = "";
	[Property, Group( "Bomb" )] public string AbortCode { get; set; } = "";
	/// <summary>The gate buster rides on its cart.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Group( "Bomb" )] public bool Cart { get; set; } = true;
	/// <summary>Its state, written on it.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Title( "Show its state" ), Group( "Bomb" )] public bool Hud { get; set; }

	[Sync( SyncFlags.FromHost )] public CapNaquadahBombState State { get; private set; }
	/// <summary>0 to 100.</summary>
	[Sync( SyncFlags.FromHost )] public float Charge { get; private set; }
	public float TimeLeft => State == CapNaquadahBombState.Charging ? ChargeTime * (100f - Charge) / 100f : 0f;

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool( Default = true ), Title( "Charging" )]
	public SignalOutput ChargingSignal { get; set; } = new();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog, Title( "Charge" )]
	public SignalOutput ChargeSignal { get; set; } = new();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog, Title( "Countdown Timer" )]
	public SignalOutput CountdownSignal { get; set; } = new();

	// Signals carry no text: a wire to Detonate counts as knowing the code, as whoever wired it owns the bomb.
	[SignalInput( Id = nameof( DetonateInput ), Default = true ), Title( "Detonate" )]
	public void DetonateInput() => Start();
	[SignalInput( Id = nameof( AbortInput ) ), Title( "Abort" )]
	public void AbortInput() => Stop();
	[SignalInput( Id = nameof( TimeInput ) ), Title( "Time to Destruct" )]
	public void TimeInput( float t ) { if ( Networking.IsHost && State != CapNaquadahBombState.Charging && t >= 1f ) ChargeTime = MathF.Max( t, 10f ); }
	[SignalInput( Id = nameof( YieldInput ) ), Title( "Yield" )]
	public void YieldInput( float y ) { if ( Networking.IsHost ) Yield = y.Clamp( 10f, 100f ); }

	TimeSince _shaken, _checked;
	SoundHandle _sound;
	CapNaquadahBombState _shownState;
	CapNaquadahBombModel _shownKind;
	bool _shownCart, _shown;
	GameObject _model, _cart;
	TextRenderer _text;

	public static string ModelOf( CapNaquadahBombModel kind ) => kind switch
	{
		CapNaquadahBombModel.Goauld => "models/boba_fett/props/goauldbomb/goauldbomb.vmdl",
		CapNaquadahBombModel.Lucian => "models/boba_fett/props/lucian_bomb/lucian_bomb.vmdl",
		_ => "models/markjaw/gate_buster.vmdl",
	};

	protected override void OnStart()
	{
		_checked = 0;
		_model = GameObject.Children.FirstOrDefault( c => c.Name == "model" );
		if ( Components.Get<CapHealth>() is { } health ) health.Broken = () => { Destruct(); };
	}

	void Show()
	{
		_shown = true;
		_shownKind = Kind;
		_shownCart = Cart;
		var cart = Cart && Kind == CapNaquadahBombModel.GateBuster;
		if ( _model.IsValid() )
		{
			var model = Model.Load( ModelOf( Kind ) );
			if ( _model.Components.Get<ModelRenderer>() is { } r ) r.Model = model;
			if ( _model.Components.Get<ModelCollider>() is { } c ) c.Model = model;
			_model.LocalPosition = cart ? Vector3.Up * 25f : Vector3.Zero;
		}
		if ( cart && !_cart.IsValid() ) _cart = CapDeviceParts.CapModel( GameObject, "cart", "models/markjaw/gate_buster_cart.vmdl", Vector3.Zero ).GameObject;
		else if ( !cart && _cart.IsValid() ) _cart.Destroy();
		// Where its state is written (Draw)
		if ( !_text.IsValid() )
		{
			var go = new GameObject( GameObject, true, "state" ) { NetworkMode = NetworkMode.Never, Flags = GameObjectFlags.NotSaved };
			_text = go.Components.Create<TextRenderer>();
			_text.Scale = 0.12f;
		}
		Vector3 at = Kind switch { CapNaquadahBombModel.Goauld => new Vector3( 0, 0, 24 ), CapNaquadahBombModel.Lucian => new Vector3( -5, 0, 56 ), _ => new Vector3( -7.5f, 9.5f, cart ? 53f : 28f ) };
		_text.LocalPosition = at;
		_text.LocalRotation = Rotation.FromYaw( Kind == CapNaquadahBombModel.GateBuster ? -90f : 180f );
	}

	protected override void OnUpdate()
	{
		if ( !_shown || Kind != _shownKind || Cart != _shownCart ) Show();
		if ( State != _shownState )
		{
			_shownState = State;
			if ( _sound.IsValid() ) _sound.Stop( 0.2f );
			if ( State == CapNaquadahBombState.Charging ) _sound = Sound.PlayFile( SoundFile.Load( "sounds/weapons/overloader_charge.vsnd" ), 1f, 1f );
		}
		if ( _sound.IsValid() ) _sound.Position = WorldPosition;
		_text.Enabled = Hud;
		if ( !Hud ) return;
		_text.Text = State == CapNaquadahBombState.Charging ? $"Charging!\n{MathF.Ceiling( TimeLeft )}" : "Armed";
		_text.Color = State == CapNaquadahBombState.Charging ? new Color( 1f, 0.35f, 0.25f ) : Color.White;
	}

	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost || State == CapNaquadahBombState.Gone ) return;
		var charging = State == CapNaquadahBombState.Charging;
		ChargingSignal.Emit( this, charging );
		ChargeSignal.Emit( this, MathF.Floor( Charge ) );
		CountdownSignal.Emit( this, MathF.Ceiling( TimeLeft ) );
		if ( charging )
		{
			Charge += 100f / MathF.Max( ChargeTime, 1f ) * Time.Delta;
			if ( _shaken > 1f )
			{
				_shaken = 0;
				CapFx.BroadcastShake( WorldPosition, 16f * Charge / 100f, 1f, Yield * 50f * Charge / 100f );
			}
			if ( Charge >= 100f ) Detonate();
			return;
		}

		// A damaged bomb gives sparks and may start by itself, sooner the worse it is
		if ( _checked < 1f ) return;
		_checked = 0;
		if ( Components.Get<CapHealth>() is not { } health || health.Health >= health.MaxHealth ) return;
		CapFx.BroadcastEnergyImpact( GameObject.GetBounds().Center, Vector3.Up, new Color( 0.6f, 0.75f, 1f ), 1f );
		if ( Game.Random.Float( 0f, MathF.Max( health.Health, 1f ) ) < 1f ) Start();
	}

	/// <summary>Host.</summary>
	public void Start()
	{
		if ( Networking.IsHost && State == CapNaquadahBombState.Armed ) State = CapNaquadahBombState.Charging;
	}

	/// <summary>Host.</summary>
	public void Stop()
	{
		if ( !Networking.IsHost || State != CapNaquadahBombState.Charging ) return;
		State = CapNaquadahBombState.Armed;
		Charge = 0f;
	}

	/// <summary>The warhead goes off. Host.</summary>
	public void Detonate()
	{
		if ( !Networking.IsHost || State == CapNaquadahBombState.Gone ) return;
		State = CapNaquadahBombState.Gone;
		var owner = CapCombat.PlayerOf( Scene, CapDeviceParts.OwnerOf( GameObject ) );
		CapNaquadahBlast.At( Scene, GameObject, WorldPosition, Yield, owner.IsValid() ? owner.GameObject : null );
		GameObject.Destroy();
	}

	/// <summary>It breaks up without its warhead going off. Host.</summary>
	void Destruct()
	{
		if ( State == CapNaquadahBombState.Gone ) return;
		State = CapNaquadahBombState.Gone;
		CapDeviceParts.Explode( GameObject, WorldPosition, 100f + Charge * 5f, 50f + Charge );
		GameObject.Destroy();
	}

	protected override void OnDestroy()
	{
		if ( _sound.IsValid() ) _sound.Stop( 0f );
	}

	// ---- Codes ----------------------------------------------------------------------------------------------

	[Rpc.Host]
	void TryCode( string code )
	{
		var player = CapCombat.PlayerOfCaller( Scene );
		if ( !player.IsValid() || GameObject.GetBounds().ClosestPoint( player.WorldPosition ).Distance( player.WorldPosition ) > 100f ) return;
		var charging = State == CapNaquadahBombState.Charging;
		var right = (code ?? "").Trim() == ((charging ? AbortCode : DetonationCode) ?? "").Trim();
		CapFx.BroadcastSound( right ? "button/ancient_button1.wav" : "button/ancient_button2.wav", WorldPosition, 1f, right ? 1f : 0.7f );
		if ( !right ) return;
		if ( charging ) Stop(); else Start();
	}

	/// <summary>The tool's settings, from its owner.</summary>
	[Rpc.Host]
	void Configure( CapNaquadahBombModel kind, float yield, float time, bool cart, bool hud )
	{
		if ( !CapFind.OwnedBy( GameObject, Rpc.Caller ) && !Rpc.Caller.IsHost || State == CapNaquadahBombState.Charging ) return;
		Kind = kind;
		Yield = yield.Clamp( 10f, 100f );
		ChargeTime = time.Clamp( 10f, 300f );
		Cart = cart;
		Hud = hud;
	}

	[Rpc.Host]
	void SetCodes( string detonation, string abort )
	{
		if ( !CapFind.OwnedBy( GameObject, Rpc.Caller ) && !Rpc.Caller.IsHost || State == CapNaquadahBombState.Charging ) return;
		DetonationCode = detonation ?? "";
		AbortCode = abort ?? "";
	}

	void OpenMenu()
	{
		var charging = State == CapNaquadahBombState.Charging;
		var code = "";
		var w = CapWindow.Open( charging ? "Enter Abort Code" : "Enter Detonation Code", GameObject );
		Action enter = () => { TryCode( code ); w.Close(); };
		var mine = !charging && (CapFind.OwnedBy( GameObject, Connection.Local ) || Networking.IsHost);
		if ( mine ) w.Tab( "Code" );
		w.Live( () => State == CapNaquadahBombState.Charging ? $"Charging: {MathF.Ceiling( TimeLeft )} s left" : $"Yield {Yield:0}, blows up {ChargeTime:0} s after the code" );
		w.Text( charging ? "Abort Code:" : "Detonation Code:", "", v => { code = v; }, null, enter );
		w.Info( "Leave it empty if the bomb was given no code." );
		if ( mine )
		{
			var kind = Kind;
			var yield = Yield;
			var time = ChargeTime;
			var cart = Cart;
			var hud = Hud;
			Action send = () => { Configure( kind, yield, time, cart, hud ); };
			var detonation = "";
			var abort = "";
			w.Tab( "Settings" );
			w.Choice( "Model", new List<string> { "Gate buster", "Goa'uld", "Lucian Alliance" }, (int)kind, i => { kind = (CapNaquadahBombModel)i; send(); } );
			w.Slider( "Yield", 10f, 100f, yield, 1f, v => { yield = v; send(); } );
			w.Slider( "Charge time (s)", 10f, 300f, time, 1f, v => { time = v; send(); } );
			w.Check( "On its cart (gate buster)", cart, v => { cart = v; send(); } );
			w.Check( "Show its state on it", hud, v => { hud = v; send(); } );
			w.Tab( "Codes" );
			w.Info( "Codes can't be read back once set: remember them." );
			w.Text( "Detonation Code:", "", v => { detonation = v; } );
			w.Text( "Abort Code:", "", v => { abort = v; } );
			w.Pick( new List<string> { "Set both codes" }, i => { SetCodes( detonation, abort ); } );
		}
		w.AddCommand( charging ? "Abort" : "Detonate", enter, true );
	}

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) => State == CapNaquadahBombState.Charging
		? new IPressable.Tooltip( "Enter Abort Code", "cancel", $"{MathF.Ceiling( TimeLeft )} s" )
		: new IPressable.Tooltip( "Enter Detonation Code", "dialpad", null );
	bool IPressable.CanPress( IPressable.Event e ) => State != CapNaquadahBombState.Gone;
	bool IPressable.Press( IPressable.Event e ) { OpenMenu(); return true; }
}

/// <summary>directional_nuke.lua: a charge that blows forward when its timer runs out. The nearest open stargate's wormhole
/// jumps to another gate.</summary>
[Title( "Shaped Charge" ), Icon( "timer" ), Pip( PipCategory.Device )]
public class CapShapedCharge : Component, Component.IPressable
{
	/// <summary>Seconds, when a signal starts it.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Range( 1, 120 ), Title( "Timer" )] public float Seconds { get; set; } = 10f;
	[Sync( SyncFlags.FromHost )] public bool Counting { get; private set; }
	[Sync( SyncFlags.FromHost )] public float TimeLeft { get; private set; }

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool( Default = true ), Title( "Counting" )]
	public SignalOutput CountingSignal { get; set; } = new();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog, Title( "Time left" )]
	public SignalOutput TimeSignal { get; set; } = new();

	[SignalInput( Id = nameof( StartInput ), Default = true ), Title( "Start" )]
	public void StartInput() => Begin( Seconds );
	[SignalInput( Id = nameof( StopInput ) ), Title( "Stop" )]
	public void StopInput() { if ( Networking.IsHost ) Counting = false; }

	int _ticked;
	TextRenderer _screen;

	protected override void OnStart()
	{
		// The red digits on its screen ("Screen" attachment)
		var go = new GameObject( GameObject, true, "screen" ) { NetworkMode = NetworkMode.Never, Flags = GameObjectFlags.NotSaved, LocalPosition = new Vector3( 15.9f, -3.5f, 0.3f ), LocalRotation = Rotation.FromYaw( 180f ) };
		_screen = go.Components.Create<TextRenderer>();
		_screen.Scale = 0.055f;
		_screen.Color = Color.Red;
	}

	protected override void OnUpdate()
	{
		var left = Counting ? MathF.Max( TimeLeft, 0f ) : 0f;
		_screen.Text = $"{(int)left / 60:00}:{(int)left % 60:00}";
	}

	void Begin( float seconds )
	{
		if ( !Networking.IsHost ) return;
		TimeLeft = seconds.Clamp( 1f, 120f );
		_ticked = (int)MathF.Ceiling( TimeLeft ) + 1;
		Counting = true;
	}

	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost ) return;
		CountingSignal.Emit( this, Counting );
		TimeSignal.Emit( this, Counting ? MathF.Ceiling( TimeLeft ) : 0f );
		if ( !Counting ) return;
		TimeLeft -= Time.Delta;
		if ( TimeLeft <= 0f ) { Explode(); return; }
		var second = (int)MathF.Ceiling( TimeLeft );
		if ( second == _ticked ) return;
		_ticked = second;
		CapFx.BroadcastSound( "tech/bomb_tick.wav", WorldPosition, 1f, 1f );
	}

	/// <summary>Host.</summary>
	public void Explode()
	{
		if ( !Networking.IsHost ) return;
		Counting = false;
		CapFind.Gate( Scene, WorldPosition, 600f )?.WormholeJump();
		var front = WorldPosition + WorldRotation.Backward * 22f; // its "Front" attachment, the cone
		CapFx.BroadcastSound( "weapons/dir_nuke.wav", front, 1f, 1f );
		CapFx.BroadcastShake( front, 2f, 1f, 700f );
		CapDeviceParts.Explode( GameObject, front, 250f, 250f );
		GameObject.Destroy();
	}

	[Rpc.Host]
	void Request( float seconds )
	{
		if ( !CapFind.OwnedBy( GameObject, Rpc.Caller ) && !Rpc.Caller.IsHost ) return;
		if ( seconds <= 0f ) { Counting = false; return; }
		Seconds = seconds.Clamp( 1f, 120f );
		Begin( Seconds );
	}

	void OpenMenu()
	{
		Request( 0f ); // opening its menu stops it, as in CAP
		var seconds = Seconds;
		var w = CapWindow.Open( "Shaped Charge Timer", GameObject );
		w.Slider( "Explode after (s)", 1f, 120f, seconds, 1f, v => { seconds = v; } );
		w.AddCommand( "OK", () => { Request( seconds ); } );
		w.AddCommand( "Cancel", () => { } );
	}

	bool Mine => CapFind.OwnedBy( GameObject, Connection.Local ) || Networking.IsHost;
	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) => new IPressable.Tooltip( Counting ? "Stop the timer" : "Set the timer", "timer", Mine ? null : "It isn't yours" );
	bool IPressable.CanPress( IPressable.Event e ) => Mine;
	bool IPressable.Press( IPressable.Event e ) { OpenMenu(); return true; }
}

/// <summary>wraith_bomb.lua: some seconds after it is started a bubble grows out of it and stuns everyone it reaches. It can
/// be used again.</summary>
[Title( "Wraith Stun Bomb" ), Icon( "bolt" ), Pip( PipCategory.Device )]
public class CapWraithBomb : CapDevice, Component.IPressable
{
	/// <summary>How far the bubble grows.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Range( 100, 1000 )] public float Yield { get; set; } = 500f;
	/// <summary>Seconds the victims stay down.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Range( 5, 30 )] public float Power { get; set; } = 5f;
	/// <summary>Seconds before it goes off.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Range( 5, 60 )] public float Timer { get; set; } = 5f;
	[Property, Sync( SyncFlags.FromHost ), ClientEditable] public bool DisableUse { get; set; }

	/// <summary>Started, until it can be used again.</summary>
	[Sync( SyncFlags.FromHost )] public bool Busy { get; private set; }
	[Sync( SyncFlags.FromHost )] public bool Charging { get; private set; }
	[Sync( SyncFlags.FromHost )] public float Radius { get; private set; }

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool( Default = true ), Title( "Active" )]
	public SignalOutput ActiveSignal { get; set; } = new();

	[SignalInput( Id = nameof( DetonateInput ), Default = true ), Title( "Detonate" )]
	public void DetonateInput() => Detonate();
	[SignalInput( Id = nameof( YieldInput ) ), Title( "Yield" )]
	public void YieldInput( float v ) { if ( Networking.IsHost ) Yield = v.Clamp( 100f, 1000f ); }
	[SignalInput( Id = nameof( PowerInput ) ), Title( "Power" )]
	public void PowerInput( float v ) { if ( Networking.IsHost ) Power = v.Clamp( 5f, 30f ); }
	[SignalInput( Id = nameof( TimerInput ) ), Title( "Timer" )]
	public void TimerInput( float v ) { if ( Networking.IsHost ) Timer = v.Clamp( 5f, 60f ); }
	[SignalInput( Id = nameof( DisableUseInput ) ), Title( "Disable Use" )]
	public void DisableUseInput( bool off ) { if ( Networking.IsHost ) DisableUse = off; }

	static readonly Color Light = new( 0.69f, 0.93f, 0.93f );
	TimeSince _started, _step;
	readonly HashSet<GameObject> _stunned = new();
	ModelRenderer _bubble;
	float _shown;

	void Detonate()
	{
		if ( !Networking.IsHost || Busy ) return;
		Busy = true;
		Charging = true;
		Radius = 20f;
		_started = 0;
		_stunned.Clear();
	}

	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost ) return;
		ActiveSignal.Emit( this, Busy );
		if ( !Busy ) return;
		var since = _started - Timer;
		if ( since > 10f ) Charging = false;
		if ( since > Power + 5f && !Charging ) { Busy = false; return; }
		if ( !Charging || since < 0f || _step < 0.1f ) return;
		_step = 0;
		Radius = MathF.Min( Radius + Yield / 50f, Yield );
		foreach ( var go in CapCombat.UnitsIn( Scene, WorldPosition, Radius ).ToList() )
		{
			if ( !go.IsValid() || !CapCombat.IsLiving( CapCombat.DamageableOf( go ) as Component ) || CapShield.IsProtected( Scene, go.WorldPosition, WorldPosition ) ) continue;
			if ( !_stunned.Add( go ) ) continue;
			CapPlayerEffects.StunAny( go, Power );
			CapFx.BroadcastZap( go, go.WorldPosition, 0.4f );
		}
	}

	protected override void OnUpdate()
	{
		if ( Charging && !_bubble.IsValid() )
		{
			var go = new GameObject( GameObject, true, "bubble" ) { NetworkMode = NetworkMode.Never, Flags = GameObjectFlags.NotSaved, LocalPosition = Vector3.Up * 15f };
			_bubble = go.Components.Create<ModelRenderer>();
			_bubble.Model = Model.Load( "models/madman07/shields/sphere.vmdl" );
			_bubble.MaterialOverride = Material.Load( "materials/effects/shielda.vmat" );
			_bubble.RenderType = ModelRenderer.ShadowRenderType.Off;
			_shown = 0f;
		}
		else if ( !Charging && _bubble.IsValid() ) _bubble.GameObject.Destroy();
		if ( !_bubble.IsValid() || !Charging ) return;
		_shown = _shown.LerpTo( Radius, 10f * Time.Delta );
		_bubble.WorldScale = Vector3.One * MathF.Max( _shown, 1f ) * 2f / _bubble.Model.Bounds.Size.x;
		_bubble.Tint = Light * (1.2f + 0.4f * MathF.Sin( RealTime.Now * 12f ));
	}

	public override void Settings( CapSettings s )
	{
		s.Number( "Yield (radius)", Yield, 100f, 1000f, v => { Yield = v; } );
		s.Number( "Power (seconds down)", Power, 5f, 30f, v => { Power = v; } );
		s.Number( "Timer (seconds)", Timer, 5f, 60f, v => { Timer = v; } );
	}

	[Rpc.Host]
	void Request() { if ( !DisableUse ) Detonate(); }

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) => new IPressable.Tooltip( Busy ? "Recharging" : "Detonate", "bolt", Busy ? null : $"Goes off in {Timer:0} s" );
	bool IPressable.CanPress( IPressable.Event e ) => !DisableUse && !Busy;
	bool IPressable.Press( IPressable.Event e )
	{
		if ( !Asked( "Wraith Stun Bomb" ) ) Request();
		return true;
	}
}
