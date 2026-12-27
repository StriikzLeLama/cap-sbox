// bearing.lua and floorchevron.lua: what lights up around a Universe gate while it dials.
//   Bearing: lit from the first chevron on, dark while the gate rolls.
//   Floor chevron: lit once every chevron is locked; as a bearing with "Bearing Mode".
// CAP lights the ones welded to the gate; here the nearest Universe gate within reach works them.

public enum CapGateLightModel
{
	[Title( "Gate bearing" )] Bearing,
	[Title( "Floor chevron" )] Chevron,
	[Title( "Floor chevron, wide" )] WideChevron,
}

[Title( "Universe Gate Light" ), Icon( "light_mode" ), Pip( PipCategory.Device )]
public sealed class CapGateLight : CapDevice, Component.IPressable
{
	const float Reach = 600f;

	[Property, Sync( SyncFlags.FromHost )] public CapGateLightModel Look { get; set; }
	/// <summary>A floor chevron that lights with each chevron, as the bearing does.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable] public bool BearingMode { get; set; }

	[SignalInput( Id = nameof( BearingInput ), Default = true ), Title( "Bearing Mode" )]
	public void BearingInput( bool on ) { if ( Networking.IsHost ) BearingMode = on; }

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool( Default = true ), Title( "Activated" )]
	public SignalOutput ActivatedSignal { get; set; } = new();

	public static string ModelOf( CapGateLightModel look ) => look == CapGateLightModel.Bearing ? "models/iziraider/gatebearing/bearing.vmdl"
		: look == CapGateLightModel.Chevron ? "models/the_sniper_9/universe/stargate/floorchevron.vmdl" : "models/boba_fett/ramps/sgu_ramp/floor_chev.vmdl";

	/// <summary>Lit now.</summary>
	public bool Lit { get; private set; }

	CapStargate _gate;
	TimeSince _looked;
	ModelRenderer _skin;
	GameObject _lamp;
	CapGateLightModel _look;
	bool _dressed;

	protected override void OnAwake() => _looked = 1f;

	protected override void OnUpdate()
	{
		if ( _looked > 0.5f )
		{
			_looked = 0;
			_gate = CapStargate.FindAll( Scene ).Where( g => g.Type == CapGateType.Universe && g.WorldPosition.Distance( WorldPosition ) < Reach )
				.OrderBy( g => g.WorldPosition.DistanceSquared( WorldPosition ) ).FirstOrDefault();
		}
		if ( !_dressed || _look != Look )
		{
			_look = Look;
			_skin = CapDeviceParts.Wear( this, ModelOf( Look ) )?.Components.Get<ModelRenderer>();
			_dressed = false; // its lamp may have to go or come
		}
		var on = _gate.IsValid() && (Look == CapGateLightModel.Bearing || BearingMode
			? _gate.IsActive || _gate.State == CapGateState.Dialling && !_gate.Ring.Moving && !_gate.CalledSlowly
			: _gate.IsActive);
		if ( Networking.IsHost ) ActivatedSignal.Emit( this, on );
		if ( _dressed && on == Lit ) return;
		_dressed = true;
		Lit = on;
		if ( _skin.IsValid() )
		{
			_skin.MaterialOverride = Look != CapGateLightModel.Chevron ? null
				: Material.Load( on ? "materials/the_sniper_9/universe/stargate/universechevronon.vmat" : "materials/the_sniper_9/universe/stargate/universechevronoff.vmat" );
			_skin.MaterialGroup = Look == CapGateLightModel.Chevron ? "default" : on ? "skin1" : "skin2";
		}
		var lamp = on && Look == CapGateLightModel.Bearing;
		if ( lamp && !_lamp.IsValid() )
		{
			_lamp = new GameObject( GameObject, true, "lamp" ) { NetworkMode = NetworkMode.Never, Flags = GameObjectFlags.NotSaved, LocalPosition = Vector3.Up * 5f };
			var light = _lamp.Components.Create<PointLight>();
			light.LightColor = Color.White * 0.8f;
			light.Radius = 250f;
			var glow = _lamp.Components.Create<SpriteRenderer>();
			glow.Sprite = CapFx.GlowSprite();
			glow.Size = new Vector2( 92f, 92f );
			glow.Color = Color.White.WithAlpha( 0.2f );
			glow.Additive = true;
			glow.Lighting = false;
			glow.Shadows = false;
			glow.DepthFeather = 20f;
		}
		else if ( !lamp && _lamp.IsValid() ) _lamp.Destroy();
	}

	public override void Settings( CapSettings s )
	{
		s.Pick( "Model", new List<string> { "Gate bearing", "Floor chevron", "Floor chevron, wide" }, (int)Look, v => { Look = (CapGateLightModel)v; } );
		s.Flag( "Lights with each chevron, as a bearing", BearingMode, v => { BearingMode = v; } );
	}

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) => Hint is null ? null
		: new IPressable.Tooltip( _gate.IsValid() ? "Lights with the gate" : "No Universe gate near it", "light_mode", Hint );
	bool IPressable.CanPress( IPressable.Event e ) => Hint is not null;
	bool IPressable.Press( IPressable.Event e ) => Asked( "Universe gate light" );
}
