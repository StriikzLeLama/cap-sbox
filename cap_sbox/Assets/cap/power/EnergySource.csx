// CAP's energy rides on Resource Distribution / Life Support (StarGate.WireRD, lua/stargate/server):
// sources AddResource/SupplyResource "energy" into a linked network and devices ConsumeResource from it.
// s&box has neither, so this is a small replacement: a source holds its own energy (synced from the host),
// and a device draws from the source wired to it, or else from the sources near it. See README.md.

/// <summary>
/// Something that holds energy: ZPMs, hubs, naquadah generators and bottles, the black hole.
/// The host owns <see cref="Stored"/>. Devices draw with <see cref="CapEnergy.TryDraw"/>.
/// </summary>
// s&box scripts can't be abstract or implement IDamageable: never add this component by itself.
public class CapEnergySource : CapDevice
{
	// ponytail: double, not float: at 88,000,000 a float can't count small drains.
	[Property, Sync( SyncFlags.FromHost ), Group( "Energy" )] public double Capacity { get; set; }
	[Property, Sync( SyncFlags.FromHost ), Group( "Energy" )] public double Stored { get; set; }

	/// <summary>Capacity a freshly spawned source starts with, full (CAP's StarGate.CFG defaults).</summary>
	protected virtual double DefaultCapacity => 0;

	/// <summary>Something drew from it in the last second (CAP's "Connected"), synced for the visuals.</summary>
	[Sync( SyncFlags.FromHost )] public bool Supplying { get; private set; }

	/// <summary>Damage taken is multiplied by this (the Mk2 takes a tenth).</summary>
	protected virtual float DamageScale => 1f;

	/// <summary>Never runs out (the black hole).</summary>
	public virtual bool Infinite => false;

	/// <summary>False while the source can't supply: a generator switched off, a ZPM sitting in a hub.</summary>
	public virtual bool Online => true;

	public virtual double Available => !Online ? 0 : Infinite ? double.MaxValue : Math.Max( Stored, 0 );
	/// <summary>What CAP's energy HUD shows when you look at it, for the tooltips.</summary>
	public string Reading => Infinite ? "Endless energy" : $"{(Stored <= 0 ? "Depleted" : Supplying ? "Connected" : "Disconnected")}   {Percent:0.##} %   {Stored:N0} energy";
	public double Percent => Infinite ? 100 : Capacity > 0 ? Stored / Capacity * 100 : 0;

	/// <summary>Seconds since a device last drew from this source (CAP's "Connected").</summary>
	public TimeSince SinceDrawn { get; private set; } = 999;

	/// <summary>For a source that gives out what others hold (a ZPM hub): it is supplying too.</summary>
	protected void MarkDrawn() => SinceDrawn = 0;

	/// <summary>The "Charge" row of a source's options (CAP's ZPM tool has it).</summary>
	public void ChargeOption( CapSettings s ) => s.Number( "Charge (%)", (float)Percent, 0f, 100f, v => { Stored = Capacity * v / 100.0; } );

	// ---- Destruction (naquadah generator: health 100, bottle: 50) ---------------------------------

	/// <summary>Damage it takes to blow it up. 0 means it can't be destroyed.</summary>
	[Property, Group( "Explosion" )] public float Health { get; set; }
	[Property, Group( "Explosion" )] public float ExplosionRadius { get; set; } = 256;
	/// <summary>None in CAP: a generator or a bottle that blows up is only seen and heard.</summary>
	[Property, Group( "Explosion" )] public float ExplosionDamage { get; set; }
	/// <summary>Goes up in a naquadah blast of this yield (the bomb's is 10 to 100) instead of an ordinary explosion; 0: no.</summary>
	[Property, Group( "Explosion" )] public float Yield { get; set; }

	// ---- Signals (CAP's wire outputs: Active, "<name> %", "<name> Energy") -------------------------

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool, Title( "Active" )]
	public SignalOutput ActiveSignal { get; set; } = new();

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog, Title( "Percent" )]
	public SignalOutput PercentSignal { get; set; } = new();

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog, Title( "Energy" )]
	public SignalOutput EnergySignal { get; set; } = new();

	bool _exploded;

	/// <summary>Takes up to <paramref name="amount"/> and returns what was taken. Host only.</summary>
	public double Take( double amount ) => Online ? Drain( amount ) : 0;

	/// <summary>Takes energy whether or not the source is <see cref="Online"/> (a hub draining its ZPMs).</summary>
	public virtual double Drain( double amount )
	{
		if ( !Networking.IsHost || amount <= 0 ) return 0;
		var got = Infinite ? amount : Math.Min( amount, Math.Max( Stored, 0 ) );
		if ( !Infinite ) Stored -= got;
		if ( got > 0 ) SinceDrawn = 0;
		return got;
	}

	protected override void OnAwake()
	{
		if ( Networking.IsHost && Capacity <= 0 && DefaultCapacity > 0 ) Capacity = Stored = DefaultCapacity;
		CapHull.Add( GameObject, d => TakeDamage( d.Damage ) );
	}

	/// <summary>
	/// One tick of any source: each class right under this one calls it from its own OnFixedUpdate.
	/// It can't be this class's OnFixedUpdate: a class between two others that has one makes the engine (26.12.18, its issue
	/// 12936) throw out every script of every addon as soon as another addon writes "global::" in a declaration.
	/// </summary>
	protected void SourceTick()
	{
		if ( !Networking.IsHost ) return;
		Supplying = SinceDrawn < 1;
		ActiveSignal.Emit( this, Online && Available > 0 );
		PercentSignal.Emit( this, (float)Percent );
		EnergySignal.Emit( this, (float)Math.Min( Stored, float.MaxValue ) );
		HostTick();
	}

	/// <summary>Per-tick host logic of the subclass (generator overload, black hole pull...).</summary>
	protected virtual void HostTick() { }

	public void TakeDamage( float damage )
	{
		if ( IsProxy || Health <= 0 ) return;
		Hurt( damage * DamageScale );
	}

	[Rpc.Host]
	public void Hurt( float damage )
	{
		Health -= damage;
		if ( Health <= 0 ) Explode();
	}

	/// <summary>Blows the source up (CAP's Boom / Detonate) and removes it.</summary>
	[Rpc.Host]
	public void Explode()
	{
		if ( _exploded ) return;
		_exploded = true;
		BeforeExplode();
		if ( Yield > 0 ) CapNaquadahBlast.At( Scene, GameObject, WorldPosition, Yield );
		else if ( ExplosionRadius > 0 )
		{
			global::Explosion.Spawn( new ExplosionEvent
			{
				Source = GameObject,
				Position = WorldPosition,
				Rotation = WorldRotation,
				Radius = ExplosionRadius,
				Damage = ExplosionDamage,
				ForceScale = ExplosionDamage > 0 ? 1 : 0,
			} );
		}
		GameObject.Destroy();
	}

	/// <summary>Last chance to resize the blast (the Mk2 only nukes when allowed and not depleted).</summary>
	protected virtual void BeforeExplode() { }

	// ---- Placeholder geometry ---------------------------------------------------------------------

	// ponytail: placeholder shapes from dev models until the CAP models are converted.
	public GameObject Part( string name, string model, Vector3 pos, Vector3 size, Color tint, bool solid = true )
	{
		var m = Model.Load( model );
		var go = new GameObject( GameObject, true, name ) { NetworkMode = NetworkMode.Never, Flags = GameObjectFlags.NotSaved, LocalPosition = pos };
		var mr = go.Components.Create<ModelRenderer>();
		mr.Model = m;
		mr.Tint = tint;
		go.LocalScale = size / m.Bounds.Size;
		if ( solid ) go.Components.Create<BoxCollider>().Scale = m.Bounds.Size;
		return go;
	}

	/// <summary>Builds the placeholder unless the prefab already carries a real model.</summary>
	protected bool NeedsPlaceholder => !CapDeviceParts.HasModel( this );
}

public static class CapEnergy
{
	/// <summary>Without a wire, a device uses the sources this close to it.</summary>
	public const float DefaultRange = 1000f;

	/// <summary>The wired source if it's valid, else every source within <paramref name="range"/>, nearest first.</summary>
	public static List<CapEnergySource> SourcesFor( Component device, float range = DefaultRange )
	{
		// The wired source, if any (only the Asgard transporter has a Power input; scripts can't declare interfaces).
		if ( device is CapAsgardTransporter t && t.Power.IsValid() ) return new() { t.Power };
		var pos = device.WorldPosition;
		// Offline sources still count as "in reach" (an empty or switched-off generator doesn't mean free power);
		// only ZPMs plugged into a hub are left out, the hub speaks for them.
		return device.Scene.GetAllComponents<CapEnergySource>()
			.Where( s => s is not CapZpm { Hub: { } hub } || !hub.IsValid() )
			.Where( s => s.WorldPosition.Distance( pos ) <= range )
			.OrderBy( s => s.WorldPosition.DistanceSquared( pos ) )
			.ToList();
	}

	/// <summary>
	/// Takes <paramref name="amount"/> for <paramref name="device"/>, all or nothing. Host only.
	/// With no source in reach the device runs for free (devices work without power, as in CAP without RD);
	/// with sources that can't cover it, nothing is taken and this returns false.
	/// </summary>
	public static bool TryDraw( Component device, double amount, float range = DefaultRange )
	{
		if ( !Networking.IsHost ) return false;
		var sources = SourcesFor( device, range );
		if ( sources.Count == 0 ) return true;

		var plan = CapEnergyRules.Plan( sources.Select( s => s.Available ).ToArray(), amount );
		if ( plan is null ) return false;
		for ( var i = 0; i < sources.Count; i++ ) sources[i].Take( plan[i] );
		return true;
	}

	/// <summary>Total energy <paramref name="device"/> could draw right now (double.MaxValue if infinite).</summary>
	public static double AvailableFor( Component device, float range = DefaultRange ) =>
		SourcesFor( device, range ).Aggregate( 0.0, ( sum, s ) => Math.Min( sum + s.Available, double.MaxValue ) );
}
