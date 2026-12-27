// Horizon weapons platform. Port of reference/cap_lua/lua/entities/horizon.lua and horizon_missile.lua
// (Iziraider, Madman07, Zup, aVoN, RononDex; CC BY-NC-SA 4.0 / GPL, see LICENSE.md).
//
// Use once: the four covers come off. Use again: ten warheads leave; six are real (a naquadah blast where they land),
// four are decoys (a small blast far away). The real ones go where the one who fired looks, spread out (CAP: wire
// HitPos inputs, otherwise random). Signal inputs: Engine (flies forward), Release Covers, Fire.
// Not ported: the HitPos vector inputs.

[Title( "Horizon" ), Icon( "rocket_launch" ), Pip( PipCategory.Device )]
public sealed class CapHorizon : Component, Component.IPressable
{
	// horizon.mdl attachments (on bones, so read from the .mdl), Source frame.
	static readonly Vector3[] Rockets =
	{
		new( 109.25f, 10.36f, 29.38f ), new( 109.25f, -10.06f, -33.47f ), new( 109.25f, -10.06f, 29.38f ), new( 109.25f, 10.36f, -33.47f ),
		new( 109.25f, -26.55f, -21.47f ), new( 109.25f, 26.94f, 17.5f ), new( 109.25f, 26.97f, -21.48f ), new( 109.25f, -26.59f, 17.41f ),
		new( 109.25f, 33.28f, -2.01f ), new( 109.25f, -32.88f, -1.99f ),
	};
	static readonly Vector3[] Engines = { new( -102.31f, -32.03f, -19.88f ), new( -102.31f, 31.95f, -19.98f ), new( -102.31f, 0.15f, 33.56f ) };

	[Sync( SyncFlags.FromHost )] public bool CoversOff { get; set; }
	[Sync( SyncFlags.FromHost )] public bool Fired { get; set; }
	[Sync( SyncFlags.FromHost )] public bool Engine { get; set; }

	readonly List<GameObject> _covers = new();
	readonly List<GameObject> _heads = new();
	bool _coversShown = true;
	SoundHandle _fly;

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) =>
		Fired ? null : new IPressable.Tooltip( CoversOff ? "Fire the warheads (where you look)" : "Release the covers", "rocket_launch", null );
	bool IPressable.Press( IPressable.Event e )
	{
		var at = CapDeviceParts.PresserAim( this, e, 60000f );
		Use( at.HasValue, at ?? Vector3.Zero );
		return true;
	}

	[Rpc.Host]
	void Use( bool aimed, Vector3 at )
	{
		if ( !CoversOff ) { ReleaseCovers(); return; }
		Fire( aimed ? at : (Vector3?)null );
	}

	[SignalInput( Id = nameof( EngineInput ) ), Title( "Engine" )]
	public void EngineInput( bool on ) { if ( Networking.IsHost && !Fired ) Engine = on; }

	[SignalInput( Id = nameof( ReleaseCovers ) ), Title( "Release Covers" )]
	public void ReleaseCovers()
	{
		if ( !Networking.IsHost || CoversOff ) return;
		CoversOff = true;
		CapFx.BroadcastSound( "horizon/horizon_missle_release cap.wav", WorldPosition, 1f, Game.Random.Float( 0.98f, 1.02f ) );
	}

	[SignalInput( Id = nameof( FireInput ) ), Title( "Fire" )]
	public void FireInput() => Fire( null );

	/// <summary>Host: launches the ten warheads; the six real ones aim around <paramref name="target"/> if given.</summary>
	public void Fire( Vector3? target )
	{
		if ( !Networking.IsHost || !CoversOff || Fired ) return;
		Fired = true;
		Engine = false;
		CapFx.BroadcastSound( "horizon/horizon_missle_smallrockets.wav", WorldPosition, 1f, 1f );
		if ( Components.Get<Rigidbody>() is { } rb ) rb.Velocity -= WorldRotation.Forward * 2000f; // recoil: CAP's 10000, that its engine caps

		for ( var i = 0; i < Rockets.Length; i++ )
		{
			var decoy = i >= 6;
			var random = WorldPosition.WithZ( 0 ) + new Vector3( Game.Random.Float( -1, 1 ), Game.Random.Float( -1, 1 ), 0 ) * 10000f;
			var aim = !decoy && target.HasValue ? target.Value + new Vector3( Game.Random.Float( -400, 400 ), Game.Random.Float( -400, 400 ), 0 ) : random;

			var go = new GameObject( true, "horizon_warhead" );
			go.WorldTransform = new Transform( WorldTransform.PointToWorld( Rockets[i] ), WorldRotation );
			var w = go.Components.Create<CapHorizonWarhead>();
			w.Target = aim;
			w.Decoy = decoy;
			w.Launcher = GameObject;
			w.Owner = CapCombat.PlayerOf( Scene, CapDeviceParts.OwnerOf( GameObject ) );
			go.NetworkSpawn();
		}
		_ = RemoveLater();
	}

	async Task RemoveLater()
	{
		await Task.DelaySeconds( 10f );
		if ( IsValid ) GameObject.Destroy();
	}

	protected override void OnStart()
	{
		for ( var i = 1; i <= 4; i++ ) _covers.Add( CapDeviceParts.CapModel( GameObject, "cover", $"models/iziraider/horizon/cover{i}.vmdl", Vector3.Zero ).GameObject );
		foreach ( var r in Rockets ) _heads.Add( CapDeviceParts.CapModel( GameObject, "warhead", "models/iziraider/horizon/warhead.vmdl", r, false ).GameObject );
	}

	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost || !Engine ) return;
		if ( Components.Get<Rigidbody>() is { } rb ) rb.Velocity = rb.Velocity.LerpTo( WorldRotation.Forward * 2000f, 2f * Time.Delta );
	}

	protected override void OnUpdate()
	{
		// RemoveCovers: they come loose and fall; gone after 10 s.
		if ( CoversOff && _coversShown )
		{
			_coversShown = false;
			foreach ( var c in _covers )
			{
				c.SetParent( null, true );
				c.Tags.Add( "horizon_cover" ); // the warheads leave between them
				c.Components.Create<CapFxLifetime>().Life = 10f; // on its own: the platform may be gone by then
				var rb = c.Components.Create<Rigidbody>();
				rb.Velocity = (c.WorldPosition + Vector3.Up * 20 - WorldPosition).Normal * 60f + Vector3.Random * 30f;
				rb.AngularVelocity = Vector3.Random;
			}
		}
		if ( Fired ) foreach ( var h in _heads ) h.Enabled = false;

		if ( Engine )
		{
			foreach ( var e in Engines ) CapFx.Glow( WorldTransform.PointToWorld( e ), new Color( 0.35f, 0.35f, 1f ), 60f, 0.05f );
			if ( !_fly.IsValid() || !_fly.IsPlaying ) _fly = Sound.PlayFile( SoundFile.Load( "sounds/horizon/horizon_missle_fly.vsnd" ), 0.8f, 1f );
		}
		else if ( _fly.IsValid() && _fly.IsPlaying ) _fly.Stop( 0.5f );
		if ( _fly.IsValid() ) _fly.Position = WorldPosition;
	}

	protected override void OnDestroy()
	{
		if ( _fly.IsValid() ) _fly.Stop( 0f );
	}
}

/// <summary>horizon_missile: flies out, then homes on <see cref="Target"/>; a naquadah blast (or a small one for decoys).</summary>
[Title( "Horizon Warhead" ), Icon( "rocket" ), Hide]
public sealed class CapHorizonWarhead : Component
{
	[Sync( SyncFlags.FromHost )] public Vector3 Target { get; set; }
	[Sync( SyncFlags.FromHost )] public bool Decoy { get; set; }
	public GameObject Launcher { get; set; }
	/// <summary>Whose it is: it can outlive its platform.</summary>
	public Player Owner { get; set; }

	TimeSince _alive, _whistled;
	float _speed = 100f;

	protected override void OnStart()
	{
		_alive = 0;
		CapDeviceParts.CapModel( GameObject, "model", "models/iziraider/horizon/warhead.vmdl", Vector3.Zero, false );
	}

	protected override void OnUpdate()
	{
		CapFx.Glow( WorldPosition - WorldRotation.Forward * 20f, new Color( 1f, 0.9f, 0.75f ), 10f, 0.05f );
		if ( _whistled < 0.6f || _alive < 0.5f || !Scene.Camera.IsValid() || Scene.Camera.WorldPosition.Distance( WorldPosition ) > 700f ) return;
		_whistled = 0;
		CapFx.Sound( "weapons/drone_flyby.mp3", WorldPosition, 0.9f, Game.Random.Float( 0.8f, 1.2f ) );
	}

	protected override void OnFixedUpdate()
	{
		if ( IsProxy ) return;
		if ( _alive > 40f ) { Blast( WorldPosition ); return; }

		// The drone base: speeds up, flies straight for a moment, then turns towards the target.
		_speed = MathF.Min( _speed + 1000f * Time.Delta, 1000f );
		if ( _alive > 1f )
		{
			var want = Rotation.LookAt( Target - WorldPosition );
			WorldRotation = Rotation.Slerp( WorldRotation, want, 2f * Time.Delta );
		}
		var from = WorldPosition;
		var to = from + WorldRotation.Forward * _speed * Time.Delta;
		var tr = Scene.Trace.Ray( from, to ).IgnoreGameObjectHierarchy( GameObject ).IgnoreGameObjectHierarchy( Launcher.IsValid() ? Launcher : GameObject ).WithoutTags( "horizon_cover" ).Run();
		if ( tr.Hit && _alive > 0.3f ) { Blast( tr.EndPosition ); return; }
		WorldPosition = to;
		if ( to.Distance( Target ) < 60f ) Blast( to );
	}

	void Blast( Vector3 pos )
	{
		if ( Decoy ) CapDeviceParts.Explode( GameObject, pos, 200f, 150f );
		else
		{
			// gate_nuke Setup( pos, 100 )
			CapNaquadahBlast.At( Scene, GameObject, pos, 100f, Owner.IsValid() ? Owner.GameObject : null );
		}
		GameObject.Destroy();
	}
}
