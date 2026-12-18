// Asserts CAP's dialling rules as ported in StargateAddress.csx.
static void Check( bool ok, string what ) { if ( !ok ) throw new Exception( "FAIL: " + what ); }

Check( StargateAddress.IsValidAddress( "ABCDEF", "M@" ), "valid address" );
Check( !StargateAddress.IsValidAddress( "ABCDEA", "M@" ), "repeated symbol" );
Check( !StargateAddress.IsValidAddress( "ABCDE", "M@" ), "too short" );
Check( !StargateAddress.IsValidAddress( "ABCDEM", "M@" ), "uses a group character" );
Check( StargateAddress.IsValidGroup( "P@", "ABCDEF" ) && !StargateAddress.IsValidGroup( "A@", "ABCDEF" ), "group rules" );

// 7 chevrons: same group, any symbol order
Check( StargateAddress.Reaches( "ABCDEF#", "M@", "ABCDEF", "M@" ), "7 chevron" );
Check( StargateAddress.Reaches( "FEDCBA#", "M@", "ABCDEF", "M@" ), "7 chevron, any order" );
Check( !StargateAddress.Reaches( "ABCDEF#", "M@", "ABCDEF", "P@" ), "7 chevron can't leave the group" );
// 8 chevrons: other 2-char group
Check( StargateAddress.Reaches( "ABCDEFP#", "M@", "ABCDEF", "P@" ), "8 chevron" );
Check( !StargateAddress.Reaches( "ABCDEFP#", "M@", "ABCDEF", "M@" ), "8 chevron not to own group" );
// 9 chevrons: Universe and back
Check( StargateAddress.Reaches( "ABCDEFU@#", "M@", "ABCDEF", "U@#" ), "9 chevron to universe" );
Check( StargateAddress.Reaches( "ABCDEFM@#", "U@#", "ABCDEF", "M@" ), "9 chevron from universe" );

foreach ( var (from, group) in new[] { ("M@", "M@"), ("M@", "P@"), ("M@", "U@#"), ("U@#", "M@") } )
	Check( StargateAddress.Reaches( StargateAddress.DialStringFor( from, "QRSTUV", group ), from, "QRSTUV", group ), $"round trip {from}->{group}" );

Console.WriteLine( "StargateAddress: all checks passed" );

// Energy rules (cap/power/EnergyRules.csx)
Check( EnergyRules.Plan( new[] { 10.0, 50 }, 30 ) is [10, 20], "draw nearest first, then the next" );
Check( EnergyRules.Plan( new[] { 10.0, 5 }, 30 ) is null, "not enough: nothing taken" );
Check( EnergyRules.Plan( new[] { double.MaxValue }, 1e12 ) is [1e12], "infinite source" );
Check( EnergyRules.StepOverload( 60, on: true, supplying: true, overloaded: false ) == 59, "mk2 heats while supplying" );
Check( EnergyRules.StepOverload( 59, on: true, supplying: false, overloaded: false ) == 60, "mk2 cools when idle" );
Check( EnergyRules.StepOverload( 10, on: false, supplying: false, overloaded: false ) == 13, "mk2 cools faster when off" );
Check( EnergyRules.StepOverload( 5, on: true, supplying: false, overloaded: true ) == 5, "overload doesn't recover" );
var heat = 60; var seconds = 0;
while ( heat >= EnergyRules.OverloadThreshold ) { heat = EnergyRules.StepOverload( heat, true, true, false ); seconds++; }
Check( seconds == 55, "mk2 overloads after 55 s of load" );
Check( !EnergyRules.TamperedShouldBlow( 50, 59 ) && EnergyRules.TamperedShouldBlow( 50, 60 ) && EnergyRules.TamperedShouldBlow( 9, 0 ), "tampered ZPM" );
Check( EnergyRules.AsgardBeamCost( 1000, 2 ) == 400, "asgard cost" );
Console.WriteLine( "EnergyRules: all checks passed" );

// Ring and transporter rules (cap/rings/RingRules.csx)
Check( RingRules.CleanAddress( "1a2-3 " ) == "123" && RingRules.CleanAddress( null ) == "", "ring address digits only" );
Check( RingRules.Height( 4, 0, false, false ) == 0 && RingRules.Height( 4, 3.0f, false, false ) == 100, "top ring rises first, to 100" );
Check( RingRules.Height( 0, 3.7f, false, false ) == 0 && RingRules.Height( 0, 4.7f, false, false ) == 20, "lowest ring rises last" );
for ( var k = 0; k < RingRules.RingCount; k++ )
{
	Check( RingRules.Height( k, RingRules.TeleportAt, false, true ) == RingRules.RaisedHeight( k, true ), $"ring {k} up before the teleport" );
	Check( RingRules.Height( k, RingRules.ReturnTime, true, false ) == 0, $"ring {k} home before usable" );
}
Check( RingRules.RaisedHeight( 0, ori: true ) == 40 && RingRules.CentreHeight( true ) == 75, "ori rings sit higher" );
Check( RingRules.TransporterReaches( "Pier", "", false, "Pier", "", false, true ), "named dial reaches a private booth" );
Check( !RingRules.TransporterReaches( "", "", false, "Pier", "", false, true ) && RingRules.TransporterReaches( "", "", false, "Pier", "", false, false ), "nearest skips private" );
Check( RingRules.TransporterReaches( "Pier", "A", false, "Pier", "B", false, false ), "groups reach each other by default" );
Check( !RingRules.TransporterReaches( "Pier", "A", true, "Pier", "B", false, false ) && !RingRules.TransporterReaches( "Pier", "A", false, "Pier", "B", true, false ), "local booths stay in their group" );
Console.WriteLine( "RingRules: all checks passed" );
