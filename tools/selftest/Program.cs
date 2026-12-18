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

Console.WriteLine( "StargateAddress: all checks passed" );
