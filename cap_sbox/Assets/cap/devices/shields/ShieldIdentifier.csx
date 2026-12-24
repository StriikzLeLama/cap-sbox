// Port of CAP's shield_identifier.lua (Matspyder) and shield_core_button.lua.
// CAP lets everything constrained to an enabled identifier pass a shield of the same frequency.
// s&box has no constraint graph to walk here, so the identifier covers its own contraption (same root)
// and anything within <see cref="CapShieldIdentifier.Range"/> of it: put it on a ship, or carry it next to you.

/// <summary>
/// Lets its carrier through any <see cref="CapShield"/> tuned to the same frequency.
/// </summary>
[Title( "Shield Identifier" ), Icon( "badge" ), Pip( PipCategory.Device )]
public class CapShieldIdentifier : Component, Component.IPressable
{
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Range( 0, 1500 )]
	public int Frequency { get; set; }

	[Property, Sync( SyncFlags.FromHost ), ClientEditable]
	public bool IsOn { get; set; }

	[Property, Sync( SyncFlags.FromHost ), ClientEditable]
	public bool DisableUse { get; set; }

	/// <summary>Things this close count as carrying the identifier.</summary>
	[Property] public float Range { get; set; } = 128f;

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool( Default = true ), Title( "Activated" )]
	public SignalOutput ActivatedSignal { get; set; } = new();

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog, Title( "Active Frequency" )]
	public SignalOutput FrequencySignal { get; set; } = new();

	[SignalInput( Id = nameof( ActivateInput ), Default = true ), Title( "Activate" )]
	public void ActivateInput( bool on ) { if ( Networking.IsHost ) IsOn = on; }

	[SignalInput( Id = nameof( FrequencyInput ) ), Title( "Frequency" )]
	public void FrequencyInput( float f ) { if ( Networking.IsHost ) Frequency = (int)f.Clamp( 0, 1500 ); }

	/// <summary>Does an enabled identifier on <paramref name="frequency"/> cover <paramref name="go"/>?</summary>
	public static bool Identifies( Scene scene, GameObject go, int frequency ) =>
		scene.GetAllComponents<CapShieldIdentifier>().Any( i => i.IsOn && i.Frequency == frequency
			&& (i.GameObject.Root == go.Root || i.WorldPosition.Distance( go.WorldPosition ) <= i.Range) );

	ModelRenderer _light;

	protected override void OnStart()
	{
		if ( CapDeviceParts.HasModel( this ) ) return;
		CapDeviceParts.Part( GameObject, "body", CapDeviceParts.Box, new Vector3( 0, 0, 4 ), new Vector3( 12, 8, 8 ), new Color( 0.35f, 0.35f, 0.4f ) );
		_light = CapDeviceParts.Part( GameObject, "light", CapDeviceParts.Sphere, new Vector3( 0, 0, 9 ), new Vector3( 3, 3, 3 ), Color.Red, false ).Components.Get<ModelRenderer>();
	}

	protected override void OnUpdate()
	{
		if ( _light.IsValid() ) _light.Tint = IsOn ? Color.Green : Color.Red;
	}

	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost ) return;
		ActivatedSignal.Emit( this, IsOn );
		FrequencySignal.Emit( this, (float)Frequency );
	}

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) =>
		DisableUse ? null : new IPressable.Tooltip( "Shield Identifier", "badge", $"{(IsOn ? "On" : "Off")}, frequency {Frequency}" );

	bool IPressable.CanPress( IPressable.Event e ) => !DisableUse;

	/// <summary>CAP's window: its frequency, and the switch.</summary>
	bool IPressable.Press( IPressable.Event e )
	{
		var frequency = Frequency;
		CapWindow.Open( "Shield Identifier", GameObject )
			.Slider( "Frequency", 0, 1500, frequency, 1, v => { frequency = (int)v; } )
			.AddCommand( "Save", () => { SetFrequency( frequency ); } )
			.AddCommand( IsOn ? "Deactivate" : "Activate", () => { SetFrequency( frequency ); Toggle(); } );
		return true;
	}

	[Rpc.Host]
	void Toggle() { if ( !DisableUse ) IsOn = !IsOn; }

	[Rpc.Host]
	void SetFrequency( int frequency ) { if ( !DisableUse ) Frequency = frequency.Clamp( 0, 1500 ); }
}

/// <summary>
/// A button that switches the nearest shield (CAP: shield_core_button, linked to a shield core).
/// </summary>
[Title( "Shield Button" ), Icon( "smart_button" ), Pip( PipCategory.Control )]
public class CapShieldButton : Component, Component.IPressable
{
	[Property] public float LinkRange { get; set; } = 2000f;

	public CapShield Shield => Scene.GetAllComponents<CapShield>()
		.Where( s => s.WorldPosition.Distance( WorldPosition ) <= LinkRange )
		.OrderBy( s => s.WorldPosition.DistanceSquared( WorldPosition ) ).FirstOrDefault();

	[SignalInput( Id = nameof( PressInput ), Default = true ), Title( "Press" )]
	public void PressInput() { var s = Shield; s?.SetActive( !s.Active ); }

	protected override void OnStart()
	{
		if ( CapDeviceParts.HasModel( this ) ) return;
		CapDeviceParts.Part( GameObject, "panel", CapDeviceParts.Box, new Vector3( 0, 0, 20 ), new Vector3( 6, 16, 40 ), new Color( 0.75f, 0.7f, 0.55f ) );
		CapDeviceParts.Part( GameObject, "button", CapDeviceParts.Sphere, new Vector3( 4, 0, 30 ), new Vector3( 4, 8, 8 ), new Color( 0.3f, 0.6f, 1f ), false );
	}

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) =>
		Shield is { } s ? new IPressable.Tooltip( s.Active ? "Shield off" : "Shield on", "shield", null ) : new IPressable.Tooltip( "No shield in range", "link_off", null );

	bool IPressable.CanPress( IPressable.Event e ) => Shield.IsValid();

	bool IPressable.Press( IPressable.Event e ) { PressInput(); return true; }
}
