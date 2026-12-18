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
