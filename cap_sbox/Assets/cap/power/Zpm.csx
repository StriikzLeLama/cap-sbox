// Port of CAP's zpm_mk3 and tampered_zpm (reference/cap_lua/lua/entities/zpm_mk3.lua, tampered_zpm.lua).
// Ported: 88,000,000 capacity, Active/%/Energy outputs, the lit state while connected, hub slots, and the
// tampered ZPM's blast (60 s after it starts supplying, or under 10%: both can be set), the lit skins and the yellow glow. The
// tampered ZPM throws sparks while supplying. CAP's energy HUD is the tooltip.

/// <summary>Zero Point Module. Supplies devices near it, or the one it is wired to, or sits in a hub.</summary>
[Title( "ZPM" ), Icon( "battery_charging_full" ), SignalOutput( Default = true )]
public class CapZpm : CapEnergySource, Component.IPressable
{
	protected override void OnFixedUpdate() => SourceTick();

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) => Hub.IsValid()
		? new IPressable.Tooltip( Hub.PressLabel( this ), "eject", Reading )
		: new IPressable.Tooltip( Title, "battery_charging_full", Hint is null ? Reading : $"{Reading}   Use: options" );

	bool IPressable.CanPress( IPressable.Event e ) => Hub.IsValid() ? !Hub.DisableUse || Hint is not null : Hint is not null;

	bool IPressable.Press( IPressable.Event e )
	{
		if ( !Hub.IsValid() ) OpenSettings( Title );
		else if ( !Asked( Title ) && !Hub.DisableUse ) Hub.PressZpm( Hub.Zpms.IndexOf( this ) );
		return true;
	}

	/// <summary>The ZPM tool's "Capacity" slider.</summary>
	public override void Settings( CapSettings s ) => ChargeOption( s );

	protected virtual string Title => "ZPM MK 3";

	/// <summary>The hub it sits in is going: it stays where it is, loose.</summary>
	public override void OnParentDestroy()
	{
		if ( IsProxy || GameObject.Parent == Scene ) return;
		GameObject.SetParent( null, true );
		Hub = null;
		if ( Components.Get<Rigidbody>( true ) is { } body ) { body.Enabled = true; body.MotionEnabled = true; body.Network.Refresh( body ); }
	}

	protected override double DefaultCapacity => CapEnergyRules.ZpmCapacity;

	/// <summary>The hub this ZPM is plugged into; a hub supplies for its ZPMs.</summary>
	[Sync( SyncFlags.FromHost )] public CapZpmHub Hub { get; set; }

	public override bool Online => !Hub.IsValid();

	/// <summary>Lit while something drew from it in the last second (CAP: Connected, skin 1).</summary>
	public bool Lit => Stored > 0 && (Supplying || Hub.IsValid() && Hub.Supplies( this ));

	ModelRenderer _glow;
	ModelRenderer _look;
	PointLight _light;

	protected override void OnStart()
	{
		// Spawned on a hub (the spawn menu puts it where the player looks): straight into a free slot
		if ( Networking.IsHost && !Hub.IsValid() && GameObject.Parent == Scene )
		{
			var hub = Scene.GetAllComponents<CapZpmHub>().Where( h => h.WorldPosition.Distance( WorldPosition ) < 90f )
				.OrderBy( h => h.WorldPosition.Distance( WorldPosition ) ).FirstOrDefault();
			hub?.Insert( this );
		}
		if ( !NeedsPlaceholder ) return;
		Part( "base", "models/dev/box.vmdl", new Vector3( 0, 0, 2 ), new Vector3( 6, 6, 4 ), new Color( 0.5f, 0.45f, 0.3f ) );
		_glow = Part( "crystal", "models/dev/box.vmdl", new Vector3( 0, 0, 9 ), new Vector3( 4, 4, 10 ), GlowColor( false ) ).Components.Get<ModelRenderer>();
	}

	protected override void OnUpdate()
	{
		var lit = Lit;
		if ( _glow.IsValid() ) _glow.Tint = GlowColor( lit );
		if ( !_look.IsValid() ) _look = GameObject.Children.FirstOrDefault( c => c.Name == "model" )?.Components.Get<ModelRenderer>();
		if ( !_look.IsValid() ) return;
		var skin = Skin( lit );
		if ( _look.MaterialGroup != skin ) _look.MaterialGroup = skin;
		if ( !_light.IsValid() )
		{
			var go = new GameObject( GameObject, true, "light" ) { NetworkMode = NetworkMode.Never, Flags = GameObjectFlags.NotSaved, LocalPosition = Vector3.Up * 4f };
			_light = go.Components.Create<PointLight>();
			_light.Radius = 90f;
			_light.Shadows = false;
		}
		_light.Enabled = lit;
		_light.LightColor = GlowColor( true ) * 1.5f;
		if ( _shine.Count == 0 ) MakeShine();
		foreach ( var s in _shine ) if ( s.IsValid() ) s.Enabled = lit;
	}

	readonly List<SpriteRenderer> _shine = new();

	/// <summary>zpm_mk3.lua Draw: five glows along the crystal while something draws from it.</summary>
	void MakeShine()
	{
		var heights = new[] { 5f, 3f, 0f, -3f, -5f };
		var sizes = new[] { 9f, 9f, 8f, 7f, 6f };
		for ( var i = 0; i < 5; i++ )
		{
			var go = new GameObject( GameObject, true, "shine" ) { NetworkMode = NetworkMode.Never, Flags = GameObjectFlags.NotSaved, LocalPosition = Vector3.Up * heights[i] };
			var glow = go.Components.Create<SpriteRenderer>();
			glow.Sprite = CapFx.GlowSprite();
			glow.Size = sizes[i] * 1.4f;
			glow.Color = ShineColor * 0.6f;
			glow.Additive = true;
			glow.Lighting = false;
			glow.Shadows = false;
			glow.Billboard = SpriteRenderer.BillboardMode.Always;
			_shine.Add( glow );
		}
	}

	protected virtual Color ShineColor => new( 1f, 0.647f, 0f );

	/// <summary>zpm_mk3.lua Skin: 1 while something draws from it.</summary>
	protected virtual string Skin( bool lit ) => lit ? "skin1" : "default";

	protected virtual Color GlowColor( bool lit ) => lit ? new Color( 1f, 0.8f, 0.2f ) : new Color( 0.4f, 0.35f, 0.2f );
}

/// <summary>A ZPM tampered with by the Replicators/Ancients: it explodes once used.</summary>
[Title( "Tampered ZPM" ), Icon( "battery_alert" ), SignalOutput( Default = true )]
public class CapTamperedZpm : CapZpm
{
	public CapTamperedZpm()
	{
		Yield = 200; // tampered_zpm.lua Nuker
	}

	/// <summary>It blows when its charge falls under this while something draws from it. 0: never for that.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Range( 0f, 100f ), Title( "Explodes below (%)" )]
	public float ExplodeBelow { get; set; } = CapEnergyRules.TamperedCharge;

	/// <summary>It blows once something has drawn from it for this many seconds without a break. 0: never for that.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Range( 0f, 600f ), Title( "Explodes after (s)" )]
	public float ExplodeAfter { get; set; } = CapEnergyRules.TamperedFuse;

	public override void Settings( CapSettings s )
	{
		base.Settings( s );
		s.Number( "Explodes below this charge (%, 0: never)", ExplodeBelow, 0f, 100f, v => { ExplodeBelow = v; } );
		s.Number( "Explodes after (seconds of use, 0: never)", ExplodeAfter, 0f, 600f, v => { ExplodeAfter = v; } );
	}

	protected override string Title => "ZPM MK 3";
	protected override string Skin( bool lit ) => lit ? "skin3" : "skin2";
	protected override Color ShineColor => new( 110 / 255f, 200 / 255f, 222 / 255f );

	TimeSince _connectedFor;
	bool _connected;

	protected override void HostTick()
	{
		var supplying = Lit;
		if ( supplying && !_connected ) _connectedFor = 0;
		_connected = supplying;
		if ( !_connected ) return;

		// Sparks: a random spark off the casing while supplying (CAP: 1 in 30 a think)
		if ( Game.Random.Int( 1, 60 ) == 1 )
			CapFx.BroadcastEnergyImpact( WorldTransform.PointToWorld( Vector3.Random * 3f + Vector3.Up * 10f ), Vector3.Random.Normal, new Color( 1f, 0.85f, 0.5f ), 0.4f );

		// CAP: NukeInit, NukeInit at 1.5 s, Detonate at 4 s
		if ( CapEnergyRules.TamperedShouldBlow( Percent, _connectedFor, ExplodeBelow, ExplodeAfter ) ) _ = Detonate();
	}

	bool _detonating;

	async Task Detonate()
	{
		if ( _detonating ) return;
		_detonating = true;
		// tampered_zpm_nuke.lua: the air bends around it, twice
		CapFx.BroadcastRipple( WorldPosition, Vector3.Zero, Vector3.Zero, new Vector2( 5f, 5f ), new Vector2( 200f, 200f ), 4f, 0.2f, GameObject );
		await Task.DelaySeconds( 1.5f );
		if ( !this.IsValid() ) return;
		CapFx.BroadcastRipple( WorldPosition, Vector3.Zero, Vector3.Zero, new Vector2( 5f, 5f ), new Vector2( 125f, 125f ), 2.5f, 0.2f, GameObject );
		await Task.DelaySeconds( 2.5f );
		if ( this.IsValid() ) Explode();
	}

	protected override Color GlowColor( bool lit ) => lit ? new Color( 0.3f, 0.6f, 1f ) : new Color( 0.2f, 0.25f, 0.4f );
}
