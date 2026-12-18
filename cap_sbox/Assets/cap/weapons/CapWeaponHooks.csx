// Contracts between the CAP weapons and entities owned by other folders. The weapons call these; the entity's
// component implements the interface (rings/, vehicles/, devices/). Until it does, the weapon finds nothing in
// range and says so on its HUD.
//
// Every call is made on the host. "player" is the player holding the remote / tool.

/// <summary>A ring transporter (rings/). Used by the ring caller, the Goa'uld hand device and the Kino remote.</summary>
public interface ICapRingTransporter
{
	GameObject GameObject { get; }

	/// <summary>Rings are mid-transport and can't be called.</summary>
	bool IsBusy { get; }

	/// <summary>CAP: <c>ring.SetRange = 0; ring:Dial("")</c> - send to the nearest other ring platform.</summary>
	void DialNearest( Player player );

	/// <summary>CAP: usermessage "RingTransporterShowWindowCap" - open the address window for this ring.</summary>
	void OpenDialMenu( Player player );
}

/// <summary>A MALP (vehicles/). weapon_malp_remote.lua: StartControl / UnControl.</summary>
public interface ICapMalp
{
	GameObject GameObject { get; }
	bool IsControlled { get; }
	void StartControl( Player player );
	void StopControl( Player player );
}

/// <summary>A puddle jumper (vehicles/). weapon_jumper_remote.lua.</summary>
public interface ICapJumper
{
	GameObject GameObject { get; }
	/// <summary>The jumper has a working shield: primary toggles it instead of the cloak.</summary>
	bool HasShield { get; }
	void ToggleShield();
	void ToggleCloak();
	void ToggleDoor();
	void SelfDestruct();
}

/// <summary>A Kino (devices/). kinoremote.lua: the player watches through it and flies it.</summary>
public interface ICapKino
{
	GameObject GameObject { get; }
	void StartControl( Player player );
	void StopControl( Player player );
}

/// <summary>An iris computer next to a gate (devices/). weapon_gdo.lua: RecieveIrisCode.</summary>
public interface ICapIrisComputer
{
	GameObject GameObject { get; }

	/// <summary>1 = iris opened, 0 = wrong code, -1 = busy, -2 = error, anything else = stand by.</summary>
	int ReceiveIrisCode( string code );
}

/// <summary>A CAP door (devices/), for the Lucian door opener.</summary>
public interface ICapDoor
{
	GameObject GameObject { get; }
	void Toggle();
}

/// <summary>A minidrone platform (devices/), for the minidrone key.</summary>
public interface ICapMinidronePlatform
{
	GameObject GameObject { get; }
	void FireDrones( Player player, Vector3 target );
}
