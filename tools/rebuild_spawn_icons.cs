// Run in the open editor (play mode not needed): sbox-cli --call run_csharp {"path":"<this file>"} from cap_sbox.
// Re-renders the spawn menu picture of every cap/**/*.sent into .sbox/thumbnails, which publishing puts in the package:
// a picture made before an entity changed stays as it was until this runs.
// Each one twice in a row: the Wraith's first picture after a load has only its gun, the second is whole.
var all = ResourceLibrary.GetAll<ScriptedEntity>().Where( x => x.ResourcePath.StartsWith( "cap/" ) ).Select( x => Editor.AssetSystem.FindByPath( x.ResourcePath ) ).Where( x => x is not null ).ToList();
foreach ( var a in all )
{
	a.RebuildThumbnail( true );
	await Task.Delay( 150 );
	a.RebuildThumbnail( true );
	await Task.Delay( 60 );
}
await Task.Delay( 1000 );
return $"{all.Count} pictures";
