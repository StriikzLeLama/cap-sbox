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
// Self-destruct: hold Slot9 for 2 s (CAP: BOOM). Systems give out as the hull goes (each ship's CanX flags in CAP), the
// pilot dies with the ship and the ship with its pilot, wreckage (GibTable), engine flames, cockpit view ("FPV"), camera
// distance and height on the arrow keys, dialling the nearest gate from the cockpit ("DHD").
// Not ported: prop limits. The F-302, the Jumper and the Daedalus draw CAP's own panels (DrawPanel).
// Bindings are Sandbox ClientInputs, rebindable in the C menu.

/// <summary>
/// A flyable ship: a Rigidbody with a <see cref="BaseChair"/> on the same object. Whoever sits in the
/// chair flies it. Each ship derives from this and sets its numbers in its constructor.
/// The host flies the body. The pilot's machine owns the aim (mouse) and the chase camera, and sends
/// the aim to the host.
/// </summary>
public class CapFlightVehicle : Component, IPlayerControllable, Local.IPlayerEvents, Component.IPressable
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
	/// <summary>The ship shield, for ships with a "shield" child (Jumper: G, shuttle).</summary>
	[Property, ClientEditable, Group( "Input" )] public ClientInput ShieldKey { get; set; } = new() { Action = "Slot5" };
	/// <summary>CAP's "BOOM" (BACKSPACE): here held for 2 s so a slip of the finger doesn't blow the ship up.</summary>
	[Property, ClientEditable, Group( "Input" )] public ClientInput SelfDestruct { get; set; } = new() { Action = "Slot9" };
	/// <summary>Chase camera, then the ship's other views (CAP: FPV, 1).</summary>
	[Property, ClientEditable, Group( "Input" )] public ClientInput ViewKey { get; set; } = new() { Action = "Slot1" };
	/// <summary>The dial window of the nearest stargate (CAP: DHD, R on the Jumper and the Dart).</summary>
	[Property, ClientEditable, Group( "Input" )] public ClientInput DialKey { get; set; } = new() { Action = "reload" };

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
	/// <summary>The engines: 0 idle, 1 forward, 2 boosting. What the flames show.</summary>
	[Sync( SyncFlags.FromHost )] public int Thrust { get; private set; }
	/// <summary>Counts the times the ship turned the pilot's view itself (a trip through a gate, the end of an
	/// autopilot); <see cref="JumpAim"/> is where they look from then on.</summary>
	[Sync( SyncFlags.FromHost )] public int Jumps { get; private set; }
	[Sync( SyncFlags.FromHost )] public Angles JumpAim { get; private set; }

	/// <summary>The pilot's chair: on the ship itself, or on a "pilot" child where only the cockpit takes you in (Tel'tak).</summary>
	public BaseChair Seat
	{
		get
		{
			if ( !_seat.IsValid() ) _seat = GameObject.Children.FirstOrDefault( c => c.Name == "pilot" )?.GetComponent<BaseChair>() ?? GetComponent<BaseChair>();
			return _seat;
		}
	}
	BaseChair _seat;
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
		if ( !Cloaked && Failing( CloakFailsAt ) ) return;
		SetCloak( !Cloaked );
	}

	TimeSince _sinceHidden;

	/// <summary>Host: NPCs don't see who is aboard a cloaked ship, seated or on their feet (puddle_jumper Think: SetNoTarget).</summary>
	void HideCrew()
	{
		_sinceHidden = 0;
		foreach ( var player in Scene.GetAllComponents<Player>() )
			if ( IsAboard( player ) ) CapPlayerEffects.Hide( player );
	}

	/// <summary>The room inside a ship with a cloak, in its own frame.</summary>
	protected BBox Cabin;
	bool Holds( Vector3 point ) => Cabin.Contains( WorldTransform.PointToLocal( point ) );

	/// <summary>Flying it, in one of its seats or on their feet inside.</summary>
	public bool IsAboard( Player player ) => player.Controller == Pilot || PassengerSeats.Any( s => s.GetOccupant() == player.Controller ) || Holds( player.WorldPosition + Vector3.Up * 36f );

	void SetCloak( bool on )
	{
		_sinceCloak = 0;
		Cloaked = on;
		CapFx.BroadcastSound( Cloaked ? "jumper/puddlejumpercloak2.wav" : "jumper/jumperuncloak.mp3", WorldPosition, 1f, Game.Random.Float( 0.8f, 1f ) );
	}

	// ---- Ship shield (ship_shield_generator: SpawnShieldGen / ToggleShield) -------------------------

	/// <summary>The ship's own shield generator: a "shield" child carrying a <see cref="CapShield"/>, or null.</summary>
	public CapShield ShipShield => GameObject.Children.FirstOrDefault( c => c.Name == "shield" )?.Components.Get<CapShield>();
	public bool HasShield => ShipShield.IsValid();
	TimeSince _sinceShield = 10;

	/// <summary>Host. On/off, 1 s apart, not while cloaked, and offline once the hull is badly damaged.</summary>
	public void ToggleShield()
	{
		if ( ShipShield is not { } s || _sinceShield < 1f || Cloaked ) return;
		if ( !s.Active && Failing( ShieldFailsAt ) ) return;
		_sinceShield = 0;
		s.SetActive( !s.Active );
	}

	// ---- Health (EntHealth, OnTakeDamage, PhysicsCollide, Bang) --------------------------------------

	/// <summary>CAP's ENT.EntHealth; 0: it can't be destroyed.</summary>
	protected float MaxHealth;
	/// <summary>The Jumper takes a tenth of the damage (sv_damage.lua).</summary>
	protected float DamageScale = 1f;
	[Sync( SyncFlags.FromHost )] public float Health { get; private set; }

	/// <summary>The hull at which a system gives out (CanShoot, CanCloak, Engine... in CAP's OnTakeDamage); 0: never.</summary>
	protected float WeaponsFailAt, CloakFailsAt, ShieldFailsAt, EngineFailsAt;
	/// <summary>Forward speed left once the engine is gone.</summary>
	protected float LimpSpeed;
	/// <summary>A hit harder than this in flight knocks the ship off its line for a moment (Jumper: 50); 0: too big for that.</summary>
	protected float JoltOver = 50f;
	/// <summary>The ship blows up when its pilot is killed (every CAP ship but the Jumper and the Daedalus).</summary>
	protected bool DiesWithPilot = true;
	/// <summary>Everyone this close to the exploding ship dies (Jumper: 500), not only its pilot.</summary>
	protected float KillRadius;
	/// <summary>The wreckage thrown out by the explosion (CAP's GibTable), model paths.</summary>
	protected readonly List<string> Wreckage = new();
	float _jolt;

	public bool Failing( float at ) => at > 0 && Health <= at;
	public bool WeaponsOut => Failing( WeaponsFailAt );
	public bool EngineOut => Failing( EngineFailsAt );

	float _lastSpeed;
	TimeSince _sinceCrash;
	bool _dead;

	/// <summary>Host. Takes <paramref name="amount"/> off the hull; at zero the ship blows up. False if it can't be hurt.</summary>
	public bool TakeHit( float amount, GameObject attacker )
	{
		if ( !Networking.IsHost || MaxHealth <= 0 || _dead ) return false;
		if ( amount <= 0 ) return true;
		if ( InFlight && JoltOver > 0 && amount > JoltOver ) _jolt = 1f;
		// The hull only takes damage while the shield is down (sg_vehicle_shuttle OnTakeDamage); the shield takes the hit
		if ( ShipShield is { Up: true } shield ) { shield.HitFrom( amount * DamageScale, attacker.IsValid() ? attacker.WorldPosition : WorldPosition + Vector3.Up * 500 ); return true; }
		Health = MathF.Max( 0, Health - amount * DamageScale );
		if ( Cloaked && Failing( CloakFailsAt ) ) SetCloak( false );
		if ( ShipShield is { Active: true } s && Failing( ShieldFailsAt ) ) s.SetActive( false );
		if ( Health <= 0 ) Bang( attacker );
		return true;
	}

	/// <summary>Host. Gives back up to <paramref name="amount"/> health (the ship hangar's repair).</summary>
	public void Repair( float amount )
	{
		if ( Networking.IsHost && MaxHealth > 0 && !_dead ) Health = MathF.Min( MaxHealth, Health + amount );
	}

	// WeltEnSTurm's PhysicsCollide: speed² · mass (world: 1000) / 9e6, at most every 0.5 s.
	// ponytail: the speed lost to the physics step stands in for the collision speed, and the other mass is always taken
	// as 1000 (a collision listener would know it, but scripts can't implement one on this base class).
	void CheckCrash()
	{
		var lost = _lastSpeed - Body.Velocity.Length; // against the speed we left it at: braking is no crash
		if ( MaxHealth <= 0 || lost < 400f || _sinceCrash < 0.5f ) return;
		_sinceCrash = 0;
		TakeHit( lost * lost * 1000f / 9000000f, null );
	}

	// The pilot's readout, bottom centre: hull, speed and the modes, or CAP's own panel for the ships that have one.
	// Scripts can't use Painter: DebugOverlay text and textures, like CapWeapon's HUD.
	TimeSince _sinceBoarded;
	bool _hudShown, _keysKept;

	/// <summary>Ships with a cloak (Jumper, Tel'tak) list its key.</summary>
	protected virtual bool HasCloak => false;

	public string KeyName( ClientInput key ) => CapKeysTool.NameOf( key );

	/// <summary>The ship's own keys for the key list, as "KEY   what it does".</summary>
	public virtual void ShipKeys( List<string> lines ) { }

	/// <summary>The ship's own lines for the pilot's readout (charges, cooldowns...).</summary>
	public virtual void ShipStatus( List<string> lines ) { }

	public string KeyLine( ClientInput key, string what ) => $"{KeyName( key )}   {what}";

	/// <summary>Keeps the key list on screen, or puts it away.</summary>
	[Property, ClientEditable, Group( "Input" )] public ClientInput KeysKey { get; set; } = new() { Key = "H" };

	/// <summary>CAP's key list (stargate/client/ship_settings.lua): shown for a while after boarding, then while Score
	/// (Tab) is held, or all the time (the Stargate Keys tool). Each key can be rebound there, or for this ship only in
	/// the inspect menu (hold C).</summary>
	void DrawKeys()
	{
		var lines = new List<string>
		{
			$"{KeyName( Forward )} {KeyName( Left )} {KeyName( Back )} {KeyName( Right )}   fly",
			ClimbSpeed > 0 ? $"{KeyName( Up )} / {KeyName( Down )}   up / down     {KeyName( Boost )}   boost" : $"{KeyName( Boost )}   boost",
		};
		if ( GunMounts.Count > 0 ) lines.Add( $"{KeyName( Shoot )}   fire" );
		if ( CanRoll ) lines.Add( $"{KeyName( RollLeft )} / {KeyName( RollRight )}   roll     {KeyName( RollReset )}   level out" );
		if ( CanLand ) lines.Add( $"{KeyName( Land )}   landing mode" );
		if ( HasCloak ) lines.Add( $"{KeyName( Cloak )}   cloak" );
		if ( HasShield ) lines.Add( $"{KeyName( ShieldKey )}   shield" );
		if ( CanDial ) lines.Add( $"{KeyName( DialKey )}   dial the nearest stargate" );
		ShipKeys( lines );
		lines.Add( $"{KeyName( ViewKey )}   view     arrow keys   camera" );
		if ( MaxHealth > 0 ) lines.Add( $"{KeyName( SelfDestruct )}   self-destruct (hold 2 s)" );
		lines.Add( $"{Input.GetButtonOrigin( "use" )?.ToUpperInvariant()}   get out" );
		var u = CapKeysTool.Unit();
		var at = new Vector2( 24f * u, Screen.Height * 0.3f );
		var title = _keysKept ? $"KEYS   ({KeyName( KeysKey )}: hide)" : $"KEYS   ({KeyName( KeysKey )}: keep on screen, hold {Input.GetButtonOrigin( "Score" )?.ToUpperInvariant()}: show)";
		DebugOverlay.ScreenText( at, title, 20f * u, TextFlag.LeftTop | TextFlag.SingleLine, new Color( 0.6f, 0.85f, 1f ) );
		for ( var i = 0; i < lines.Count; i++ )
			DebugOverlay.ScreenText( at + new Vector2( 0, (30f + i * 26f) * u ), lines[i], 19f * u, TextFlag.LeftTop | TextFlag.SingleLine, Color.White );
	}

	void DrawShipHud()
	{
		if ( !_hudShown )
		{
			_hudShown = true;
			_sinceBoarded = 0;
			var mine = CapKeysTool.Mine( Scene );
			_keysKept = mine is not null && mine.KeepKeys;
			if ( mine?.Changed() is { Length: > 0 } keys ) UseKeys( keys );
		}
		if ( KeysKey.LocalPressed() )
		{
			CapKeysTool.Keep( Scene, _keysKept = !_keysKept );
			if ( !_keysKept ) _sinceBoarded = CapKeysTool.Seconds; // put away at once
		}
		if ( _keysKept || _sinceBoarded < CapKeysTool.Seconds || Input.Down( "Score" ) ) DrawKeys();
		PilotKeys();
		DrawAim();
		var panel = DrawPanel();
		var lines = new List<string>();
		if ( panel <= 0f )
		{
			if ( WeaponsOut ) lines.Add( "WEAPONS OFFLINE" );
			if ( EngineOut ) lines.Add( "ENGINE FAILURE" );
			if ( HasCloak && Failing( CloakFailsAt ) ) lines.Add( "CLOAK OFFLINE" );
			if ( HasShield && Failing( ShieldFailsAt ) ) lines.Add( "SHIELD OFFLINE" );
		}
		var red = lines.Count;
		ShipStatus( lines );
		var at = new Vector2( Screen.Width * 0.5f, panel > 0f ? panel - 56f - 20f * lines.Count : Screen.Height * 0.72f );
		if ( MaxHealth > 0 && panel <= 0f )
		{
			var frac = Math.Clamp( Health / MaxHealth, 0f, 1f );
			var bars = (int)MathF.Round( frac * 20 );
			var color = frac > 0.5f ? Color.Lerp( Color.Yellow, Color.Green, (frac - 0.5f) * 2 ) : Color.Lerp( Color.Red, Color.Yellow, frac * 2 );
			DebugOverlay.ScreenText( at, $"HULL  {new string( '█', bars )}{new string( '░', 20 - bars )}  {frac * 100:0}%", 18f, TextFlag.CenterTop | TextFlag.SingleLine, color );
		}
		_hudBoom = SelfDestruct.LocalDown() ? _hudBoom + Time.Delta : 0f;
		if ( _hudBoom > 0f && MaxHealth > 0 )
			DebugOverlay.ScreenText( at - new Vector2( 0, 30f ), $"SELF-DESTRUCT  {MathF.Max( 0, 2f - _hudBoom ):0.0}", 20f, TextFlag.CenterTop | TextFlag.SingleLine, Color.Red );
		var kmh = Body.IsValid() ? Body.Velocity.Length * 0.09144f : 0f; // in/s to km/h
		var modes = (Cloaked ? "  ·  CLOAKED" : "") + (LandingMode ? "  ·  LANDING" : "")
			+ (ShipShield is { } sh ? sh.Up ? $"  ·  SHIELD {sh.Strength:0}%" : sh.Active ? "  ·  SHIELD DEPLETED" : "" : "");
		DebugOverlay.ScreenText( at + new Vector2( 0, 26f ), $"{kmh:0} km/h{modes}", 16f, TextFlag.CenterTop | TextFlag.SingleLine, Color.White.WithAlpha( 0.85f ) );
		for ( var i = 0; i < lines.Count; i++ )
			DebugOverlay.ScreenText( at + new Vector2( 0, 50f + i * 20f ), lines[i], 15f, TextFlag.CenterTop | TextFlag.SingleLine, i < red ? Color.Red : new Color( 0.6f, 0.85f, 1f ) );
	}

	/// <summary>CAP's own instrument panel, for the ships that have one, instead of the hull bar. Returns the height on
	/// screen the plain lines end at, above it; 0: the ship has none.</summary>
	protected virtual float DrawPanel() => 0f;

	protected static readonly Color PanelGood = new( 0.1f, 1f, 0.1f ), PanelBad = new( 1f, 0.15f, 0.1f );

	/// <summary>One of CAP's textures of materials/vgui/hud, on the pilot's screen.</summary>
	public void PanelArt( string name, Rect at, float alpha = 1f ) =>
		CapFx.Picture( this, $"materials/vgui/hud/{name}.png", at, Color.White.WithAlpha( alpha ) );

	public void PanelText( float x, float y, string text, float size, Color color ) =>
		DebugOverlay.ScreenText( new Vector2( x, y ), text, size, TextFlag.CenterTop | TextFlag.SingleLine, color );

	/// <summary>The keys the pilot's own machine answers: views, camera distance, the dial window.</summary>
	void PilotKeys()
	{
		if ( ViewKey.LocalPressed() ) _view = (_view + 1) % (Views + 1);
		if ( CanDial && DialKey.LocalPressed() ) OpenDial();
		// CAP's arrow keys: 5 units a tick, further for the big ships
		var step = CameraDefault * 0.5f * Time.Delta;
		CameraDistance = (CameraDistance + step * ((Input.Keyboard.Down( "DOWNARROW" ) ? 1 : 0) - (Input.Keyboard.Down( "UPARROW" ) ? 1 : 0))).Clamp( CameraDefault * 0.4f, CameraDefault * 3f );
		CameraHeight = (CameraHeight + step * ((Input.Keyboard.Down( "LEFTARROW" ) ? 1 : 0) - (Input.Keyboard.Down( "RIGHTARROW" ) ? 1 : 0))).Clamp( -CameraDefault, CameraDefault );
	}

	/// <summary>Ships that go through stargates open the dial window of the nearest one, up to 5000 units away.</summary>
	protected virtual bool CanDial => true;

	/// <summary>Opens the dial window of the nearest gate within 5000 units (never a supergate) on this machine.</summary>
	public void OpenDial()
	{
		var gate = CapStargate.FindAll( Scene ).Where( g => g.Type != CapGateType.Supergate && g.WorldCenter.Distance( WorldPosition ) < 5000f )
			.OrderBy( g => g.WorldCenter.DistanceSquared( WorldPosition ) ).FirstOrDefault();
		if ( gate.IsValid() ) CapDialMenu.Open( gate, GameObject );
	}

	// Where the guns will hit: CAP had no marker, but its guns fired along the nose; ours go to the aim.
	void DrawAim()
	{
		if ( GunMounts.Count == 0 && !AimMarker ) return;
		var at = Scene.Camera.PointToScreenPixels( AimAt( _localAim.ToRotation() ), out var behind );
		if ( !behind ) DebugOverlay.ScreenText( at, "+", 26f, TextFlag.Center | TextFlag.SingleLine, WeaponsOut ? Color.Red : Color.White.WithAlpha( 0.8f ) );
	}

	/// <summary>Shows the aim marker on ships whose weapons aren't <see cref="GunMounts"/>.</summary>
	protected virtual bool AimMarker => false;

	/// <summary>Bang: the explosion sound and blast, the wreckage, the pilot killed, the ship gone. Host.</summary>
	public void Bang( GameObject attacker )
	{
		if ( _dead || !Networking.IsHost ) return;
		_dead = true;
		var pos = WorldPosition;
		CapFx.BroadcastSound( "jumper/jumperexplosion.mp3", pos, 1f, 1f );
		CapFx.BroadcastShake( pos, 4f, 1.5f, 2500f );
		CapFx.BroadcastDirtyBlast( pos );
		var pilot = CapCombat.PlayerOf( Pilot?.GameObject );
		if ( pilot.IsValid() ) Seat.Eject( Pilot );
		var reach = MathF.Max( 300f, GameObject.GetBounds().Size.Length * 0.5f );
		CapCombat.Blast( pos, reach, 100f, attacker, GameObject );
		foreach ( var p in Scene.GetAllComponents<Player>().ToList() )
		{
			if ( p != pilot && (KillRadius <= 0 || p.WorldPosition.Distance( pos ) > KillRadius) ) continue;
			if ( !CapCombat.IsUntouchable( p ) ) CapCombat.Hurt( p.GameObject, 10000f, attacker.IsValid() && attacker != p.GameObject ? attacker : GameObject, GameObject, p.WorldPosition, pos );
		}
		if ( Wreckage.Count > 0 ) CapShipDebris.Throw( string.Join( "|", Wreckage ), pos, WorldRotation, Body.IsValid() ? Body.Velocity : Vector3.Zero );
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
		DamageSmoke();
		DustUnder();
		HidePilot();
		LightCabin();
		if ( string.IsNullOrEmpty( EngineSound ) ) return;
		var flying = Pilot.IsValid() && !Cloaked;
		if ( flying && (!_engine.IsValid() || !_engine.IsPlaying) )
			_engine = CapFx.Play( EngineSound, WorldPosition, 0.8f, 0.75f );
		else if ( !flying && _engine.IsValid() && _engine.IsPlaying ) _engine.Stop( 1f );
		if ( !_engine.IsValid() ) return;
		_engine.Position = WorldPosition;
		var speed = Body.IsValid() ? Body.Velocity.Length : 0f;
		_engine.Pitch = Math.Clamp( 60f + speed / 25f, 75f, 100f ) / 100f;
	}

	protected override void OnDestroy()
	{
		ShowPilot();
		if ( _engine.IsValid() ) _engine.Stop( 0f );
	}

	/// <summary>A cockpit nobody fits in (gliders, dart): the pilot isn't drawn, as in CAP.</summary>
	protected virtual bool HidesPilot => false;
	readonly List<ModelRenderer> _pilotHidden = new();

	void HidePilot()
	{
		if ( !HidesPilot || !Pilot.IsValid() ) { ShowPilot(); return; }
		foreach ( var r in Pilot.GameObject.GetComponentsInChildren<ModelRenderer>() )
		{
			r.Enabled = false;
			_pilotHidden.Add( r );
		}
	}

	void ShowPilot()
	{
		foreach ( var r in _pilotHidden )
			if ( r.IsValid() ) r.Enabled = true;
		_pilotHidden.Clear();
	}

	/// <summary>A soft lamp in the cabin of the ships one walks into, or null. Local, only seen from close.</summary>
	protected Vector3? CabinLight;
	protected float CabinRadius = 260f, CabinBrightness = 0.9f;
	PointLight _cabin;

	void LightCabin()
	{
		if ( CabinLight is not { } at || !Scene.Camera.IsValid() ) return;
		if ( !_cabin.IsValid() )
		{
			var go = new GameObject( GameObject, true, "cabin_light" ) { NetworkMode = NetworkMode.Never, Flags = GameObjectFlags.NotSaved, LocalPosition = at };
			_cabin = go.Components.Create<PointLight>();
			_cabin.LightColor = new Color( 0.75f, 0.85f, 1f ) * CabinBrightness;
			_cabin.Radius = CabinRadius;
			_cabin.Shadows = false;
		}
		_cabin.Enabled = !Cloaked && Scene.Camera.WorldPosition.Distance( _cabin.WorldPosition ) < 900f;
	}

	/// <summary>Cloaked (CAP's "cloaking" entity): whoever is outside sees neither it nor who and what it carries, whoever is
	/// aboard sees it faded. Before each frame: adds what this machine's player mustn't see to <paramref name="hidden"/>.</summary>
	public void ShowCloak( HashSet<GameObject> hidden )
	{
		var me = Cloaked ? Scene.GetAllComponents<Player>().FirstOrDefault( p => !p.IsProxy ) : null;
		var aboard = me.IsValid() && IsAboard( me );
		Fade( aboard && !CapCloak.Veils( GameObject ) );
		if ( !Cloaked || aboard ) return;
		hidden.Add( GameObject );
		if ( _sinceCargo > 0.3f )
		{
			_sinceCargo = 0;
			_cargo.Clear();
			foreach ( var go in CapCombat.UnitsIn( Scene, WorldTransform.PointToWorld( Cabin.Center ), Cabin.Size.Length * 0.5f ) )
				if ( go != GameObject && CapCloak.Coverable( go ) && Holds( go.GetBounds().Center ) ) _cargo.Add( go );
		}
		foreach ( var go in _cargo ) hidden.Add( go );
	}

	readonly List<GameObject> _cargo = new();
	TimeSince _sinceCargo = 10;
	// What is faded, with its own tint
	readonly Dictionary<ModelRenderer, Color> _faded = new();

	void Fade( bool on )
	{
		if ( on )
		{
			// Its doors, seats, rings and panels too, but not the people in it
			foreach ( var r in Components.GetAll<ModelRenderer>( FindMode.EnabledInSelfAndDescendants ) )
			{
				if ( _faded.ContainsKey( r ) || r.GetComponentInParent<PlayerController>() is not null ) continue;
				_faded[r] = r.Tint;
				r.Tint = r.Tint.WithAlpha( 0.3f );
			}
			return;
		}
		if ( _faded.Count == 0 ) return;
		foreach ( var (r, tint) in _faded ) if ( r.IsValid() ) r.Tint = tint;
		_faded.Clear();
	}

	protected override void OnPreRender() => CapCloak.HideAll( Scene );
	protected override void OnDisabled() => CapCloak.Leave( this );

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
		CapHull.Add( GameObject, d => TakeHit( d.Damage, d.Attacker ) );
		CameraDefault = CameraDistance;
		Body = GetComponent<Rigidbody>();
		foreach ( var spec in Jets )
		{
			var go = new GameObject( GameObject, true, "jet" ) { NetworkMode = NetworkMode.Never, Flags = GameObjectFlags.NotSaved, LocalPosition = spec.At };
			var jet = go.Components.Create<CapEngineJet>();
			jet.Ship = this;
			jet.Spec = spec;
		}
		_hoverPos = _lastPos = WorldPosition;
		_lastRot = WorldRotation;
		if ( PlaceholderHull ) BuildPlaceholderHull();
		else HullRenderers.AddRange( GameObject.Children.Where( c => c.Name == "model" ).SelectMany( c => c.Components.GetAll<ModelRenderer>( FindMode.EverythingInSelfAndDescendants ) ) );
	}

	/// <summary>A part of the ship made on every machine: a converted CAP model at <paramref name="at"/>, animated, cloaked
	/// and tinted with the hull.</summary>
	protected SkinnedModelRenderer AddPart( string name, string model, Vector3 at )
	{
		var go = new GameObject( GameObject, true, name ) { NetworkMode = NetworkMode.Never, Flags = GameObjectFlags.NotSaved, LocalPosition = at, LocalRotation = CapDeviceParts.ModelToSource };
		var r = go.Components.Create<SkinnedModelRenderer>();
		r.UseAnimGraph = false;
		r.Model = Model.Load( model );
		HullRenderers.Add( r );
		return r;
	}

	/// <summary>Plays a sequence of a part once and holds its last frame.</summary>
	public static void PlayOnce( SkinnedModelRenderer r, string sequence, float rate = 1f )
	{
		if ( !r.IsValid() ) return;
		r.Sequence.Looping = false;
		r.Sequence.Name = sequence;
		r.Sequence.Time = 0;
		r.PlaybackRate = rate;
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
			go.Flags |= GameObjectFlags.NotSaved;
			go.LocalPosition = col.Center;
			go.LocalScale = col.Scale / box.Bounds.Size;
			var mr = go.Components.Create<ModelRenderer>();
			mr.Model = box;
			mr.Tint = HullColor;
			HullRenderers.Add( mr );
		}
	}

	protected virtual Color HullColor => new( 0.55f, 0.55f, 0.6f );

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
		if ( Land.Pressed() && CanLand ) LandingMode = !LandingMode;
		if ( ShieldKey.Pressed() ) ToggleShield();
		_boomHeld = SelfDestruct.Down() ? _boomHeld + Time.Delta : 0f;
		if ( _boomHeld >= 2f && MaxHealth > 0 ) { Bang( Pilot.GameObject ); return; }
		if ( GunMounts.Count > 0 && Shoot.Down() && _sinceShot > GunDelay && !WeaponsOut ) FireGuns();

		OnPilotControl();
	}

	// ---- The pilot's own keys (the Stargate Keys tool; CAP: ship_settings.lua) ---------------------

	/// <summary>Goes through the ship's keys by name: each becomes what <paramref name="f"/> gives back.</summary>
	public virtual void EachKey( Func<string, ClientInput, ClientInput> f )
	{
		Forward = f( "Forward", Forward );
		Back = f( "Back", Back );
		Left = f( "Left", Left );
		Right = f( "Right", Right );
		Up = f( "Up", Up );
		Down = f( "Down", Down );
		Boost = f( "Boost", Boost );
		RollLeft = f( "RollLeft", RollLeft );
		RollRight = f( "RollRight", RollRight );
		RollReset = f( "RollReset", RollReset );
		Land = f( "Land", Land );
		Shoot = f( "Shoot", Shoot );
		ShieldKey = f( "ShieldKey", ShieldKey );
		Cloak = f( "Cloak", Cloak );
		ViewKey = f( "ViewKey", ViewKey );
		DialKey = f( "DialKey", DialKey );
		SelfDestruct = f( "SelfDestruct", SelfDestruct );
		KeysKey = f( "KeysKey", KeysKey );
	}

	// Host: the ship's own keys that the pilot's took the place of, and those of the pilot
	string _shipKeys = "", _pilotKeys = "";

	/// <summary>The pilot boards with the keys they changed in the tool: the ship answers to those until they leave.</summary>
	[Rpc.Host]
	public void UseKeys( string keys )
	{
		if ( Pilot?.Network.Owner != Rpc.Caller || keys is null || keys.Length > 4000 ) return;
		GiveKeysBack();
		var theirs = CapKeysTool.Read( keys );
		var own = "";
		EachKey( ( name, key ) => { if ( theirs.ContainsKey( name ) ) own += CapKeysTool.Line( name, key ); return key; } );
		_shipKeys = own;
		_pilotKeys = keys;
		SetKeys( keys );
	}

	// Host. A key changed meanwhile in the inspect menu stays as it is.
	void GiveKeysBack()
	{
		if ( _shipKeys == "" ) return;
		var own = CapKeysTool.Read( _shipKeys );
		var theirs = CapKeysTool.Read( _pilotKeys );
		var back = "";
		EachKey( ( name, key ) =>
		{
			if ( own.ContainsKey( name ) && CapKeysTool.Line( name, key ) == CapKeysTool.Line( name, theirs[name] ) ) back += CapKeysTool.Line( name, own[name] );
			return key;
		} );
		_shipKeys = _pilotKeys = "";
		SetKeys( back );
	}

	[Rpc.Broadcast( NetFlags.HostOnly )]
	public void SetKeys( string keys )
	{
		var set = CapKeysTool.Read( keys );
		EachKey( ( name, key ) => set.TryGetValue( name, out var other ) ? other : key );
	}

	/// <summary>False for ships whose landing key does something else (the Jumper's autopilot).</summary>
	protected virtual bool CanLand => true;

	TimeSince _sinceShot;
	int _nextGun;
	float _boomHeld, _hudBoom;

	/// <summary>Where the pilot aims: the first thing along their aim from the ship. Host.</summary>
	public Vector3 AimPoint() => AimAt( _aim.ToRotation() );

	public Vector3 AimAt( Rotation aim )
	{
		var from = AimFrom;
		return Scene.Trace.Ray( from, from + aim.Forward * 30000f ).IgnoreGameObjectHierarchy( GameObject )
			.WithoutTags( "trigger", "projectile" ).Run().EndPosition;
	}

	/// <summary>Where the aim starts: the ship, or the eye of a view that isn't centred on it.</summary>
	protected virtual Vector3 AimFrom => WorldPosition;

	/// <summary>Host: the guns have just fired; they wait <see cref="GunDelay"/>.</summary>
	protected void GunsFired() => _sinceShot = 0;

	/// <summary>Fire the guns once at the pilot's aim (public for Wire and tests). Host.</summary>
	public virtual void FireGuns()
	{
		_sinceShot = 0;
		var target = AimPoint();
		var count = GunsAlternate ? 1 : GunMounts.Count;
		for ( var i = 0; i < count; i++ )
		{
			var mount = WorldTransform.PointToWorld( GunMounts[_nextGun++ % GunMounts.Count] );
			CapEnergyPulse.Fire( Scene, mount, target - mount, GameObject, GunPulseSize, GunSpeed, 10f, GunColor, false );
			CapFx.BroadcastGlow( mount, GunColor, 10f + 3f * GunPulseSize, 0.1f );
		}
		CapFx.BroadcastSound( GunSound, WorldPosition, 1f, Game.Random.Float( 0.9f, 1.1f ) );
	}

	// ---- Passengers (CAP: SpawnPassengerSeats; Use on a ship with its pilot aboard) -------------------

	/// <summary>The ship's other chairs, the prefab's "seat_1", "seat_2"...</summary>
	public IEnumerable<BaseChair> PassengerSeats => GameObject.Children.Where( c => c.Name.StartsWith( "seat_" ) ).Select( c => c.GetComponent<BaseChair>() ).Where( s => s.IsValid() );

	/// <summary>The chair pressing the hull puts you in: the pilot's when it isn't on the hull itself, then a passenger's.</summary>
	BaseChair FreeSeat => !Seat.IsValid() ? null
		: Seat.IsOccupied ? PassengerSeats.FirstOrDefault( s => !s.IsOccupied )
		: Seat.GameObject != GameObject && !CockpitOnly ? Seat : null;

	/// <summary>The hull can't be pressed to fly the ship, only the pilot's chair (Tel'tak: one walks in).</summary>
	protected virtual bool CockpitOnly => false;

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) =>
		FreeSeat is not { } seat || e.Source?.GameObject.GetComponentInParent<BaseChair>( true ) is not null ? null : new IPressable.Tooltip( seat == Seat ? "Fly it" : "Get in", seat == Seat ? "flight" : "airline_seat_recline_normal", seat == Seat ? "" : "Passenger" );
	// Nobody already sitting down: the pilot's own E gets them out
	bool IPressable.CanPress( IPressable.Event e ) => FreeSeat is not null && e.Source?.GameObject.GetComponentInParent<BaseChair>( true ) is null;
	bool IPressable.Press( IPressable.Event e )
	{
		var player = e.Source?.GameObject?.Root.Components.Get<PlayerController>( FindMode.EverythingInSelfAndDescendants );
		if ( player is null ) return false;
		Board( player );
		return true;
	}

	[Rpc.Host]
	public void Board( PlayerController player )
	{
		if ( player.IsValid() && player.Network.Owner == Rpc.Caller && FreeSeat is { } seat && seat.CanEnter( player ) ) seat.Sit( player );
	}

	/// <summary>Ship-specific keys, on the host, while someone is flying.</summary>
	protected virtual void OnPilotControl() { }

	/// <summary>The pilot's machine sends where they look, and from which view. Ignored from anyone else, or from before a
	/// gate trip.</summary>
	[Rpc.Host( NetFlags.Unreliable )]
	public void SendAim( Angles aim, int seenJumps, int view )
	{
		if ( Pilot?.Network.Owner != Rpc.Caller || seenJumps != Jumps ) return;
		_aim = aim;
		_sentView = view;
	}
	int _sentView;

	/// <summary>The view the pilot aims from, on the host and on the pilot's machine.</summary>
	protected int AimView => Pilot is { IsProxy: false } ? _view : _sentView;
	/// <summary>Host: the pilot's aim.</summary>
	protected Angles AimAngles => _aim;

	// ---- Flight (host) ----------------------------------------------------------------------------

	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost || !Body.IsValid() ) return;

		DetectGateTravel();
		CheckCrash();
		InWater = CapFind.InWater( Scene, WorldPosition );
		if ( Cloaked && _sinceHidden > 0.2f ) HideCrew();

		var flying = Pilot.IsValid();
		if ( flying ) { _lastPilot = CapCombat.PlayerOf( Pilot.GameObject ); _lastPilotOwner = Pilot.Network.Owner; }
		if ( flying != InFlight )
		{
			InFlight = flying;
			_fwd = _right = _up = 0;
			_sinceCrash = 0;
			LandingMode = false;
			if ( flying ) { _aim = WorldRotation.Angles().WithRoll( 0 ); _roll = 0; }
			else { _hoverPos = WorldPosition; GiveKeysBack(); }
			OnFlightChanged( flying );
			// A dead player's object is gone, like that of one who left; only the dead one is still connected.
			if ( !flying && DiesWithPilot && MaxHealth > 0 && !_lastPilot.IsValid() && Connection.All.Contains( _lastPilotOwner ) ) { Bang( null ); return; }
		}

		var dt = Time.Delta;
		GiveOwner();
		if ( flying ) Fly( dt );
		else if ( HoverAlways ) Park( dt );
		else Body.Gravity = true;
		_lastSpeed = Body.Velocity.Length;
		Thrust = !flying || !_keys.Fwd || EngineOut ? 0 : _fwd > ForwardSpeed + 1f || IsBoosting ? 2 : 1;

		HealthSignal.Emit( this, MathF.Ceiling( Health ) );
		DriverSignal.Emit( this, flying );
		SpeedSignal.Emit( this, MathF.Round( _lastSpeed ) );
		if ( ShipShield is not { } ward ) return;
		ShieldSignal.Emit( this, ward.Active );
		StrengthSignal.Emit( this, MathF.Round( ward.Strength ) );
	}

	/// <summary>The weapon whoever spawns the ship gets with it (the Jumper's remote, the Tel'tak's ring caller).</summary>
	protected string OwnerGift;
	bool _gaveGift;

	void GiveOwner()
	{
		if ( _gaveGift || string.IsNullOrEmpty( OwnerGift ) ) return;
		var owner = CapDeviceParts.OwnerOf( GameObject );
		if ( owner is null ) return;
		_gaveGift = true;
		var player = Scene.GetAllComponents<Player>().FirstOrDefault( p => p.Network.Owner == owner );
		if ( player.IsValid() ) CapWeapon.Give( player, OwnerGift );
	}

	Player _lastPilot;
	Connection _lastPilotOwner;

	protected virtual void OnFlightChanged( bool flying ) { }

	/// <summary>Host: the ship is in water (CAP's WaterLevel). The F-302 stalls there, the Jumper takes harm.</summary>
	protected bool InWater { get; private set; }

	/// <summary>True while a booster of the ship's own runs (the F-302's rocket).</summary>
	protected virtual bool IsBoosting => false;

	/// <summary>The forward speed the pilot asks for, units/s.</summary>
	protected virtual float WantedSpeed => EngineOut ? _keys.Fwd ? LimpSpeed : 0f
		: _keys.Fwd ? _keys.Boost ? BoostSpeed : ForwardSpeed : _keys.Back ? BackwardSpeed : 0f;

	/// <summary>The current forward speed, for ships that kick it (airbrake, booster).</summary>
	protected float Throttle { get => _fwd; set => _fwd = value; }

	/// <summary>An autopilot takes the controls: sets the body's velocity and spin itself and returns true.</summary>
	protected virtual bool SteerItself( float dt ) => false;

	// ---- Wire (CAP: the Jumper's inputs and outputs, here on every ship) -----------------------------

	[SignalInput( Id = nameof( CloakInput ) ), Title( "Cloak" )]
	public void CloakInput( bool on ) { if ( Networking.IsHost && HasCloak && on != Cloaked ) ToggleCloak(); }
	[SignalInput( Id = nameof( ShieldInput ) ), Title( "Shield" )]
	public void ShieldInput( bool on ) { if ( Networking.IsHost && ShipShield is { } s && on != s.Active ) ToggleShield(); }
	[SignalInput( Id = nameof( DestructInput ) ), Title( "Self Destruct" )]
	public void DestructInput() { if ( MaxHealth > 0 ) Bang( null ); }

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog( Default = true ), Title( "Health" )]
	public SignalOutput HealthSignal { get; set; } = new();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool, Title( "Driver" )]
	public SignalOutput DriverSignal { get; set; } = new();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog, Title( "Speed" )]
	public SignalOutput SpeedSignal { get; set; } = new();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool, Title( "Shield Enabled" )]
	public SignalOutput ShieldSignal { get; set; } = new();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog, Title( "Shield Strength" )]
	public SignalOutput StrengthSignal { get; set; } = new();

	void Fly( float dt )
	{
		if ( SteerItself( dt ) ) { Body.Gravity = false; return; }
		_fwd = _fwd.Approach( WantedSpeed, ForwardAccel * dt );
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
		var turn = target.ToRotation();
		if ( _jolt > 0f )
		{
			// A hard hit (sv_damage.lua: 35 up, 15 aside, 10 of roll), shaken off in a moment
			turn *= Rotation.From( -35f * _jolt, 15f * _jolt, 10f * _jolt );
			_jolt -= dt * 2f;
		}
		TurnTo( turn, TurnRate );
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
			_sinceCrash = 0;
			JumpAim = _aim;
			Jumps++;
		}
		_lastPos = WorldPosition;
		_lastRot = WorldRotation;
	}

	/// <summary>Host: points the pilot's view along the ship (they were steered by something else).</summary>
	protected void AlignAim()
	{
		_aim = JumpAim = WorldRotation.Angles().WithRoll( 0 );
		_fwd = _right = _up = 0;
		Jumps++;
	}

	/// <summary>Host: turns the pilot's view right round, and the ship after it (the F-302's airbrake).</summary>
	protected void FlipAim()
	{
		_aim = JumpAim = _aim.WithYaw( _aim.yaw + 180f );
		Jumps++;
	}

	/// <summary>Host: the pilot is holding a flying key.</summary>
	protected bool Steering => _keys.Fwd || _keys.Back || _keys.Left || _keys.Right || _keys.Up || _keys.Down;
	/// <summary>Host: +1 left, -1 right.</summary>
	protected float SideKeys => (_keys.Left ? 1f : 0f) - (_keys.Right ? 1f : 0f);
	/// <summary>Host: +1 up, -1 down.</summary>
	protected float ClimbKeys => (_keys.Up ? 1f : 0f) - (_keys.Down ? 1f : 0f);
	/// <summary>Host: a throttle key is held.</summary>
	protected bool Throttling => _keys.Fwd || _keys.Back || _keys.Boost;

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
			_view = 0;
		}

		if ( _seenJumps != Jumps )
		{
			_localAim = JumpAim;
			_seenJumps = Jumps;
		}

		var look = Input.AnalogLook;
		_localAim.yaw += look.yaw;
		_localAim.pitch = (_localAim.pitch + look.pitch).Clamp( -89f, 89f );

		if ( _sinceAimSent > 1f / 30f )
		{
			_sinceAimSent = 0;
			SendAim( _localAim, _seenJumps, _view );
		}

		if ( _view > 0 ) { SetView( camera, _view, _localAim.ToRotation() ); return; }

		// CAP: behind the aim and above the ship, looking where we aim.
		var aim = _localAim.ToRotation();
		var pivot = WorldPosition + WorldRotation.Up * CameraHeight;
		var desired = pivot - aim.Forward * CameraDistance;
		var tr = Scene.Trace.Sphere( 8f, pivot, desired ).IgnoreDynamic().IgnoreKeyframed().IgnoreGameObjectHierarchy( GameObject ).Run();

		camera.WorldPosition = tr.Hit ? tr.EndPosition : desired;
		camera.WorldRotation = aim;
	}

	int _view;
	/// <summary>0 the chase camera, then the views of <see cref="SetView"/>. The pilot's machine only.</summary>
	public int View { get => _view; set => _view = value; }

	/// <summary>How far the chase camera starts from the ship.</summary>
	protected float CameraDefault { get; private set; } = 650f;

	/// <summary>The cockpit's eye in the ship's space; null: the prefab's "eye".</summary>
	protected Vector3? CockpitEye;

	/// <summary>How many views the view key goes through after the chase camera.</summary>
	public virtual int Views => 1;

	/// <summary>View 1: from the cockpit, turning with the ship (CAP's FPV).</summary>
	public virtual void SetView( CameraComponent camera, int view, Rotation aim )
	{
		var eye = CockpitEye ?? GameObject.Children.FirstOrDefault( c => c.Name == "eye" )?.LocalPosition ?? Vector3.Up * 40f;
		camera.WorldPosition = WorldTransform.PointToWorld( eye );
		camera.WorldRotation = WorldRotation;
	}

	// ---- Engine flames -------------------------------------------------------------------------------

	/// <summary>False while something hides the nozzles (the Jumper's pods folded in).</summary>
	public virtual bool JetsLit => true;

	/// <summary>The ship's nozzles, set in its constructor.</summary>
	protected readonly List<CapJetSpec> Jets = new();
	/// <summary>Where the smoke of a failing ship comes from (CAP: the right engine).</summary>
	protected Vector3 SmokeAt => Jets.Count > 0 ? Jets[^1].At : Vector3.Backward * 100f;
	TimeSince _sinceSmoke;

	/// <summary>CAP's ShouldRotorwash: dust flies from the ground under the ship when it is flown low.</summary>
	protected bool BlowsDust;
	TimeSince _sinceDust;

	// env_rotorwash_emitter: from 512 up, more the lower it is
	void DustUnder()
	{
		if ( !BlowsDust || !InFlight || Cloaked || _sinceDust < 0.06f || !Scene.Camera.IsValid() || Scene.Camera.WorldPosition.Distance( WorldPosition ) > 5000f ) return;
		_sinceDust = 0;
		var tr = Scene.Trace.Ray( WorldPosition, WorldPosition + Vector3.Down * 512f ).IgnoreGameObjectHierarchy( GameObject ).WithoutTags( "trigger", "player", "debris" ).Run();
		if ( !tr.Hit ) return;
		var strength = 1f - tr.Fraction * 0.8f;
		for ( var i = 0; i < 2; i++ )
		{
			var way = Rotation.FromYaw( Game.Random.Float( 360f ) ).Forward;
			CapFx.Puff( tr.EndPosition + way * CameraDefault * Game.Random.Float( 0.1f, 0.25f ) + Vector3.Up * 8f, way * 420f * strength + Vector3.Up * 30f,
				new Color( 0.62f, 0.58f, 0.52f, 0.32f * strength ), 34f, 170f, Game.Random.Float( 0.8f, 1.3f ) );
		}
	}

	// F-302 / Jumper Smoke(): dark puffs (40,40,40) from the right engine once the hull is badly hit.
	void DamageSmoke()
	{
		if ( Cloaked || MaxHealth <= 0 || Health <= 0 || Health > MathF.Max( WeaponsFailAt, MaxHealth * 0.3f ) || _sinceSmoke < 0.06f ) return;
		if ( Scene.Camera.IsValid() && Scene.Camera.WorldPosition.Distance( WorldPosition ) > 12000f ) return;
		_sinceSmoke = 0;
		var size = CameraDefault * 0.06f;
		CapFx.Puff( WorldTransform.PointToWorld( SmokeAt ), Vector3.Up * 50f + Vector3.Random * 20f, new Color( 0.16f, 0.16f, 0.16f, 0.6f ), size, size * 2.5f, 0.9f );
	}
}

/// <summary>One engine nozzle: where, how big, what colour, and whether only the boost lights it.</summary>
public sealed class CapJetSpec
{
	public Vector3 At { get; set; }
	public float Size { get; set; } = 40f;
	public Color Color { get; set; } = new( 1f, 0.94f, 0.72f );
	public bool BoostOnly { get; set; }
	/// <summary>A model attachment to follow instead of <see cref="At"/> (the Jumper's pods move).</summary>
	public string Attachment { get; set; }
}

/// <summary>The flame of an engine (CAP's fire_cloud and orangecore particles behind the nozzles): a glow and a short
/// trail while the pilot holds the throttle. Local.</summary>
[Hide]
public sealed class CapEngineJet : Component
{
	public CapFlightVehicle Ship { get; set; }
	public CapJetSpec Spec { get; set; }

	SpriteRenderer _glow;
	TrailRenderer _trail;
	SkinnedModelRenderer _model;
	float _power;

	protected override void OnStart()
	{
		_glow = Components.Create<SpriteRenderer>();
		_glow.Sprite = CapFx.GlowSprite();
		_glow.Additive = true;
		_glow.Lighting = false;
		_glow.Shadows = false;
		_glow.Billboard = SpriteRenderer.BillboardMode.Always;
		_trail = Components.Create<TrailRenderer>();
		_trail.LifeTime = 0.09f;
		_trail.MaxPoints = 24;
		_trail.PointDistance = 8f;
		_trail.Face = SceneLineObject.FaceMode.Camera;
		_trail.Opaque = false;
		_trail.BlendMode = BlendMode.Lighten;
		_trail.CastShadows = false;
		_trail.Color = new Gradient( new Gradient.ColorFrame( 0f, Spec.Color ), new Gradient.ColorFrame( 1f, Spec.Color.WithAlpha( 0f ) * 0.3f ) );
		_trail.Width = new Curve( new Curve.Frame( 0f, Spec.Size * 0.9f ), new Curve.Frame( 1f, Spec.Size * 0.15f ) );
		_trail.Emitting = false;
		if ( Spec.Attachment is not null ) _model = Ship.Components.Get<SkinnedModelRenderer>( FindMode.EverythingInDescendants );
	}

	protected override void OnUpdate()
	{
		if ( !Ship.IsValid() ) return;
		var want = Ship.Cloaked || !Ship.JetsLit ? 0f : Spec.BoostOnly ? Ship.Thrust == 2 ? 1f : 0f : Ship.Thrust == 2 ? 1.4f : Ship.Thrust;
		_power = _power.Approach( want, Time.Delta * 5f );
		_glow.Enabled = _power > 0.02f;
		_trail.Emitting = _power > 0.3f;
		if ( _model.IsValid() && _model.GetAttachment( Spec.Attachment ) is { } at ) WorldPosition = at.Position;
		if ( !_glow.Enabled ) return;
		var size = Spec.Size * 4f * _power * Game.Random.Float( 0.9f, 1.1f ); // the glow fills a quarter of its sprite
		_glow.Size = new Vector2( size, size );
		_glow.Color = Spec.Color * 1.5f;
	}
}

/// <summary>What is left of a ship (CAP's GibTable): its parts thrown out, smoking, gone after 10 s. Local on each machine.</summary>
[Hide]
public sealed class CapShipDebris : Component
{
	TimeSince _born, _smoked;

	/// <summary>Host: throws the models of <paramref name="models"/> (paths joined by "|") on every machine.</summary>
	[Rpc.Broadcast( NetFlags.HostOnly )]
	public static void Throw( string models, Vector3 at, Rotation rotation, Vector3 velocity )
	{
		var scene = Game.ActiveScene;
		if ( !scene.IsValid() ) return;
		foreach ( var path in models.Split( '|' ) )
		{
			var model = Model.Load( path );
			if ( model is null || model.IsError ) continue;
			var go = scene.CreateObject();
			go.Name = "ship_debris";
			go.NetworkMode = NetworkMode.Never;
			go.Flags |= GameObjectFlags.NotSaved;
			go.Tags.Add( "debris" );
			go.WorldPosition = at;
			go.WorldRotation = rotation * CapDeviceParts.ModelToSource;
			go.Components.Create<ModelRenderer>().Model = model;
			if ( model.Physics is not null ) go.Components.Create<ModelCollider>().Model = model;
			var body = go.Components.Create<Rigidbody>();
			body.Velocity = velocity * 0.5f + Vector3.Random * 700f + Vector3.Up * 300f;
			body.AngularVelocity = Vector3.Random * 4f;
			go.Components.Create<CapShipDebris>();
		}
	}

	protected override void OnStart() => _born = 0;

	protected override void OnUpdate()
	{
		if ( _born > 10f ) { GameObject.Destroy(); return; }
		if ( _born > 6f || _smoked < 0.08f ) return;
		_smoked = 0;
		CapFx.Puff( GameObject.GetBounds().Center, Vector3.Up * 40f + Vector3.Random * 15f, new Color( 0.1f, 0.1f, 0.1f, 0.55f ), 24f, 70f, 1.1f );
	}
}
