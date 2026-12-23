// A "Stargate" tab in the spawn menu with everything from CAP (CAP's own Q menu tab in Garry's Mod): gates and
// DHDs, rings, weapons, NPCs, ships, power, shields, bombs and the other devices, one page each, plus all of it.
// The weapons stay in Weapons > All as well, the devices in Entities > Stargate.

[Title( "Stargate" ), Order( 2005 ), Icon( "blur_circular" )]
public class CapSpawnPage : BaseSpawnMenu
{
	protected override void Rebuild()
	{
		AddOption( "apps", "All", () => new EntityListLocal { GroupByCategory = true, Where = e => In( e, "cap/" ) } );
		AddHeader( "Stargate" );
		AddOption( "blur_circular", "Stargates & DHDs", () => new EntityListLocal { Where = e => In( e, "cap/stargate/" ) } );
		AddOption( "radio_button_checked", "Rings", () => new EntityListLocal { Where = e => In( e, "cap/rings/" ) } );
		AddOption( "target", "Weapons", () => new EntityListLocal { Where = e => In( e, "cap/weapons/" ) } );
		AddOption( "person", "NPCs", () => new EntityListLocal { Where = e => In( e, "cap/npcs/" ) } );
		AddOption( "flight", "Ships & vehicles", () => new EntityListLocal { Where = e => In( e, "cap/vehicles/" ) } );
		AddOption( "gps_fixed", "Turrets & cannons", () => new EntityListLocal { Where = e => In( e, "cap/devices/weapons/" ) } );
		AddOption( "shield", "Shields & cloaking", () => new EntityListLocal { Where = e => In( e, "cap/devices/shields/" ) || In( e, "cap/devices/cloaking/" ) } );
		AddOption( "battery_charging_full", "Power", () => new EntityListLocal { Where = e => In( e, "cap/power/" ) } );
		AddOption( "brightness_7", "Bombs", () => new EntityListLocal { Where = e => In( e, "cap/devices/bombs/" ) } );
		AddOption( "smart_toy", "Drones", () => new EntityListLocal { Where = e => In( e, "cap/devices/drones/" ) } );
		AddOption( "construction", "Other devices", () => new EntityListLocal { Where = e => In( e, "cap/devices/misc/" ) } );
	}

	bool In( ScriptedEntity e, string folder ) => e.ResourcePath?.StartsWith( folder, StringComparison.OrdinalIgnoreCase ) == true;
}
