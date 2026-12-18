// Run in the open editor (play mode not needed): sbox-cli --call run_csharp {"path":"<this file>"} from cap_sbox.
// Re-renders the spawn menu icon of every cap/**/*.sent from its prefab's current model. The game caches the
// render, so icons drawn before an entity got its CAP model stay stale until this runs.
var done = 0;
var failed = new List<string>();
foreach ( var e in ResourceLibrary.GetAll<ScriptedEntity>().Where( x => x.ResourcePath.StartsWith( "cap/" ) ).ToList() )
{
	var ok = await ResourceLibrary.RebuildThumbnailAsync( e.ResourcePath );
	if ( ok ) done++; else failed.Add( e.ResourcePath );
}
return $"rebuilt {done}, failed {failed.Count}: {string.Join( ", ", failed )}";
