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

// 8 chevrons only between 2-symbol groups (CAP: g:len()==2), so a Universe gate needs 9 to reach the Milky Way
Check( !StargateAddress.Reaches( "ABCDEFM#", "U@#", "ABCDEF", "M@" ), "8 chevron not from a 3-symbol group" );
// Local gates only take 7-chevron dials
Check( !StargateAddress.Reaches( "ABCDEFP#", "M@", "ABCDEF", "P@", isLocal: true ), "local gate refuses 8 chevrons" );
Check( !StargateAddress.Reaches( "ABCDEFU@#", "M@", "ABCDEF", "U@#", isLocal: true ), "local gate refuses 9 chevrons" );
Check( StargateAddress.Reaches( "ABCDEF#", "M@", "ABCDEF", "M@", isLocal: true ), "local gate takes 7 chevrons" );
// Universe gates: 7 chevrons within range whatever the group, 8 beyond it (stargate_sgu_find_range)
Check( StargateAddress.Reaches( "ABCDEF#", "U@#", "ABCDEF", "X@#", fromUniverse: true, distance: 100, universeRange: 16000 ), "universe 7 chevron in range" );
Check( !StargateAddress.Reaches( "ABCDEF#", "U@#", "ABCDEF", "X@#", fromUniverse: true, distance: 20000, universeRange: 16000 ), "universe 7 chevron out of range" );
Check( StargateAddress.Reaches( "ABCDEFX#", "U@#", "ABCDEF", "X@#", fromUniverse: true, distance: 20000, universeRange: 16000 ), "universe 8 chevron out of range" );
Check( StargateAddress.Reaches( "ABCDEF#", "U@#", "ABCDEF", "M@", fromUniverse: true, universeRange: 0 ), "universe range 0 reaches anything" );
Check( !StargateAddress.Reaches( "ABCDEF#", "U@#", "ABCDEF", "X@#" ), "non-universe gate can't 7-chevron another group" );
foreach ( var (dist, range) in new[] { (100f, 16000f), (20000f, 16000f), (5f, 0f) } )
	Check( StargateAddress.Reaches( StargateAddress.DialStringFor( "U@#", "QRSTUV", "X@#", true, dist, range ), "U@#", "QRSTUV", "X@#", false, true, dist, range ), $"universe round trip {dist}/{range}" );

// Inbound address display: 0 never, 1 unless private, 2 always
Check( StargateAddress.InboundDisplay( 2, true, "ABCDEF#" ) == "ABCDEF#", "inbound shown" );
Check( StargateAddress.InboundDisplay( 1, true, "ABCDEF#" ) == "" && StargateAddress.InboundDisplay( 1, false, "ABCDEF#" ) == "ABCDEF#", "inbound hidden when private" );
Check( StargateAddress.InboundDisplay( 0, false, "ABCDEF#" ) == "", "inbound never shown" );

// Iris codes: digits 1-9 only
var codes = IrisCodes.Parse( "1234=SG-1; 50 67 = Tok'ra,abc=bad" );
Check( codes.Count == 2 && codes["1234"] == "SG-1" && codes["567"] == "Tok'ra", "iris code list" );
Check( IrisCodes.Parse( IrisCodes.Write( codes ) ).OrderBy( c => c.Key ).SequenceEqual( codes.OrderBy( c => c.Key ) ), "iris codes survive writing" );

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

// Typed addresses: the point of origin is added when it was left out (SetAddress)
Check( StargateAddress.Complete( "abcdef" ) == "ABCDEF#" && StargateAddress.Complete( "ABCDEF#" ) == "ABCDEF#", "6 symbols get their origin" );
Check( StargateAddress.Complete( "ABCDEFP" ) == "ABCDEFP#" && StargateAddress.Complete( "ABCDEFU@#" ) == "ABCDEFU@#", "7 without origin get it, 9 are kept" );

// The symbol ring (GateRing.csx): CAP's SymbolsLockGroup tables
Check( GateRing.AngleOf( '#', false ) == 180 && GateRing.AngleOf( 'A', false ) == 252 && GateRing.AngleOf( 'D', false ) == 351, "Milky Way ring angles" );
Check( GateRing.AngleOf( 'Z', true ) == 8 && GateRing.AngleOf( '#', true ) == 168 && GateRing.AngleOf( '3', true ) == 352, "Universe ring angles" );
Check( (StargateAddress.Symbols + "@#").All( c => GateRing.AngleOf( c, true ) > 0 && GateRing.AngleOf( c, false ) >= 0 ), "every symbol is on both rings" );
Check( GateRing.AngleOf( '.', true ) < 0 && GateRing.AngleOf( '$', false ) < 0, "a chevron isn't a symbol" );
Check( GateRing.Next( 10, 40, 1 ) == 40 && GateRing.Next( 10, 40, -1 ) == -320 && GateRing.Next( 400, 40, 1 ) == 760, "the ring turns the way it is told" );
Check( GateRing.ChevronsFor( "ABCDEF#" ) == 7 && GateRing.ChevronsFor( "ABCDEFP" ) == 9 && GateRing.ChevronsFor( "ABCDEFP#" ) == 8, "chevrons for a half-typed address" );
foreach ( var (from, to, speed, fps) in new[] { (0f, 90f, 30f, 60), (0f, -351f, 30f, 60), (20f, 25f, 30f, 144), (0f, 720f, 66f, 20), (0f, 9f, 66f, 30) } )
{
	var ring = new RingMotion { Angle = from };
	var t = 0f;
	var dt = 1f / fps;
	while ( ring.Angle != to && t < 60 ) { ring.Step( to, speed, dt ); t += dt; Check( MathF.Abs( ring.Velocity ) <= speed + 0.01f, "ring speed limit" ); }
	Check( ring.Angle == to, $"ring rests on its goal {from}->{to}" );
	Check( MathF.Abs( t - GateRing.Seconds( from, to, speed ) ) < GateRing.StopDelay * 0.7f, $"ring on time {from}->{to}: {t} for {GateRing.Seconds( from, to, speed )}" );
}
{
	// Told to stop at full speed, it coasts forward and never turns back
	var ring = new RingMotion();
	for ( var i = 0; i < 120; i++ ) ring.Step( 1000, 30, 1f / 60 );
	var goal = GateRing.Coast( ring.Angle, ring.Velocity, 30 );
	var last = ring.Angle;
	for ( var i = 0; i < 120; i++ ) { ring.Step( goal, 30, 1f / 60 ); Check( ring.Angle >= last - 0.001f, "coasting ring doesn't turn back" ); last = ring.Angle; }
	Check( !ring.Moving && ring.Angle == goal, "coasting ring stops" );
}
Console.WriteLine( "GateRing: all checks passed" );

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
Check( RingRules.Height( 0, RingRules.TeleportAt, false, false, 330 ) == 240 && RingRules.Height( 4, RingRules.TeleportAt, false, false, 330 ) == 320 && RingRules.CentreHeight( false, 330 ) == 280, "rings on a ceiling come down to the floor" );
Check( !RingRules.Moving( 4, 1.9f, false ) && RingRules.Moving( 4, 2.5f, false ) && !RingRules.Moving( 4, 3.1f, false ), "a ring moves for one second" );
Check( RingRules.TransporterReaches( "Pier", "", false, "Pier", "", false, true ), "named dial reaches a private booth" );
Check( !RingRules.TransporterReaches( "", "", false, "Pier", "", false, true ) && RingRules.TransporterReaches( "", "", false, "Pier", "", false, false ), "nearest skips private" );
Check( RingRules.TransporterReaches( "Pier", "A", false, "Pier", "B", false, false ), "groups reach each other by default" );
Check( !RingRules.TransporterReaches( "Pier", "A", true, "Pier", "B", false, false ) && !RingRules.TransporterReaches( "Pier", "A", false, "Pier", "B", true, false ), "local booths stay in their group" );
for ( var i = 0; i < 50; i++ )
{
	var a = RingRules.RandomAddress( new Random( i ) );
	Check( a.Length == 3 && a.Distinct().Count() == 3 && a.All( c => c is >= '1' and <= '5' ), "ring addresses can be typed on 5 keys" );
}
Console.WriteLine( "RingRules: all checks passed" );

// The riddle of Arthur's mantle and the secret address (cap/devices/misc/MantleRiddle.csx, StargateAddress.Secret)
for ( var i = 0; i < 200; i++ )
{
	var random = new Random( i );
	var riddle = new MantleRiddle();
	riddle.Say( "hello", random );
	var code = riddle.Phase;
	Check( riddle.Step == 0 && code.Length is >= 8 and <= 14 && code.Distinct().Count() == code.Length, "the mantle shows a code" );
	riddle.Say( code.ToLowerInvariant(), random );
	Check( riddle.Step == 1 && riddle.Phase.EndsWith( "=?" ), "then a sum" );
	var at = riddle.Phase.IndexOfAny( new[] { '+', '-', '*' } );
	long a = long.Parse( riddle.Phase[..at] ), b = long.Parse( riddle.Phase[(at + 1)..^2] );
	var sum = $"{(riddle.Phase[at] == '+' ? a + b : riddle.Phase[at] == '-' ? a - b : a * b)}";
	riddle.Say( sum, random );
	Check( riddle.Step == 2, "then a phrase" );
	riddle.Say( riddle.Phase.Replace( "RESULT", sum ).Replace( "OLDCODE", code ), random );
	Check( riddle.Step == 3 && riddle.Phase == "", "then it is solved" );
	riddle.Say( "page6", random );
	Check( riddle.Step == 8, "and its pages turn" );
	riddle.Say( "page7", random );
	Check( riddle.Step == 0 && riddle.Phase != "", "a wrong word starts it again" );
}
for ( var step = 0; step <= 8; step++ ) Check( MantleRiddle.Lines( step, "X" ).Count is >= 6 and <= 8, $"mantle page {step}" );
for ( var i = 0; i < StargateAddress.Secret.Length; i++ )
{
	Check( StargateAddress.IsSecretSoFar( StargateAddress.Secret[..i], StargateAddress.Secret[i] ), $"secret symbol {i}" );
	Check( GateRing.AngleOf( StargateAddress.Secret[i], false, true ) >= 0 && GateRing.Glyph( StargateAddress.Secret[i] ) >= 0, $"secret symbol {i} is on the ring" );
}
Check( !StargateAddress.IsSecretSoFar( "H5C", 'W' ) && !StargateAddress.IsSecretSoFar( StargateAddress.Secret, '#' ), "not the secret address" );
Check( StargateAddress.Complete( StargateAddress.Secret ) != StargateAddress.Secret, "it can't be typed" );
Console.WriteLine( "MantleRiddle: all checks passed" );
