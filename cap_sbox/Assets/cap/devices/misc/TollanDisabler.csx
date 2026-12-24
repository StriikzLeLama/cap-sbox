// Tollan weapon disabler. Port of reference/cap_lua/lua/entities/tollan_disabler.lua (Madman07; CC BY-NC-SA 4.0 / GPL,
// see LICENSE.md). While on, players inside its sphere can only hold tools: anything else is swapped for the physgun.

[Title( "Tollan Disabler" ), Icon( "block" ), Pip( PipCategory.Device )]
public sealed class CapTollanDisabler : CapDevice, Component.IPressable
{
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Range( 1, 1024 )] public float Size { get; set; } = 100f;
	/// <summary>The one who spawned it keeps their weapons.</summary>
	[Property, Sync( SyncFlags.FromHost ), ClientEditable] public bool Immunity { get; set; }
	[Property, Sync( SyncFlags.FromHost )] public bool Active { get; set; }

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Bool( Default = true ), Title( "Activated" )]
	public SignalOutput ActivatedSignal { get; set; } = new();

	TimeSince _check;

	public override void Settings( CapSettings s )
	{
		s.Number( "Size", Size, 1f, 1024f, v => { Size = v; } );
		s.Flag( "Immunity: you keep your weapons", Immunity, v => { Immunity = v; } );
	}

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) => new IPressable.Tooltip( Active ? "Turn the disabler off" : "Turn the disabler on", "block", Hint );
	bool IPressable.Press( IPressable.Event e )
	{
		if ( !Asked( "Tollan Weapon Disabler" ) ) Toggle();
		return true;
	}

	[SignalInput( Id = nameof( SetActive ) ), Title( "Activate" )]
	public void SetActive( bool on )
	{
		if ( !Networking.IsHost ) return;
		Active = on;
		ActivatedSignal.Emit( this, on );
	}

	[Rpc.Host]
	void Toggle() => SetActive( !Active );

	/// <summary>CAP's ENT.Tools: what may still be held inside.</summary>
	public static bool Allowed( BaseCombatWeapon w ) =>
		w is Physgun or Toolgun or CameraWeapon or MeleeWeapon and not CapAtanikArmbandWeapon and not CapWraithHandWeapon
		|| w is CapToolWeapon and not CapHandDeviceWeapon;

	// Each machine checks its own player, a few times a second.
	protected override void OnUpdate()
	{
		if ( !Active || _check < 0.25f ) return;
		_check = 0;
		if ( Immunity && CapAntiPrior.SparesMe( GameObject, CapDeviceImmunity.OnlyOwner ) ) return;

		var player = Scene.GetAllComponents<PlayerController>().FirstOrDefault( p => !p.IsProxy );
		if ( !player.IsValid() || player.WorldPosition.Distance( WorldPosition ) > Size ) return;
		var inv = player.GameObject.Components.Get<PlayerInventory>( FindMode.EverythingInSelfAndDescendants );
		if ( inv is null || !inv.ActiveWeapon.IsValid() || Allowed( inv.ActiveWeapon ) ) return;

		var physgun = inv.Weapons.FirstOrDefault( w => w is Physgun );
		if ( physgun is null ) { inv.Pickup( "weapons/physgun/physgun.prefab", false ); physgun = inv.Weapons.FirstOrDefault( w => w is Physgun ); }
		if ( physgun.IsValid() ) inv.SwitchWeapon( physgun );
	}
}
