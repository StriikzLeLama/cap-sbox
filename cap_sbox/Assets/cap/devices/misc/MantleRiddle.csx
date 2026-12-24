// Engine-free: the riddle of Arthur's mantle (reference/cap_lua/lua/entities/arthur_mantle/: TriggerInput "Secret Code" in
// init.lua, the pages in cl_data.lua, by AlexALX). Say the code the mantle shows, then the result of its sum, then the
// phrase it asks for: six pages then tell how to dial CAP's secret address (CapStargateAddress.Secret).

/// <summary>Where someone is with the riddle, and what the mantle says.</summary>
public sealed class CapMantleRiddle
{
	/// <summary>0 to 2: the riddle. 3 to 8: the six pages it gives away.</summary>
	public int Step { get; private set; }
	/// <summary>The code, the sum or the phrase it shows.</summary>
	public string Phase { get; private set; } = "";

	string _code = "", _first = "";
	bool _solved;

	const string Letters = "1234567890ABCDEGHIJKLMNOPQRSTVWXYZ";

	/// <summary>Someone says <paramref name="said"/>. Anything it doesn't expect starts the riddle again.</summary>
	public void Say( string said, Random random )
	{
		said = (said ?? "").Trim().ToUpperInvariant();
		if ( _solved )
		{
			var page = said.StartsWith( "PAGE" ) && int.TryParse( said[4..], out var n ) ? n : 0;
			if ( page is >= 1 and <= 6 ) { Step = page + 2; return; }
		}
		else if ( _code != "" && said == _code )
		{
			Next( random );
			return;
		}

		_code = Distinct( Letters, random.Next( 8, 15 ), random );
		_first = "";
		_solved = false;
		Phase = _code;
		Step = 0;
	}

	void Next( Random random )
	{
		Step++;
		if ( Step == 1 )
		{
			long a = Number( random ), b = Number( random );
			var act = "+-*"[random.Next( 3 )];
			_first = _code;
			_code = $"{(act == '+' ? a + b : act == '-' ? a - b : a * b)}";
			Phase = $"{a}{act}{b}=?";
		}
		else if ( Step == 2 )
		{
			var word = Distinct( Letters, random.Next( 8, 15 ), random );
			var act = "+-*"[random.Next( 3 )];
			Phase = act == '+' ? $"{word} + RESULT + OLDCODE" : act == '-' ? $"OLDCODE - RESULT - {word}" : $"OLDCODE * RESULT * {word} * OLDCODE";
			_code = Phase.Replace( "RESULT", _code ).Replace( "OLDCODE", _first );
		}
		else
		{
			_code = Phase = "";
			_solved = true;
		}
	}

	static string Distinct( string from, int count, Random random ) => new( from.OrderBy( _ => random.Next() ).Take( count ).ToArray() );

	static int Number( Random random ) => int.Parse( Distinct( "1234567890", random.Next( 2, 5 ), random ) );

	/// <summary>In front of a line that is drawn with the gates' symbols.</summary>
	public const char Drawn = '~';

	/// <summary>What stands on the mantle, line by line.</summary>
	public static List<string> Lines( int step, string phase )
	{
		if ( step <= 0 )
		{
			var lines = new List<string> { "This is Arthurs Mantle, it was created", "by Merlin, also known as Merudi", "and by Madman07. Use this device to hide" };
			if ( string.IsNullOrEmpty( phase ) ) lines.Add( "yourself from ancients. Take and remember" );
			else { lines.Add( "yourself from ancients. Secret code" ); lines.Add( $"is {phase} Take and remember" ); }
			lines.Add( "this gate address:" );
			lines.Add( Drawn + "ASCEND#" );
			return lines;
		}
		return Pages[Math.Min( step, Pages.Length ) - 1].Select( line => line.Replace( "{0}", phase ) ).ToList();
	}

	static readonly string[][] Pages =
	{
		new[] { "You have entered the correct code!", "Next you will need to calculate.", "But before you start, please,", "remember the secret code which", "you've entered earlier.", "{0}", "The number should be entered as a string" },
		new[] { "Correct!", "But this is not the end just yet!", "You will need enter a", "string in the next format:", "{0}", "including spaces!" },
		new[] { "You've completed all the conditions.", "Now the secret will be revealed.", "In the Stargate Carter Addon Pack", "There is a secret Stargate address,", "Which you can dial and experience the secret.", "Say page2 to show the next page" },
		new[] { "Dialling this address will lead you to", "another dimensions. There are", "up to ten different dimensions.", "You can dial it with the following address:", Drawn + CapStargateAddress.Secret, "But it is not as easy as normally dialling a gate.", "Say page1 to go back one page.", "Say page3 to show the next page." },
		new[] { "How to dial this address", "Instruction:", "1 You require a gate whose ring turns!", "2 The Stargate should NOT be a local gate!", "3 You require to dial this address by hand, symbol by symbol.", "4 You require to set the point of origin to Earth manually.", "Say page2 to go back one page.", "Say page4 to show the next page." },
		new[] { "5 You can not dial this address any other way!", "These are all the steps you need to perform the dial.", "Best of luck successfully dialling the address.", "Thank you for translating this ancient text.", "If you still can not get a connection, then proceed to the next page.", "Say page3 to go back one page.", "Say page5 to show the next page." },
		new[] { "Open the By hand tab of the gate's dial menu,", "turn the ring, stop it on a symbol and encode it.", "Slow the ring down in its options if it is too fast.", "Watch the symbols that are on the ring.", "You should understand what the missing symbols are.", "One of the point of origins is not the usual number sign!", "Say page4 to go back one page.", "Say page6 to show the next page." },
		new[] { "Still having problems? Wires do it too:", "Rotate Ring, then Chevron Encode under each symbol.", "The last symbol opens the gate by itself.", "That's everything and I hope you", "enjoyed translating this text!", "(C) 2014 by AlexALX", "Say page5 to go back one page.", "Say page1 to go to the first page." },
	};
}
