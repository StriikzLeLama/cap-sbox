// Communication stones (Ancient long-range communication device). Port of reference/cap_lua/lua/entities/comstones_stone.lua
// and comstones_tablet.lua (cooldudetb, Madman07, Rafael De Jongh; CC BY-NC-SA 4.0 / GPL, see LICENSE.md).
//
// Use a stone to imprint it (Use again to clear it). Put an imprinted stone on a tablet: if a tablet on the same channel
// holds another imprinted stone, the two players swap bodies (here: places and view). Taking a stone off swaps them back.
// Not ported: swapping health/weapons/models, the linked death, wire I/O.

[Title( "Communication Stone" ), Icon( "circle" ), Pip( PipCategory.Device )]
public sealed class ComStone : Component, Component.IPressable
{
	/// <summary>The player imprinted on this stone.</summary>
	[Sync( SyncFlags.FromHost )] public Guid BoundId { get; set; }
	[Sync( SyncFlags.FromHost )] public string BoundName { get; set; } = "";

	/// <summary>The stone it is linked to through two tablets. Host only.</summary>
	public ComStone Paired { get; set; }

	IPressable.Tooltip? IPressable.GetTooltip( IPressable.Event e ) =>
		new IPressable.Tooltip( BoundId == Guid.Empty ? "Imprint the stone" : $"Stone of {BoundName}", "fingerprint", null );

	bool IPressable.Press( IPressable.Event e ) { Imprint(); return true; }

	[Rpc.Host]
	void Imprint()
	{
		var who = Rpc.Caller;
		if ( who is null ) return;
		if ( Paired.IsValid() ) ComTablet.Unlink( this );
		if ( BoundId == who.Id ) { BoundId = Guid.Empty; BoundName = ""; }
		else { BoundId = who.Id; BoundName = who.DisplayName; }
	}

	/// <summary>The tablet this stone lies on, or null.</summary>
	public ComTablet Tablet() => Scene.GetAllComponents<ComTablet>().FirstOrDefault( t => t.Holds( this ) );

	public PlayerController Player() => BoundId == Guid.Empty ? null
		: Scene.GetAllComponents<PlayerController>().FirstOrDefault( p => p.GameObject.Network.Owner?.Id == BoundId );

	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost || !Paired.IsValid() ) return;
		if ( BoundId == Guid.Empty || Tablet() is null || !Player().IsValid() ) ComTablet.Unlink( this );
	}

	protected override void OnDestroy()
	{
		if ( Networking.IsHost && Paired.IsValid() ) ComTablet.Unlink( this );
	}
}

[Title( "Communication Tablet" ), Icon( "tablet" ), Pip( PipCategory.Device )]
public sealed class ComTablet : Component
{
	[Property, Sync( SyncFlags.FromHost ), ClientEditable, Range( 1, 10 )] public int Channel { get; set; } = 1;

	readonly HashSet<ComStone> _on = new();

	/// <summary>A stone lying on the tablet (its 18×18 top, a little above).</summary>
	public bool Holds( ComStone s )
	{
		var p = WorldTransform.PointToLocal( s.WorldPosition );
		return MathF.Abs( p.x ) < 11f && MathF.Abs( p.y ) < 11f && p.z > -2f && p.z < 12f;
	}

	protected override void OnFixedUpdate()
	{
		if ( !Networking.IsHost ) return;
		foreach ( var s in Scene.GetAllComponents<ComStone>() )
		{
			var on = Holds( s );
			if ( on == _on.Contains( s ) ) continue;
			if ( on ) _on.Add( s ); else _on.Remove( s );
			CapFx.BroadcastSound( "tech/comstone_placestone.wav", WorldPosition, 1f, Game.Random.Float( 0.98f, 1.02f ) );
		}
		_on.RemoveWhere( s => !s.IsValid() );

		foreach ( var s in _on.Where( s => !s.Paired.IsValid() && s.BoundId != Guid.Empty ).ToList() )
		{
			var other = Scene.GetAllComponents<ComTablet>()
				.Where( t => t != this && t.Channel == Channel )
				.SelectMany( t => t._on )
				.FirstOrDefault( o => o.IsValid() && !o.Paired.IsValid() && o.BoundId != Guid.Empty && o.BoundId != s.BoundId );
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
	public static void Unlink( ComStone s )
	{
		var other = s.Paired;
		s.Paired = null;
		if ( !other.IsValid() ) return;
		other.Paired = null;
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
