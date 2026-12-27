// The two obelisks (CAP: ancient_obelisk.lua, sodan_obelisk.lua; effects arthur_cloak, arthur_cloak_light).
//   Ancient: every 60 s one obelisk picks another, each with a stargate within 500. Its gate dials the other's and
//     10 s later everyone within 1000 of the obelisk stands around the other gate. Busy gates are closed first.
//   Sodan: two obelisks work as a pair. Type the code (digits 1-6, each once) on its keys to go to the other one;
//     only the owner sets the code, with the PASS key.
// Improvements over CAP: Use starts an ancient obelisk without waiting for the minute, and two Sodan obelisks pair up
// by themselves (in CAP they have to touch; touching still pairs them).
// Not ported: the per-player limits, the screen refraction of the effect (a flash stands in for it).

/// <summary>What both obelisks do once they go off, on every machine: the sound and the flash, then 0.5 s later the
/// players and the NPCs moved (each machine moves its own).</summary>
public static class CapObeliskTransport
{
	public static List<GameObject> Begin( GameObject source, GameObject target, float range, string sound )
	{
		CapFx.Sound( sound, source.WorldPosition, 1f, Game.Random.Float( 0.9f, 1.1f ) );
		CapFx.Sound( sound, target.WorldPosition, 1f, Game.Random.Float( 0.9f, 1.1f ) );
		var travellers = source.Scene.GetAllComponents<PlayerController>().Select( p => p.GameObject )
			.Concat( source.Scene.GetAllComponents<Sandbox.Npcs.BaseNpc>().Select( n => n.GameObject ) ).Distinct()
			.Where( p => p.WorldPosition.Distance( source.WorldPosition ) < range ).ToList();
		foreach ( var p in travellers ) CapFx.TransportFlash( p.WorldPosition + Vector3.Up * 40f, 70f );
		return travellers;
	}

	public static void Arrive( List<GameObject> travellers, Transform from, Transform to )
	{
		foreach ( var p in travellers.Where( p => p.IsValid() ) )
		{
			CapTransport.Move( p, from, to );
			CapFx.TransportFlash( p.WorldPosition + Vector3.Up * 40f, 70f );
		}
	}
}

[Title( "Ancient Obelisk" ), Icon( "change_history" ), Pip( PipCategory.Device )]
public sealed class CapAncientObelisk : CapDevice, Component.IPressable
{
	[Property] public float Range { get; set; } = 1000f;
	/// <summary>How far the obelisk looks for its stargate (CAP: 500).</summary>
	[Property] public float GateRange { get; set; } = 500f;
	/// <summary>CAP's timer: one obelisk goes off every 60 s. Off: only Use and the signal.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable] public bool Automatic { get; set; } = true;

	[Sync( SyncFlags.FromHost )] public bool Working { get; private set; }

	[SignalInput( Id = nameof( TeleportInput ), Default = true ), Title( "Teleport" )]
	public void TeleportInput() { if ( Networking.IsHost ) _ = Go(); }

	TimeSince _sinceTurn;

	protected override void OnStart() => _sinceTurn = 0;

	/// <summary>The nearest gate with an address within reach; Orlin's little gate doesn't count.</summary>
	public CapStargate Gate() => CapStargate.FindAll( Scene )
		.Where( g => g.Type != CapGateType.Orlin && g.Address != "" && g.WorldPosition.Distance( WorldPosition ) <= GateRange )
		.OrderBy( g => g.WorldPosition.DistanceSquared( WorldPosition ) ).FirstOrDefault();

	/// <summary>The obelisks it can send people to: near another gate than its own.</summary>
	List<CapAncientObelisk> Targets()
	{
		var mine = Gate();
		if ( !mine.IsValid() ) return new List<CapAncientObelisk>();
		return Scene.GetAllComponents<CapAncientObelisk>().Where( o => o != this && o.Gate() is { } g && g != mine ).ToList();
	}

	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost || _sinceTurn < 60f ) return;
		_sinceTurn = 0;
		// One of them runs the clock for all, as CAP's single timer does.
		var all = Scene.GetAllComponents<CapAncientObelisk>().Where( o => o.Automatic ).OrderBy( o => o.GameObject.Id ).ToList();
		if ( all.Count == 0 || all[0] != this ) return;
		_ = Game.Random.FromList( all ).Go();
	}

	/// <summary>Host: dials a random other obelisk's gate and sends everyone around there.</summary>
	public async Task Go()
	{
		var mine = Gate();
		var others = Targets();
		if ( Working || others.Count == 0 ) return;
		var target = Game.Random.FromList( others );
		var theirs = target.Gate();
		Working = true;

		// CAP aborts both gates over and over for 16 s when one is in use.
		for ( var i = 0; i < 4 && (mine.State != CapGateState.Idle || theirs.State != CapGateState.Idle); i++ )
		{
			mine.Close();
			theirs.Close();
			await Task.DelaySeconds( 4f );
			if ( !mine.IsValid() || !theirs.IsValid() || !target.IsValid() ) { Working = false; return; }
		}

		mine.Dial( mine.DialStringTo( theirs ), true );
		await Task.DelaySeconds( 10f );
		if ( mine.IsValid() && theirs.IsValid() && target.IsValid() )
			Teleport( target.GameObject, mine.WorldTransform, theirs.WorldTransform );
		await Task.DelaySeconds( 1f );
		if ( mine.IsValid() ) mine.Close();
		if ( theirs.IsValid() ) theirs.Close();
		Working = false;
	}

	protected override void OnDestroy()
	{
		if ( Networking.IsHost && Working && Gate() is { } gate ) gate.Close();
	}

	[Rpc.Broadcast( NetFlags.HostOnly )]
	void Teleport( GameObject target, Transform from, Transform to )
	{
		if ( target.IsValid() ) _ = Send( target, from, to );
	}

	async Task Send( GameObject target, Transform from, Transform to )
	{
		var travellers = CapObeliskTransport.Begin( GameObject, target, Range, "tech/gate_transport_oblisk.wav" );
		await Task.DelaySeconds( 0.5f );
		CapObeliskTransport.Arrive( travellers, from, to );
	}

	public override void Settings( CapSettings s )
	{
		s.Flag( "Goes off by itself every minute", Automatic, v => { Automatic = v; } );
	}

	[Rpc.Host]
	void RequestGo() => _ = Go();

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e )
	{
		if ( Working ) return new IPressable.Tooltip( "Stand close...", "change_history", "The gate is dialling." );
		if ( !Gate().IsValid() ) return new IPressable.Tooltip( "Ancient Obelisk", "change_history", "Place it within 500 units of a stargate that has an address." );
		if ( Targets().Count == 0 ) return new IPressable.Tooltip( "Ancient Obelisk", "change_history", "Needs a second obelisk beside another stargate." );
		return new IPressable.Tooltip( "Activate the obelisk", "change_history", "Everyone around it goes to another obelisk's gate. It also goes off by itself." );
	}

	bool IPressable.CanPress( IPressable.Event e ) => !Working && Targets().Count > 0;
	bool IPressable.Press( IPressable.Event e )
	{
		if ( !Asked( "Ancient Obelisk" ) ) RequestGo();
		return true;
	}
}

[Title( "Sodan Obelisk" ), Icon( "change_history" ), Pip( PipCategory.Device )]
public sealed class CapSodanObelisk : Component
{
	[Property] public float Range { get; set; } = 600f;
	[Property, Sync( SyncFlags.FromHost )] public string Code { get; set; } = "";
	[Sync( SyncFlags.FromHost )] public CapSodanObelisk Twin { get; private set; }
	/// <summary>The digits typed so far.</summary>
	[Sync( SyncFlags.FromHost )] public string Entered { get; private set; } = "";

	[SignalInput( Id = nameof( TeleportInput ), Default = true ), Title( "Teleport" )]
	public void TeleportInput() { if ( Networking.IsHost ) Go(); }

	// ENT.ButtonPos: keys 1 to 6, then PASS
	static readonly Vector3[] Keys =
	{
		new( 22.53f, -3.98f, 94.35f ), new( 22.53f, 4.63f, 94.35f ), new( 22.53f, -3.98f, 81.5f ), new( 22.53f, 4.63f, 81.5f ),
		new( 22.53f, -3.98f, 69.45f ), new( 22.53f, 4.63f, 69.45f ), new( 22.53f, 4.63f, 43.4f ),
	};

	readonly List<TextRenderer> _labels = new();
	TimeSince _sinceKey;
	bool _accepted;

	protected override void OnStart()
	{
		for ( var i = 0; i < Keys.Length; i++ )
		{
			var go = new GameObject( GameObject, true, "key" ) { NetworkMode = NetworkMode.Never, Flags = GameObjectFlags.NotSaved, LocalPosition = Keys[i] };
			go.Components.Create<BoxCollider>().Scale = i == 6 ? new Vector3( 6f, 9f, 5f ) : new Vector3( 3f, 6f, 8f );
			var key = go.Components.Create<CapSodanKey>();
			key.Obelisk = this;
			key.Number = i + 1;

			var label = new GameObject( go, true, "label" ) { NetworkMode = NetworkMode.Never, Flags = GameObjectFlags.NotSaved, LocalPosition = Vector3.Forward * 1.6f, LocalRotation = Rotation.FromYaw( 180 ) };
			var text = label.Components.Create<TextRenderer>();
			text.Text = i == 6 ? "PASS" : $"{i + 1}";
			text.FontSize = 32f;
			text.Scale = i == 6 ? 0.07f : 0.12f;
			_labels.Add( text );
		}
	}

	protected override void OnUpdate()
	{
		// Readable from close by, brighter for the typed digits (CAP: alpha 100, 200)
		var cam = Scene.Camera;
		var near = cam.IsValid() && cam.WorldPosition.Distance( WorldPosition + Vector3.Up * 80f ) < 200f;
		for ( var i = 0; i < _labels.Count; i++ )
			_labels[i].Color = Color.White.WithAlpha( Entered.Contains( $"{i + 1}" ) ? 1f : near ? 0.45f : 0f );
	}

	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost ) return;
		if ( Entered != "" && _sinceKey > (_accepted ? 2f : 3f) ) { Entered = ""; _accepted = false; }
		if ( _sinceTwin < 0.5f ) return;
		_sinceTwin = 0;
		FindTwin();
	}

	TimeSince _sinceTwin;

	/// <summary>The obelisk that touches it (CAP), else the nearest free one of the same owner when it has none.</summary>
	void FindTwin()
	{
		var others = Scene.GetAllComponents<CapSodanObelisk>().Where( o => o != this ).ToList();
		var touching = others.FirstOrDefault( o => o.WorldPosition.Distance( WorldPosition ) < 60f );
		if ( touching.IsValid() ) { if ( touching != Twin ) Pair( touching ); return; }
		if ( Twin.IsValid() ) return;
		var mine = CapDeviceParts.OwnerOf( GameObject )?.Id;
		var other = others.Where( o => !o.Twin.IsValid() && CapDeviceParts.OwnerOf( o.GameObject )?.Id == mine )
			.OrderBy( o => o.WorldPosition.DistanceSquared( WorldPosition ) ).FirstOrDefault();
		if ( other.IsValid() ) Pair( other );
	}

	void Pair( CapSodanObelisk other )
	{
		if ( Twin.IsValid() && Twin != other ) Twin.Twin = null;
		if ( other.Twin.IsValid() && other.Twin != this ) other.Twin.Twin = null;
		Twin = other;
		other.Twin = this;
		// they share the code, whichever had one
		if ( Code == "" ) Code = other.Code; else other.Code = Code;
	}

	/// <summary>A key pressed by the local player.</summary>
	public void Press( int number )
	{
		if ( number < 7 ) { RequestKey( number ); return; }
		if ( !CapFind.OwnedBy( GameObject, Connection.Local ) ) return;
		CapFx.Sound( "button/ancient_button2.wav", WorldPosition, 1f, 1f );
		var code = Code;
		var window = CapWindow.Open( "Password", GameObject );
		window.Info( "Set obelisk password (only numbers from 1 to 6, each used once):" );
		window.Text( "Password", code, v => { code = v; } );
		window.AddCommand( "OK", () => { RequestCode( code ); } );
	}

	[Rpc.Host]
	void RequestKey( int number )
	{
		if ( !Twin.IsValid() || _accepted || number is < 1 or > 6 || Entered.Contains( $"{number}" ) ) return;
		Entered += $"{number}";
		_sinceKey = 0;
		_accepted = Entered == Code;
		CapFx.BroadcastSound( _accepted ? "button/ancient_button2.wav" : "button/ancient_button1.wav", WorldPosition, 1f, 1f );
		if ( _accepted ) Go();
	}

	[Rpc.Host]
	void RequestCode( string code )
	{
		if ( !CapFind.OwnedBy( GameObject, Rpc.Caller ) ) return;
		Code = string.Concat( (code ?? "").Where( c => c >= '1' && c <= '6' ).Distinct() );
		if ( Twin.IsValid() ) Twin.Code = Code;
	}

	void Go()
	{
		if ( Twin.IsValid() ) Teleport( Twin.GameObject );
	}

	[Rpc.Broadcast( NetFlags.HostOnly )]
	void Teleport( GameObject target )
	{
		if ( target.IsValid() ) _ = Send( target, WorldTransform, target.WorldTransform );
	}

	async Task Send( GameObject target, Transform from, Transform to )
	{
		var travellers = CapObeliskTransport.Begin( GameObject, target, Range, "tech/sodan_oblisk.wav" );
		await Task.DelaySeconds( 0.5f );
		CapObeliskTransport.Arrive( travellers, from, to );
	}
}

/// <summary>One key of a Sodan obelisk.</summary>
[Hide]
public sealed class CapSodanKey : Component, Component.IPressable
{
	public CapSodanObelisk Obelisk { get; set; }
	public int Number { get; set; }

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e )
	{
		if ( Number == 7 ) return CapFind.OwnedBy( GameObject, Connection.Local ) ? new IPressable.Tooltip( "Set the password", "password", null ) : null;
		if ( !Obelisk.Twin.IsValid() ) return new IPressable.Tooltip( "Sodan Obelisk", "change_history", "Place a second one: they pair up." );
		return new IPressable.Tooltip( $"{Number}", "dialpad", Obelisk.Code == "" ? "No password yet: its owner sets one with the PASS key below." : null );
	}

	bool IPressable.CanPress( IPressable.Event e ) => Obelisk.IsValid() && (Number == 7 || Obelisk.Twin.IsValid());
	bool IPressable.Press( IPressable.Event e ) { Obelisk.Press( Number ); return true; }
}
