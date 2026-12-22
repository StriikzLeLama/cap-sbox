// Port of CAP's ship base, reference/cap_lua/lua/entities/sg_vehicle_base.lua (RononDex), with the
// flight code shared by puddle_jumper/server/sv_physics.lua. CC BY-NC-SA 4.0 / GPL, see LICENSE.md.
//
// Ported: getting in and out (a Sandbox BaseChair on the ship), mouse-aim flight (the ship turns to
// face where the pilot looks), forward / strafe / climb with CAP's speeds and ramp-up, boost ("SPD"),
// roll on the mouse wheel and its reset, the banking in turns (aVoN), landing mode ("LAND": level
// flight), "Hover" ships that hold still with the keys up versus planes that fall below 200 u/s,
// "HoverAlways" (parked ships hold their position), the chase camera (Dist / UDist), and the pilot's
// view turning with the ship through a stargate (ENT.FixAngles).
// Engine sounds: CAP loops them for the pilot only; here every nearby player hears the ship.
// Health (ENT.EntHealth per ship), CAP weapon damage, crash damage and Bang() are ported; scripts can't implement
// IDamageable, so CAP's damage paths call TakeHit (CapCombat.HurtShip) and Sandbox's own guns don't hurt ships.
// Self-destruct: hold Slot9 for 2 s (CAP: BOOM). Not ported:
// rotorwash, CAP's per-ship vgui HUD art (one plain readout stands in) and stargate/client/ship_settings.lua (bindings are Sandbox ClientInputs,
// rebindable in the C menu; the camera distance is a property), wire, prop limits.

/// <summary>
/// A flyable ship: a Rigidbody with a <see cref="BaseChair"/> on the same object. Whoever sits in the
/// chair flies it. Each ship derives from this and sets its numbers in its constructor.
/// The host flies the body. The pilot's machine owns the aim (mouse) and the chase camera, and sends
/// the aim to the host.
/// </summary>
public class FlightVehicle : Component, IPlayerControllable, Local.IPlayerEvents
{
	/// <summary>CAP's numbers are per physics tick; Garry's Mod runs physics at about 66 ticks a second.</summary>
	protected const float LuaTickRate = 66f;

	// ---- Tuning (CAP's names in brackets) ---------------------------------------------------------

	/// <summary>Forward speed with W, units/s [ForwardSpeed].</summary>
	[Property, Group( "Flight" )] public float ForwardSpeed { get; set; } = 1500;
	/// <summary>Forward speed with W and the boost key [MaxSpeed].</summary>
	[Property, Group( "Flight" )] public float BoostSpeed { get; set; } = 2000;
	/// <summary>Speed with S, negative is backwards [BackwardSpeed].</summary>
	[Property, Group( "Flight" )] public float BackwardSpeed { get; set; } = 0;
	/// <summary>Strafe speed, 0 for ships that can't strafe [RightSpeed, GoesRight].</summary>
	[Property, Group( "Flight" )] public float StrafeSpeed { get; set; } = 0;
	/// <summary>Climb speed, 0 for ships that can't climb straight up [UpSpeed, GoesUp].</summary>
	[Property, Group( "Flight" )] public float ClimbSpeed { get; set; } = 0;
	/// <summary>How fast the speeds above are reached, units/s² [Accel.SpeedForward × tick rate].</summary>
	[Property, Group( "Flight" )] public float ForwardAccel { get; set; } = 20 * LuaTickRate;
	[Property, Group( "Flight" )] public float StrafeAccel { get; set; } = 10 * LuaTickRate;
	[Property, Group( "Flight" )] public float ClimbAccel { get; set; } = 10 * LuaTickRate;
	/// <summary>Holds still with the keys up. Without it the ship is a plane, and falls below 200 u/s [Hover].</summary>
	[Property, Group( "Flight" )] public bool Hover { get; set; } = true;
	/// <summary>Parked (no pilot), the ship holds where it was left [HoverAlways].</summary>
	[Property, Group( "Flight" )] public bool HoverAlways { get; set; }
	[Property, Group( "Flight" )] public bool CanRoll { get; set; } = true;
	/// <summary>How quickly the ship turns to face the aim, per second.</summary>
	[Property, Group( "Flight" )] public float TurnRate { get; set; } = 3f;
	/// <summary>Most bank in a turn, degrees, reached at <see cref="BankSpeed"/> (aVoN's extra roll).</summary>
	[Property, Group( "Flight" )] public float MaxBank { get; set; } = 25f;
	[Property, Group( "Flight" )] public float BankSpeed { get; set; } = 1700f;

	/// <summary>Chase camera: how far behind the aim [-Dist] and above the ship [UDist].</summary>
	[Property, Group( "Camera" )] public float CameraDistance { get; set; } = 650f;
	[Property, Group( "Camera" )] public float CameraHeight { get; set; } = 190f;

	/// <summary>Builds dev-box visuals from the root's box colliders, until the real model is on the prefab.</summary>
	[Property] public bool PlaceholderHull { get; set; } = true;

	[Property, ClientEditable, Group( "Input" )] public ClientInput Forward { get; set; } = new() { Action = "Forward" };
	[Property, ClientEditable, Group( "Input" )] public ClientInput Back { get; set; } = new() { Action = "Backward" };
	[Property, ClientEditable, Group( "Input" )] public ClientInput Left { get; set; } = new() { Action = "Left" };
	[Property, ClientEditable, Group( "Input" )] public ClientInput Right { get; set; } = new() { Action = "Right" };
	[Property, ClientEditable, Group( "Input" )] public ClientInput Up { get; set; } = new() { Action = "Jump" };
	[Property, ClientEditable, Group( "Input" )] public ClientInput Down { get; set; } = new() { Action = "Duck" };
	[Property, ClientEditable, Group( "Input" )] public ClientInput Boost { get; set; } = new() { Action = "Run" };
	[Property, ClientEditable, Group( "Input" )] public ClientInput RollLeft { get; set; } = new() { Action = "SlotNext" };
	[Property, ClientEditable, Group( "Input" )] public ClientInput RollRight { get; set; } = new() { Action = "SlotPrev" };
	[Property, ClientEditable, Group( "Input" )] public ClientInput RollReset { get; set; } = new() { Action = "ToolMenu" };
	[Property, ClientEditable, Group( "Input" )] public ClientInput Land { get; set; } = new() { Action = "Slot3" };
	[Property, ClientEditable, Group( "Input" )] public ClientInput Shoot { get; set; } = new() { Action = "attack1" };
	/// <summary>CAP's "BOOM" (BACKSPACE): here held for 2 s so a slip of the finger doesn't blow the ship up.</summary>
	/// <summary>The ship shield, for ships with a "shield" child (Jumper: G, shuttle).</summary>
	[Property, ClientEditable, Group( "Input" )] public ClientInput ShieldKey { get; set; } = new() { Action = "Slot5" };
	[Property, ClientEditable, Group( "Input" )] public ClientInput SelfDestruct { get; set; } = new() { Action = "Slot9" };

	// ---- Guns (CAP's FireBlast / FireTurrets: energy pulses from fixed mounts) --------------------

	/// <summary>Where the guns are, in the ship's space. None: the ship has no guns.</summary>
	protected readonly List<Vector3> GunMounts = new();
	/// <summary>Fire every mount at once, or one after the other (the Dart).</summary>
	protected bool GunsAlternate;
	protected float GunDelay = 0.3f;
	/// <summary>CAP's energy_pulse size (damage 30+40·size, radius 20+30·size).</summary>
	protected float GunPulseSize = 6f;
	protected float GunSpeed = 16000f;
	protected Color GunColor = new( 1f, 0.8f, 0.45f );
	protected string GunSound = "pulse_weapon/staff_weapon.mp3";

	// ---- Synced state -----------------------------------------------------------------------------

	[Sync( SyncFlags.FromHost )] public bool InFlight { get; private set; }
	[Sync( SyncFlags.FromHost )] public bool LandingMode { get; private set; }
	/// <summary>Counts trips through a gate; with <see cref="JumpRotation"/> it turns the pilot's aim with the ship.</summary>
	[Sync( SyncFlags.FromHost )] public int Jumps { get; private set; }
	[Sync( SyncFlags.FromHost )] public Rotation JumpRotation { get; private set; } = Rotation.Identity;

	public BaseChair Seat => GetComponent<BaseChair>();
	public PlayerController Pilot => Seat?.GetOccupant();

	protected Rigidbody Body { get; private set; }
	protected readonly List<ModelRenderer> HullRenderers = new();

	// ---- Cloak (Jumper, Tel'tak: the "cloaking" entity they spawn) -------------------------------

	/// <summary>Toggles the cloak, for ships that call <see cref="ToggleCloak"/> from their keys.</summary>
	[Property, ClientEditable, Group( "Input" )] public ClientInput Cloak { get; set; } = new() { Action = "Walk" };
	[Sync( SyncFlags.FromHost )] public bool Cloaked { get; private set; }
	TimeSince _sinceCloak = 10;

	/// <summary>Host. CAP waits 2 s between toggles and plays the jumper's cloak sounds.</summary>
	public void ToggleCloak()
	{
		if ( _sinceCloak < 2f || ShipShield is { Active: true } ) return; // sv_toggles: no cloak with the shield up
		_sinceCloak = 0;
		Cloaked = !Cloaked;
		CapFx.BroadcastSound( Cloaked ? "jumper/puddlejumpercloak2.wav" : "jumper/jumperuncloak.mp3", WorldPosition, 1f, Game.Random.Float( 0.8f, 1f ) );
	}

	// ---- Ship shield (ship_shield_generator: SpawnShieldGen / ToggleShield) -------------------------

	/// <summary>The ship's own shield generator: a "shield" child carrying a <see cref="CapShield"/>, or null.</summary>
	public CapShield ShipShield => GameObject.Children.FirstOrDefault( c => c.Name == "shield" )?.Components.Get<CapShield>();
	public bool HasShield => ShipShield.IsValid();
	TimeSince _sinceShield = 10;

	/// <summary>Host. On/off, 1 s apart, not while cloaked, and offline once the hull is badly damaged (shuttle: 150 of 2000).</summary>
	public void ToggleShield()
	{
		if ( ShipShield is not { } s || _sinceShield < 1f || Cloaked ) return;
		if ( !s.Active && MaxHealth > 0 && Health <= MaxHealth * 0.075f ) return;
		_sinceShield = 0;
		s.SetActive( !s.Active );
	}

	// ---- Health (EntHealth, OnTakeDamage, PhysicsCollide, Bang) --------------------------------------

	/// <summary>CAP's ENT.EntHealth; 0: it can't be destroyed.</summary>
	protected float MaxHealth;
	/// <summary>The Jumper takes a tenth of the damage (sv_damage.lua).</summary>
	protected float DamageScale = 1f;
	[Sync( SyncFlags.FromHost )] public float Health { get; private set; }
	float _lastSpeed;
	TimeSince _sinceCrash;
	bool _dead;

	/// <summary>Host. Takes <paramref name="amount"/> off the hull; at zero the ship blows up. False if it can't be hurt.</summary>
	public bool TakeHit( float amount, GameObject attacker )
	{
		if ( !Networking.IsHost || MaxHealth <= 0 || _dead ) return false;
		if ( amount <= 0 ) return true;
		// The hull only takes damage while the shield is down (sg_vehicle_shuttle OnTakeDamage); the shield takes the hit
		if ( ShipShield is { Up: true } shield ) { shield.HitFrom( amount * DamageScale, attacker.IsValid() ? attacker.WorldPosition : WorldPosition + Vector3.Up * 500 ); return true; }
		Health = MathF.Max( 0, Health - amount * DamageScale );
		if ( Health <= 0 ) Bang( attacker );
		return true;
	}

	/// <summary>Host. Gives back up to <paramref name="amount"/> health (the ship hangar's repair).</summary>
	public void Repair( float amount )
	{
		if ( Networking.IsHost && MaxHealth > 0 && !_dead ) Health = MathF.Min( MaxHealth, Health + amount );
	}

	// WeltEnSTurm's PhysicsCollide: speed² · mass (world: 1000) / 9e6, at most every 0.5 s.
	// ponytail: the speed lost in one tick stands in for the collision speed, and the other mass is always taken
	// as 1000 (a collision listener would know it, but scripts can't implement one on this base class).
	void CheckCrash()
	{
		var speed = Body.Velocity.Length;
		var lost = _lastSpeed - speed;
		_lastSpeed = speed;
		if ( MaxHealth <= 0 || lost < 400f || _sinceCrash < 0.5f ) return;
		_sinceCrash = 0;
		TakeHit( lost * lost * 1000f / 9000000f, null );
	}

	// The pilot's readout, bottom centre: hull, speed and the modes. CAP's vgui HUD was per ship art; this is one
	// plain panel for all of them. Scripts can't use Painter: DebugOverlay text, like CapWeapon's HUD.
	TimeSince _sinceBoarded;
	bool _hudShown;

	/// <summary>Ships with a cloak (Jumper, Tel'tak) list its key.</summary>
	protected virtual bool HasCloak => false;

	public string KeyName( ClientInput ci ) => ci.HasKey ? ci.Key.ToUpperInvariant() : Input.GetButtonOrigin( ci.Action )?.ToUpperInvariant() ?? ci.Action;

	/// <summary>The ship's own keys for the key list, as "KEY   what it does".</summary>
	public virtual void ShipKeys( List<string> lines ) { }

	public string KeyLine( ClientInput key, string what ) => $"{KeyName( key )}   {what}";

	/// <summary>CAP's key list (stargate/client/ship_settings.lua): shown for 10 s after boarding, then while Score (Tab)
	/// is held. Each key can be rebound in the inspect menu (hold C).</summary>
	void DrawKeys()
	{
		var lines = new List<string>
		{
			$"{KeyName( Forward )} {KeyName( Left )} {KeyName( Back )} {KeyName( Right )}   fly",
			$"{KeyName( Up )} / {KeyName( Down )}   up / down     {KeyName( Boost )}   boost",
		};
		if ( GunMounts.Count > 0 ) lines.Add( $"{KeyName( Shoot )}   fire" );
		if ( CanRoll ) lines.Add( $"{KeyName( RollLeft )} / {KeyName( RollRight )}   roll     {KeyName( RollReset )}   level out" );
		lines.Add( $"{KeyName( Land )}   landing mode" );
		if ( HasCloak ) lines.Add( $"{KeyName( Cloak )}   cloak" );
		if ( HasShield ) lines.Add( $"{KeyName( ShieldKey )}   shield" );
		ShipKeys( lines );
		if ( MaxHealth > 0 ) lines.Add( $"{KeyName( SelfDestruct )}   self-destruct (hold 2 s)" );
		lines.Add( $"{Input.GetButtonOrigin( "use" )?.ToUpperInvariant()}   get out" );
		var at = new Vector2( 24f, Screen.Height * 0.3f );
		DebugOverlay.ScreenText( at, "KEYS  (hold " + Input.GetButtonOrigin( "Score" )?.ToUpperInvariant() + ")", 15f, TextFlag.LeftTop | TextFlag.SingleLine, new Color( 0.6f, 0.85f, 1f ) );
		for ( var i = 0; i < lines.Count; i++ )
			DebugOverlay.ScreenText( at + new Vector2( 0, 22f + i * 19f ), lines[i], 14f, TextFlag.LeftTop | TextFlag.SingleLine, Color.White.WithAlpha( 0.9f ) );
	}

	void DrawShipHud()
	{
		if ( !_hudShown ) { _hudShown = true; _sinceBoarded = 0; }
		if ( _sinceBoarded < 10f || Input.Down( "Score" ) ) DrawKeys();
		var at = new Vector2( Screen.Width * 0.5f, Screen.Height * 0.72f );
		if ( MaxHealth > 0 )
		{
			var frac = Math.Clamp( Health / MaxHealth, 0f, 1f );
			var bars = (int)MathF.Round( frac * 20 );
			var color = frac > 0.5f ? Color.Lerp( Color.Yellow, Color.Green, (frac - 0.5f) * 2 ) : Color.Lerp( Color.Red, Color.Yellow, frac * 2 );
			DebugOverlay.ScreenText( at, $"HULL  {new string( '█', bars )}{new string( '░', 20 - bars )}  {frac * 100:0}%", 18f, TextFlag.CenterTop | TextFlag.SingleLine, color );
		}
		_hudBoom = SelfDestruct.Down() ? _hudBoom + Time.Delta : 0f;
		if ( _hudBoom > 0f && MaxHealth > 0 )
			DebugOverlay.ScreenText( at - new Vector2( 0, 30f ), $"SELF-DESTRUCT  {MathF.Max( 0, 2f - _hudBoom ):0.0}", 20f, TextFlag.CenterTop | TextFlag.SingleLine, Color.Red );
		var kmh = Body.IsValid() ? Body.Velocity.Length * 0.09144f : 0f; // in/s to km/h
		var modes = (Cloaked ? "  ·  CLOAKED" : "") + (LandingMode ? "  ·  LANDING" : "")
			+ (ShipShield is { } sh ? sh.Up ? $"  ·  SHIELD {sh.Strength:0}%" : sh.Active ? "  ·  SHIELD DEPLETED" : "" : "");
		DebugOverlay.ScreenText( at + new Vector2( 0, 26f ), $"{kmh:0} km/h{modes}", 16f, TextFlag.CenterTop | TextFlag.SingleLine, Color.White.WithAlpha( 0.85f ) );
	}

	/// <summary>Bang: the explosion sound and blast, the pilot thrown out, the ship gone. Host.</summary>
	public void Bang( GameObject attacker )
	{
		if ( _dead ) return;
		_dead = true;
		var pos = WorldPosition;
		CapFx.BroadcastSound( "jumper/jumperexplosion.mp3", pos, 1f, 1f );
		CapFx.BroadcastShake( pos, 4f, 1.5f, 2500f );
		var pilot = Pilot;
		if ( pilot.IsValid() ) Seat.Eject( pilot );
		CapCombat.Blast( pos, 300f, 100f, attacker, GameObject );
		GameObject.Destroy();
	}

	// ---- Engine sound (sg_vehicle_base.lua cl Think: loops while flown, pitch 60 + speed/25 in 75..100) ------

	/// <summary>The ship's engine loop (sounds/...), set in its constructor; none when empty.</summary>
	protected string EngineSound;
	SoundHandle _engine;

	protected override void OnUpdate()
	{
		if ( Pilot is { IsProxy: false } && Scene.Camera.IsValid() ) DrawShipHud();
		else _hudShown = false;
		if ( string.IsNullOrEmpty( EngineSound ) ) return;
		var flying = Pilot.IsValid() && !Cloaked;
		if ( flying && (!_engine.IsValid() || !_engine.IsPlaying) )
			_engine = Sound.PlayFile( SoundFile.Load( "sounds/" + EngineSound[..EngineSound.LastIndexOf( '.' )] + ".vsnd" ), 0.8f, 0.75f );
		else if ( !flying && _engine.IsValid() && _engine.IsPlaying ) _engine.Stop( 1f );
		if ( !_engine.IsValid() ) return;
		_engine.Position = WorldPosition;
		var speed = Body.IsValid() ? Body.Velocity.Length : 0f;
		_engine.Pitch = Math.Clamp( 60f + speed / 25f, 75f, 100f ) / 100f;
	}

	protected override void OnDestroy()
	{
		if ( _engine.IsValid() ) _engine.Stop( 0f );
	}

	/// <summary>Cloaked: gone for everyone but the pilot, who sees it faded. Call from OnUpdate.</summary>
	protected void ShowCloak()
	{
		var pilotHere = Pilot is { IsProxy: false };
		foreach ( var mr in HullRenderers )
		{
			if ( !mr.IsValid() ) continue;
			mr.Enabled = !Cloaked || pilotHere;
			mr.Tint = HullTint.WithAlpha( Cloaked ? 0.3f : 1f );
		}
	}

	// host
	class Keys { public bool Fwd, Back, Left, Right, Up, Down, Boost; } // scripts can't declare structs
	Keys _keys = new();
	Angles _aim;          // where the pilot looks, world space
	float _fwd, _right, _up, _roll;
	Vector3 _hoverPos, _lastPos;
	Rotation _lastRot;

	// pilot's machine
	bool _cameraActive;
	Angles _localAim;
	int _seenJumps;
	RealTimeSince _sinceAimSent;

	protected override void OnStart()
	{
		if ( Networking.IsHost ) Health = MaxHealth;
		Body = GetComponent<Rigidbody>();
		_hoverPos = _lastPos = WorldPosition;
		_lastRot = WorldRotation;
		if ( PlaceholderHull ) BuildPlaceholderHull();
		else HullRenderers.AddRange( GameObject.Children.Where( c => c.Name == "model" ).SelectMany( c => c.Components.GetAll<ModelRenderer>( FindMode.EverythingInSelfAndDescendants ) ) );
	}

	// Placeholder geometry (dev box per collider), for a prefab without CAP's model (tools/attach_models.py).
	void BuildPlaceholderHull()
	{
		var box = Model.Load( "models/dev/box.vmdl" );
		foreach ( var col in GetComponents<BoxCollider>() )
		{
			if ( col.IsTrigger ) continue;
			var go = new GameObject( GameObject, true, "hull" );
			go.NetworkMode = NetworkMode.Never;
			go.LocalPosition = col.Center;
			go.LocalScale = col.Scale / box.Bounds.Size;
			var mr = go.Components.Create<ModelRenderer>();
			mr.Model = box;
			mr.Tint = HullColor;
			HullRenderers.Add( mr );
		}
	}

	protected virtual Color HullColor => new( 0.55f, 0.55f, 0.6f );

	/// <summary>Tint for the hull renderers: the placeholder colour, or none on CAP's model.</summary>
	protected Color HullTint => PlaceholderHull ? HullColor : Color.White;

	// ---- Input (host, from the seat's ControlSystem) ----------------------------------------------

	/// <summary>Only the pilot flies it, not someone in a chair welded inside.</summary>
	bool IPlayerControllable.CanControl( Player player ) => player.Controller == Pilot;

	void IPlayerControllable.OnControl()
	{
		_keys = new Keys
		{
			Fwd = Forward.Down(), Back = Back.Down(), Left = Left.Down(), Right = Right.Down(),
			Up = Up.Down(), Down = Down.Down(), Boost = Boost.Down(),
		};

		if ( !Pilot.IsValid() ) return; // the last "nothing held" call after the pilot leaves

		if ( CanRoll && !LandingMode )
		{
			if ( RollLeft.Pressed() ) _roll -= 15;
			if ( RollRight.Pressed() ) _roll += 15;
			if ( RollReset.Pressed() ) _roll = 0;
		}
		if ( Land.Pressed() ) LandingMode = !LandingMode;
		if ( ShieldKey.Pressed() ) ToggleShield();
		_boomHeld = SelfDestruct.Down() ? _boomHeld + Time.Delta : 0f;
		if ( _boomHeld >= 2f && MaxHealth > 0 ) { Bang( Pilot.GameObject ); return; }
		if ( GunMounts.Count > 0 && Shoot.Down() && _sinceShot > GunDelay ) FireGuns();

		OnPilotControl();
	}

	TimeSince _sinceShot;
	int _nextGun;
	float _boomHeld, _hudBoom;

	/// <summary>Where the pilot aims: the first thing along their aim from the ship. Host.</summary>
	protected Vector3 AimPoint()
	{
		var from = WorldPosition;
		return Scene.Trace.Ray( from, from + _aim.ToRotation().Forward * 30000f ).IgnoreGameObjectHierarchy( GameObject )
			.WithoutTags( "trigger", "projectile" ).Run().EndPosition;
	}

	/// <summary>Fire the guns once at the pilot's aim (public for Wire and tests). Host.</summary>
	public void FireGuns()
	{
		_sinceShot = 0;
		var target = AimPoint();
		var count = GunsAlternate ? 1 : GunMounts.Count;
		for ( var i = 0; i < count; i++ )
		{
			var mount = WorldTransform.PointToWorld( GunMounts[_nextGun++ % GunMounts.Count] );
			EnergyPulse.Fire( Scene, mount, target - mount, GameObject, GunPulseSize, GunSpeed, 10f, GunColor, false );
			CapFx.BroadcastGlow( mount, GunColor, 10f + 3f * GunPulseSize, 0.1f );
		}
		CapFx.BroadcastSound( GunSound, WorldPosition, 1f, Game.Random.Float( 0.9f, 1.1f ) );
	}

	/// <summary>Ship-specific keys, on the host, while someone is flying.</summary>
	protected virtual void OnPilotControl() { }

	/// <summary>The pilot's machine sends where they look. Ignored from anyone else, or from before a gate trip.</summary>
	[Rpc.Host( NetFlags.Unreliable )]
	public void SendAim( Angles aim, int seenJumps )
	{
		if ( Pilot?.Network.Owner != Rpc.Caller || seenJumps != Jumps ) return;
		_aim = aim;
	}

	// ---- Flight (host) ----------------------------------------------------------------------------

	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost || !Body.IsValid() ) return;

		DetectGateTravel();
		CheckCrash();

		var flying = Pilot.IsValid();
		if ( flying != InFlight )
		{
			InFlight = flying;
			_fwd = _right = _up = 0;
			LandingMode = false;
			if ( flying ) { _aim = WorldRotation.Angles().WithRoll( 0 ); _roll = 0; }
			else _hoverPos = WorldPosition;
			OnFlightChanged( flying );
		}

		var dt = Time.Delta;
		if ( flying ) Fly( dt );
		else if ( HoverAlways ) Park( dt );
		else Body.Gravity = true;
	}

	protected virtual void OnFlightChanged( bool flying ) { }

	void Fly( float dt )
	{
		var fwdTarget = _keys.Fwd ? (_keys.Boost ? BoostSpeed : ForwardSpeed) : _keys.Back ? BackwardSpeed : 0;
		_fwd = _fwd.Approach( fwdTarget, ForwardAccel * dt );
		_right = _right.Approach( StrafeSpeed * ((_keys.Right ? 1 : 0) - (_keys.Left ? 1 : 0)), StrafeAccel * dt );
		_up = _up.Approach( ClimbSpeed * ((_keys.Up ? 1 : 0) - (_keys.Down ? 1 : 0)), ClimbAccel * dt );

		// A plane below flying speed just falls (CAP: "with these you float and won't move").
		if ( !Hover && MathF.Abs( _fwd ) < 200 )
		{
			Body.Gravity = true;
			return;
		}

		Body.Gravity = false;
		var fwd = WorldRotation.Forward;
		var right = fwd.Cross( Vector3.Up );
		right = right.Length < 0.01f ? WorldRotation.Right : right.Normal;
		var velocity = fwd * _fwd + right * _right + Vector3.Up * _up;
		Body.Velocity = Body.Velocity.LerpTo( velocity, Ease( 10f, dt ) );

		Angles target;
		if ( LandingMode )
		{
			target = new Angles( 0, WorldRotation.Yaw(), _roll );
		}
		else
		{
			// Bank into turns, more the faster we go (aVoN).
			var localAim = WorldRotation.Inverse * _aim.ToRotation().Forward;
			var bank = MathX.RadianToDegree( MathF.Asin( localAim.y.Clamp( -1, 1 ) ) ).Clamp( -MaxBank, MaxBank );
			var mul = (Body.Velocity.Length / BankSpeed).Clamp( 0, 1 );
			target = _aim.WithRoll( _roll - bank * mul );
		}
		TurnTo( target.ToRotation(), TurnRate );
	}

	void Park( float dt )
	{
		Body.Gravity = false;
		Body.Velocity = (_hoverPos - WorldPosition) * 2f;
		TurnTo( Rotation.FromYaw( WorldRotation.Yaw() ), 2f );
	}

	/// <summary>Spins the body towards <paramref name="target"/>, closing <paramref name="rate"/> of the gap a second.</summary>
	public void TurnTo( Rotation target, float rate )
	{
		var q = target * WorldRotation.Inverse;
		if ( q.w < 0 ) q = new Rotation( -q.x, -q.y, -q.z, -q.w ); // shortest way round
		var axis = new Vector3( q.x, q.y, q.z );
		var sin = axis.Length;
		Body.AngularVelocity = sin < 1e-5f ? Vector3.Zero : axis / sin * (2f * MathF.Atan2( sin, q.w ) * rate);
	}

	/// <summary>
	/// A stargate moves and turns the ship in one tick. Turn the pilot's aim with it, so the ship doesn't
	/// U-turn back into the gate (CAP's ENT.FixAngles).
	/// </summary>
	void DetectGateTravel()
	{
		// Faster than any ship in one tick, or turned more than a ship turns in one tick. A false
		// positive is harmless: the aim is turned by the (tiny) rotation of that tick.
		var delta = WorldRotation * _lastRot.Inverse;
		if ( (WorldPosition - _lastPos).Length > 200f || delta.Angle() > 30f )
		{
			_aim = (delta * _aim.ToRotation()).Angles().WithRoll( 0 );
			_hoverPos = WorldPosition;
			JumpRotation = delta;
			Jumps++;
		}
		_lastPos = WorldPosition;
		_lastRot = WorldRotation;
	}

	static float Ease( float rate, float dt ) => 1f - MathF.Exp( -rate * dt );

	// ---- Chase camera (pilot's machine) -----------------------------------------------------------

	// Scripts can't use ICameraModifier/CameraView; the player's post-setup camera event is the script-side hook.
	void Local.IPlayerEvents.OnCameraPostSetup( CameraComponent camera )
	{
		if ( Scene.Camera != camera ) return;

		var pilot = Pilot;
		if ( !pilot.IsValid() || pilot.IsProxy )
		{
			_cameraActive = false;
			return;
		}

		if ( !_cameraActive )
		{
			_cameraActive = true;
			_localAim = WorldRotation.Angles().WithRoll( 0 );
			_seenJumps = Jumps;
		}

		if ( _seenJumps != Jumps )
		{
			_localAim = (JumpRotation * _localAim.ToRotation()).Angles().WithRoll( 0 );
			_seenJumps = Jumps;
		}

		var look = Input.AnalogLook;
		_localAim.yaw += look.yaw;
		_localAim.pitch = (_localAim.pitch + look.pitch).Clamp( -89f, 89f );

		if ( _sinceAimSent > 1f / 30f )
		{
			_sinceAimSent = 0;
			SendAim( _localAim, _seenJumps );
		}

		// CAP: behind the aim and above the ship, looking where we aim.
		var aim = _localAim.ToRotation();
		var pivot = WorldPosition + WorldRotation.Up * CameraHeight;
		var desired = pivot - aim.Forward * CameraDistance;
		var tr = Scene.Trace.Sphere( 8f, pivot, desired ).WithTag( "world" ).IgnoreGameObjectHierarchy( GameObject ).Run();

		camera.WorldPosition = tr.Hit ? tr.EndPosition : desired;
		camera.WorldRotation = aim;
	}
}
