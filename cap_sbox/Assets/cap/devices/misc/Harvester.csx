// Wraith culling beam. Port of reference/cap_lua/lua/entities/wraith_harvester.lua and dart_harvester.lua
// (Catdaemon, aVoN; GPL, see LICENSE.md).
//
// While on, a beam takes loose props and players around where it hits (100 units, at most 5 things), hides them
// inside, and lets them out again where the beam points, one at a time. The people inside see the harvester from
// outside; its owner can get out alone (CAP: with the key of its tool). Not ported: energy use, the "allow
// constrained/frozen" settings, the shield hit, the dynamic light.

/// <summary>What one culling beam holds. Host only; used by <see cref="CapWraithHarvester"/> and the Dart.</summary>
public sealed class CapCullBeam
{
	public int MaxEnts { get; set; } = 5;
	public float Length { get; set; } = 1000f;

	readonly List<GameObject> _props = new();
	readonly List<Player> _players = new();
	TimeSince _tick;

	public int Count => _props.Count( p => p.IsValid() ) + _players.Count( p => p.IsValid() );

	public SceneTraceResult Trace( GameObject self, Vector3 from, Vector3 dir ) =>
		self.Scene.Trace.Ray( from, from + dir * Length ).IgnoreGameObjectHierarchy( self.Root ).Run();

	/// <summary>Host, every physics step whether the beam is on or not: the people inside travel with it.</summary>
	public void Carry( Vector3 at )
	{
		foreach ( var p in _players )
		{
			var fx = CapPlayerEffects.Find( p );
			if ( fx is not null ) fx.HoldAt = at;
		}
	}

	/// <summary>Each physics step while on: every 0.2 s, takes what is around the beam's end.</summary>
	public void Suck( GameObject self, Vector3 from, Vector3 dir )
	{
		if ( _tick < 0.2f ) return;
		_tick = 0;

		var tr = Trace( self, from, dir );
		var hit = tr.EndPosition;
		CapFx.BroadcastCullBeam( from, hit );
		if ( Count >= MaxEnts || from.Distance( hit ) <= 110f ) return;

		foreach ( var root in CapCombat.UnitsIn( self.Scene, hit, 100f ) )
		{
			if ( Count >= MaxEnts ) return;
			if ( root == self.Root || !root.IsValid() ) continue;
			if ( Spared( root ) || _let.TryGetValue( root, out var since ) && since < 0.7f ) continue;

			// Someone in a ship or a chair is out of its reach; not who lies there stunned
			var player = root.Components.Get<Player>( FindMode.EverythingInSelfAndDescendants );
			if ( player is not null && player.GameObject != root ) continue;
			player ??= root.Components.Get<CapStunnedBody>()?.Of;
			if ( player.IsValid() )
			{
				if ( CapCombat.IsUntouchable( player ) || _let.TryGetValue( player.GameObject, out since ) && since < 0.7f ) continue;
				var fx = CapPlayerEffects.For( player );
				if ( fx is null || fx.Harvested ) continue;
				fx.TakeIn( self, from );
				_players.Add( player );
			}
			else if ( (root.Components.Get<Rigidbody>() is { MotionEnabled: true } || root.Components.Get<Sandbox.Npcs.BaseNpc>() is not null) && !root.Tags.Has( "map" ) )
			{
				_props.Add( root );
				root.Enabled = false;
			}
			else continue;

			CapFx.BroadcastBeam( root.WorldPosition, from, Color.White, 20f );
			CapFx.BroadcastSound( "tech/wraith_cullbeam.wav", hit, 0.5f, 1.4f );
		}
	}

	/// <summary>CAP's list of what the beam never takes: gates, dialling devices, rings; and whatever carries someone.</summary>
	static bool Spared( GameObject root ) =>
		root.Components.Get<CapStargate>( FindMode.EverythingInSelfAndDescendants ) is not null
		|| root.Components.Get<CapDhd>( FindMode.EverythingInSelfAndDescendants ) is not null
		|| root.Components.Get<CapRingTransporter>( FindMode.EverythingInSelfAndDescendants ) is not null
		|| root.Components.GetAll<BaseChair>( FindMode.EverythingInSelfAndDescendants ).Any( s => s.IsOccupied );

	/// <summary>What has just been let out, and when: it isn't taken straight back.</summary>
	readonly Dictionary<GameObject, TimeSince> _let = new();

	/// <summary>Lets out one thing (or everything) where the beam points: <paramref name="first"/> if they are in there.</summary>
	public void Spit( GameObject self, Vector3 from, Vector3 dir, bool all, Player first = null )
	{
		if ( first is not null && _players.Remove( first ) ) _players.Insert( 0, first );
		var tr = Trace( self, from, dir );
		var at = tr.EndPosition + tr.Normal * 10f;
		_props.RemoveAll( p => !p.IsValid() );
		_players.RemoveAll( p => !p.IsValid() );

		while ( _props.Count + _players.Count > 0 )
		{
			if ( _players.Count > 0 )
			{
				var p = _players[0];
				_players.RemoveAt( 0 );
				CapPlayerEffects.For( p )?.LetOut( CapStunnedBody.StandingRoom( self.Scene, at ) );
				_let[p.GameObject] = 0;
			}
			else
			{
				var go = _props[0];
				_props.RemoveAt( 0 );
				go.WorldPosition = at + Vector3.Up * MathF.Max( 0f, -go.GetLocalBounds().Mins.z );
				go.WorldRotation = Rotation.Identity;
				go.Enabled = true;
				_let[go] = 0;
				if ( go.Components.Get<Rigidbody>() is { } rb ) rb.Velocity = Vector3.Zero;
			}
			CapFx.BroadcastBeam( from, at, Color.White, 20f );
			CapFx.BroadcastSound( "tech/wraith_cullbeam.wav", at, 0.6f, 1.6f );
			if ( !all ) break;
		}
	}
}

[Title( "Wraith Harvester" ), Icon( "blur_on" ), Pip( PipCategory.Device )]
public sealed class CapWraithHarvester : CapDevice, Component.IPressable, IPlayerControllable
{
	/// <summary>Beam straight down whatever way it's turned (CAP always_down); otherwise along its up axis.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable] public bool AlwaysDown { get; set; }
	[Property, Sync( SyncFlags.FromHost )] public bool On { get; set; }
	[Sync( SyncFlags.FromHost )] public int Stored { get; set; }

	/// <summary>The beam works while it is held (the tool's "Suck" key).</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Group( "Input" )] public ClientInput BeamKey { get; set; }
	/// <summary>Lets one out (the tool's "Spit" key).</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Group( "Input" )] public ClientInput SpitKey { get; set; }

	public bool HasCreatorInput => BeamKey.UsesCreator || SpitKey.UsesCreator;
	bool IPlayerControllable.CanControl( Player player ) => true;
	bool _held;

	void IPlayerControllable.OnControl()
	{
		if ( !Networking.IsHost ) return;
		var held = BeamKey.Down();
		if ( held != _held ) SetOn( held );
		_held = held;
		if ( SpitKey.Pressed() ) SpitInput();
	}

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog( Default = true ), Title( "Objects" )]
	public SignalOutput ObjectsSignal { get; set; } = new();

	readonly CapCullBeam _beam = new();
	SoundHandle _loop;

	Vector3 Dir => AlwaysDown ? Vector3.Down : WorldRotation.Up;

	/// <summary>CAP's was a vase of Half-Life 2, or another of its props. A small Wraith bomb, also for the copies of before.</summary>
	protected override void OnStart()
	{
		if ( CapDeviceParts.Wear( this, "models/assassin21/wraith_bomb/stunner_bomb.vmdl" ) is { } part ) part.LocalScale = 0.5f;
	}

	public override void Settings( CapSettings s )
	{
		s.Flag( "The beam always points down", AlwaysDown, v => { AlwaysDown = v; } );
	}

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) =>
		new IPressable.Tooltip( On ? "Stop the beam" : Stored > 0 ? $"Let one out ({Stored} inside)" : "Start the culling beam", "blur_on", Hint );
	bool IPressable.Press( IPressable.Event e )
	{
		if ( !Asked( "Wraith Harvester" ) ) Use();
		return true;
	}

	[Rpc.Host]
	void Use()
	{
		if ( On ) SetOn( false );
		else if ( Stored > 0 ) SpitInput();
		else SetOn( true );
	}

	[SignalInput( Id = nameof( SetOn ) ), Title( "On" )]
	public void SetOn( bool on )
	{
		if ( Networking.IsHost ) On = on;
	}

	[SignalInput( Id = nameof( SpitInput ) ), Title( "Spit" )]
	public void SpitInput()
	{
		if ( !Networking.IsHost ) return;
		_beam.Spit( GameObject, WorldPosition, Dir, false );
	}

	/// <summary>Host: its owner, caught in their own harvester, wants out. The beam stops, or it would take them back.</summary>
	public void LetOut( Player player )
	{
		On = false;
		_beam.Spit( GameObject, WorldPosition, Dir, false, player );
	}

	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost ) return;
		_beam.Carry( WorldPosition );
		if ( On ) _beam.Suck( GameObject, WorldPosition, Dir );
		var n = _beam.Count;
		if ( n != Stored ) { Stored = n; ObjectsSignal.Emit( this, (float)n ); }
	}

	protected override void OnUpdate()
	{
		if ( On && (!_loop.IsValid() || !_loop.IsPlaying) ) _loop = CapFx.Play( "tech/wraith_cullbeam", WorldPosition, 0.6f, 1f );
		else if ( !On && _loop.IsValid() && _loop.IsPlaying ) _loop.Stop( 1f );
		if ( _loop.IsValid() ) _loop.Position = WorldPosition;
	}

	protected override void OnDestroy()
	{
		if ( _loop.IsValid() ) _loop.Stop( 0f );
		if ( Networking.IsHost ) _beam.Spit( GameObject, WorldPosition, Dir, true );
	}
}
