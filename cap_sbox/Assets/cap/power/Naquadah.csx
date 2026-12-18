// Port of CAP's naquadah_generator, naq_gen_mk2 and naquadah_bottle
// (reference/cap_lua/lua/entities/naquadah_generator.lua, naq_gen_mk2.lua, naquadah_bottle.lua).
// Ported: capacities (naquadah × multiplier), On/Off by Use and by signal, "Disable Use", health and the
// explosion when destroyed, the Mk2 overload (Detonation counter, 5 s countdown, big blast).
// Not ported: the generation rate (a generator here is a store that only supplies while on, CAP fills a
// network buffer at Generate × multiplier per second), sounds, animations, the bottle's ammo on Use.

/// <summary>Naquadah generator Mk1: supplies energy while switched on.</summary>
[Title( "Naquadah Generator" ), Icon( "power" ), SignalOutput( Default = true )]
public class NaquadahGenerator : EnergySource, Component.IPressable
{
	public NaquadahGenerator()
	{
		Health = 100;
	}

	protected override double DefaultCapacity => EnergyRules.NaquadahGeneratorCapacity;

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
	void RequestOn( bool on ) => SetOn( on );

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) =>
		Stored <= 0 ? new IPressable.Tooltip( "Depleted", "battery_0_bar", null )
		: new IPressable.Tooltip( On ? "Switch off" : "Switch on", "power_settings_new", null );

	bool IPressable.CanPress( IPressable.Event e ) => !DisableUse && Stored > 0;

	bool IPressable.Press( IPressable.Event e )
	{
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

	protected override void OnUpdate()
	{
		if ( _core.IsValid() ) _core.Tint = CoreColor();
	}

	protected virtual Color CoreColor() => On && Stored > 0 ? new Color( 0.3f, 1f, 0.4f ) : new Color( 0.1f, 0.2f, 0.1f );
}

/// <summary>
/// Naquadah generator Mk2: far bigger, but running it under load for a minute overloads it, and an
/// overloaded generator can't be switched off: it explodes 5 seconds later.
/// </summary>
[Title( "Naquadah Generator Mk2" ), Icon( "power" ), SignalOutput( Default = true )]
public class NaquadahGeneratorMk2 : NaquadahGenerator
{
	public NaquadahGeneratorMk2()
	{
		ExplosionRadius = 2048; // ponytail: CAP's sat_blast_wave is not ported, a big explosion stands in
		ExplosionDamage = 5000;
	}

	protected override double DefaultCapacity => EnergyRules.NaquadahGeneratorMk2Capacity;

	/// <summary>CAP: health -= damage / 10.</summary>
	protected override float DamageScale => 0.1f;

	/// <summary>CAP's nuke_explode setting: off (or depleted), it blows up like an ordinary explosive.</summary>
	[Property, Group( "Generator" )] public bool AllowNuke { get; set; } = true;

	[Sync( SyncFlags.FromHost )] public int Detonation { get; private set; } = EnergyRules.OverloadStart;
	[Sync( SyncFlags.FromHost )] public bool Overloaded { get; private set; }
	int _countdown = EnergyRules.OverloadCountdown;
	TimeSince _second;

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog, Title( "Countdown" )]
	public SignalOutput CountdownSignal { get; set; } = new();

	protected override bool Locked => Overloaded;

	protected override void HostTick()
	{
		CountdownSignal.Emit( this, Overloaded ? _countdown : Detonation );
		if ( _second < 1 ) return;
		_second = 0;

		Detonation = EnergyRules.StepOverload( Detonation, On, SinceDrawn < 1, Overloaded );
		if ( Detonation >= EnergyRules.OverloadThreshold || Stored <= 0 ) return;

		Overloaded = true;
		if ( --_countdown <= 0 ) Explode(); // CAP: Bang
	}

	protected override void BeforeExplode()
	{
		if ( AllowNuke && Stored > 0 ) return;
		ExplosionRadius = 256;
		ExplosionDamage = 200;
	}

	protected override void BuildBody() =>
		Part( "body", "models/dev/box.vmdl", new Vector3( 0, 0, 20 ), new Vector3( 40, 40, 40 ), new Color( 0.3f, 0.3f, 0.35f ) );

	protected override Color CoreColor() => Overloaded ? new Color( 1f, 0.15f, 0.1f ) : base.CoreColor();
}

/// <summary>A small naquadah cell that supplies whatever draws from it. Shooting it makes it explode.</summary>
[Title( "Naquadah Bottle" ), Icon( "science" ), SignalOutput( Default = true )]
public class NaquadahBottle : EnergySource
{
	public NaquadahBottle()
	{
		Health = 50;
		ExplosionRadius = 192;
		ExplosionDamage = 100;
	}

	protected override double DefaultCapacity => EnergyRules.NaquadahBottleCapacity;

	/// <summary>CAP's "Disable" input.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, SignalInput, Title( "Disable" )]
	public bool Disabled { get; set; }

	public override bool Online => !Disabled;

	ModelRenderer _liquid;

	protected override void OnStart()
	{
		if ( !NeedsPlaceholder ) return;
		Part( "glass", "models/dev/box.vmdl", new Vector3( 0, 0, 6 ), new Vector3( 5, 5, 12 ), new Color( 0.7f, 0.8f, 0.9f, 0.5f ) );
		_liquid = Part( "liquid", "models/dev/box.vmdl", new Vector3( 0, 0, 5 ), new Vector3( 4, 4, 9 ), Color.Black, false ).Components.Get<ModelRenderer>();
	}

	protected override void OnUpdate()
	{
		if ( _liquid.IsValid() ) _liquid.Tint = Stored > 0 && !Disabled ? new Color( 0.2f, 1f, 0.3f ) : new Color( 0.15f, 0.2f, 0.15f );
	}
}
