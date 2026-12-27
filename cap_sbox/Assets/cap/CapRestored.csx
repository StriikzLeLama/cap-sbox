// What comes back from a saved game or from the duplicator. CAP's objects build their parts when they start
// (GameObjectFlags.NotSaved), but the first versions of the addon saved those too: the object builds them again beside them.
// And two gates of a group can't have the same address, which the copy of a gate has.

/// <summary>Host: puts right what a save or a dupe has brought back. CapPlacement says when.</summary>
public sealed class CapRestored : Component
{
	readonly List<GameObject> _restored = new();
	TimeSince _since;

	public static void Watch( IEnumerable<GameObject> restored )
	{
		// Only CAP's own: the rest of the map, the players and the other addons are none of its business
		var list = restored.Where( o => o.IsValid() && o.Tags.Has( "cap" ) ).ToList();
		if ( list.Count == 0 ) return;
		var go = new GameObject( true, "cap_restored" ) { NetworkMode = NetworkMode.Never, Flags = GameObjectFlags.NotSaved };
		var watch = go.Components.Create<CapRestored>();
		watch._restored.AddRange( list );
		watch._since = 0f;
	}

	protected override void OnUpdate()
	{
		if ( _since < 1f ) return; // everything has started by then
		foreach ( var go in _restored )
		{
			if ( !go.IsValid() ) continue;
			DropOldParts( go );
			foreach ( var gate in go.Components.GetAll<CapStargate>( FindMode.EverythingInSelfAndDescendants ).ToList() ) gate.OwnAddress();
			foreach ( var booth in go.Components.GetAll<CapAtlantisTransporter>( FindMode.EverythingInSelfAndDescendants ).ToList() ) booth.OwnName();
		}
		GameObject.Destroy();
	}

	void DropOldParts( GameObject go )
	{
		if ( !go.IsValid() ) return;
		var parts = go.Children.Where( c => c.NetworkMode == NetworkMode.Never ).ToList();
		var built = parts.Where( c => c.Flags.Contains( GameObjectFlags.NotSaved ) ).Select( c => c.Name ).ToHashSet();
		foreach ( var old in parts.Where( c => !c.Flags.Contains( GameObjectFlags.NotSaved ) && built.Contains( c.Name ) ) ) old.Destroy();
		foreach ( var child in go.Children.ToList() ) DropOldParts( child );
	}
}
