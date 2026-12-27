// The server of the SGC's computer: reference/cap_lua/lua/entities/sgc_server.lua (glebqip / AlexALX; CC BY-NC-SA 4.0 / GPL,
// see LICENSE.md). It finds the stargate, the iris computer and the naquadah bomb around it and tells its monitors about them.
//
// As in CAP: Use starts it (17 seconds of BIOS), holding Use stops it; it lists the gates that can be dialled every ten
// seconds, says why a dial failed, has the codes of travellers analysed before the iris opens, and sets off the bomb when
// two people at two monitors know a code. CAP kept the self-destruct codes in a file of the player's; here they are the
// server's own, only the host knows them and their owner changes them with Alt + Use.

/// <summary>One line of the server's address list.</summary>
public sealed class CapSgcAddress
{
	public string Name = "", Address = "", Group = "", Kind = "";
	/// <summary>In thousands of units.</summary>
	public float Distance;
	/// <summary>Where it is on the galaxy map, 0 to 1.</summary>
	public float X, Y;
	public bool Blocked;
	public uint Checksum;
}

[Title( "SGC Server" ), Icon( "dns" ), Pip( PipCategory.Device )]
public sealed class CapSgcServer : CapDevice, Component.IPressable
{
	/// <summary>How far it looks for the gate, the iris computer, the bomb and its monitors.</summary>
	public const float Reach = 2000f;
	/// <summary><see cref="Stage"/> once it has started: before that -2 is the colour bars and 1 to 6 the BIOS.</summary>
	public const int Started = -1;

	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Title( "Find the stargate" )] public bool FindGate { get; set; } = true;
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Title( "Find the iris computer" )] public bool FindIris { get; set; } = true;
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Title( "Find the naquadah bomb" )] public bool FindBomb { get; set; } = true;
	/// <summary>The self-destruct takes two people at two monitors, each with a code of their own (not when there is only one).</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Title( "Two people for the self-destruct" )] public bool TwoPeople { get; set; } = true;
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, SignalInput, Title( "Disable Use" )] public bool UseDisabled { get; set; }
	/// <summary>"1234=O'Neill; 5678=Carter", digits 1 to 9, up to 8. Only on the host: nobody else can read them.</summary>
	[Property] public string DestructCodes { get; set; } = "";
	[Property] public string AbortCodes { get; set; } = "";

	// ---- What the monitors show ------------------------------------------------------------------

	[Sync( SyncFlags.FromHost )] public bool On { get; private set; }
	[Sync( SyncFlags.FromHost )] public int Stage { get; private set; }
	[Sync( SyncFlags.FromHost )] public CapStargate Gate { get; private set; }
	[Sync( SyncFlags.FromHost )] public CapIrisComputer Iris { get; private set; }
	[Sync( SyncFlags.FromHost )] public CapNaquadahBomb Bomb { get; private set; }
	/// <summary>Why the last dial failed (DCError): 1 nobody there, 2 busy or covered, 3 can't be parsed, 4 no energy.</summary>
	[Sync( SyncFlags.FromHost )] public int Fault { get; private set; }
	/// <summary>What was dialled, without its last symbol, and that symbol.</summary>
	[Sync( SyncFlags.FromHost )] public string FaultAddress { get; private set; } = "";
	[Sync( SyncFlags.FromHost )] public string FaultSymbol { get; private set; } = "";
	/// <summary>The symbol comes out of the list (ErrorAnim).</summary>
	[Sync( SyncFlags.FromHost )] public bool FaultFlies { get; private set; }
	[Sync( SyncFlags.FromHost )] public bool Destructing { get; private set; }
	/// <summary>The bomb's countdown.</summary>
	[Sync( SyncFlags.FromHost )] public int DestructTime { get; private set; }
	/// <summary>A traveller's code: 1 signal received, 2 analysing it, 3 its digits come up, 4 the answer, 6 done.</summary>
	[Sync( SyncFlags.FromHost )] public int CodeStage { get; private set; }
	[Sync( SyncFlags.FromHost )] public string Code { get; private set; } = "";
	[Sync( SyncFlags.FromHost )] public string CodeName { get; private set; } = "";
	/// <summary>0 good, 1 expired, 2 unknown.</summary>
	[Sync( SyncFlags.FromHost )] public int CodeAnswer { get; private set; }
	/// <summary>The address list, a line each. Read it with <see cref="Addresses"/>.</summary>
	[Sync( SyncFlags.FromHost )] public string Book { get; private set; } = "";

	public bool Running => On && Stage == Started;
	public bool Connected => Running && Gate.IsValid();

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool( Default = true ), Title( "On" )]
	public SignalOutput OnSignal { get; set; } = new();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool, Title( "Self-destruct" )]
	public SignalOutput DestructSignal { get; set; } = new();

	[SignalInput( Id = nameof( PowerInput ), Default = true ), Title( "Power" )]
	public void PowerInput( bool toggle ) { if ( Networking.IsHost && toggle ) Switch( !On ); }
	[SignalInput( Id = nameof( ResetInput ) ), Title( "Reset" )]
	public void ResetInput( bool reset ) { if ( Networking.IsHost && reset && On ) Switch( true ); }

	// ---- The address list ------------------------------------------------------------------------

	string _read = "";
	readonly List<CapSgcAddress> _addresses = new();

	/// <summary>The first one is its own gate, then those it can dial.</summary>
	public List<CapSgcAddress> Addresses()
	{
		if ( _read == Book ) return _addresses;
		_read = Book;
		_addresses.Clear();
		foreach ( var line in Book.Split( '\n' ) )
		{
			var p = line.Split( '|' );
			if ( p.Length < 8 ) continue;
			_addresses.Add( new CapSgcAddress { Name = p[0], Address = p[1], Group = p[2], Kind = p[3], Distance = p[4].ToFloat(), X = p[5].ToFloat(), Y = p[6].ToFloat(), Blocked = p[7] == "1", Checksum = Crc( p[1] ) } );
		}
		return _addresses;
	}

	/// <summary>util.CRC</summary>
	static uint Crc( string text )
	{
		var crc = 0xFFFFFFFFu;
		foreach ( var c in text )
		{
			crc ^= c;
			for ( var i = 0; i < 8; i++ ) crc = (crc & 1u) != 0u ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
		}
		return ~crc;
	}

	void List( CapStargate gate )
	{
		var gates = gate.AddressBook().Take( 100 ).ToList();
		var all = new List<CapStargate> { gate };
		all.AddRange( gates );
		var west = MathF.Min( WorldPosition.x, all.Min( g => g.WorldPosition.x ) );
		var east = MathF.Max( WorldPosition.x, all.Max( g => g.WorldPosition.x ) );
		var south = MathF.Min( WorldPosition.y, all.Min( g => g.WorldPosition.y ) );
		var north = MathF.Max( WorldPosition.y, all.Max( g => g.WorldPosition.y ) );
		var lines = new List<string>();
		foreach ( var g in all )
		{
			var name = new string( g.GateName.Where( c => c is not ('|' or '\n') ).ToArray() );
			var address = g == gate ? g.Address + CapStargateAddress.Origin : gate.DialStringTo( g );
			var kind = g.Type switch { CapGateType.Movie => "MOV", CapGateType.Infinity => "INF", CapGateType.Atlantis => "ATL", CapGateType.Tollan => "TOL", CapGateType.Universe => "UNI", _ => "STD" };
			// CAP divides X by a mix of both sizes, which throws the gates off the map: each by its own here, clear of the edge
			var x = east - west < 1f ? 0.5f : 0.05f + 0.86f * (g.WorldPosition.x - west) / (east - west);
			var y = north - south < 1f ? 0.5f : 0.07f + 0.86f * (g.WorldPosition.y - south) / (north - south);
			lines.Add( $"{(name == "" ? "N/A" : name)}|{address}|{g.Group}|{kind}|{(g.WorldPosition.Distance( gate.WorldPosition ) / 1000f).ToString( "0.00" )}|{x.ToString( "0.000" )}|{y.ToString( "0.000" )}|{(g.Blocked ? 1 : 0)}" );
		}
		Book = string.Join( "\n", lines );
	}

	// ---- Host ------------------------------------------------------------------------------------

	TimeSince _booted, _linked, _listed, _faulted;
	TimeUntil _codeEnds;
	int _failures;
	bool _standBy, _hadBomb;
	/// <summary>The monitors where a good code was typed (SelfDestructClients).</summary>
	readonly List<CapSgcMonitor> _keys = new();

	protected override void OnStart()
	{
		_linked = 10f;
		_listed = 10f;
		if ( !CapDeviceParts.HasModel( this ) )
		{
			var body = new GameObject( GameObject, true, "model" ) { NetworkMode = NetworkMode.Never, Flags = GameObjectFlags.NotSaved, LocalPosition = Vector3.Up * 0.11f };
			var model = Model.Load( "models/sbox/office/computer_drive_unit/computer_drive_unit.vmdl" );
			body.Components.Create<ModelRenderer>().Model = model;
			body.Components.Create<ModelCollider>().Model = model;
		}
		_power = Lamp( new Vector3( 14.3f, 2.6f, 14.2f ) ); // its button
		_alone = Lamp( new Vector3( 14.3f, 2.6f, 15.8f ) );
	}

	public void Switch( bool on )
	{
		On = on;
		Stage = 0;
		_booted = 0;
		_listed = 10f;
		if ( on ) return;
		Fault = 0;
		CodeStage = 0;
		SetText( "" );
	}

	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost ) return;
		OnSignal.Emit( this, On );
		DestructSignal.Emit( this, Destructing );
		if ( _linked > 2f ) Link();
		if ( !On ) return;
		if ( Stage != Started ) { Boot(); return; }
		if ( Game.Random.Float() > 0.9985f ) Disk();
		if ( !Gate.IsValid() ) { Book = ""; CodeStage = 0; return; }

		if ( _listed > 10f )
		{
			_listed = 0;
			List( Gate );
		}
		Destruct();
		Faults();
		Analyse();
	}

	/// <summary>What is missing is looked for every two seconds (AutoConnect).</summary>
	void Link()
	{
		_linked = 0;
		if ( FindGate && !Gate.IsValid() )
		{
			var gate = CapStargate.FindAll( Scene ).Where( g => g.Type is CapGateType.Sg1 or CapGateType.Infinity or CapGateType.Movie && g.WorldPosition.Distance( WorldPosition ) < Reach )
				.OrderBy( g => g.WorldPosition.DistanceSquared( WorldPosition ) ).FirstOrDefault();
			if ( gate.IsValid() )
			{
				Gate = gate;
				gate.SgcType = true;
				_failures = gate.Failures;
				_listed = 10f;
			}
		}
		if ( FindIris && !Iris.IsValid() )
			Iris = Scene.GetAllComponents<CapIrisComputer>().Where( c => c.WorldPosition.Distance( WorldPosition ) < Reach && !c.Server.IsValid() )
				.OrderBy( c => c.WorldPosition.DistanceSquared( WorldPosition ) ).FirstOrDefault();
		if ( Iris.IsValid() ) Iris.Server = this;
		if ( FindBomb && !Bomb.IsValid() )
			Bomb = Scene.GetAllComponents<CapNaquadahBomb>().Where( b => b.State != CapNaquadahBombState.Gone && b.WorldPosition.Distance( WorldPosition ) < Reach )
				.OrderBy( b => b.WorldPosition.DistanceSquared( WorldPosition ) ).FirstOrDefault();
	}

	void Boot()
	{
		var time = _booted.Relative;
		var stage = time > 17f ? Started : time > 15f ? 6 : time > 11f ? 5 : time > 7.3f ? 4 : time > 7f ? 3 : time > 4f ? 2 : time > 3f ? 1 : time > 2f ? -2 : 0;
		if ( stage > 0 && Game.Random.Float() > 0.9925f ) Disk();
		if ( stage == Stage ) return;
		if ( stage == 1 ) CapFx.BroadcastSound( "glebqip/computer_beep.wav", WorldPosition, 0.7f, 1f );
		Stage = stage;
	}

	void Disk() => CapFx.BroadcastSound( $"glebqip/hdd_{Game.Random.Int( 1, 6 )}.wav", WorldPosition, 0.3f, 1f );

	protected override void OnDestroy()
	{
		if ( _hum.IsValid() ) _hum.Stop();
		if ( !Networking.IsHost ) return;
		if ( Iris.IsValid() && Iris.Server == this ) { SetText( "" ); Iris.Server = null; }
		if ( Gate.IsValid() ) Gate.SgcType = false;
	}

	// ---- Dialling --------------------------------------------------------------------------------

	/// <summary>Host: a monitor dials with the ring, or is told why it can't (dial_comp.lua Trigger).</summary>
	public void Dial( string address )
	{
		if ( !Connected || address.Length < 7 ) return;
		if ( address.Length > 7 && Gate.Local ) Fail( 3, address, false );
		else if ( Gate.Jammed ) Fail( 4, address, false );
		else Gate.Dial( address, false );
	}

	void Fail( int why, string address, bool flies )
	{
		if ( address.Length < 2 ) return;
		Fault = why;
		FaultAddress = address.Substring( 0, address.Length - 1 );
		FaultSymbol = address.Substring( address.Length - 1 );
		FaultFlies = flies;
		_faulted = why >= 3 ? -2f : 0f;
	}

	void Faults()
	{
		if ( Fault != 0 && (_faulted > 10f || Gate.State != CapGateState.Idle) ) Fault = 0;
		if ( _failures == Gate.Failures ) return;
		_failures = Gate.Failures;
		Fail( Gate.FailedBusy ? 2 : 1, Gate.FailedAddress, Gate.FailedFast );
	}

	/// <summary>Host: any key puts an old error away.</summary>
	public void Acknowledge() { if ( Fault != 0 && _faulted > 2f ) Fault = 0; }

	// ---- Self-destruct ---------------------------------------------------------------------------

	Dictionary<string, string> Codes( bool abort ) => CapIrisCodes.Parse( abort ? AbortCodes : DestructCodes );

	/// <summary>Host: a code was typed at <paramref name="monitor"/>. Whose it is, or null when it's wrong or already in use.</summary>
	public string Accept( CapSgcMonitor monitor, string code, bool abort )
	{
		var codes = Codes( abort );
		if ( !codes.TryGetValue( code, out var who ) ) return null;
		if ( codes.Count > 1 && _keys.Any( k => k.IsValid() && k != monitor && (abort ? k.AbortCode : k.ArmCode) == code ) ) return null;
		if ( !_keys.Contains( monitor ) ) _keys.Add( monitor );
		return who;
	}

	void Destruct()
	{
		_keys.RemoveAll( k => !k.IsValid() || k.Server != this || (Destructing ? k.AbortStage : k.ArmStage) == 0 );
		var needed = TwoPeople && Codes( Destructing ).Count != 1 ? 2 : 1;
		var turned = _keys.Count( k => Destructing || k.HoldsKey );
		if ( turned >= needed && !Destructing )
		{
			_hadBomb = Bomb.IsValid();
			if ( _hadBomb ) Bomb.Start();
			Destructing = true;
		}
		else if ( turned >= needed )
		{
			if ( Bomb.IsValid() ) Bomb.Stop();
			Destructing = false;
		}
		// It went off without taking the server along
		else if ( Destructing && _hadBomb && (!Bomb.IsValid() || Bomb.State == CapNaquadahBombState.Gone) ) Destructing = false;
		DestructTime = Destructing && Bomb.IsValid() ? (int)MathF.Ceiling( Bomb.TimeLeft ) : 0;
	}

	// ---- The codes of travellers -----------------------------------------------------------------

	bool Inbound => Gate.IsValid() && !Gate.Outbound && (Gate.IsActive || Gate.State == CapGateState.Dialling && !Gate.CalledSlowly);

	/// <summary>Host: does it check the codes sent to that gate?</summary>
	public bool Checks( CapStargate gate ) => Connected && Gate == gate;

	/// <summary>Host: a code came through the gate. False if it is still busy with another.</summary>
	public bool CheckCode( string code, bool known, string who )
	{
		if ( !Inbound || CodeStage is not (0 or 6) ) return false;
		Code = code;
		var expired = who.StartsWith( "!" );
		CodeName = expired ? who.Substring( 1 ) : who;
		CodeAnswer = !known ? 2 : expired ? 1 : 0;
		CodeStage = 1;
		_codeEnds = 0.8f;
		_standBy = false;
		SetText( "CODE CHECK" );
		return true;
	}

	void SetText( string text ) { if ( Iris.IsValid() ) Iris.GdoText = text; }

	void Analyse()
	{
		if ( CodeStage is 0 or 6 && (Inbound || CodeStage == 0) ) return;
		if ( !Inbound || !Iris.IsValid() )
		{
			CodeStage = 0;
			SetText( "" );
			return;
		}
		if ( !_codeEnds ) return;
		if ( CodeStage == 1 )
		{
			CodeStage = 2;
			_codeEnds = 2.2f;
		}
		else if ( CodeStage == 2 )
		{
			CodeStage = 3;
			_codeEnds = Code.Length * 0.1f + 0.1f;
		}
		else if ( CodeStage == 3 )
		{
			CodeStage = 4;
			_codeEnds = 5f;
			SetText( CodeAnswer == 0 ? "ACCEPT" : CodeAnswer == 1 ? "EXPIRED" : "UNKNOWN" );
			if ( CodeAnswer != 0 ) return;
			if ( Iris.DontAutoOpen && Gate.IrisClosed )
			{
				_standBy = true;
				_codeEnds = 0.5f;
				SetText( "STAND-BY" );
			}
			else Iris.Accept();
		}
		else if ( _standBy )
		{
			// until someone opens the iris
			_codeEnds = Gate.IrisClosed ? 0.5f : 5f;
			_standBy = Gate.IrisClosed;
			if ( !_standBy ) SetText( "OPEN" );
		}
		else
		{
			CodeStage = 6;
			Code = "";
			SetText( "" );
		}
	}

	// ---- Everyone --------------------------------------------------------------------------------

	SpriteRenderer _power, _alone;
	SoundHandle _hum;
	bool _wasOn;

	SpriteRenderer Lamp( Vector3 at )
	{
		var go = new GameObject( GameObject, true, "lamp" ) { NetworkMode = NetworkMode.Never, Flags = GameObjectFlags.NotSaved, LocalPosition = at };
		var lamp = go.Components.Create<SpriteRenderer>( false );
		lamp.Sprite = CapFx.GlowSprite();
		lamp.Size = 4f;
		lamp.Additive = true;
		lamp.Lighting = false;
		lamp.Shadows = false;
		return lamp;
	}

	protected override void OnUpdate()
	{
		if ( _power.IsValid() )
		{
			_power.Enabled = On;
			_power.Color = new Color( 0f, 0.78f, 0f ) * 2f;
		}
		if ( _alone.IsValid() )
		{
			_alone.Enabled = On && !Gate.IsValid();
			_alone.Color = new Color( 0.78f, 0f, 0f ) * 2f;
		}
		if ( On && (!_hum.IsValid() || !_hum.IsPlaying) ) _hum = Sound.PlayFile( SoundFile.Load( "sounds/glebqip/computer_loop.vsnd" ), 0.3f, 1f );
		else if ( !On && _hum.IsValid() ) _hum.Stop();
		if ( On && _hum.IsValid() )
		{
			_hum.Position = WorldPosition;
			_hum.Distance = 600f;
		}
		if ( _wasOn && !On ) CapFx.Sound( "glebqip/computer_end.wav", WorldPosition, 0.7f );
		_wasOn = On;
	}

	TimeSince _held;
	/// <summary>This press began on a running server: not the one that starts it.</summary>
	bool _stops;

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) => new IPressable.Tooltip( !On ? "Start the server" : !Gate.IsValid() ? "No stargate nearby. Hold to stop the server" : "Hold to stop the server", "dns", Hint );
	bool IPressable.CanPress( IPressable.Event e ) => !UseDisabled || Hint is not null;

	bool IPressable.Press( IPressable.Event e )
	{
		_held = 0;
		_stops = false;
		if ( Asked( "SGC Server" ) || UseDisabled ) return false;
		_stops = On;
		if ( On ) return true;
		RequestPower( true );
		return false;
	}

	bool IPressable.Pressing( IPressable.Event e )
	{
		if ( !On || !_stops ) return false;
		if ( _held < 0.8f ) return true;
		RequestPower( false );
		return false;
	}

	[Rpc.Host]
	public void RequestPower( bool on ) { if ( !UseDisabled && on != On ) Switch( on ); }

	public override void Settings( CapSettings s )
	{
		s.Flag( "Find the stargate", FindGate, v => { FindGate = v; if ( !v ) Gate = null; } );
		s.Flag( "Find the iris computer", FindIris, v => { FindIris = v; if ( !v && Iris.IsValid() ) { SetText( "" ); Iris.Server = null; Iris = null; } } );
		s.Flag( "Find the naquadah bomb", FindBomb, v => { FindBomb = v; if ( !v ) Bomb = null; } );
		s.Flag( "The self-destruct takes two people", TwoPeople, v => { TwoPeople = v; } );
		s.Flag( "Disable Use", UseDisabled, v => { UseDisabled = v; } );
		s.Window?.AddCommand( "Self-destruct codes", () => { AskCodes(); }, true );
	}

	/// <summary>Only the host has the codes, only the owner gets them.</summary>
	[Rpc.Host]
	public void AskCodes()
	{
		if ( !CapFind.OwnedBy( GameObject, Rpc.Caller ) ) return;
		using ( Rpc.FilterInclude( Rpc.Caller ) ) ShowCodes( DestructCodes, AbortCodes );
	}

	[Rpc.Broadcast( NetFlags.HostOnly )]
	public void ShowCodes( string destruct, string abort )
	{
		var window = CapWindow.Open( "Self-destruct codes", GameObject );
		CodeTab( window, "Destruct", CapIrisCodes.Parse( destruct ), false );
		CodeTab( window, "Abort", CapIrisCodes.Parse( abort ), true );
	}

	void CodeTab( CapWindow window, string name, Dictionary<string, string> codes, bool abort )
	{
		var code = "";
		var who = "";
		window.Tab( name );
		window.Info( abort ? "Typed on the \"Gate active\" screen, these stop the countdown." : "On the gate data or \"Gate active\" screen, Delete asks for one of these; hold Delete again to arm." );
		window.Lists( new List<string> { "Codes" }, _ => codes.OrderBy( c => c.Key ).Select( c => $"{c.Key}   {c.Value}" ).ToList(), ( _, line ) =>
		{
			var picked = codes.OrderBy( c => c.Key ).ElementAt( line );
			code = picked.Key;
			who = picked.Value;
		} );
		window.Text( "Code (1 to 9, 8 at most)", "", v => { code = v; }, () => code );
		window.Text( "Who", "", v => { who = v; }, () => who );
		window.AddCommand( $"Add ({name.ToLower()})", () =>
		{
			var clean = CapIrisCodes.Clean( code );
			if ( clean.Length > 8 ) clean = clean.Substring( 0, 8 );
			if ( clean == "" ) return;
			codes[clean] = who.Trim() == "" ? "?" : who.Trim();
			code = who = "";
			SetCodes( CapIrisCodes.Write( codes ), abort );
		}, true );
		window.AddCommand( $"Remove ({name.ToLower()})", () =>
		{
			if ( !codes.Remove( CapIrisCodes.Clean( code ) ) ) return;
			code = who = "";
			SetCodes( CapIrisCodes.Write( codes ), abort );
		}, true );
	}

	[Rpc.Host]
	public void SetCodes( string codes, bool abort )
	{
		if ( !CapFind.OwnedBy( GameObject, Rpc.Caller ) || codes is null || codes.Length > 4000 ) return;
		codes = CapIrisCodes.Write( CapIrisCodes.Parse( codes ) );
		if ( abort ) AbortCodes = codes;
		else DestructCodes = codes;
	}
}
