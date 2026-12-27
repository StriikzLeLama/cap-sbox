// Port of CAP's zpmhub, sgc_zpm_hub and asuran_zpm_hub (reference/cap_lua/lua/entities/zpmhub.lua,
// sgc_zpm_hub.lua, asuran_zpm_hub.lua). The three share their logic and slot layout; only the look differs.
// Ported: CAP's slots (three on the Atlantis hub, one on the SGC and Asuran hubs) at CAP's heights; a ZPM that
// touches the hub goes in, slid out (CAP: Touch), and one spawned on the hub goes straight in; Use on the hub
// slides them all in (or all out), Use on a ZPM slides it out, or takes it off when it is out (CAP: UseZPM);
// the physgun pulls one off; only ZPMs slid in supply. Eject, outputs Active / Hub % / Hub Energy / ZPM n %.
// The slide (ZPMsMovement, about a second), the slide sounds and the idle hum are ported.
// The hub's lights are on while it supplies, and removing the hub leaves its ZPMs behind.
// Wire inputs as in CAP: only signals, Disable Sound, Deactivate and Eject per slot. Not ported: the hidden-text input.

public enum CapZpmHubStyle { Atlantis, Sgc, Asuran }

/// <summary>Holds ZPMs (Atlantis: three, SGC and Asuran: one) and supplies from those slid in.</summary>
[Title( "ZPM Hub" ), Icon( "battery_std" ), SignalOutput( Default = true )]
public class CapZpmHub : CapEnergySource, Component.IPressable
{
	protected override void OnFixedUpdate() => SourceTick();

	[Property] public CapZpmHubStyle Style { get; set; }

	/// <summary>Slot positions (CAP Positions/Position: F forward, R right, × 0.93) and heights: in, and how far a
	/// ZPM rises when slid out (zpmhub 41 + 10, sgc_zpm_hub 29.1 + 10, asuran_zpm_hub 36.1 + 13).</summary>
	Vector3[] Slots => Style == CapZpmHubStyle.Atlantis
		? new[] { new Vector3( -13 * 0.93f, 0, 41 ), new Vector3( 6.5f * 0.93f, 11.2f * 0.93f, 41 ), new Vector3( 6.5f * 0.93f, -11.2f * 0.93f, 41 ) }
		: new[] { new Vector3( 0, 0, Style == CapZpmHubStyle.Sgc ? 29.1f : 36.1f ) };
	float Travel => Style == CapZpmHubStyle.Asuran ? 13f : 10f;

	/// <summary>True when every ZPM is slid in (CAP: none at Dist 1).</summary>
	[Sync( SyncFlags.FromHost )] public bool SlidIn { get; private set; }

	[Property, Sync( SyncFlags.FromHost ), ClientEditable] public bool DisableUse { get; set; }

	/// <summary>CAP's "Disable Sound" input: no hum.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, SignalInput, Title( "Disable Sound" )] public bool Quiet { get; set; }

	public override void Settings( CapSettings s )
	{
		s.Flag( "ZPMs slid in", SlidIn, v => { SetActive( v ); } );
		s.Flag( "Only signals work it", DisableUse, v => { DisableUse = v; } );
		s.Flag( "Silent", Quiet, v => { Quiet = v; } );
	}

	/// <summary>Slot i's ZPM (null when empty).</summary>
	[Sync( SyncFlags.FromHost )] public NetList<CapZpm> Zpms { get; set; } = new();

	// Per slot: 0 = in, 1 = out (CAP Dist), and where it is heading (CAP Dir)
	[Sync( SyncFlags.FromHost )] public NetList<float> Dist { get; set; } = new();
	[Sync( SyncFlags.FromHost )] public NetList<float> Way { get; set; } = new();

	protected override void OnAwake()
	{
		base.OnAwake();
		if ( !Networking.IsHost ) return;
		while ( Dist.Count < 3 ) Dist.Add( 1f );
		while ( Way.Count < 3 ) Way.Add( 1f );
	}

	/// <summary>Where slot <paramref name="i"/> is, whatever the lists have received yet.</summary>
	public static float At( NetList<float> list, int i ) => i >= 0 && i < list.Count ? list[i] : 1f;

	/// <summary>True when <paramref name="zpm"/> is fully slid in, so the hub draws on it (CAP: HubLink at Dist 0).</summary>
	public bool Supplies( CapZpm zpm ) { var i = Zpms.IndexOf( zpm ); return i >= 0 && At( Dist, i ) <= 0f; }

	IEnumerable<CapZpm> InZpms => Zpms.Where( z => z.IsValid() && Supplies( z ) );

	public override bool Online => InZpms.Any();
	public override double Available => InZpms.Sum( z => Math.Max( z.Stored, 0 ) );

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog, Title( "ZPM 1 %" )] public SignalOutput Zpm1Signal { get; set; } = new();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog, Title( "ZPM 2 %" )] public SignalOutput Zpm2Signal { get; set; } = new();
	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog, Title( "ZPM 3 %" )] public SignalOutput Zpm3Signal { get; set; } = new();

	[SignalInput( Id = nameof( ToggleInput ), Default = true ), Title( "Slide in/out" )]
	public void ToggleInput() => SetActive( !SlidIn );

	[SignalInput( Id = nameof( EjectInput ) ), Title( "Eject" )]
	public void EjectInput() => Eject();

	// One input per slot, as CAP's "Deactivate ZPM n" and "Eject ZPM n"
	[SignalInput( Id = nameof( Out1Input ) ), Title( "Deactivate ZPM 1" )] public void Out1Input( bool on ) => Slide( 0, on );
	[SignalInput( Id = nameof( Out2Input ) ), Title( "Deactivate ZPM 2" )] public void Out2Input( bool on ) => Slide( 1, on );
	[SignalInput( Id = nameof( Out3Input ) ), Title( "Deactivate ZPM 3" )] public void Out3Input( bool on ) => Slide( 2, on );
	[SignalInput( Id = nameof( Eject1Input ) ), Title( "Eject ZPM 1" )] public void Eject1Input( bool on ) { if ( on ) EjectSlot( 0 ); }
	[SignalInput( Id = nameof( Eject2Input ) ), Title( "Eject ZPM 2" )] public void Eject2Input( bool on ) { if ( on ) EjectSlot( 1 ); }
	[SignalInput( Id = nameof( Eject3Input ) ), Title( "Eject ZPM 3" )] public void Eject3Input( bool on ) { if ( on ) EjectSlot( 2 ); }

	void Slide( int slot, bool outside ) { if ( Networking.IsHost && slot < Zpms.Count ) Way[slot] = outside ? 1f : 0f; }

	/// <summary>Only a ZPM that is out comes off.</summary>
	void EjectSlot( int slot ) { if ( Networking.IsHost && slot < Zpms.Count && Zpms[slot].IsValid() && Dist[slot] >= 1f ) Release( slot, pop: true ); }

	/// <summary>Slides every ZPM in or out (CAP Use: all in if any is out, else all out).</summary>
	public void SetActive( bool active )
	{
		if ( !Networking.IsHost ) { RequestActive( active ); return; }
		for ( var i = 0; i < Zpms.Count; i++ ) Way[i] = active ? 0f : 1f;
	}

	[Rpc.Host]
	public void RequestActive( bool active ) => SetActive( active );

	public override double Drain( double amount )
	{
		if ( !Networking.IsHost ) return 0;
		var zpms = InZpms.ToList();
		var plan = CapEnergyRules.Plan( zpms.Select( z => Math.Max( z.Stored, 0 ) ).ToArray(), amount );
		if ( plan is null ) return 0;
		for ( var i = 0; i < zpms.Count; i++ ) zpms[i].Drain( plan[i] );
		if ( amount > 0 ) MarkDrawn();
		return amount;
	}

	protected override void HostTick()
	{
		// Forget ZPMs that were removed, or pulled off with the physgun (CAP: the weld broke)
		for ( var i = Zpms.Count - 1; i >= 0; i-- )
		{
			var z = Zpms[i];
			if ( !z.IsValid() || z.GameObject.Parent != GameObject ) Release( i );
			else if ( z.Components.Get<Rigidbody>() is { MotionEnabled: true } ) Release( i, detach: true );
		}

		// Loose, the hub and its ZPMs are one body, or they push each other around; frozen, each ZPM can be pulled off
		if ( Components.Get<Rigidbody>() is { } hub )
			foreach ( var z in Zpms )
				if ( z.Components.Get<Rigidbody>( true ) is { } own && own.Enabled == hub.MotionEnabled ) { own.Enabled = !hub.MotionEnabled; own.Network.Refresh( own ); }

		// ZPMsMovement: 0.015 a tick at 66 ticks, so about a second end to end
		var slots = Slots;
		for ( var i = 0; i < Zpms.Count; i++ )
		{
			if ( Dist[i] != Way[i] && (Dist[i] == 0 || Dist[i] == 1) )
				CapFx.BroadcastSound( Way[i] == 0 ? "zpmhub/zpm_hub_slide_in.wav" : "zpmhub/zpm_hub_slide_out.wav", WorldPosition, 0.6f, 1f );
			if ( Dist[i] != Way[i] ) Dist[i] = Dist[i].Approach( Way[i], Time.Delta );
			Zpms[i].GameObject.LocalPosition = slots[i] + Vector3.Up * Travel * Dist[i];
		}
		SlidIn = Zpms.Count > 0 && Zpms.Select( ( z, i ) => Dist[i] ).All( d => d <= 0 );

		Capacity = slots.Length * CapEnergyRules.ZpmCapacity; // empty slots count, as in CAP's Hub %
		Stored = Zpms.Where( z => z.IsValid() ).Sum( z => Math.Max( z.Stored, 0 ) );

		var outputs = new[] { Zpm1Signal, Zpm2Signal, Zpm3Signal };
		for ( var i = 0; i < outputs.Length; i++ )
			outputs[i].Emit( this, i < Zpms.Count && Zpms[i].IsValid() ? (float)Zpms[i].Percent : -1f );

		if ( Zpms.Count < slots.Length && _sinceEject > 1 ) SnapTouchingZpm(); // CAP: CanEject, 1 s
	}

	TimeSince _sinceEject = 999;
	SoundHandle _idle;
	ModelRenderer _look;

	// SoundIdle: the hum while a ZPM is in and supplying (pitch 85, level 70)
	protected override void OnUpdate()
	{
		// CAP's skin 1 is dark. Its skin 2, for a hub at work, is the SGC's lit slot with its buttons off; the others have none: the lit one
		if ( !_look.IsValid() ) _look = GameObject.Children.FirstOrDefault( c => c.Name == "model" )?.Components.Get<ModelRenderer>();
		var skin = Zpms.Any( z => z.IsValid() && z.Lit ) ? (Style == CapZpmHubStyle.Sgc ? "skin2" : "default") : "skin1";
		if ( _look.IsValid() && _look.MaterialGroup != skin ) _look.MaterialGroup = skin;

		var hum = SlidIn && !Quiet;
		if ( hum && (!_idle.IsValid() || !_idle.IsPlaying) ) _idle = Sound.PlayFile( SoundFile.Load( "sounds/zpmhub/zpm_hub_idle.vsnd" ), 0.5f, 0.85f );
		else if ( !hum && _idle.IsValid() && _idle.IsPlaying ) _idle.Stop( 0.5f );
		if ( _idle.IsValid() ) _idle.Position = WorldPosition;
	}

	/// <summary>CAP Touch: a loose ZPM that touches the hub goes into the next free slot, out (Use slides it in).</summary>
	void SnapTouchingZpm()
	{
		var reach = (GameObject.Children.FirstOrDefault( c => c.Name == "model" ) ?? GameObject).GetBounds().Grow( 6f );
		var zpm = Scene.GetAllComponents<CapZpm>()
			.FirstOrDefault( z => !z.Hub.IsValid() && z.GameObject != GameObject && reach.Overlaps( z.GameObject.GetBounds() ) );
		if ( zpm is not null ) Insert( zpm );
	}

	/// <summary>Host: puts <paramref name="zpm"/> in the next free slot, slid out. False when the hub is full.</summary>
	public bool Insert( CapZpm zpm )
	{
		if ( !Networking.IsHost || Zpms.Count >= Slots.Length || zpm.Hub.IsValid() ) return false;
		var i = Zpms.Count;
		var go = zpm.GameObject;
		go.Network.TakeOwnership();
		if ( go.Components.Get<Rigidbody>() is { } body ) { body.Velocity = 0; body.MotionEnabled = false; }
		go.SetParent( GameObject, false );
		Dist[i] = Way[i] = 1f;
		go.LocalPosition = Slots[i] + Vector3.Up * Travel;
		go.LocalRotation = Rotation.Identity;
		zpm.Hub = this;
		Zpms.Add( zpm );
		CapFx.BroadcastSound( "zpmhub/zpm_power_up.wav", WorldPosition, 0.6f, 1f );
		return true;
	}

	/// <summary>Pops every ZPM out of the hub (CAP: EjectZPM).</summary>
	public void Eject()
	{
		if ( !Networking.IsHost ) { RequestEject(); return; }
		while ( Zpms.Count > 0 ) Release( Zpms.Count - 1, pop: true );
	}

	[Rpc.Host]
	public void RequestEject() => Eject();

	void Release( int index, bool pop = false, bool detach = false )
	{
		var zpm = Zpms[index];
		var slot = Slots[Math.Min( index, Slots.Length - 1 )];
		Zpms.RemoveAt( index );
		// Later slots move down one, as the list does
		for ( var i = index; i < Dist.Count - 1; i++ ) { Dist[i] = Dist[i + 1]; Way[i] = Way[i + 1]; }
		_sinceEject = 0;
		if ( !zpm.IsValid() ) return;
		zpm.Hub = null;
		var go = zpm.GameObject;
		if ( go.Components.Get<Rigidbody>( true ) is { Enabled: false } own ) { own.Enabled = true; own.Network.Refresh( own ); }
		if ( detach ) { go.SetParent( null, true ); return; }
		if ( !pop ) return;

		// CAP: out past the hub's edge (slot offset × 3.2), 12 above the slot; here clear of the hub, so it doesn't fall back in
		go.SetParent( null, true );
		var side = slot.WithZ( 0 ).IsNearZeroLength ? Vector3.Forward : slot.WithZ( 0 ).Normal;
		var radius = GameObject.Children.FirstOrDefault( c => c.Name == "model" )?.GetBounds().Size.WithZ( 0 ).Length * 0.5f ?? 30f;
		go.WorldPosition = WorldTransform.PointToWorld( side * (radius + 14) + Vector3.Up * (slot.z + 12) );
		if ( go.Components.Get<Rigidbody>() is { } body ) { body.MotionEnabled = true; body.Velocity = WorldRotation * side * 60; }
	}

	protected override void OnDestroy()
	{
		if ( _idle.IsValid() ) _idle.Stop( 0f ); // its ZPMs free themselves (Zpm.OnParentDestroy)
	}

	/// <summary>The hub's ZPM under the presser's aim, if any.</summary>
	public CapZpm Aimed( IPressable.Event e )
	{
		if ( e.Ray is not { } ray ) return null;
		var tr = Scene.Trace.Ray( ray, 200 ).IgnoreGameObjectHierarchy( e.Source.GameObject.Root ).Run();
		return tr.GameObject?.Components.Get<CapZpm>( FindMode.EverythingInSelfAndAncestors ) is { } z && Zpms.Contains( z ) ? z : null;
	}

	/// <summary>What Use does to <paramref name="z"/>, for its tooltip.</summary>
	public string PressLabel( CapZpm z ) => At( Way, Zpms.IndexOf( z ) ) == 0f ? "Slide this ZPM out" : "Take the ZPM out";

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e )
	{
		if ( Aimed( e ) is { } z ) return new IPressable.Tooltip( PressLabel( z ), "eject", z.Reading );
		if ( Zpms.Count == 0 ) return new IPressable.Tooltip( "ZPM Hub", "battery_std", Hint is null ? "Put a ZPM on it, or spawn one while looking at it" : $"Put a ZPM on it, or spawn one while looking at it   {Hint}" );
		return new IPressable.Tooltip( DisableUse ? "ZPM Hub" : SlidIn ? "Slide the ZPMs out" : "Slide the ZPMs in", "swap_vert", Hint is null ? Reading : $"{Reading}   {Hint}" );
	}

	bool IPressable.CanPress( IPressable.Event e ) => !DisableUse || Hint is not null;

	bool IPressable.Press( IPressable.Event e )
	{
		if ( Asked( "ZPM Hub" ) || DisableUse ) return true;
		if ( Aimed( e ) is { } z ) PressZpm( Zpms.IndexOf( z ) );
		else PressHub();
		return true;
	}

	/// <summary>CAP UseZPM: a ZPM that is in slides out; one that is out comes off the hub.</summary>
	[Rpc.Host]
	public void PressZpm( int i )
	{
		if ( i < 0 || i >= Zpms.Count ) return;
		if ( Dist[i] >= 1 && Way[i] >= 1 ) Release( i, pop: true );
		else Way[i] = 1f;
	}

	/// <summary>CAP Use: all in when any is out, else all out.</summary>
	[Rpc.Host]
	public void PressHub()
	{
		var anyOut = Zpms.Select( ( z, i ) => Way[i] ).Any( d => d >= 1 );
		SetActive( anyOut );
	}

	protected override void OnStart()
	{
		if ( !NeedsPlaceholder ) return;
		var tint = Style switch
		{
			CapZpmHubStyle.Sgc => new Color( 0.4f, 0.42f, 0.45f ),
			CapZpmHubStyle.Asuran => new Color( 0.25f, 0.3f, 0.45f ),
			_ => new Color( 0.55f, 0.5f, 0.35f ),
		};
		Part( "base", "models/dev/box.vmdl", new Vector3( 0, 0, 7 ), new Vector3( 40, 40, 14 ), tint );
	}
}

[Title( "SGC ZPM Hub" ), Icon( "battery_std" ), SignalOutput( Default = true )]
public class CapSgcZpmHub : CapZpmHub { public CapSgcZpmHub() { Style = CapZpmHubStyle.Sgc; } }

[Title( "Asuran ZPM Hub" ), Icon( "battery_std" ), SignalOutput( Default = true )]
public class CapAsuranZpmHub : CapZpmHub { public CapAsuranZpmHub() { Style = CapZpmHubStyle.Asuran; } }
