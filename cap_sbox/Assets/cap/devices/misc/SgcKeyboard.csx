// The keyboard of an CapSgcMonitor. CAP links one of Wiremod's (KeysConst in the monitor's init.lua are its key codes); here it
// is a device of its own: Use sits down at it, everything typed goes to its monitor and nothing to the game, Escape gets up.
// F1 is s&box's own key, so the self-destruct is on Delete.

using Sandbox.UI;

[Title( "SGC Keyboard" ), Icon( "keyboard" ), Pip( PipCategory.Device )]
public sealed class CapSgcKeyboard : CapDevice, Component.IPressable
{
	/// <summary>How far it may be from its monitor, and the player from it.</summary>
	const float Reach = 200f, ArmLength = 130f;

	[Sync( SyncFlags.FromHost )] public CapSgcMonitor Monitor { get; private set; }
	/// <summary>Who types on it.</summary>
	[Sync( SyncFlags.FromHost )] public Guid Typist { get; private set; }

	TimeSince _looked;

	/// <summary>Host: puts one in front of a monitor.</summary>
	public static void Place( CapSgcMonitor monitor )
	{
		if ( GameObject.GetPrefab( "cap/devices/misc/sgc_keyboard.prefab" ) is not { } prefab ) return;
		var at = new Transform( monitor.WorldPosition + monitor.WorldRotation.Forward * monitor.Front, monitor.WorldRotation );
		// On the desk or the floor, if there is one below
		if ( monitor.WorldRotation.Up.z > 0.7f )
		{
			var desk = monitor.Scene.Trace.Ray( at.Position + Vector3.Up * 8f, at.Position + Vector3.Down * 150f ).IgnoreGameObjectHierarchy( monitor.GameObject ).WithoutTags( "player", "trigger" ).Run();
			if ( desk.Hit && !desk.StartedSolid ) at.Position = desk.EndPosition;
		}
		var go = prefab.Clone( new CloneConfig { StartEnabled = false, Transform = at } );
		go.Tags.Add( "removable" );
		if ( go.Components.Get<Rigidbody>( true ) is { } body ) body.MotionEnabled = monitor.Components.Get<Rigidbody>() is { MotionEnabled: true };
		if ( CapDeviceParts.OwnerOf( monitor.GameObject ) is { } owner ) Ownable.Set( go, owner );
		var keyboard = go.Components.Get<CapSgcKeyboard>( true );
		keyboard.Monitor = monitor;
		monitor.Own( keyboard );
		go.Enabled = true;
		go.NetworkSpawn( true, null );
	}

	protected override void OnStart()
	{
		_looked = 10f;
		if ( CapDeviceParts.HasModel( this ) ) return;
		var body = new GameObject( GameObject, true, "model" ) { NetworkMode = NetworkMode.Never, Flags = GameObjectFlags.NotSaved };
		var model = Model.Load( "models/sbox/office/computer_keyboard/computer_keyboard.vmdl" );
		body.Components.Create<ModelRenderer>().Model = model;
		body.Components.Create<ModelCollider>().Model = model;
	}

	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost || _looked < 0.5f ) return;
		_looked = 0;
		if ( !Monitor.IsValid() || Monitor.WorldPosition.Distance( WorldPosition ) > Reach * 2f )
		{
			var taken = Scene.GetAllComponents<CapSgcKeyboard>().Where( k => k != this && k.Monitor.IsValid() ).Select( k => k.Monitor ).ToList();
			Monitor = Scene.GetAllComponents<CapSgcMonitor>().Where( m => !taken.Contains( m ) && m.WorldPosition.Distance( WorldPosition ) < Reach )
				.OrderBy( m => m.WorldPosition.DistanceSquared( WorldPosition ) ).FirstOrDefault();
		}
		if ( Typist != Guid.Empty && !AtIt( Connection.Find( Typist ) ) ) GetUp();
	}

	bool AtIt( Connection who ) => CapCombat.PlayerOf( Scene, who ) is { } player && player.IsValid() && player.WorldPosition.Distance( WorldPosition ) < ArmLength + 40f;

	void GetUp()
	{
		Typist = Guid.Empty;
		if ( Monitor.IsValid() ) Monitor.Release();
	}

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) => new IPressable.Tooltip( !Monitor.IsValid() ? "No monitor nearby" : Typist != Guid.Empty ? "Someone is typing" : "Type", "keyboard", null );
	bool IPressable.CanPress( IPressable.Event e ) => Monitor.IsValid() && Typist == Guid.Empty;
	bool IPressable.Press( IPressable.Event e )
	{
		SitDown();
		CapSgcTyping.Begin( this );
		return false;
	}

	[Rpc.Host]
	public void SitDown() { if ( Typist == Guid.Empty && AtIt( Rpc.Caller ) ) Typist = Rpc.Caller.Id; }

	[Rpc.Host]
	public void Leave() { if ( Typist == Rpc.Caller.Id ) GetUp(); }

	[Rpc.Host]
	public void Key( string key, bool down ) { if ( Typist == Rpc.Caller.Id && Monitor.IsValid() ) Monitor.Press( key, down ); }

	[Rpc.Host]
	public void Letter( char typed ) { if ( Typist == Rpc.Caller.Id && Monitor.IsValid() ) Monitor.Type( typed ); }
}

/// <summary>Takes the local player's keyboard while they type, and says which key does what.</summary>
[Hide]
public sealed class CapSgcTyping : PanelComponent
{
	CapSgcKeyboard _keyboard;
	CapSgcKeys _keys;
	Label _help;
	TimeSince _began, _focused;

	public static void Begin( CapSgcKeyboard keyboard )
	{
		foreach ( var old in Game.ActiveScene.GetAllComponents<CapSgcTyping>().ToList() ) old.GameObject.Destroy();
		var go = new GameObject( true, "sgc_typing" ) { NetworkMode = NetworkMode.Never, Flags = GameObjectFlags.NotSaved };
		go.Components.Create<ScreenPanel>().ZIndex = 200;
		go.Components.Create<CapSgcTyping>()._keyboard = keyboard;
	}

	protected override void OnStart() => _began = 0;

	protected override void OnTreeFirstBuilt()
	{
		base.OnTreeFirstBuilt();
		Panel.StyleSheet.Parse( @"
			.root { position: absolute; left: 0; right: 0; bottom: 0; top: 0; justify-content: center; align-items: flex-end; padding-bottom: 60px; font-family: Poppins; }
			.help { padding: 8px 18px; background-color: rgba(18,24,34,0.85); border: 1px solid rgba(110,170,230,0.5); border-radius: 6px; color: #e8eef5; font-size: 18px; }
		" );
		Panel.AddClass( "root" );
		_keys = new CapSgcKeys { AcceptsFocus = true, Keyboard = _keyboard };
		Panel.AddChild( _keys );
		_help = new Label( "" ) { Classes = "help" };
		Panel.AddChild( _help );
		_keys.Focus();
		_focused = 0;
	}

	/// <summary>What the keys do on each program.</summary>
	static string Help( CapSgcMonitor m ) => m.Screen == 0 ? "The computer isn't running"
		: m.Menu > 0 ? "Up, Down: choose · Enter: open"
		: m.Program switch
		{
			1 => "Letters, digits: address · Enter: # then dial · Backspace: erase, close the gate · Insert: iris",
			2 => "Up, Down: choose · Page Up, Page Down: scroll · Enter: to the dialing computer · Insert: iris",
			3 => "Delete: self-destruct code",
			5 => "Arrows: move · Page Up, Page Down: zoom",
			6 => "Enter: turn the ring",
			7 => m.Server.Destructing ? "Digits, Enter: code to abort the self-destruct" : "Delete: self-destruct code",
			11 => "Left, Right: next MALP",
			_ => "",
		};

	protected override void OnUpdate()
	{
		if ( _keys is null ) return;
		_keys.Flush();
		if ( _keys.HasFocus ) _focused = 0;
		var me = Scene.GetAllComponents<PlayerController>().FirstOrDefault( p => !p.IsProxy );
		if ( Input.EscapePressed ) Input.EscapePressed = false;
		else if ( _focused < 0.1f && _keyboard.IsValid() && _keyboard.Monitor.IsValid() && me.IsValid() && me.WorldPosition.Distance( _keyboard.WorldPosition ) < 130f
			&& (_began < 1f || _keyboard.Typist == Connection.Local.Id) )
		{
			var help = Help( _keyboard.Monitor );
			_help.Text = $"{help}{(help == "" ? "" : " · ")}Ctrl: programs · Escape: stop typing";
			return;
		}
		GameObject.Destroy();
	}

	protected override void OnDestroy()
	{
		base.OnDestroy();
		if ( _keyboard.IsValid() ) _keyboard.Leave();
	}
}

/// <summary>The focused panel. Letters come as characters, for any keyboard layout; the others as keys.</summary>
public sealed class CapSgcKeys : Panel
{
	public CapSgcKeyboard Keyboard { get; set; }
	readonly HashSet<string> _down = new();
	/// <summary>A digit waits for its character: on some layouts that key is a # or a \ too.</summary>
	char _digit;

	static string NameOf( string button ) => button switch
	{
		"enter" or "pad_enter" => "enter",
		"backspace" => "backspace",
		"uparrow" or "up" => "up",
		"downarrow" or "down" => "down",
		"leftarrow" or "left" => "left",
		"rightarrow" or "right" => "right",
		"pageup" or "pgup" => "pageup",
		"pagedown" or "pgdn" => "pagedown",
		"lcontrol" or "rcontrol" or "ctrl" or "tab" => "menu",
		"delete" or "del" => "destruct",
		"insert" or "ins" => "iris",
		_ => "",
	};

	public override void OnButtonEvent( ButtonEvent e )
	{
		e.StopPropagation = true;
		if ( !Keyboard.IsValid() ) return;
		var button = e.Button.ToLowerInvariant();
		if ( e.Pressed != (e.Pressed ? _down.Add( button ) : !_down.Remove( button )) && button != "backspace" ) return;
		var key = NameOf( button );
		if ( key != "" ) Keyboard.Key( key, e.Pressed );
		else if ( e.Pressed && button.Length > 0 && char.IsAsciiDigit( button[^1] ) && (button.Length == 1 || button.StartsWith( "pad_" )) )
		{
			Flush();
			_digit = button[^1];
		}
	}

	public override void OnKeyTyped( char k )
	{
		if ( !Keyboard.IsValid() ) return;
		if ( k is '#' or '@' or '*' or '\\' )
		{
			_digit = default;
			Keyboard.Letter( k );
		}
		else if ( char.IsAsciiLetter( k ) ) Keyboard.Letter( k );
	}

	/// <summary>Every frame: the digit was just a digit.</summary>
	public void Flush()
	{
		if ( _digit != default && Keyboard.IsValid() ) Keyboard.Letter( _digit );
		_digit = default;
	}
}
