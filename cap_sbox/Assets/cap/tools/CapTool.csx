// CAP's toolgun tools (reference/cap_lua/lua/weapons/gmod_tool/stools): in Sandbox's Tools tab, under "Stargate".
// Left click places what the tool makes with its settings, or gives those settings to the one you aim at (hold Run to
// place another one); right click takes the settings of the one you aim at. As in CAP what is put on the map is frozen,
// what is put on something else is welded to it.
// Settings are [Sync]: the host refreshes a guest's tools each time they take another, with its own copy of the settings
// (Sandbox's own tools forget theirs that way).
// EntityPlacementTool can't be used: a script can't derive from a generic class of a script type.

/// <summary>
/// What CAP's tools share. By itself (the base can't be hidden from the list: the others would be too) it opens the
/// options of the device you aim at, as Alt + Use does.
/// </summary>
[Title( "Device Settings" ), Icon( "tune" ), ClassName( "cap_tool" ), Group( "Stargate" )]
public class CapTool : ToolMode
{
	public override string Description => "Opens the options of a Stargate device. Left click on it from close by";
	/// <summary>Its name in the hints and the undo list.</summary>
	public virtual string Thing => "";
	/// <summary>Which of the things it can make is chosen. The host only gets this number, never a path.</summary>
	public virtual int Choice => 0;
	public virtual string PrefabOf( int choice ) => "";
	/// <summary>The one this object is or belongs to, for the tool to change instead of placing another.</summary>
	public virtual Component Of( GameObject go ) => Thing != "" ? null
		: (Component)go.Components.Get<CapDevice>( FindMode.EverythingInSelfAndAncestors ) ?? go.Components.Get<CapStargate>( FindMode.EverythingInSelfAndAncestors );
	/// <summary>Can it be used there?</summary>
	public virtual bool Fits( SelectionPoint point ) => point.IsValid() && !point.IsPlayer;
	/// <summary>The settings to send to the host.</summary>
	public virtual string Settings() => "";
	/// <summary>Host: gives <paramref name="go"/> the settings.</summary>
	public virtual void Dress( GameObject go, int choice, string settings ) { }
	/// <summary>For <see cref="Dress"/>. ApplyConfiguration itself can't be called from a tool two classes down.</summary>
	public void Configure( Component target, string settings ) => ApplyConfiguration( target, settings );
	/// <summary>Copies the settings of the one aimed at.</summary>
	public virtual void Take( Component from ) { if ( Thing != "" ) CopyConfiguration( from ); }
	/// <summary>Where it goes.</summary>
	public virtual Transform Stand( SelectionPoint point, int choice ) => Flat( point );
	public virtual void Preview( Transform at ) => DrawPrefab( PrefabOf( Choice ), at );
	/// <summary>What the left click does.</summary>
	public virtual string LeftHint( bool aimed ) => Thing == "" ? aimed ? "Open its options" : null : aimed ? "Give it these settings" : $"Place: {Thing}";
	public virtual string RightHint( bool aimed ) => Thing != "" && aimed ? "Take its settings" : null;
	public virtual void Right( SelectionPoint point ) { if ( _aimed.IsValid() ) Take( _aimed ); }

	Component _aimed;
	HighlightOutline _outline;

	protected override void OnStart()
	{
		base.OnStart();
		RegisterAction( ToolInput.Primary, () => LeftHint( _aimed.IsValid() ), () => { Left(); } );
		RegisterAction( ToolInput.Secondary, () => RightHint( _aimed.IsValid() ), () => { Right( TraceSelect() ); } );
	}

	void Left()
	{
		var point = TraceSelect();
		if ( Thing == "" )
		{
			// a window closes itself when its device is far away
			if ( !_aimed.IsValid() ) return;
			if ( point.WorldPosition().Distance( Player.WorldPosition ) > 200f ) { Sandbox.UI.Notices.AddNotice( "info", Color.White, "Too far away", 3f ); return; }
			if ( _aimed is CapStargate gate ) CapDialMenu.Open( gate );
			else if ( _aimed is CapDevice device && !device.OpenSettings( DeviceName( device.GameObject ) ).IsValid() )
				Sandbox.UI.Notices.AddNotice( "info", Color.White, "It has no options, or it isn't yours", 3f );
			return;
		}
		if ( !Fits( point ) )
		{
			if ( point.IsValid() ) Sandbox.UI.Notices.AddNotice( "error", new Color( 1f, 0.4f, 0.3f ), Refusal, 3f );
			return;
		}
		Make( point, Choice, Settings(), Input.Down( "run" ) );
		ShootEffects( point );
	}

	/// <summary>Why it can't be used there.</summary>
	public virtual string Refusal => "It can't go there";

	/// <summary>"jamming_device" -> "Jamming device"</summary>
	public static string DeviceName( GameObject go )
	{
		var name = go.Name.Replace( '_', ' ' );
		return name.Length > 0 ? name[..1].ToUpper() + name[1..] : "Options";
	}

	public override void OnControl()
	{
		var point = TraceSelect();
		var aimed = point.IsValid() && !Input.Down( "run" ) ? Of( point.GameObject ) : null;
		if ( aimed != _aimed || aimed.IsValid() && !_outline.IsValid() )
		{
			_aimed = aimed;
			if ( aimed.IsValid() && !_outline.IsValid() ) _outline = ObjectHighlight.Create( GameObject );
			if ( _outline.IsValid() )
			{
				if ( aimed.IsValid() ) ObjectHighlight.Show( _outline, aimed.GameObject.Root, HighlightStyle.Hovered );
				else ObjectHighlight.Hide( _outline );
			}
		}
		IsValidState = !point.IsValid() || Fits( point );
		base.OnControl();
		if ( Thing != "" && !aimed.IsValid() && Fits( point ) ) Preview( Stand( point, Choice ) );
	}

	protected override void OnDisabled()
	{
		base.OnDisabled();
		if ( _outline.IsValid() ) _outline.Destroy();
		_outline = null;
		_aimed = null;
	}

	/// <summary>Host: places it, or changes the one aimed at.</summary>
	[Rpc.Host( NetFlags.OwnerOnly )]
	public void Make( SelectionPoint point, int choice, string settings, bool another )
	{
		if ( Thing == "" || !Fits( point ) || !CanTarget( point ) || settings is null || settings.Length > 4000 ) return;
		var old = another ? null : Of( point.GameObject );
		if ( old.IsValid() )
		{
			if ( !CanTarget( old.GameObject ) || !FireToolAction( ToolInput.Primary, true ) ) return;
			Dress( old.GameObject, choice, settings );
			old.GameObject.Network.Refresh();
			FirePostToolAction( ToolInput.Primary );
			return;
		}
		if ( !FireToolAction( ToolInput.Primary ) ) return;
		var go = Build( point, choice );
		if ( !go.IsValid() ) return;
		go.Tags.Add( "removable" );
		Dress( go, choice, settings );
		SetOwner( go );
		go.NetworkSpawn( true, null );
		Track( go );
		AddUndoObject( go, Thing );
		FirePostToolAction( ToolInput.Primary );
	}

	/// <summary>Host: the thing itself, not yet enabled nor on the network.</summary>
	public virtual GameObject Build( SelectionPoint point, int choice )
	{
		if ( GameObject.GetPrefab( PrefabOf( choice ) ) is not { } prefab ) return null;
		var at = Stand( point, choice );
		var go = prefab.Clone( new CloneConfig { StartEnabled = false, Transform = Lifted( prefab, at ) } );
		Hold( go, point );
		return go;
	}

	/// <summary>stargate_base_tool Weld: frozen on the map, welded to anything else.</summary>
	public void Hold( GameObject go, SelectionPoint point )
	{
		var body = go.Components.Get<Rigidbody>( true );
		if ( body is null ) return;
		var on = point.GameObject.Components.Get<Rigidbody>( FindMode.EverythingInSelfAndAncestors );
		body.MotionEnabled = on.IsValid() && !point.IsWorld;
		if ( !body.MotionEnabled ) return;
		var joint = go.Components.Create<FixedJoint>();
		joint.Attachment = Joint.AttachmentMode.LocalFrames;
		joint.LocalFrame1 = new Transform( Vector3.Zero );
		joint.LocalFrame2 = point.GetWeldFrame( go.WorldTransform );
		joint.AngularFrequency = 0;
		joint.LinearFrequency = 0;
		joint.Body = point.GameObject;
		joint.EnableCollision = false;
	}

	/// <summary>stargate_base_tool SetPositionAndAngles: standing out of the surface, facing the player on a floor.</summary>
	public Transform Flat( SelectionPoint point )
	{
		var surface = point.WorldTransform();
		var normal = surface.Rotation.Forward;
		var forward = Vector3.Down;
		if ( MathF.Abs( normal.z ) >= 0.7071f )
		{
			forward = (Player.WorldPosition - surface.Position).WithZ( 0 );
			if ( forward.Length < 1f ) forward = Vector3.Forward;
		}
		forward -= normal * Vector3.Dot( forward, normal );
		return new Transform( surface.Position, Rotation.LookAt( forward.Normal, normal ) );
	}

	/// <summary>The same place, for something whose lowest point must rest on the surface.</summary>
	public static Transform Lifted( GameObject prefab, Transform at )
	{
		at.Position -= at.Rotation.Up * MathF.Min( prefab.GetLocalBounds().Mins.z, 0f );
		return at;
	}

	public void DrawPrefab( string path, Transform at )
	{
		if ( GameObject.GetPrefab( path ) is not { } prefab ) return;
		at = Lifted( prefab, at );
		foreach ( var r in prefab.Components.GetAll<ModelRenderer>( FindMode.EverythingInSelfAndDescendants ) )
			DrawModel( r.Model, at.ToWorld( prefab.WorldTransform.ToLocal( r.WorldTransform ) ) );
	}

	public void DrawModel( Model model, Transform at )
	{
		if ( model is not null ) DebugOverlay.Model( model, Color.White.WithAlpha( 0.6f ), 0f, at, castShadows: false );
	}
}
