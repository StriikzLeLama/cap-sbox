// Compiles every method of the addon's scripts and lists the ones the engine refuses. s&box compiles a method the first
// time it is called, so an error in one that is rarely called stays hidden until a player reaches it.
// Run by `tools/scriptcheck.sh bodies` in the open editor. It reads the script compiler's internals: an engine update
// may break it.
var any = (System.Reflection.BindingFlags)62;
var report = "";
object Field( object x, string name )
{
	for ( var t = x.GetType(); t != null; t = t.BaseType )
		if ( (t.GetField( name, any ) ?? t.GetField( "<" + name + ">k__BackingField", any )) is { } f ) return f.GetValue( x );
	throw new Exception( $"{x.GetType()} has no {name}: the engine changed, see tools/compile_bodies.cs" );
}
var breen = AppDomain.CurrentDomain.GetAssemblies().First( x => x.GetName().Name == "Breen" );
var definitions = breen.GetType( "Breen.ScriptType" ).GetField( "definitions", any ).GetValue( null );
// By name, newest first: after an edit the editor may keep the scripts it had before in memory.
var gate = AppDomain.CurrentDomain.GetAssemblies().Where( a => a.GetName().Name.StartsWith( "Sandbox.Game.Scripts" ) )
	.OrderByDescending( a => a.GetName().Version ).Select( a => a.GetType( "CapStargate" ) ).First( t => t != null );
var found = new object[] { gate, null };
definitions.GetType().GetMethod( "TryGetValue" ).Invoke( definitions, found );
var methods = Field( Field( Field( Field( Field( Field( found[1], "Definition" ), "Host" ), "template" ), "code" ), "cold" ), "DeferredMethods" );
var compile = methods.GetType().GetMethods( any ).First( m => m.Name == "GetBody" );
int good = 0, bad = 0;
foreach ( var m in (Array)Field( methods, "methods" ) )
{
	if ( m == null ) continue;
	try { compile.Invoke( methods, new[] { m } ); good++; }
	catch ( Exception e )
	{
		bad++;
		report += $"{Field( Field( m, "Owner" ), "fullName" )}.{m.GetType().GetProperty( "Name", any ).GetValue( m )}: {(e.InnerException ?? e).Message}\n";
	}
}
return report + $"{good} methods compile, {bad} don't";
