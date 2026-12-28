// The tools themselves. Their settings are those of the thing they make, under the same names.

/// <summary>naqbomb.lua</summary>
[Title( "Naquadah Bomb" ), Icon( "brightness_high" ), ClassName( "cap_naqbomb" ), Group( "Stargate" )]
public sealed class CapNaquadahBombTool : CapTool
{
	[Property, Sync, Title( "Model" )] public CapNaquadahBombModel Kind { get; set; }
	/// <summary>At 100 everything alive dies within 2300 units.</summary>
	[Property, Sync, Range( 10, 100 ), Step( 1 )] public float Yield { get; set; } = 50f;
	/// <summary>Seconds from the code to the blast.</summary>
	[Property, Sync, Range( 10, 300 ), Step( 1 ), Title( "Charge time" )] public float ChargeTime { get; set; } = 10f;
	/// <summary>Empty: no code needed.</summary>
	// Not [Sync]: the other players would have them
	[Property, Title( "Detonation code" )] public string DetonationCode { get; set; } = "";
	[Property, Title( "Abort code" )] public string AbortCode { get; set; } = "";
	/// <summary>The gate buster rides on its cart.</summary>
	[Property, Sync] public bool Cart { get; set; } = true;
	/// <summary>Its state, written on it.</summary>
	[Property, Sync, Title( "Show its state" )] public bool Hud { get; set; }

	public override string Description => "Places a naquadah bomb as powerful as you want";
	public override string Thing => "Naquadah Bomb";
	public override string PrefabOf( int choice ) => "cap/devices/bombs/naquadah_bomb.prefab";
	public override Component Of( GameObject go ) => go.Components.Get<CapNaquadahBomb>( FindMode.EverythingInSelfAndAncestors );
	public override string Settings() => $"{WriteConfiguration<CapNaquadahBomb>()}\n{DetonationCode}\n{AbortCode}";

	public override void Preview( Transform at )
	{
		var cart = Cart && Kind == CapNaquadahBombModel.GateBuster;
		if ( cart ) DrawModel( Model.Load( "models/markjaw/gate_buster_cart.vmdl" ), at.ToWorld( new Transform( Vector3.Zero, CapDeviceParts.ModelToSource ) ) );
		DrawModel( Model.Load( CapNaquadahBomb.ModelOf( Kind ) ), at.ToWorld( new Transform( cart ? Vector3.Up * 25f : Vector3.Zero, CapDeviceParts.ModelToSource ) ) );
	}

	public override void Dress( GameObject go, int choice, string settings )
	{
		var bomb = go.Components.Get<CapNaquadahBomb>( true );
		var parts = settings.Split( '\n' );
		Configure( bomb, parts[0] );
		if ( parts.Length < 3 ) return;
		bomb.DetonationCode = parts[1].Trim();
		bomb.AbortCode = parts[2].Trim();
	}
}

/// <summary>wraith_bomb.lua</summary>
[Title( "Wraith Bomb" ), Icon( "flash_on" ), ClassName( "cap_wraith_bomb" ), Group( "Stargate" )]
public sealed class CapWraithBombTool : CapTool
{
	/// <summary>How far it stuns.</summary>
	[Property, Sync, Range( 100, 1000 ), Step( 10 )] public float Yield { get; set; } = 500f;
	/// <summary>Seconds the stun lasts.</summary>
	[Property, Sync, Range( 5, 30 ), Step( 1 )] public float Power { get; set; } = 5f;
	/// <summary>Seconds before it goes off.</summary>
	[Property, Sync, Range( 5, 60 ), Step( 1 )] public float Timer { get; set; } = 5f;

	public override string Description => "Places a Wraith stun bomb";
	public override string Thing => "Wraith Bomb";
	public override string PrefabOf( int choice ) => "cap/devices/bombs/wraith_bomb.prefab";
	public override Component Of( GameObject go ) => go.Components.Get<CapWraithBomb>( FindMode.EverythingInSelfAndAncestors );
	public override string Settings() => WriteConfiguration<CapWraithBomb>();
	public override void Dress( GameObject go, int choice, string settings ) => Configure( go.Components.Get<CapWraithBomb>( true ), settings );
}

public enum CapZpmKind
{
	[Title( "ZPM MK 3" )] Mk3,
	[Title( "Tampered: it blows up once used" )] Tampered,
}

/// <summary>zpm_mk3.lua, tampered_zpm.lua</summary>
[Title( "Zero Point Module" ), Icon( "battery_charging_full" ), ClassName( "cap_zpm" ), Group( "Stargate" )]
public sealed class CapZpmTool : CapTool
{
	[Property, Sync, Title( "Model" )] public CapZpmKind Kind { get; set; }
	/// <summary>How full it is, in percent.</summary>
	[Property, Sync, Range( 1, 100 ), Step( 1 )] public float Charge { get; set; } = 100f;

	public override string Description => "Places a ZPM as full as you want. On a hub it goes into a free slot";
	public override string Thing => "ZPM";
	public override int Choice => (int)Kind;
	public override string PrefabOf( int choice ) => choice == (int)CapZpmKind.Tampered ? "cap/power/tampered_zpm.prefab" : "cap/power/zpm_mk3.prefab";
	public override Component Of( GameObject go ) => go.Components.Get<CapZpm>( FindMode.EverythingInSelfAndAncestors );
	public override string Settings() => $"{(int)Charge}";

	public override void Dress( GameObject go, int choice, string settings )
	{
		if ( go.Components.Get<CapZpm>( true ) is not { } zpm || !int.TryParse( settings, out var charge ) ) return;
		if ( zpm.Capacity <= 0 ) zpm.Capacity = CapEnergyRules.ZpmCapacity;
		zpm.Stored = zpm.Capacity * charge.Clamp( 1, 100 ) / 100.0;
	}

	public override void Take( Component from ) { if ( from is CapZpm zpm ) Charge = MathF.Round( (float)zpm.Percent ).Clamp( 1f, 100f ); }

	public override GameObject Build( SelectionPoint point, int choice )
	{
		var go = base.Build( point, choice );
		// The hub takes it by itself: neither frozen nor welded
		if ( !go.IsValid() || point.GameObject.Components.Get<CapZpmHub>( FindMode.EverythingInSelfAndAncestors ) is null ) return go;
		if ( go.Components.Get<FixedJoint>( true ) is { } joint ) joint.Destroy();
		if ( go.Components.Get<Rigidbody>( true ) is { } body ) body.MotionEnabled = true;
		return go;
	}
}

/// <summary>stargate_iris.lua</summary>
[Title( "Iris" ), Icon( "camera" ), ClassName( "cap_iris" ), Group( "Stargate" )]
public sealed class CapIrisTool : CapTool
{
	[Property, Sync, Title( "Model" )] public CapIrisKind Kind { get; set; }
	[Property, Sync, Title( "Open or close" )] public ClientInput ToggleKey { get; set; }
	[Property, Sync, Title( "Close" )] public ClientInput CloseKey { get; set; }
	[Property, Sync, Title( "Open" )] public ClientInput OpenKey { get; set; }

	public override string Description => "Puts an iris or a shield on a stargate, closed, with keys of your own to work it";
	public override string Thing => "Iris";
	public override string Refusal => "Aim at a stargate that can hold an iris";
	static CapStargate GateOf( GameObject go ) => go.IsValid() ? go.Components.Get<CapStargate>( FindMode.EverythingInSelfAndAncestors ) : null;
	public override bool Fits( SelectionPoint point ) => point.IsValid() && GateOf( point.GameObject ) is { } gate && gate.Type is not (CapGateType.Supergate or CapGateType.Orlin);
	public override Component Of( GameObject go ) => GateOf( go )?.Components.Get<CapIrisKeys>( FindMode.EnabledInSelfAndDescendants );
	public override string LeftHint( bool aimed ) => aimed ? "Give it these settings" : "Put the iris on";
	public override string RightHint( bool aimed ) => "Open or close the iris";
	public override string Settings() => $"{(int)Kind}\n{WriteConfiguration<CapIrisKeys>()}";
	public override void Preview( Transform at ) { }

	public override void Right( SelectionPoint point )
	{
		if ( !Fits( point ) ) return;
		GateOf( point.GameObject ).ToggleIris();
		ShootEffects( point );
	}

	public override GameObject Build( SelectionPoint point, int choice )
	{
		var go = new GameObject( GateOf( point.GameObject ).GameObject, false, "iris_keys" );
		go.Components.Create<CapIrisKeys>();
		return go;
	}

	public override void Dress( GameObject go, int choice, string settings )
	{
		var parts = settings.Split( '\n' );
		if ( parts.Length < 2 || !int.TryParse( parts[0], out var kind ) || GateOf( go ) is not { } gate ) return;
		Configure( go.Components.Get<CapIrisKeys>( true ), parts[1] );
		gate.IrisKind = (CapIrisKind)kind.Clamp( 0, 2 );
		gate.SetIris( true );
	}
}

/// <summary>janus_door.lua</summary>
[Title( "Janus Door" ), Icon( "door_sliding" ), ClassName( "cap_janus_door" ), Group( "Stargate" )]
public class CapJanusDoorTool : CapTool
{
	[Property, Sync] public ClientInput Key { get; set; }
	/// <summary>The key switches it, instead of holding it.</summary>
	[Property, Sync] public bool Toggle { get; set; } = true;
	/// <summary>It starts open, and the key closes it.</summary>
	[Property, Sync] public bool Reversed { get; set; }

	public virtual bool Shield => false;
	public override string Description => "Makes any prop a door that people walk through while it is open";
	public override string Thing => "Janus Door";
	public override string Refusal => "Aim at a prop";
	public override string Settings() => $"{(Reversed ? 1 : 0)}\n{WriteConfiguration<CapFadingDoor>()}";
	public override void Preview( Transform at ) { }
	public override string LeftHint( bool aimed ) => aimed ? "Give it these settings" : "Make it a door";
	public override string RightHint( bool aimed ) => aimed ? "Open or close it" : null;

	public override Component Of( GameObject go ) => go.IsValid() ? go.Root.Components.Get<CapFadingDoor>( FindMode.EnabledInSelfAndDescendants ) : null;

	public override bool Fits( SelectionPoint point )
	{
		if ( !point.IsValid() || point.IsWorld || point.IsPlayer ) return false;
		var root = point.GameObject.Root;
		return !CapTransport.IsPerson( root ) && root.Components.Get<CapStargate>() is null && root.Components.Get<CapFlightVehicle>() is null
			&& root.Components.Get<ModelRenderer>( FindMode.EverythingInSelfAndDescendants ) is not null;
	}

	public override void Right( SelectionPoint point ) { if ( point.IsValid() && Of( point.GameObject ) is { } door ) Work( door.GameObject ); }

	[Rpc.Host( NetFlags.OwnerOnly )]
	public void Work( GameObject go ) { if ( CanTarget( go ) && go.IsValid() && go.Components.Get<CapFadingDoor>() is { } door ) door.Flip(); }

	public override GameObject Build( SelectionPoint point, int choice )
	{
		var go = new GameObject( point.GameObject.Root, false, Shield ? "shield_door" : "janus_door" );
		var door = go.Components.Create<CapFadingDoor>();
		door.Shield = Shield;
		return go;
	}

	public override void Dress( GameObject go, int choice, string settings )
	{
		var parts = settings.Split( '\n' );
		if ( parts.Length < 2 || go.Components.Get<CapFadingDoor>( true ) is not { } door ) return;
		Configure( door, parts[1] );
		door.Reversed = parts[0] == "1";
		door.Switch( door.Reversed );
	}
}

public enum CapShieldDoorColour
{
	Custom,
	[Title( "Goa'uld" )] Goauld,
	Asgard,
	Alteran,
}

/// <summary>shield_door.lua</summary>
[Title( "Shield Door" ), Icon( "shield" ), ClassName( "cap_shield_door" ), Group( "Stargate" )]
public sealed class CapShieldDoorTool : CapJanusDoorTool
{
	CapShieldDoorColour _preset = CapShieldDoorColour.Goauld;

	[Property, Title( "Preset" )] public CapShieldDoorColour Preset
	{
		get => _preset;
		set
		{
			_preset = value;
			if ( value == CapShieldDoorColour.Goauld ) Tint = new Color( 1f, 128 / 255f, 59 / 255f );
			else if ( value == CapShieldDoorColour.Asgard ) Tint = new Color( 170 / 255f, 189 / 255f, 1f );
			else if ( value == CapShieldDoorColour.Alteran ) Tint = new Color( 124 / 255f, 1f, 189 / 255f );
		}
	}

	[Property, Sync, Title( "Colour" )] public Color Tint { get; set; } = new Color( 1f, 128 / 255f, 59 / 255f );

	public override bool Shield => true;
	public override string Description => "Makes any prop a force field of the same shape, that you open and close";
	public override string Thing => "Shield Door";
}

public enum CapDoorButtonMake
{
	Destiny,
	Atlantis,
	[Title( "Goa'uld" )] Goauld,
	Ori,
	Ancient,
}

/// <summary>capdoors_contr.lua</summary>
[Title( "Door Controller" ), Icon( "smart_button" ), ClassName( "cap_door_controller" ), Group( "Stargate" )]
public sealed class CapDoorControllerTool : CapTool
{
	[Property, Sync, Title( "Model" )] public CapDoorButtonMake Look { get; set; }

	public override string Description => "Places a button that opens and closes the nearest door";
	public override string Thing => "Door Controller";
	public override int Choice => (int)Look;
	public override string PrefabOf( int choice ) => "cap/devices/misc/cap_doors_contr.prefab";

	public override Component Of( GameObject go ) => go.Components.Get<CapConsole>( FindMode.EverythingInSelfAndAncestors ) is { DoorRange: > 0f } button ? button : null;
	public override void Take( Component from ) { }
	public override string RightHint( bool aimed ) => null;

	static string ModelOf( int make ) => (CapDoorButtonMake)make switch
	{
		CapDoorButtonMake.Atlantis => "models/boba_fett/props/buttons/atlantis_button.vmdl",
		CapDoorButtonMake.Goauld => "models/madman07/ring_panel/goauld_panel.vmdl",
		CapDoorButtonMake.Ori => "models/zsdaniel/ori-ringpanel/panel.vmdl",
		CapDoorButtonMake.Ancient => "models/madman07/ring_panel/ancient/panel.vmdl",
		_ => "models/iziraider/destinybutton/destinybutton.vmdl",
	};

	/// <summary>The panels stand against the wall, centred on where you click (Angle( 270, 0, 0 ) in the tool's list).</summary>
	static Transform Place( int make )
	{
		var down = (CapDoorButtonMake)make switch { CapDoorButtonMake.Goauld => 12f, CapDoorButtonMake.Ori => 5f, CapDoorButtonMake.Ancient => 10f, _ => 0f };
		if ( down == 0f ) return new Transform( Vector3.Zero, CapDeviceParts.ModelToSource );
		var up = Rotation.FromPitch( -90f );
		return new Transform( up * new Vector3( 0f, 0f, -down ), up * CapDeviceParts.ModelToSource );
	}

	public override void Preview( Transform at ) => DrawModel( Model.Load( ModelOf( Choice ) ), at.ToWorld( Place( Choice ) ) );

	public override void Dress( GameObject go, int choice, string settings )
	{
		if ( go.Children.FirstOrDefault( c => c.Name == "model" ) is not { } part ) return;
		var model = Model.Load( ModelOf( choice ) );
		part.LocalTransform = Place( choice );
		if ( part.Components.Get<ModelRenderer>( true ) is { } r ) r.Model = model;
		if ( part.Components.Get<ModelCollider>( true ) is { } c ) c.Model = model;
	}
}

public enum CapRampModel
{
	[Title( "2010 (animated)" )] Future,
	[Title( "SGC (animated)" )] Sgc,
	[Title( "Icarus (animated)" )] Icarus,
	[Title( "Goa'uld (animated)" )] Goauld,
	[Title( "Destiny (animated)" )] Sgu,
	[Title( "Ramp 2 (animated)" )] Ramp2,
	[Title( "Ramp 1" )] Ramp1,
	[Title( "Ramp 3" )] Ramp3,
	[Title( "Ramp 4" )] Ramp4,
	[Title( "Atlantis" )] Atlantis,
	[Title( "Brick" )] Brick,
	[Title( "Destiny 2" )] SguMarkjaw,
	[Title( "Stone steps" )] Zsdaniel,
	[Title( "Ori" )] Ori,
	[Title( "Destiny 3" )] SguBoba,
	[Title( "Destiny 3, old" )] SguBobaOld,
	[Title( "Destiny 3, small" )] SguBobaSmall,
	[Title( "Moebius" )] Moebius,
	[Title( "Hovering, with rings" )] Hover,
	[Title( "Boba Fett 1" )] Boba1,
	[Title( "Boba Fett 2" )] Boba2,
	[Title( "Boba Fett 3" )] Boba3,
	[Title( "Boba Fett 4" )] Boba4,
	[Title( "Boba Fett 5" )] Boba5,
	[Title( "Boba Fett 6" )] Boba6,
	[Title( "Boba Fett 7" )] Boba7,
	[Title( "Boba Fett 9" )] Boba9,
	[Title( "Boba Fett 10" )] Boba10,
	[Title( "Boba Fett 11" )] Boba11,
	[Title( "Boba Fett 12" )] Boba12,
	[Title( "Midway station" )] Midway,
	[Title( "Rings: spawn" )] Ring1,
	[Title( "Rings: platform" )] RingPlatform,
	[Title( "Rings: ramp 1" )] RingRamp1,
	[Title( "Rings: ramp 2" )] RingRamp2,
	[Title( "Rings: ramp 3" )] RingRamp3,
}

/// <summary>anim_ramps.lua, non_anim_ramps.lua and ring_ramps.lua: every ramp CAP has. A gate, a DHD, rings or a ring
/// panel placed on one goes to its place.</summary>
[Title( "Ramps" ), Icon( "stairs" ), ClassName( "cap_ramps" ), Group( "Stargate" )]
public sealed class CapRampTool : CapTool
{
	[Property, Sync, Title( "Model" )] public CapRampModel Ramp { get; set; } = CapRampModel.Ramp1;

	// StarGate.Ramps and StarGate.RampOffset (stargate/shared/init.lua), one line for each CapRampModel:
	// model (or @prefab) | gate | its angles | DHD | its angles | rings | ring panel | its angles | second gate
	static readonly string[] Table =
	{
		"@cap/devices/misc/future_ramp.prefab",
		"@cap/devices/misc/sgc_ramp.prefab",
		"@cap/devices/misc/icarus_ramp.prefab",
		"@cap/devices/misc/goauld_ramp.prefab",
		"@cap/devices/misc/sgu_ramp.prefab",
		"@cap/devices/misc/ramp_2.prefab",
		"iziraider/ramp1/ramp1|-240,0,128||300,0,5|15,0,0",
		"iziraider/ramp3/ramp3|0,-120,124.5|0,90,0|0,165,13|0,90,0",
		"iziraider/ramp4/ramp4|-270,0,171||95,5,11|15,0,0",
		"iziraider/sga_ramp/sga_ramp|-234,0,87||-160,-163,-7|15,35,0",
		"zup/ramps/brick_01|0,0,-10",
		"markjaw/sgu_ramp|-2,0,-1",
		"zsdaniel/ramp/ramp|0,0,140",
		"madman07/ori_ramp/ori_ramp|-338,0,143||100,0,39|15,0,0",
		"boba_fett/ramps/sgu_ramp/sgu_ramp|-109,0,135",
		"boba_fett/ramps/sgu_ramp/sgu_ramp_old|-109,0,135",
		"boba_fett/ramps/sgu_ramp/sgu_ramp_small|-92.2,0,142",
		"boba_fett/ramps/moebius_ramp/moebius_ramp|0,0,149",
		"boba_fett/catwalk_build/hover_ramp|-400,0,195||-290,-140,97|15,35,0|270,0,112.5|369.5,0,162.5|0,180,0",
		"boba_fett/ramps/ramp|-85,0,159",
		"boba_fett/ramps/ramp2|-65,0,145",
		"boba_fett/ramps/ramp3|-67,0,225",
		"boba_fett/ramps/ramp4|0,0,90",
		"boba_fett/ramps/ramp5|0,0,219",
		"boba_fett/ramps/ramp6|-38,0,159",
		"boba_fett/ramps/ramp7|0,0,110",
		"boba_fett/ramps/ramp9|-198,0,142||20,0,20",
		"boba_fett/ramps/ramp10|-184,0,133||-10,-110,56|15,35,0",
		"boba_fett/ramps/ramp11|-180,0,126",
		"boba_fett/ramps/ramp12|-50,0,137",
		"markjaw/midway/midway|675,0,0|0,180,0||||||-672,0,0",
		"madman07/spawn_ramp/spawn_ring|||||8,0,12|-98,0,57.5",
		"boba_fett/rings/ring_platform|||||0,0,20",
		"boba_fett/ramps/ring_ramps/ring_ramp|||||0,0,23|0,-96.5,69|0,90,0",
		"boba_fett/ramps/ring_ramps/ring_ramp2|||||0,0,20|-98.5,0,58",
		"boba_fett/ramps/ring_ramps/ring_ramp3|||||0,0,14|-88.5,0,47",
	};

	static string[] Row( int choice ) => Table[choice.Clamp( 0, Table.Length - 1 )].Split( '|' );
	static string Cell( string[] row, int i ) => i < row.Length ? row[i] : "";

	public override string Description => "Places a ramp for a stargate or for rings";
	public override string Thing => "Ramp";
	public override string Refusal => "Ramps stand on the ground";
	public override int Choice => (int)Ramp;
	public override string PrefabOf( int choice ) => Row( choice )[0].StartsWith( '@' ) ? Row( choice )[0][1..] : "cap/devices/misc/ramp.prefab";
	public override bool Fits( SelectionPoint point ) => point.IsValid() && !point.IsPlayer && point.WorldTransform().Rotation.Forward.z > 0.7f;
	public override string RightHint( bool aimed ) => null;

	static Model ModelOf( int choice ) => Row( choice )[0].StartsWith( '@' ) ? null : Model.Load( $"models/{Row( choice )[0]}.vmdl" );

	public override Transform Stand( SelectionPoint point, int choice )
	{
		var at = Flat( point );
		at.Rotation = Rotation.FromYaw( at.Rotation.Yaw() );
		if ( ModelOf( choice ) is { } model ) at.Position -= Vector3.Up * model.Bounds.Mins.z;
		return at;
	}

	public override void Preview( Transform at )
	{
		if ( ModelOf( Choice ) is { } model ) DrawModel( model, at.ToWorld( new Transform( Vector3.Zero, CapDeviceParts.ModelToSource ) ) );
		else base.Preview( at );
	}

	public override GameObject Build( SelectionPoint point, int choice )
	{
		if ( GameObject.GetPrefab( PrefabOf( choice ) ) is not { } prefab ) return null;
		var at = Stand( point, choice );
		if ( ModelOf( choice ) is null ) at = Lifted( prefab, at );
		var go = prefab.Clone( new CloneConfig { StartEnabled = false, Transform = at } );
		Hold( go, point );
		return go;
	}

	public override void Dress( GameObject go, int choice, string settings )
	{
		if ( ModelOf( choice ) is not { } model || go.Components.Get<CapRamp>( true ) is not { } ramp ) return;
		if ( go.Children.FirstOrDefault( c => c.Name == "model" ) is { } part )
		{
			if ( part.Components.Get<ModelRenderer>( true ) is { } r ) r.Model = model;
			if ( part.Components.Get<ModelCollider>( true ) is { } c ) c.Model = model;
		}
		var row = Row( choice );
		// StarGate.Ramps.Anim: Destiny's four light up with their gate, as the ramp from the spawn menu
		if ( row[0].Contains( "sgu_ramp" ) )
		{
			var lights = go.Components.GetOrCreate<CapRampSkins>( FindMode.EverythingInSelf );
			var old = row[0].StartsWith( "markjaw" );
			lights.Idle = old ? "skin1" : "default";
			lights.Dialling = old ? "default" : "skin1";
			lights.Incoming = lights.Outgoing = old ? "default" : "skin2";
		}
		ramp.HasGateSlot = Cell( row, 1 ) != "";
		if ( ramp.HasGateSlot ) ramp.GateOffset = Vector3.Parse( row[1] );
		ramp.GateAngles = Cell( row, 2 ) != "" ? Angles.Parse( row[2] ) : default;
		ramp.HasDhdSlot = Cell( row, 3 ) != "";
		if ( ramp.HasDhdSlot ) ramp.DhdOffset = Vector3.Parse( row[3] );
		ramp.DhdAngles = Cell( row, 4 ) != "" ? Angles.Parse( row[4] ) : default;
		ramp.HasRingSlot = Cell( row, 5 ) != "";
		if ( ramp.HasRingSlot ) ramp.RingOffset = Vector3.Parse( row[5] );
		ramp.HasPanelSlot = Cell( row, 6 ) != "";
		if ( ramp.HasPanelSlot ) ramp.PanelOffset = Vector3.Parse( row[6] );
		ramp.PanelAngles = Cell( row, 7 ) != "" ? Angles.Parse( row[7] ) : default;
		ramp.HasSecondGate = Cell( row, 8 ) != "";
		if ( ramp.HasSecondGate ) ramp.SecondGateOffset = Vector3.Parse( row[8] );
	}
}

/// <summary>capdoors.lua</summary>
[Title( "Doors" ), Icon( "door_front" ), ClassName( "cap_doors" ), Group( "Stargate" )]
public sealed class CapDoorTool : CapTool
{
	[Property, Sync, Title( "Model" )] public CapDoorModel Look { get; set; }
	/// <summary>Opens and closes it from anywhere.</summary>
	[Property, Sync] public ClientInput Key { get; set; }
	/// <summary>On the first two Atlantis doors.</summary>
	[Property, Sync, Title( "Red frame" )] public bool RedFrame { get; set; }

	public override string Description => "Places a door of Destiny or Atlantis in its frame";
	public override string Thing => "Door";
	public override string PrefabOf( int choice ) => "cap/devices/misc/cap_doors_frame.prefab";
	public override Component Of( GameObject go ) => go.Components.Get<CapDoor>( FindMode.EverythingInSelfAndAncestors ) is { Changeable: true } door ? door : null;
	public override string Settings() => $"{(int)Look}\n{(RedFrame ? 1 : 0)}\n{WriteConfiguration<CapDoor>()}";

	public override void Take( Component from )
	{
		if ( from is not CapDoor door ) return;
		Look = door.Look;
		RedFrame = door.RedFrame;
		Key = door.Key;
	}

	public override void Dress( GameObject go, int choice, string settings )
	{
		var parts = settings.Split( '\n' );
		if ( parts.Length < 3 || !int.TryParse( parts[0], out var look ) || go.Components.Get<CapDoor>( true ) is not { } door ) return;
		Configure( door, parts[2] );
		door.Look = (CapDoorModel)look.Clamp( 0, 5 );
		door.RedFrame = parts[1] == "1";
	}

	public override void Preview( Transform at )
	{
		at = at.ToWorld( new Transform( Vector3.Zero, CapDeviceParts.ModelToSource ) );
		DrawModel( Model.Load( CapDoor.ModelOf( Look, 0 ) ), at );
		DrawModel( Model.Load( CapDoor.ModelOf( Look, 1 ) ), at );
	}
}

public enum CapLampModel
{
	[Title( "Atlantis lamp 1" )] Lamp1,
	[Title( "Atlantis lamp 2" )] Lamp2,
	[Title( "Atlantis lamp 3" )] Lamp3,
	[Title( "Brazier, bronze" )] Bronze,
	[Title( "Brazier, dark bronze" )] DarkBronze,
	[Title( "Brazier, Goa'uld" )] Goauld,
	[Title( "Brazier, Jaffa" )] Jaffa,
	[Title( "Brazier, Ori" )] Ori,
	[Title( "Brazier, gold Ori" )] GoldOri,
}

/// <summary>atlantis_light.lua and braziers.lua</summary>
[Title( "Lights & Braziers" ), Icon( "light" ), ClassName( "cap_lights" ), Group( "Stargate" )]
public sealed class CapLightTool : CapTool
{
	[Property, Sync, Title( "Model" )] public CapLampModel Lamp { get; set; }
	/// <summary>Lamps only: a brazier burns in its own colour.</summary>
	[Property, Sync, Title( "Colour" )] public Color LightColor { get; set; } = Color.White;
	[Property, Sync, Range( 0, 10 ), Step( 0.1f )] public float Brightness { get; set; } = 5f;
	/// <summary>How far it lights.</summary>
	[Property, Sync, Range( 16, 2048 ), Step( 1 )] public float Size { get; set; } = 500f;

	bool IsBrazier => Lamp >= CapLampModel.Bronze;
	public override string Description => "Places an Atlantis wall lamp or a fire bowl";
	public override string Thing => IsBrazier ? "Brazier" : "Lamp";
	public override int Choice => (int)Lamp;
	public override string PrefabOf( int choice ) => choice >= (int)CapLampModel.Bronze ? "cap/devices/misc/brazier.prefab" : "cap/devices/misc/atlantis_light.prefab";
	public override Component Of( GameObject go ) => go.Components.Get<CapLight>( FindMode.EverythingInSelfAndAncestors ) is { } light && light.Brazier == IsBrazier ? light : null;
	public override string Settings() => WriteConfiguration<CapLight>();

	public override void Take( Component from )
	{
		if ( from is not CapLight light ) return;
		if ( !light.Brazier ) CopyConfiguration( light );
		Lamp = (CapLampModel)(light.Look + (light.Brazier ? 3 : 0));
	}

	public override void Dress( GameObject go, int choice, string settings )
	{
		if ( go.Components.Get<CapLight>( true ) is not { } light ) return;
		light.Look = light.Brazier ? (choice - 3).Clamp( 0, 5 ) : choice.Clamp( 0, 2 );
		if ( !light.Brazier ) Configure( light, settings );
	}

	public override void Preview( Transform at ) =>
		DrawModel( Model.Load( CapLight.ModelOf( IsBrazier, IsBrazier ? Choice - 3 : Choice ) ), at.ToWorld( new Transform( Vector3.Zero, CapDeviceParts.ModelToSource ) ) );
}

public enum CapPanelModel
{
	[Title( "Atlantis console 1" )] Console1,
	[Title( "Atlantis console 2" )] Console2,
	[Title( "Keypad, Goa'uld" )] Goauld,
	[Title( "Keypad, Ori" )] Ori,
	[Title( "Keypad, Ancient" )] Ancient,
}

/// <summary>cappanel.lua and controlpanel.lua</summary>
[Title( "Consoles & Keypads" ), Icon( "dialpad" ), ClassName( "cap_panels" ), Group( "Stargate" )]
public sealed class CapPanelTool : CapTool
{
	[Property, Sync, Title( "Model" )] public CapPanelModel Panel { get; set; }

	bool IsKeypad => Panel >= CapPanelModel.Goauld;
	public override string Description => "Places a console or a keypad to wire to anything";
	public override string Thing => IsKeypad ? "Keypad" : "Console";
	public override int Choice => (int)Panel;
	public override string PrefabOf( int choice ) => choice >= (int)CapPanelModel.Goauld ? "cap/devices/misc/control_panel.prefab" : "cap/devices/misc/cap_console.prefab";
	public override Component Of( GameObject go )
	{
		if ( IsKeypad ) return go.Components.Get<CapControlPanel>( FindMode.EverythingInSelfAndAncestors );
		return go.Components.Get<CapConsole>( FindMode.EverythingInSelfAndAncestors ) is { LightRange: > 0f } console ? console : null;
	}
	public override string RightHint( bool aimed ) => null;
	public override void Take( Component from ) { }

	public override void Dress( GameObject go, int choice, string settings )
	{
		if ( go.Components.Get<CapControlPanel>( true ) is { } keys ) keys.Look = (CapPanelLook)(choice - 2).Clamp( 0, 2 );
		else if ( go.Components.Get<CapConsole>( true ) is { } console ) console.Other = choice == 1;
	}
}

/// <summary>bearing.lua and floorchevron.lua</summary>
[Title( "Universe Gate Lights" ), Icon( "light_mode" ), ClassName( "cap_gate_lights" ), Group( "Stargate" )]
public sealed class CapGateLightTool : CapTool
{
	[Property, Sync, Title( "Model" )] public CapGateLightModel Look { get; set; }
	/// <summary>A floor chevron that lights with each chevron, as the bearing does.</summary>
	[Property, Sync, Title( "Bearing mode" )] public bool BearingMode { get; set; }

	public override string Description => "Places a bearing or a floor chevron that lights up with a Universe gate";
	public override string Thing => Look == CapGateLightModel.Bearing ? "Gate Bearing" : "Floor Chevron";
	public override int Choice => (int)Look;
	public override string PrefabOf( int choice ) => choice == 0 ? "cap/devices/misc/gate_bearing.prefab" : "cap/devices/misc/floor_chevron.prefab";
	public override Component Of( GameObject go ) => go.Components.Get<CapGateLight>( FindMode.EverythingInSelfAndAncestors );
	public override string Settings() => WriteConfiguration<CapGateLight>();
	public override void Take( Component from )
	{
		if ( from is not CapGateLight light ) return;
		Look = light.Look;
		BearingMode = light.BearingMode;
	}
	public override void Dress( GameObject go, int choice, string settings )
	{
		if ( go.Components.Get<CapGateLight>( true ) is not { } light ) return;
		Configure( light, settings );
		light.Look = (CapGateLightModel)choice.Clamp( 0, 2 );
	}
	public override void Preview( Transform at ) => DrawModel( Model.Load( CapGateLight.ModelOf( Look ) ), at.ToWorld( new Transform( Vector3.Zero, CapDeviceParts.ModelToSource ) ) );
}

public enum CapGliderCannonPreset
{
	Custom,
	[Title( "Goa'uld" )] Goauld,
	[Title( "Bird of Prey" )] BirdOfPrey,
	[Title( "Tuned staff" )] TunedStaff,
	[Title( "Quantum torpedo" )] QuantumTorpedo,
}

/// <summary>staff_weapon.lua</summary>
[Title( "Glider Staff Cannon" ), Icon( "rocket_launch" ), ClassName( "cap_glider_cannon" ), Group( "Stargate" )]
public sealed class CapGliderCannonTool : CapTool
{
	CapGliderCannonPreset _preset;

	[Property] public CapGliderCannonPreset Preset
	{
		get => _preset;
		set
		{
			_preset = value;
			if ( value == CapGliderCannonPreset.Custom ) return;
			BoltColor = CapGliderCannon.PresetColour( (int)value );
			Explosion = value != CapGliderCannonPreset.QuantumTorpedo;
		}
	}

	[Property, Sync, Title( "Fire" )] public ClientInput FireKey { get; set; }
	[Property, Sync, Title( "Explode the shots" )] public ClientInput ExplodeKey { get; set; }
	[Property, Sync, Title( "Colour" )] public Color BoltColor { get; set; } = new( 1f, 200 / 255f, 120 / 255f );
	/// <summary>Its shots end in a fireball.</summary>
	[Property, Sync] public bool Explosion { get; set; } = true;

	public override string Description => "Places the death glider's cannon. It fires along itself: weld it to what you want";
	public override string Thing => "Glider Cannon";
	public override string PrefabOf( int choice ) => "cap/devices/weapons/staff_weapon_glider.prefab";
	public override Component Of( GameObject go ) => go.Components.Get<CapGliderCannon>( FindMode.EverythingInSelfAndAncestors );
	public override string Settings() => WriteConfiguration<CapGliderCannon>();
	public override void Dress( GameObject go, int choice, string settings ) => Configure( go.Components.Get<CapGliderCannon>( true ), settings );
}

/// <summary>The programs of an SGC monitor, in the order of <see cref="CapSgcMonitor.Programs"/>.</summary>
public enum CapSgcProgram
{
	[Title( "Dialing computer" )] Dialling,
	[Title( "Address book" )] AddressBook,
	[Title( "Gate data monitor" )] GateData,
	[Title( "Gate integrity monitor" )] GateIntegrity,
	[Title( "Galaxy map" )] GalaxyMap,
	[Title( "7 Chevron" )] SeventhChevron,
	[Title( "Gate active" )] GateActive,
	[Title( "Energy output (movie)" )] EnergyMovie,
	[Title( "Energy output (series)" )] EnergySeries,
	[Title( "Energy flux" )] EnergyFlux,
	[Title( "MALP Screen" )] Malp,
}

/// <summary>sgc_screen.lua: left click a monitor, right click its server.</summary>
[Title( "SGC Computer" ), Icon( "monitor" ), ClassName( "cap_sgc_screen" ), Group( "Stargate" )]
public sealed class CapSgcScreenTool : CapTool
{
	/// <summary>The choice after the four monitors.</summary>
	const int ServerChoice = 4;

	[Property, Sync, Title( "Model" )] public CapSgcLook Look { get; set; }
	[Property, Sync] public CapSgcProgram Program { get; set; }
	/// <summary>A keyboard comes in front of it.</summary>
	[Property, Sync, Title( "Keyboard" )] public bool WithKeyboard { get; set; } = true;
	/// <summary>It connects to the nearest server within 2000 units.</summary>
	[Property, Sync, Title( "Monitor: find a server" )] public bool FindServer { get; set; } = true;
	[Property, Sync, Title( "Server: find the stargate" )] public bool FindGate { get; set; } = true;
	[Property, Sync, Title( "Server: find the iris computer" )] public bool FindIris { get; set; } = true;
	[Property, Sync, Title( "Server: find the naquadah bomb" )] public bool FindBomb { get; set; } = true;
	/// <summary>Two people at two monitors, each with a code of their own.</summary>
	[Property, Sync, Title( "Server: two people for the self-destruct" )] public bool TwoPeople { get; set; } = true;

	public override string Description => "Places the SGC's computer: a monitor with the left button, its server with the right one";
	public override string Thing => "SGC Computer";
	public override int Choice => (int)Look;
	public override string PrefabOf( int choice ) => choice == ServerChoice ? "cap/devices/misc/sgc_server.prefab" : "cap/devices/misc/sgc_monitor.prefab";
	public override Component Of( GameObject go ) => go.Components.Get<CapSgcMonitor>( FindMode.EverythingInSelfAndAncestors );
	public override string Settings() => $"{(int)Program}\n{(WithKeyboard ? 1 : 0)}\n{(FindServer ? 1 : 0)}";
	public override string LeftHint( bool aimed ) => aimed ? "Give it these settings" : "Place a monitor";
	public override string RightHint( bool aimed ) => aimed ? "Take its settings" : "Place a server";

	public override void Take( Component from )
	{
		if ( from is not CapSgcMonitor monitor ) return;
		Look = monitor.Look;
		Program = (CapSgcProgram)(monitor.Program - 1);
		FindServer = monitor.FindServer;
	}

	public override void Right( SelectionPoint point )
	{
		if ( point.IsValid() && Of( point.GameObject ) is { } monitor ) Take( monitor );
		else if ( Fits( point ) )
		{
			Make( point, ServerChoice, WriteConfiguration<CapSgcServer>(), true );
			ShootEffects( point );
		}
	}

	/// <summary>A wall screen hangs on a wall around where you aim, a monitor stands before it.</summary>
	public override Transform Stand( SelectionPoint point, int choice )
	{
		var normal = point.WorldTransform().Rotation.Forward;
		if ( choice == ServerChoice || MathF.Abs( normal.z ) >= 0.7071f ) return Flat( point );
		var at = new Transform( point.WorldPosition(), Rotation.LookAt( normal.WithZ( 0f ).Normal, Vector3.Up ) );
		if ( choice >= (int)CapSgcLook.Wall ) at.Position -= Vector3.Up * (CapSgcMonitor.WidthOf( (CapSgcLook)choice ) * 0.375f + 1.5f);
		else at.Position += normal * 14f;
		return at;
	}

	public override void Preview( Transform at )
	{
		if ( CapSgcMonitor.ModelOf( Look ) is { } model ) DrawModel( model, at );
		else
		{
			var width = CapSgcMonitor.WidthOf( Look );
			var size = new Vector3( 2f, width + 3f, width * 0.75f + 3f );
			DrawModel( CapDeviceParts.Box, new Transform( at.PointToWorld( new Vector3( 1f, 0f, size.z * 0.5f ) ), at.Rotation, size / 50f ) );
		}
	}

	public override void Dress( GameObject go, int choice, string settings )
	{
		if ( choice == ServerChoice )
		{
			Configure( go.Components.Get<CapSgcServer>( true ), settings );
			return;
		}
		var monitor = go.Components.Get<CapSgcMonitor>( true );
		var parts = settings.Split( '\n' );
		if ( parts.Length < 3 ) return;
		monitor.Look = (CapSgcLook)choice.Clamp( 0, 3 );
		monitor.Program = parts[0].ToInt().Clamp( 0, CapSgcMonitor.Programs.Length - 1 ) + 1;
		monitor.WithKeyboard = parts[1] == "1" && !monitor.Active;
		monitor.FindServer = parts[2] == "1";
	}
}
