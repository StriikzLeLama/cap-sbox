// The options CAP had in its tools' menus, here on the devices themselves: Alt + Use opens a window with them.

/// <summary>
/// A device whose owner can set options. It lists them in <see cref="Settings"/>; the same list makes the rows of the
/// window on the owner's machine and applies the changes on the host.
/// </summary>
[Hide]
public class CapDevice : Component
{
	public virtual void Settings( CapSettings s ) { }

	/// <summary>For tooltips: tells the owner about the options.</summary>
	public string Hint => CapFind.OwnedBy( GameObject, Connection.Local ) ? "Alt + Use: options" : null;

	/// <summary>Alt + Use opens the options: true when it did.</summary>
	public bool Asked( string title ) => Input.Down( "walk" ) && OpenSettings( title ).IsValid();

	/// <summary>The window of its options; null for anyone but its owner.</summary>
	public CapWindow OpenSettings( string title )
	{
		if ( !CapFind.OwnedBy( GameObject, Connection.Local ) ) return null;
		var window = CapWindow.Open( title, GameObject );
		var settings = new CapSettings { Device = this, Window = window };
		Settings( settings );
		if ( settings.Count > 0 ) return window;
		window.Close();
		return null;
	}

	/// <summary>Host: sets one option, from its owner.</summary>
	[Rpc.Host]
	public void Change( int option, float number, Color tint, string word )
	{
		if ( !CapFind.OwnedBy( GameObject, Rpc.Caller ) || !float.IsFinite( number ) ) return;
		Settings( new CapSettings { Device = this, Wanted = option, Amount = number, Tint = tint, Text = word ?? "" } );
	}
}

/// <summary>The options of a <see cref="CapDevice"/>, one call each: rows in a window, or the one change asked for.</summary>
public sealed class CapSettings
{
	public CapDevice Device { get; set; }
	/// <summary>The window to fill, or null on the host to apply a change.</summary>
	public CapWindow Window { get; set; }

	public int Wanted { get; set; } = -1;
	public float Amount { get; set; }
	public Color Tint { get; set; }
	public string Text { get; set; } = "";

	int _next;
	/// <summary>How many options there are.</summary>
	public int Count => _next;

	public void Flag( string label, bool value, Action<bool> set )
	{
		var n = _next++;
		if ( Window.IsValid() ) Window.Check( label, value, v => { Device.Change( n, v ? 1f : 0f, Color.White, "" ); } );
		else if ( n == Wanted ) set( Amount > 0f );
	}

	public void Number( string label, float value, float min, float max, Action<float> set, float step = 1f )
	{
		var n = _next++;
		if ( Window.IsValid() ) Window.Slider( label, min, max, value, step, v => { Device.Change( n, v, Color.White, "" ); } );
		else if ( n == Wanted ) set( Amount.Clamp( min, max ) );
	}

	public void Pick( string label, List<string> options, int value, Action<int> set )
	{
		var n = _next++;
		if ( Window.IsValid() ) Window.Choice( label, options, value, v => { Device.Change( n, v, Color.White, "" ); } );
		else if ( n == Wanted ) set( ((int)Amount).Clamp( 0, options.Count - 1 ) );
	}

	public void Colour( string label, Color value, Action<Color> set )
	{
		var n = _next++;
		if ( Window.IsValid() ) Window.Tint( label, value, v => { Device.Change( n, 0f, v, "" ); } );
		else if ( n == Wanted ) set( Tint.WithAlpha( 1f ) );
	}

	public void Word( string label, string value, Action<string> set )
	{
		var n = _next++;
		if ( Window.IsValid() ) Window.Text( label, value, v => { Device.Change( n, 0f, Color.White, v ); } );
		else if ( n == Wanted ) set( Text.Length > 64 ? Text.Substring( 0, 64 ) : Text );
	}
}
