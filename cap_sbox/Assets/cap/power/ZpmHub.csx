// Port of CAP's zpmhub, sgc_zpm_hub and asuran_zpm_hub (reference/cap_lua/lua/entities/zpmhub.lua,
// sgc_zpm_hub.lua, asuran_zpm_hub.lua). The three share their logic and slot layout; only the look differs.
// Ported: three slots a ZPM snaps into when brought close (CAP: Touch), Use slides them all in/out
// (in = the hub supplies from them), Eject, outputs Active / Hub % / Hub Energy / ZPM n %.
// The slide (10 units in about a second, ZPMsMovement), the slide sounds and the idle hum are ported.
// Not ported: per-slot Deactivate inputs, the hidden-text input.

public enum ZpmHubStyle { Atlantis, Sgc, Asuran }

/// <summary>Holds up to three ZPMs and supplies their combined energy while they are slid in.</summary>
[Title( "ZPM Hub" ), Icon( "battery_std" ), SignalOutput( Default = true )]
public class ZpmHub : EnergySource, Component.IPressable
{
	/// <summary>Slot positions from CAP (R = right, F = forward, × 0.93), on top of the hub.</summary>
	static readonly Vector3[] Slots =
	{
		new( -13 * 0.93f, 0, 14 ),
		new( 6.5f * 0.93f, 11.2f * 0.93f, 14 ),
		new( 6.5f * 0.93f, -11.2f * 0.93f, 14 ),
	};

	/// <summary>How close a ZPM must come to a free slot to snap in.</summary>
	const float SnapDistance = 16f;

	[Property] public ZpmHubStyle Style { get; set; }

	/// <summary>True when the ZPMs are slid in and supplying.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable] public bool SlidIn { get; set; } = true;

	[Property, Sync( SyncFlags.FromHost ), ClientEditable] public bool DisableUse { get; set; }

	[Sync( SyncFlags.FromHost )] public NetList<Zpm> Zpms { get; set; } = new();

	public override bool Online => SlidIn;
	public override double Available => Online ? Zpms.Where( z => z.IsValid() ).Sum( z => Math.Max( z.Stored, 0 ) ) : 0;

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog, Title( "ZPM 1 %" )] public SignalOutput Zpm1Signal { get; set; } = new();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog, Title( "ZPM 2 %" )] public SignalOutput Zpm2Signal { get; set; } = new();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog, Title( "ZPM 3 %" )] public SignalOutput Zpm3Signal { get; set; } = new();

	[SignalInput( Id = nameof( ToggleInput ), Default = true ), Title( "Slide in/out" )]
	public void ToggleInput() => SetActive( !SlidIn );

	[SignalInput( Id = nameof( EjectInput ) ), Title( "Eject" )]
	public void EjectInput() => Eject();

	public void SetActive( bool active )
	{
		if ( !Networking.IsHost ) { RequestActive( active ); return; }
		if ( SlidIn == active ) return;
		SlidIn = active;
		if ( Zpms.Count > 0 ) CapFx.BroadcastSound( active ? "zpmhub/zpm_hub_slide_in.wav" : "zpmhub/zpm_hub_slide_out.wav", WorldPosition, 0.6f, 1f );
	}

	[Rpc.Host]
	void RequestActive( bool active ) => SetActive( active );

	public override double Drain( double amount )
	{
		if ( !Networking.IsHost ) return 0;
		var zpms = Zpms.Where( z => z.IsValid() ).ToList();
		var plan = EnergyRules.Plan( zpms.Select( z => Math.Max( z.Stored, 0 ) ).ToArray(), amount );
		if ( plan is null ) return 0;
		for ( var i = 0; i < zpms.Count; i++ ) zpms[i].Drain( plan[i] );
		return amount;
	}

	protected override void HostTick()
	{
		// Forget ZPMs that were removed or pulled out with the physgun
		for ( var i = Zpms.Count - 1; i >= 0; i-- )
			if ( !Zpms[i].IsValid() || Zpms[i].GameObject.Parent != GameObject ) Release( i );
		// ZPMsMovement: 0.015 a tick at 66 ticks, so 10 units in about a second
		_slide = _slide.Approach( SlidIn ? 0f : 1f, Time.Delta );
		for ( var i = 0; i < Zpms.Count; i++ ) Zpms[i].GameObject.LocalPosition = SlotPosition( i ) + Vector3.Up * 10f * _slide; // close gaps

		Capacity = Slots.Length * EnergyRules.ZpmCapacity; // empty slots count, as in CAP's Hub %
		Stored = Zpms.Where( z => z.IsValid() ).Sum( z => Math.Max( z.Stored, 0 ) );

		var outputs = new[] { Zpm1Signal, Zpm2Signal, Zpm3Signal };
		for ( var i = 0; i < outputs.Length; i++ )
			outputs[i].Emit( this, i < Zpms.Count && Zpms[i].IsValid() ? (float)Zpms[i].Percent : -1f );

		if ( Zpms.Count < Slots.Length && _sinceEject > 1 ) SnapNearbyZpm(); // CAP: CanEject, 1 s
	}

	TimeSince _sinceEject = 999;
	float _slide;
	SoundHandle _idle;

	// SoundIdle: the hum while the ZPMs are in and supplying (pitch 85, level 70)
	protected override void OnUpdate()
	{
		var hum = SlidIn && Zpms.Count > 0;
		if ( hum && (!_idle.IsValid() || !_idle.IsPlaying) ) _idle = Sound.PlayFile( SoundFile.Load( "sounds/zpmhub/zpm_hub_idle.vsnd" ), 0.5f, 0.85f );
		else if ( !hum && _idle.IsValid() && _idle.IsPlaying ) _idle.Stop( 0.5f );
		if ( _idle.IsValid() ) _idle.Position = WorldPosition;
	}

	static Vector3 SlotPosition( int i ) => Slots[i] - Vector3.Up * 10; // sits half inside the hub

	void SnapNearbyZpm()
	{
		var slot = WorldTransform.PointToWorld( Slots[Zpms.Count] );
		var zpm = Scene.GetAllComponents<Zpm>()
			.FirstOrDefault( z => !z.Hub.IsValid() && z.WorldPosition.Distance( slot ) <= SnapDistance );
		if ( zpm is null ) return;

		var go = zpm.GameObject;
		go.Network.TakeOwnership();
		go.SetParent( GameObject, false );
		go.LocalPosition = SlotPosition( Zpms.Count );
		go.LocalRotation = Rotation.Identity;
		if ( go.Components.Get<Rigidbody>() is { } body ) body.MotionEnabled = false;
		zpm.Hub = this;
		Zpms.Add( zpm );
		CapFx.BroadcastSound( "zpmhub/zpm_power_up.wav", WorldPosition, 0.6f, 1f );
	}

	/// <summary>Pops every ZPM out of the hub (CAP: EjectZPM).</summary>
	public void Eject()
	{
		if ( !Networking.IsHost ) { RequestEject(); return; }
		_sinceEject = 0;
		while ( Zpms.Count > 0 ) Release( Zpms.Count - 1, pop: true );
	}

	[Rpc.Host]
	void RequestEject() => Eject();

	void Release( int index, bool pop = false )
	{
		var zpm = Zpms[index];
		Zpms.RemoveAt( index );
		if ( !zpm.IsValid() ) return;
		zpm.Hub = null;
		if ( !pop ) return;

		// CAP: out past the hub's edge, slot offset × 3.2, 53 units up
		var go = zpm.GameObject;
		go.SetParent( null, true );
		go.WorldPosition = WorldTransform.PointToWorld( Slots[index].WithZ( 0 ) * 3.2f + Vector3.Up * 53 );
		if ( go.Components.Get<Rigidbody>() is { } body ) body.MotionEnabled = true;
	}

	protected override void OnDestroy()
	{
		if ( _idle.IsValid() ) _idle.Stop( 0f );
		if ( Networking.IsHost ) Eject();
	}

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) =>
		new IPressable.Tooltip( SlidIn ? "Slide ZPMs out" : "Slide ZPMs in", "swap_vert", null );

	bool IPressable.CanPress( IPressable.Event e ) => !DisableUse;

	bool IPressable.Press( IPressable.Event e )
	{
		SetActive( !SlidIn );
		return true;
	}

	protected override void OnStart()
	{
		if ( !NeedsPlaceholder ) return;
		var tint = Style switch
		{
			ZpmHubStyle.Sgc => new Color( 0.4f, 0.42f, 0.45f ),
			ZpmHubStyle.Asuran => new Color( 0.25f, 0.3f, 0.45f ),
			_ => new Color( 0.55f, 0.5f, 0.35f ),
		};
		Part( "base", "models/dev/box.vmdl", new Vector3( 0, 0, 7 ), new Vector3( 40, 40, 14 ), tint );
	}
}

[Title( "SGC ZPM Hub" ), Icon( "battery_std" ), SignalOutput( Default = true )]
public class SgcZpmHub : ZpmHub { public SgcZpmHub() { Style = ZpmHubStyle.Sgc; } }

[Title( "Asuran ZPM Hub" ), Icon( "battery_std" ), SignalOutput( Default = true )]
public class AsuranZpmHub : ZpmHub { public AsuranZpmHub() { Style = ZpmHubStyle.Asuran; } }
