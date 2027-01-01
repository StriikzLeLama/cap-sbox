// Asserts CAP's dialling rules as ported in StargateAddress.csx.
static void Check( bool ok, string what ) { if ( !ok ) throw new Exception( "FAIL: " + what ); }

Check( CapStargateAddress.IsValidAddress( "ABCDEF", "M@" ), "valid address" );
Check( !CapStargateAddress.IsValidAddress( "ABCDEA", "M@" ), "repeated symbol" );
Check( !CapStargateAddress.IsValidAddress( "ABCDE", "M@" ), "too short" );
Check( !CapStargateAddress.IsValidAddress( "ABCDEM", "M@" ), "uses a group character" );
Check( CapStargateAddress.IsValidGroup( "P@", "ABCDEF" ) && !CapStargateAddress.IsValidGroup( "A@", "ABCDEF" ), "group rules" );

// 7 chevrons: same group, any symbol order
Check( CapStargateAddress.Reaches( "ABCDEF#", "M@", "ABCDEF", "M@" ), "7 chevron" );
Check( CapStargateAddress.Reaches( "FEDCBA#", "M@", "ABCDEF", "M@" ), "7 chevron, any order" );
Check( !CapStargateAddress.Reaches( "ABCDEF#", "M@", "ABCDEF", "P@" ), "7 chevron can't leave the group" );
// 8 chevrons: other 2-char group
Check( CapStargateAddress.Reaches( "ABCDEFP#", "M@", "ABCDEF", "P@" ), "8 chevron" );
Check( !CapStargateAddress.Reaches( "ABCDEFP#", "M@", "ABCDEF", "M@" ), "8 chevron not to own group" );
// 9 chevrons: Universe and back
Check( CapStargateAddress.Reaches( "ABCDEFU@#", "M@", "ABCDEF", "U@#" ), "9 chevron to universe" );
Check( CapStargateAddress.Reaches( "ABCDEFM@#", "U@#", "ABCDEF", "M@" ), "9 chevron from universe" );

foreach ( var (from, group) in new[] { ("M@", "M@"), ("M@", "P@"), ("M@", "U@#"), ("U@#", "M@") } )
	Check( CapStargateAddress.Reaches( CapStargateAddress.DialStringFor( from, "QRSTUV", group ), from, "QRSTUV", group ), $"round trip {from}->{group}" );

// 8 chevrons only between 2-symbol groups (CAP: g:len()==2), so a Universe gate needs 9 to reach the Milky Way
Check( !CapStargateAddress.Reaches( "ABCDEFM#", "U@#", "ABCDEF", "M@" ), "8 chevron not from a 3-symbol group" );
// Local gates only take 7-chevron dials
Check( !CapStargateAddress.Reaches( "ABCDEFP#", "M@", "ABCDEF", "P@", isLocal: true ), "local gate refuses 8 chevrons" );
Check( !CapStargateAddress.Reaches( "ABCDEFU@#", "M@", "ABCDEF", "U@#", isLocal: true ), "local gate refuses 9 chevrons" );
Check( CapStargateAddress.Reaches( "ABCDEF#", "M@", "ABCDEF", "M@", isLocal: true ), "local gate takes 7 chevrons" );
// Universe gates: 7 chevrons within range whatever the group, 8 beyond it (stargate_sgu_find_range)
Check( CapStargateAddress.Reaches( "ABCDEF#", "U@#", "ABCDEF", "X@#", fromUniverse: true, distance: 100, universeRange: 16000 ), "universe 7 chevron in range" );
Check( !CapStargateAddress.Reaches( "ABCDEF#", "U@#", "ABCDEF", "X@#", fromUniverse: true, distance: 20000, universeRange: 16000 ), "universe 7 chevron out of range" );
Check( CapStargateAddress.Reaches( "ABCDEFX#", "U@#", "ABCDEF", "X@#", fromUniverse: true, distance: 20000, universeRange: 16000 ), "universe 8 chevron out of range" );
Check( CapStargateAddress.Reaches( "ABCDEF#", "U@#", "ABCDEF", "M@", fromUniverse: true, universeRange: 0 ), "universe range 0 reaches anything" );
Check( !CapStargateAddress.Reaches( "ABCDEF#", "U@#", "ABCDEF", "X@#" ), "non-universe gate can't 7-chevron another group" );
foreach ( var (dist, range) in new[] { (100f, 16000f), (20000f, 16000f), (5f, 0f) } )
	Check( CapStargateAddress.Reaches( CapStargateAddress.DialStringFor( "U@#", "QRSTUV", "X@#", true, dist, range ), "U@#", "QRSTUV", "X@#", false, true, dist, range ), $"universe round trip {dist}/{range}" );

// Inbound address display: 0 never, 1 unless private, 2 always
Check( CapStargateAddress.InboundDisplay( 2, true, "ABCDEF#" ) == "ABCDEF#", "inbound shown" );
Check( CapStargateAddress.InboundDisplay( 1, true, "ABCDEF#" ) == "" && CapStargateAddress.InboundDisplay( 1, false, "ABCDEF#" ) == "ABCDEF#", "inbound hidden when private" );
Check( CapStargateAddress.InboundDisplay( 0, false, "ABCDEF#" ) == "", "inbound never shown" );

// Iris codes: digits 1-9 only
var codes = CapIrisCodes.Parse( "1234=SG-1; 50 67 = Tok'ra,abc=bad" );
Check( codes.Count == 2 && codes["1234"] == "SG-1" && codes["567"] == "Tok'ra", "iris code list" );
Check( CapIrisCodes.Parse( CapIrisCodes.Write( codes ) ).OrderBy( c => c.Key ).SequenceEqual( codes.OrderBy( c => c.Key ) ), "iris codes survive writing" );

Console.WriteLine( "StargateAddress: all checks passed" );

// Energy rules (cap/power/EnergyRules.csx)
Check( CapEnergyRules.Plan( new[] { 10.0, 50 }, 30 ) is [10, 20], "draw nearest first, then the next" );
Check( CapEnergyRules.Plan( new[] { 10.0, 5 }, 30 ) is null, "not enough: nothing taken" );
Check( CapEnergyRules.Plan( new[] { double.MaxValue }, 1e12 ) is [1e12], "infinite source" );
Check( CapEnergyRules.StepOverload( 60, on: true, supplying: true, overloaded: false ) == 59, "mk2 heats while supplying" );
Check( CapEnergyRules.StepOverload( 59, on: true, supplying: false, overloaded: false ) == 60, "mk2 cools when idle" );
Check( CapEnergyRules.StepOverload( 10, on: false, supplying: false, overloaded: false ) == 13, "mk2 cools faster when off" );
Check( CapEnergyRules.StepOverload( 5, on: true, supplying: false, overloaded: true ) == 5, "overload doesn't recover" );
var heat = 60; var seconds = 0;
while ( heat >= CapEnergyRules.OverloadThreshold ) { heat = CapEnergyRules.StepOverload( heat, true, true, false ); seconds++; }
Check( seconds == 55, "mk2 overloads after 55 s of load" );
Check( !CapEnergyRules.TamperedShouldBlow( 50, 59 ) && CapEnergyRules.TamperedShouldBlow( 50, 60 ) && CapEnergyRules.TamperedShouldBlow( 9, 0 ), "tampered ZPM" );
Check( CapEnergyRules.TamperedShouldBlow( 39, 0, 40 ) && !CapEnergyRules.TamperedShouldBlow( 1, 0, 0 ) && !CapEnergyRules.TamperedShouldBlow( 50, 9000, 10, 0 ) && CapEnergyRules.TamperedShouldBlow( 50, 5, 10, 5 ), "tampered ZPM, set by its owner" );
Check( CapEnergyRules.AsgardBeamCost( 1000, 2 ) == 400, "asgard cost" );
Console.WriteLine( "EnergyRules: all checks passed" );

// Typed addresses: the point of origin is added when it was left out (SetAddress)
Check( CapStargateAddress.Complete( "abcdef" ) == "ABCDEF#" && CapStargateAddress.Complete( "ABCDEF#" ) == "ABCDEF#", "6 symbols get their origin" );
Check( CapStargateAddress.Complete( "ABCDEFP" ) == "ABCDEFP#" && CapStargateAddress.Complete( "ABCDEFU@#" ) == "ABCDEFU@#", "7 without origin get it, 9 are kept" );

// The symbol ring (GateRing.csx): CAP's SymbolsLockGroup tables
Check( CapGateRing.AngleOf( '#', false ) == 180 && CapGateRing.AngleOf( 'A', false ) == 252 && CapGateRing.AngleOf( 'D', false ) == 351, "Milky Way ring angles" );
Check( CapGateRing.AngleOf( 'Z', true ) == 8 && CapGateRing.AngleOf( '#', true ) == 168 && CapGateRing.AngleOf( '3', true ) == 352, "Universe ring angles" );
Check( (CapStargateAddress.Symbols + "@#").All( c => CapGateRing.AngleOf( c, true ) > 0 && CapGateRing.AngleOf( c, false ) >= 0 ), "every symbol is on both rings" );
Check( CapGateRing.AngleOf( '.', true ) < 0 && CapGateRing.AngleOf( '$', false ) < 0, "a chevron isn't a symbol" );
Check( CapGateRing.Next( 10, 40, 1 ) == 40 && CapGateRing.Next( 10, 40, -1 ) == -320 && CapGateRing.Next( 400, 40, 1 ) == 760, "the ring turns the way it is told" );
Check( CapGateRing.Next( -104, 264, 1, CapGateRing.UniverseLeast ) == 264 && CapGateRing.Next( 0, 104, 1, CapGateRing.UniverseLeast ) == 104, "a symbol too near takes the Universe gate once around" );
// A fast dial turns the Universe gate back to its start before the wormhole opens, wherever it was and whatever its speed
Check( CapGateRing.Home( 0, 66 ) == 360 && CapGateRing.Home( 720, 66 ) == 1080 && CapGateRing.Home( -360, 66 ) == 0, "a fast dial turns the Universe gate once" );
foreach ( var speed in new[] { 66f, 132f } )
	for ( var from = -400f; from < 800f; from += 7f )
		Check( CapGateRing.Home( from, speed ) > from - 1f && CapGateRing.Home( from, speed ) % 360f == 0f
			&& CapGateRing.Seconds( from, CapGateRing.Home( from, speed ), speed ) < CapGateRing.UniverseRoll, $"the Universe gate is back before the wormhole, from {from} at {speed}" );
Check( CapGateRing.ChevronsFor( "ABCDEF#" ) == 7 && CapGateRing.ChevronsFor( "ABCDEFP" ) == 9 && CapGateRing.ChevronsFor( "ABCDEFP#" ) == 8, "chevrons for a half-typed address" );
foreach ( var (from, to, speed, fps) in new[] { (0f, 90f, 30f, 60), (0f, -351f, 30f, 60), (20f, 25f, 30f, 144), (0f, 720f, 66f, 20), (0f, 9f, 66f, 30), (0f, 368f, 66f, 15), (8f, -120f, 132f, 30) } )
{
	var ring = new CapRingMotion { Angle = from };
	var t = 0f;
	var dt = 1f / fps;
	while ( ring.Angle != to && t < 60 ) { ring.Step( to, speed, dt ); t += dt; Check( MathF.Abs( ring.Velocity ) <= speed + 0.01f, "ring speed limit" ); }
	Check( ring.Angle == to, $"ring rests on its goal {from}->{to}" );
	Check( t <= CapGateRing.Seconds( from, to, speed ) + CapGateRing.UniverseStopDelay, $"ring at rest as its symbol lights {from}->{to}" );
	Check( MathF.Abs( t - CapGateRing.Seconds( from, to, speed ) ) < CapGateRing.StopDelay * 0.7f, $"ring on time {from}->{to}: {t} for {CapGateRing.Seconds( from, to, speed )}" );
}
{
	// Told to stop at full speed, it coasts forward and never turns back
	var ring = new CapRingMotion();
	for ( var i = 0; i < 120; i++ ) ring.Step( 1000, 30, 1f / 60 );
	var goal = CapGateRing.Coast( ring.Angle, ring.Velocity, 30 );
	var last = ring.Angle;
	for ( var i = 0; i < 120; i++ ) { ring.Step( goal, 30, 1f / 60 ); Check( ring.Angle >= last - 0.001f, "coasting ring doesn't turn back" ); last = ring.Angle; }
	Check( !ring.Moving && ring.Angle == goal, "coasting ring stops" );
}

// The light of the Atlantis gate (stargate_atlantis/modules/dialling.lua): CAP's steps, times and chevrons
foreach ( var count in new[] { 7, 8, 9 } )
{
	Check( Enumerable.Range( 1, count ).Select( o => CapGlyphRing.Chevron( o, count, false ) ).SequenceEqual( new[] { 1, 2, 3, 4, 5, 6 }.Concat( count == 7 ? new[] { 7 } : count == 8 ? new[] { 8, 7 } : new[] { 8, 9, 7 } ) ), $"outgoing chevrons of {count}" );
	Check( Enumerable.Range( 1, count ).Select( o => CapGlyphRing.Chevron( o, count, true ) ).SequenceEqual( new[] { 1, 2, 3 }.Concat( count == 7 ? new int[0] : count == 8 ? new[] { 8 } : new[] { 8, 9 } ).Concat( new[] { 4, 5, 6, 7 } ) ), $"incoming chevrons of {count}" );
	Check( Enumerable.Range( 1, count ).All( o => CapGlyphRing.IncomingOrder( CapGlyphRing.Chevron( o, count, true ), count ) == o ), $"incoming order of {count}" );
	foreach ( var run in new[] { CapGlyphRun.Slow, CapGlyphRun.Quick, CapGlyphRun.Fast, CapGlyphRun.Incoming } )
	{
		var time = 0f;
		var places = new List<int>();
		for ( var o = 1; o <= count; o++ )
		{
			var until = CapGlyphRing.Until( run, o, count );
			for ( var t = 0f; t < until - 0.001f; t += 0.005f )
			{
				var p = CapGlyphRing.Light( run, o, count, t );
				Check( p is >= 0 and <= 36, "a place on the ring" );
				if ( p != 0 && (places.Count == 0 || places[^1] != p) ) places.Add( p );
			}
			time += until;
		}
		var rest = CapGlyphRing.Total( run, count ) - time;
		Check( rest is > -0.02f and < 1.7f, $"{run} dial of {count} is over in time: {time} of {CapGlyphRing.Total( run, count )}" );
		Check( places[^1] == 36, $"{run} dial of {count} ends at the top" );
		// (a DHD's dial has no time to: there the light starts anew near each chevron)
		if ( run != CapGlyphRun.Fast ) Check( places.Zip( places.Skip( 1 ) ).All( s => Math.Abs( s.First - s.Second ) is 1 or 35 ), $"{run} light of {count} goes from glyph to glyph" );
		if ( run == CapGlyphRun.Incoming ) Check( places.SequenceEqual( Enumerable.Range( 1, 36 ) ), $"a call of {count} fills the ring" );
	}
}
Check( CapGlyphRing.Light( CapGlyphRun.Slow, 1, 7, 0f ) == 35 && CapGlyphRing.Light( CapGlyphRun.Slow, 2, 7, 0.51f ) == 5 && CapGlyphRing.Light( CapGlyphRun.Fast, 1, 7, 0f ) == 27, "where the light sets off" );
Check( CapGlyphRing.Light( CapGlyphRun.Slow, 2, 7, 0.3f ) == 0 && CapGlyphRing.Light( CapGlyphRun.Slow, 8, 7, 1f ) == 0 && CapGlyphRing.Light( CapGlyphRun.Incoming, 8, 7, 0f ) == 36, "between chevrons, and at the end" );
Check( MathF.Abs( CapGlyphRing.Until( CapGlyphRun.Typed, 3, 9 ) - 0.8f ) < 0.001f && MathF.Abs( CapGlyphRing.Until( CapGlyphRun.TypedSlowly, 3, 9 ) - 1.92f ) < 0.001f, "typed symbols" );
Check( CapGlyphRing.LockedGlyphs( 0, 7 ) == 0 && CapGlyphRing.LockedGlyphs( 6, 7 ) == 7 && CapGlyphRing.LockedGlyphs( 7, 7 ) == 8 && CapGlyphRing.LockedGlyphs( 7, 9 ) == 9 && CapGlyphRing.LockedGlyphs( 8, 9 ) == 10
	&& CapGlyphRing.LockedGlyphs( 8, 8 ) == 11 && CapGlyphRing.LockedGlyphs( 9, 9 ) == 12, "lit glyphs of locked chevrons" );
Console.WriteLine( "GateRing: all checks passed" );

// Ring and transporter rules (cap/rings/RingRules.csx)
Check( CapRingRules.CleanAddress( "1a2-3 " ) == "123" && CapRingRules.CleanAddress( null ) == "", "ring address digits only" );
Check( CapRingRules.Height( 4, 0, false, false ) == 0 && CapRingRules.Height( 4, 3.0f, false, false ) == 100, "top ring rises first, to 100" );
Check( CapRingRules.Height( 0, 3.7f, false, false ) == 0 && CapRingRules.Height( 0, 4.7f, false, false ) == 20, "lowest ring rises last" );
for ( var k = 0; k < CapRingRules.RingCount; k++ )
{
	Check( CapRingRules.Height( k, CapRingRules.TeleportAt, false, true ) == CapRingRules.RaisedHeight( k, true ), $"ring {k} up before the teleport" );
	Check( CapRingRules.Height( k, CapRingRules.ReturnTime, true, false ) == 0, $"ring {k} home before usable" );
}
Check( CapRingRules.RaisedHeight( 0, ori: true ) == 40 && CapRingRules.CentreHeight( true ) == 75, "ori rings sit higher" );
Check( CapRingRules.Height( 0, CapRingRules.TeleportAt, false, false, 330 ) == 240 && CapRingRules.Height( 4, CapRingRules.TeleportAt, false, false, 330 ) == 320 && CapRingRules.CentreHeight( false, 330 ) == 280, "rings on a ceiling come down to the floor" );
Check( !CapRingRules.Moving( 4, 1.9f, false ) && CapRingRules.Moving( 4, 2.5f, false ) && !CapRingRules.Moving( 4, 3.1f, false ), "a ring moves for one second" );
Check( CapRingRules.TransporterReaches( "Pier", "", false, "Pier", "", false, true ), "named dial reaches a private booth" );
Check( !CapRingRules.TransporterReaches( "", "", false, "Pier", "", false, true ) && CapRingRules.TransporterReaches( "", "", false, "Pier", "", false, false ), "nearest skips private" );
Check( CapRingRules.TransporterReaches( "Pier", "A", false, "Pier", "B", false, false ), "groups reach each other by default" );
Check( !CapRingRules.TransporterReaches( "Pier", "A", true, "Pier", "B", false, false ) && !CapRingRules.TransporterReaches( "Pier", "A", false, "Pier", "B", true, false ), "local booths stay in their group" );
for ( var i = 0; i < 50; i++ )
{
	var a = CapRingRules.RandomAddress( new Random( i ) );
	Check( a.Length == 3 && a.Distinct().Count() == 3 && a.All( c => c is >= '1' and <= '5' ), "ring addresses can be typed on 5 keys" );
}
Console.WriteLine( "RingRules: all checks passed" );

// The riddle of Arthur's mantle and the secret address (cap/devices/misc/MantleRiddle.csx, CapStargateAddress.Secret)
for ( var i = 0; i < 200; i++ )
{
	var random = new Random( i );
	var riddle = new CapMantleRiddle();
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
for ( var step = 0; step <= 8; step++ ) Check( CapMantleRiddle.Lines( step, "X" ).Count is >= 6 and <= 8, $"mantle page {step}" );
for ( var i = 0; i < CapStargateAddress.Secret.Length; i++ )
{
	Check( CapStargateAddress.IsSecretSoFar( CapStargateAddress.Secret[..i], CapStargateAddress.Secret[i] ), $"secret symbol {i}" );
	Check( CapGateRing.AngleOf( CapStargateAddress.Secret[i], false, true ) >= 0 && CapGateRing.Glyph( CapStargateAddress.Secret[i] ) >= 0, $"secret symbol {i} is on the ring" );
}
Check( !CapStargateAddress.IsSecretSoFar( "H5C", 'W' ) && !CapStargateAddress.IsSecretSoFar( CapStargateAddress.Secret, '#' ), "not the secret address" );
Check( CapStargateAddress.Complete( CapStargateAddress.Secret ) != CapStargateAddress.Secret, "it can't be typed" );
Console.WriteLine( "MantleRiddle: all checks passed" );
