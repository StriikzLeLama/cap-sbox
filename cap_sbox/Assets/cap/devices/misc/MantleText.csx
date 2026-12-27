using Sandbox.UI;

/// <summary>What stands on Arthur's mantle, glowing in the air on both sides (arthur_mantle/cl_init.lua). Local.</summary>
[Hide]
public sealed class CapMantleText : Component
{
	readonly List<CapMantlePage> _pages = new();

	protected override void OnStart()
	{
		for ( var side = 0; side < 2; side++ )
		{
			var go = new GameObject( GameObject, true, "side" ) { NetworkMode = NetworkMode.Never, Flags = GameObjectFlags.NotSaved, LocalRotation = Rotation.FromYaw( side * 180f ) };
			go.Components.Create<Sandbox.WorldPanel>().PanelSize = new Vector2( 2600f, 1000f );
			_pages.Add( go.Components.Create<CapMantlePage>() );
		}
	}

	public void Show( int step, string phase )
	{
		var camera = Scene.Camera;
		foreach ( var page in _pages )
		{
			// The other side would show through, the wrong way round
			page.GameObject.Enabled = !camera.IsValid() || Vector3.Dot( camera.WorldPosition - page.WorldPosition, page.WorldRotation.Forward ) > 0f;
			if ( page.GameObject.Enabled ) page.Show( step, phase );
		}
	}
}

/// <summary>One side of <see cref="CapMantleText"/>.</summary>
[Hide]
public sealed class CapMantlePage : PanelComponent
{
	int _step = -1;
	string _phase;
	readonly List<Panel> _glyphs = new();

	protected override void OnTreeFirstBuilt()
	{
		base.OnTreeFirstBuilt();
		Panel.StyleSheet.Parse( @"
			.mantle { width: 100%; height: 100%; flex-direction: column; justify-content: center; align-items: center; pointer-events: none; }
			.line { font-size: 36px; height: 50px; flex-shrink: 0; white-space: nowrap; }
			.drawn { flex-direction: row; height: 55px; flex-shrink: 0; }
			.cell { flex-shrink: 0; width: 50px; height: 50px; position: relative; overflow: hidden; }
			.sheet { position: absolute; width: 400px; height: 250px; background-size: 100% 100%; background-repeat: no-repeat; }" );
		Panel.AddClass( "mantle" );
		_step = -1;
	}

	public void Show( int step, string phase )
	{
		if ( Panel is null ) return;
		if ( step != _step || phase != _phase ) Write( step, phase );
		// It flickers like embers
		var glow = new Color( Game.Random.Float( 0.78f, 1f ), Game.Random.Float( 0.2f, 0.3f ), Game.Random.Float( 0.1f, 0.2f ), Game.Random.Float( 0.6f, 0.8f ) );
		Panel.Style.FontColor = glow;
		foreach ( var sheet in _glyphs ) sheet.Style.BackgroundTint = glow;
	}

	void Write( int step, string phase )
	{
		_step = step;
		_phase = phase;
		_glyphs.Clear();
		Panel.DeleteChildren( true );
		foreach ( var line in CapMantleRiddle.Lines( step, phase ) )
		{
			if ( !line.StartsWith( CapMantleRiddle.Drawn ) ) { Panel.AddChild( new Label( line ) { Classes = "line" } ); continue; }
			var row = Panel.AddChild( new Panel { Classes = "drawn" } );
			foreach ( var symbol in line.Skip( 1 ) )
			{
				var cell = CapGateRing.Glyph( symbol );
				var sheet = row.AddChild( new Panel { Classes = "cell" } ).AddChild( new Panel { Classes = "sheet" } );
				sheet.Style.SetBackgroundImage( Texture.Load( "materials/cap/glyphs_sg1.png" ) );
				sheet.Style.Left = Length.Pixels( -(cell % 8) * 50 );
				sheet.Style.Top = Length.Pixels( -(cell / 8) * 50 );
				_glyphs.Add( sheet );
			}
		}
	}
}
