// Communication stones (Ancient long-range communication device). Port of reference/cap_lua/lua/entities/comstones_stone.lua
// and comstones_tablet.lua (cooldudetb, Madman07, Rafael De Jongh; CC BY-NC-SA 4.0 / GPL, see LICENSE.md).
//
// Use a stone to imprint it (Use again to clear it). Put an imprinted stone on a tablet: if a tablet on the same channel
// holds another imprinted stone, the two players swap bodies (here: places, view and health). Taking a stone off swaps
// them back, and when one dies the other does too.
// Not ported: swapping the weapons and the models.

[Title( "Communication Stone" ), Icon( "circle" ), Pip( PipCategory.Device )]
public sealed class CapComStone : Component, Component.IPressable
{
	/// <summary>The player imprinted on this stone.</summary>
	[Sync( SyncFlags.FromHost )] public Guid BoundId { get; set; }
	[Sync( SyncFlags.FromHost )] public string BoundName { get; set; } = "";

	/// <summary>The stone it is linked to through two tablets. Host only.</summary>
	public CapComStone Paired { get; set; }
	/// <summary>It has been unlinked: it won't link again until it leaves its tablet or somebody uses it. Host only.</summary>
	public bool Spent { get; set; }

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) =>
		new IPressable.Tooltip( "Stone", "fingerprint", $"Finger print: {(BoundId == Guid.Empty ? "---" : BoundName)}" );

	bool IPressable.Press( IPressable.Event e ) { Imprint(); return true; }

	[Rpc.Host]
	void Imprint()
	{
		var who = Rpc.Caller;
		if ( who is null ) return;
		if ( Paired.IsValid() ) CapComTablet.Unlink( this );
		Spent = false;
		if ( BoundId == who.Id ) { BoundId = Guid.Empty; BoundName = ""; }
		else { BoundId = who.Id; BoundName = who.DisplayName; }
	}

	/// <summary>The tablet this stone lies on, or null.</summary>
	public CapComTablet Tablet() => Scene.GetAllComponents<CapComTablet>().FirstOrDefault( t => t.Holds( this ) );

	public PlayerController Player() => BoundId == Guid.Empty ? null
		: Scene.GetAllComponents<PlayerController>().FirstOrDefault( p => p.GameObject.Network.Owner?.Id == BoundId );

	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost || !Paired.IsValid() ) return;
		var mine = Player();
		if ( BoundId == Guid.Empty || Tablet() is null ) { CapComTablet.Unlink( this ); return; }
		if ( mine.IsValid() ) return;

		// Dead (its player is still here, without a body), or gone: one body's death is the other's
		var died = Connection.Find( BoundId ) is not null;
		var other = Paired.Player();
		CapComTablet.Unlink( this );
		if ( died && other.IsValid() ) CapDeviceParts.Kill( other.GameObject, new DamageInfo( 999999f, GameObject, null ) );
	}

	protected override void OnDestroy()
	{
		if ( Networking.IsHost && Paired.IsValid() ) CapComTablet.Unlink( this );
	}
}

[Title( "Communication Tablet" ), Icon( "tablet" ), Pip( PipCategory.Device )]
public sealed class CapComTablet : Component, Component.IPressable
{
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Range( 1, 10 )] public int Channel { get; set; } = 1;
	/// <summary>How many of its stones are linked.</summary>
	[Sync( SyncFlags.FromHost )] public int Linked { get; private set; }

	[Property, Sync( SyncFlags.FromHost ), Hide, SignalOutput.Analog( Default = true ), Title( "Active" )]
	public SignalOutput ActiveSignal { get; set; } = new();
	[SignalInput( Id = nameof( ChannelInput ), Default = true ), Title( "Channel" )]
	public void ChannelInput( float channel ) { if ( Networking.IsHost ) Channel = (int)channel.Clamp( 1, 10 ); }

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) => new IPressable.Tooltip( "Com. Device", "tablet", $"Channel: {Channel}   Active: {Linked}" );
	bool IPressable.Press( IPressable.Event e )
	{
		var channel = Channel;
		CapWindow.Open( "Communication Device", GameObject )
			.Slider( "Operating channel:", 1, 10, channel, 1, v => { channel = (int)v; } )
			.AddCommand( "OK", () => { SetChannel( channel ); } )
			.AddCommand( "Cancel", null );
		return true;
	}

	[Rpc.Host]
	void SetChannel( int channel ) => Channel = channel.Clamp( 1, 10 );

	readonly HashSet<CapComStone> _on = new();

	/// <summary>A stone lying on the tablet (its 18×18 top, a little above).</summary>
	public bool Holds( CapComStone s )
	{
		var p = WorldTransform.PointToLocal( s.WorldPosition );
		return MathF.Abs( p.x ) < 11f && MathF.Abs( p.y ) < 11f && p.z > -2f && p.z < 12f;
	}

	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost ) return;
		foreach ( var s in Scene.GetAllComponents<CapComStone>() )
		{
			var on = Holds( s );
			if ( on == _on.Contains( s ) ) continue;
			if ( on ) _on.Add( s ); else { _on.Remove( s ); s.Spent = false; }
			CapFx.BroadcastSound( "tech/comstone_placestone.wav", WorldPosition, 1f, Game.Random.Float( 0.98f, 1.02f ) );
		}
		_on.RemoveWhere( s => !s.IsValid() );
		Linked = _on.Count( s => s.Paired.IsValid() );
		ActiveSignal.Emit( this, (float)Linked );

		foreach ( var s in _on.Where( s => !s.Paired.IsValid() && !s.Spent && s.BoundId != Guid.Empty ).ToList() )
		{
			var other = Scene.GetAllComponents<CapComTablet>()
				.Where( t => t != this && t.Channel == Channel )
				.SelectMany( t => t._on )
				.FirstOrDefault( o => o.IsValid() && !o.Paired.IsValid() && !o.Spent && o.BoundId != Guid.Empty && o.BoundId != s.BoundId );
			if ( other is null ) continue;
			var a = s.Player();
			var b = other.Player();
			if ( !a.IsValid() || !b.IsValid() ) continue;

			s.Paired = other;
			other.Paired = s;
			Swap( a, b );
			CapFx.BroadcastSound( "tech/comstone_transferminds.wav", WorldPosition, 1f, 1f );
			CapFx.BroadcastSound( "tech/comstone_placestone.wav", other.WorldPosition, 1f, 1f );
		}
	}

	/// <summary>Breaks the link of <paramref name="s"/> and swaps its two players back. Host only.</summary>
	public static void Unlink( CapComStone s )
	{
		var other = s.Paired;
		s.Paired = null;
		s.Spent = true;
		if ( !other.IsValid() ) return;
		other.Paired = null;
		other.Spent = true;
		var a = s.Player();
		var b = other.Player();
		if ( a.IsValid() && b.IsValid() ) Swap( a, b );
		CapFx.BroadcastSound( "tech/comstone_transferminds.wav", s.WorldPosition, 1f, 1f );
	}

	public static void Swap( PlayerController a, PlayerController b )
	{
		var ap = a.WorldPosition; var ae = a.EyeAngles;
		Place( a.GameObject, b.WorldPosition, b.EyeAngles );
		Place( b.GameObject, ap, ae );
		var first = a.GameObject.Components.Get<Player>();
		var second = b.GameObject.Components.Get<Player>();
		if ( !first.IsValid() || !second.IsValid() ) return;
		var health = first.Health;
		first.Health = second.Health;
		second.Health = health;
		CapFx.BroadcastTransportFlash( a.WorldPosition + Vector3.Up * 40f, 50f );
		CapFx.BroadcastTransportFlash( b.WorldPosition + Vector3.Up * 40f, 50f );
	}

	[Rpc.Broadcast( NetFlags.HostOnly )]
	static void Place( GameObject go, Vector3 pos, Angles eye )
	{
		if ( !go.IsValid() || go.IsProxy ) return;
		go.WorldPosition = pos;
		if ( go.Components.Get<PlayerController>() is { } pc ) pc.EyeAngles = eye;
		go.Transform.ClearInterpolation();
	}
}
