// Port of CAP's dhd_base (reference/cap_lua/lua/entities/dhd_base): links to the nearest gate
// (FindDHD range), fast-dials it, and closes an outbound wormhole on the next press.
// The symbol keypad menu is not ported yet: the address is typed into the DHD's inspector (Pips / C menu).

/// <summary>
/// Dial Home Device. Press it to dial <see cref="DialAddress"/>, press again to close the wormhole.
/// </summary>
[Title( "DHD" ), Icon( "dialpad" )]
public class Dhd : Component, Component.IPressable
{
	/// <summary>CAP links a DHD to a gate within this many units.</summary>
	[Property] public float LinkRange { get; set; } = 1000f;

	/// <summary>The address to dial: 6 symbols then '#', or 8/9 symbols for other groups.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Title( "Address to dial" )]
	public string DialAddress { get; set; } = "";

	/// <summary>The linked gate, the nearest one in range.</summary>
	public Stargate Gate => Stargate.FindAll( Scene )
		.Where( g => g.WorldPosition.Distance( WorldPosition ) <= LinkRange )
		.OrderBy( g => g.WorldPosition.DistanceSquared( WorldPosition ) )
		.FirstOrDefault();

	[SignalInput( Id = nameof( DialInput ), Default = true ), Title( "Dial" )]
	public void DialInput() => Gate?.Dial( DialAddress, fast: true );

	[SignalInput( Id = nameof( CloseInput ) ), Title( "Close" )]
	public void CloseInput() => Gate?.Close();

	protected override void OnStart() => BuildPlaceholder();

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e )
	{
		var gate = Gate;
		if ( !gate.IsValid() ) return new IPressable.Tooltip( "No stargate in range", "link_off", null );
		if ( gate.IsActive && gate.Outbound ) return new IPressable.Tooltip( "Close wormhole", "close", null );
		if ( gate.State != GateState.Idle ) return null;
		return new IPressable.Tooltip( string.IsNullOrEmpty( DialAddress ) ? "Set an address (C menu)" : $"Dial {DialAddress}", "dialpad", null );
	}

	bool IPressable.CanPress( IPressable.Event e ) => Gate.IsValid();

	bool IPressable.Press( IPressable.Event e )
	{
		var gate = Gate;
		if ( !gate.IsValid() ) return false;
		if ( gate.IsActive && gate.Outbound ) gate.Close();
		else gate.Dial( DialAddress, fast: true );
		return true;
	}

	// ponytail: placeholder pedestal + dome from dev models, replaced when the DHD model is converted.
	void BuildPlaceholder()
	{
		if ( Components.Get<ModelRenderer>() is not null ) return; // a real model was set on the prefab
		var box = Model.Load( "models/dev/box.vmdl" );
		var sphere = Model.Load( "models/dev/sphere.vmdl" );

		Part( "pedestal", box, new Vector3( 0, 0, 20 ), new Vector3( 30, 30, 40 ), new Color( 0.4f, 0.35f, 0.3f ), true );
		Part( "dome", sphere, new Vector3( 0, 0, 44 ), new Vector3( 16, 16, 8 ), new Color( 0.9f, 0.15f, 0.1f ), false );
	}

	void Part( string name, Model model, Vector3 pos, Vector3 size, Color tint, bool solid )
	{
		var go = new GameObject( GameObject, true, name ) { NetworkMode = NetworkMode.Never, LocalPosition = pos };
		var mr = go.Components.Create<ModelRenderer>();
		mr.Model = model;
		mr.Tint = tint;
		go.LocalScale = size / model.Bounds.Size;
		if ( solid ) go.Components.Create<BoxCollider>().Scale = model.Bounds.Size;
	}
}
