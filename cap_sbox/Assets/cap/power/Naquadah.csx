// Port of CAP's naquadah_generator, naq_gen_mk2 and naquadah_bottle
// (reference/cap_lua/lua/entities/naquadah_generator.lua, naq_gen_mk2.lua, naquadah_bottle.lua).
// Ported: capacities (naquadah × multiplier), On/Off by Use and by signal, "Disable Use", health and the
// explosion when destroyed, the Mk2 overload (Detonation counter, 5 s countdown on its owner's screen, big blast),
// the Mk1's opening casing, the Mk2's skins (off, on, overloaded). CAP's energy HUD is the tooltip.
// Not ported: the generation rate (a generator here is a store that only supplies while on, CAP fills a
// network buffer at Generate × multiplier per second), the bottle's ammo on Use.

/// <summary>Naquadah generator Mk1: supplies energy while switched on.</summary>
[Title( "Naquadah Generator" ), Icon( "power" ), SignalOutput( Default = true )]
public class CapNaquadahGenerator : CapEnergySource, Component.IPressable
{
	protected override void OnFixedUpdate() => SourceTick();

	public CapNaquadahGenerator()
	{
		Health = 100f;
	}

	protected override double DefaultCapacity => CapEnergyRules.NaquadahGeneratorCapacity;

	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Group( "Generator" )] public bool On { get; set; }

	/// <summary>CAP's "Disable Use" input: only signals can switch it.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Group( "Generator" )] public bool DisableUse { get; set; }

	public override bool Online => On && Stored > 0;

	/// <summary>Can't be switched off (the Mk2 when overloaded).</summary>
	protected virtual bool Locked => false;

	[SignalInput( Id = nameof( ToggleInput ), Default = true ), Title( "On/Off" )]
	public void ToggleInput() => SetOn( !On );

	public void SetOn( bool on )
	{
		if ( !Networking.IsHost ) { RequestOn( on ); return; }
		if ( Stored <= 0 || !on && Locked ) return;
		On = on;
	}

	[Rpc.Host]
	public void RequestOn( bool on ) => SetOn( on );

	/// <summary>What its window is called.</summary>
	protected virtual string Label => "Naquadah Generator";

	public override void Settings( CapSettings s )
	{
		ChargeOption( s );
		s.Flag( "Only signals switch it", DisableUse, v => { DisableUse = v; } );
	}

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) =>
		Locked ? new IPressable.Tooltip( "Systems aren't responding! Explosion is imminent", "warning", Reading )
		: Stored <= 0 ? new IPressable.Tooltip( "Depleted", "battery_0_bar", Hint )
		: new IPressable.Tooltip( DisableUse ? Label : On ? "Switch off" : "Switch on", "power_settings_new", Hint is null ? Reading : $"{Reading}   {Hint}" );

	bool IPressable.CanPress( IPressable.Event e ) => !DisableUse && Stored > 0 || Hint is not null;

	bool IPressable.Press( IPressable.Event e )
	{
		if ( Asked( Label ) || DisableUse ) return true;
		SetOn( !On );
		return true;
	}

	ModelRenderer _core;

	protected override void OnStart()
	{
		if ( !NeedsPlaceholder ) return;
		BuildBody();
		_core = Part( "core", "models/dev/sphere.vmdl", new Vector3( 0, 0, 30 ), new Vector3( 14, 14, 14 ), Color.Black, false ).Components.Get<ModelRenderer>();
	}

	protected virtual void BuildBody() =>
		Part( "body", "models/dev/box.vmdl", new Vector3( 0, 0, 15 ), new Vector3( 30, 30, 30 ), new Color( 0.35f, 0.38f, 0.35f ) );

	ModelRenderer _look;
	bool _wasOn;

	protected override void OnUpdate()
	{
		if ( _core.IsValid() ) _core.Tint = CoreColor();
		if ( !_look.IsValid() ) _look = GameObject.Children.FirstOrDefault( c => c.Name == "model" )?.Components.Get<ModelRenderer>();
		if ( _look.IsValid() ) Look( _look );
	}

	/// <summary>Mk1: the casing opens when it runs ("close": CAP's names are the wrong way round).</summary>
	public virtual void Look( ModelRenderer model )
	{
		var on = On && Stored > 0;
		if ( on == _wasOn || model is not SkinnedModelRenderer casing ) return;
		_wasOn = on;
		casing.Sequence.Looping = false;
		casing.Sequence.Name = on ? "close" : "open";
		casing.Sequence.Time = 0;
	}

	protected virtual Color CoreColor() => On && Stored > 0 ? new Color( 0.3f, 1f, 0.4f ) : new Color( 0.1f, 0.2f, 0.1f );
}

/// <summary>
/// Naquadah generator Mk2: far bigger, but running it under load for a minute overloads it, and an
/// overloaded generator can't be switched off: it explodes 5 seconds later.
/// </summary>
[Title( "Naquadah Generator Mk2" ), Icon( "power" ), SignalOutput( Default = true )]
public class CapNaquadahGeneratorMk2 : CapNaquadahGenerator
{
	protected override double DefaultCapacity => CapEnergyRules.NaquadahGeneratorMk2Capacity;

	protected override string Label => "Naquadah Generator Mk2";

	public override void Settings( CapSettings s )
	{
		base.Settings( s );
		s.Flag( "Nuclear blast when it goes", AllowNuke, v => { AllowNuke = v; } );
	}

	/// <summary>CAP: health -= damage / 10.</summary>
	protected override float DamageScale => 0.1f;

	/// <summary>CAP's nuke_explode setting: off (or depleted), it blows up like an ordinary explosive.</summary>
	[Property, Group( "Generator" )] public bool AllowNuke { get; set; } = true;

	[Sync( SyncFlags.FromHost )] public int Detonation { get; private set; } = CapEnergyRules.OverloadStart;
	[Sync( SyncFlags.FromHost )] public bool Overloaded { get; private set; }
	int _countdown = CapEnergyRules.OverloadCountdown;
	TimeSince _second;

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog, Title( "Countdown" )]
	public SignalOutput CountdownSignal { get; set; } = new();

	protected override bool Locked => Overloaded;

	protected override void HostTick()
	{
		CountdownSignal.Emit( this, Overloaded ? _countdown : Detonation );
		if ( _second < 1 ) return;
		_second = 0;

		Detonation = CapEnergyRules.StepOverload( Detonation, On, SinceDrawn < 1, Overloaded );
		if ( Detonation >= CapEnergyRules.OverloadThreshold || Stored <= 0 ) return;

		Overloaded = true;
		Warn( _countdown );
		if ( --_countdown <= 0 ) Explode(); // CAP: Bang
	}

	/// <summary>CAP prints the countdown on its owner's screen; here everyone near it is warned too.</summary>
	[Rpc.Broadcast( NetFlags.HostOnly )]
	void Warn( int left )
	{
		_warning = left;
		_warned = 0;
	}

	int _warning;
	TimeSince _warned = 100f;

	public override void Look( ModelRenderer model )
	{
		var skin = Overloaded ? "skin2" : On && Stored > 0 ? "skin1" : "default";
		if ( model.MaterialGroup != skin ) model.MaterialGroup = skin;
		if ( _warned > 1.2f || !Scene.Camera.IsValid() ) return;
		if ( Components.Get<Ownable>()?.Owner != Connection.Local && Scene.Camera.WorldPosition.Distance( WorldPosition ) > 1500f ) return;
		DebugOverlay.ScreenText( new Vector2( Screen.Width * 0.5f, Screen.Height * 0.35f ), $"Naquadah Generator overloads in: {_warning}", 28, TextFlag.Center, new Color( 1f, 0.35f, 0.2f ) );
	}

	protected override void BeforeExplode()
	{
		Yield = 0; // 100 in what was saved with the first versions
		if ( AllowNuke && Stored > 0 )
		{
			CapSatelliteBlast.At( Scene, WorldPosition + WorldRotation.Up * 15f, null );
			ExplosionRadius = 0;
			return;
		}
		ExplosionRadius = 256;
	}

	protected override void BuildBody() =>
		Part( "body", "models/dev/box.vmdl", new Vector3( 0, 0, 20 ), new Vector3( 40, 40, 40 ), new Color( 0.3f, 0.3f, 0.35f ) );

	protected override Color CoreColor() => Overloaded ? new Color( 1f, 0.15f, 0.1f ) : base.CoreColor();
}

/// <summary>A small naquadah cell that supplies whatever draws from it. Shooting it makes it explode.</summary>
[Title( "Naquadah Bottle" ), Icon( "science" ), SignalOutput( Default = true )]
public class CapNaquadahBottle : CapEnergySource, Component.IPressable
{
	protected override void OnFixedUpdate() => SourceTick();

	public CapNaquadahBottle()
	{
		Health = 50f;
		ExplosionRadius = 192;
	}

	protected override double DefaultCapacity => CapEnergyRules.NaquadahBottleCapacity;
	string _wears = "";

	/// <summary>CAP's "Disable" input.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, SignalInput, Title( "Disable" )]
	public bool Disabled { get; set; }

	public override bool Online => !Disabled;

	public override void Settings( CapSettings s )
	{
		ChargeOption( s );
		s.Flag( "Disabled", Disabled, v => { Disabled = v; } );
	}

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) => new IPressable.Tooltip( Disabled ? "Naquadah Bottle (disabled)" : "Naquadah Bottle", "battery_charging_full", Hint is null ? Reading : $"{Reading}   Use: options" );
	bool IPressable.CanPress( IPressable.Event e ) => Hint is not null;
	bool IPressable.Press( IPressable.Event e ) { OpenSettings( "Naquadah Bottle" ); return true; }

	ModelRenderer _liquid, _look;

	protected override void OnStart()
	{
		if ( !NeedsPlaceholder ) return;
		Part( "glass", "models/dev/box.vmdl", new Vector3( 0, 0, 6 ), new Vector3( 5, 5, 12 ), new Color( 0.7f, 0.8f, 0.9f, 0.5f ) );
		_liquid = Part( "liquid", "models/dev/box.vmdl", new Vector3( 0, 0, 5 ), new Vector3( 4, 4, 9 ), Color.Black, false ).Components.Get<ModelRenderer>();
	}

	protected override void OnUpdate()
	{
		if ( _liquid.IsValid() ) _liquid.Tint = Stored > 0 && !Disabled ? new Color( 0.2f, 1f, 0.3f ) : new Color( 0.15f, 0.2f, 0.15f );
		// naquadah_bottle.lua: it glows all over while something draws from it, and is dull once empty
		if ( !_look.IsValid() ) _look = GameObject.Children.FirstOrDefault( c => c.Name == "model" )?.Components.Get<ModelRenderer>();
		if ( !_look.IsValid() ) return;
		var want = Stored <= 0 ? "base" : Supplying && !Disabled ? "liquid" : "";
		if ( _wears == want ) return;
		_wears = want;
		_look.MaterialOverride = want == "" ? null : Material.Load( want == "base" ? "materials/models/sandeno/base.vmat" : "materials/models/sandeno/liquid.vmat" );
	}
}
