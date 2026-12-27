// What the SGC computer's screens draw on. CAP draws them with Garry's Mod's surface library on a 512 x 384 screen
// (reference/cap_lua/lua/entities/sgc_monitor/cl_init.lua); the calls here take the same numbers.
// A script can't pass s&box's Painter to a method, so a screen notes down what it wants and Paint does it all in one go.

using Sandbox.UI;

public enum CapSgcOpKind { Rect, Line, Image, Text, Glyph, Fade, Push, Pop, Clip, Unclip }

/// <summary>One thing to draw. They are used again for each picture.</summary>
public sealed class CapSgcOp
{
	public CapSgcOpKind Kind;
	public float X, Y, W, H, Angle;
	public Color Tint, Other;
	public string Text;
	public Texture Texture;
	public TextFlag Align;
}

/// <summary>A picture of 512 x 384 units, twice as fine in pixels.</summary>
public sealed class CapSgcCanvas
{
	public const float Width = 512f, Height = 384f, Fineness = 2f;
	/// <summary>GMod's font sizes are the height of a line, s&box's the height of the letters' square.</summary>
	const float FontScale = 0.87f;

	readonly List<CapSgcOp> _ops = new();
	int _count;

	public Texture Target { get; private set; }
	/// <summary>Of everything drawn from now on (surface.SetAlphaMultiplier).</summary>
	public float Alpha { get; set; } = 1f;

	public void Start()
	{
		_count = 0;
		Alpha = 1f;
	}

	public CapSgcOp Next( CapSgcOpKind kind, float x, float y, float w, float h, Color tint )
	{
		if ( _count == _ops.Count ) _ops.Add( new CapSgcOp() );
		var op = _ops[_count++];
		op.Kind = kind;
		op.X = x;
		op.Y = y;
		op.W = w;
		op.H = h;
		op.Tint = tint.WithAlpha( tint.a * Alpha );
		return op;
	}

	public void Rect( float x, float y, float w, float h, Color tint )
	{
		// GMod draws rectangles of negative size, s&box doesn't
		if ( w < 0f ) { x += w; w = -w; }
		if ( h < 0f ) { y += h; h = -h; }
		if ( w > 0f && h > 0f ) Next( CapSgcOpKind.Rect, x, y, w, h, tint );
	}

	/// <summary>draw.OutlinedBox</summary>
	public void Box( float x, float y, float w, float h, float thickness, Color tint )
	{
		Rect( x, y, w, thickness, tint );
		Rect( x, y + h - thickness, w, thickness, tint );
		Rect( x, y + thickness, thickness, h - thickness * 2f, tint );
		Rect( x + w - thickness, y + thickness, thickness, h - thickness * 2f, tint );
	}

	public void Line( float x1, float y1, float x2, float y2, float width, Color tint ) =>
		Next( CapSgcOpKind.Line, x1, y1, x2, y2, tint ).Angle = width;

	/// <summary>surface.DrawTexturedRectRotated: around its middle, anticlockwise.</summary>
	public void Image( string name, float x, float y, float w, float h, float angle, Color tint )
	{
		if ( w <= 0f || h <= 0f ) return;
		var op = Next( CapSgcOpKind.Image, x, y, w, h, tint );
		op.Angle = angle;
		op.Texture = Texture.Load( "materials/glebqip/" + name + ".png" );
	}

	/// <summary>A picture that fills a rectangle.</summary>
	public void Picture( Texture picture, float x, float y, float w, float h, Color tint )
	{
		var op = Next( CapSgcOpKind.Image, x + w * 0.5f, y + h * 0.5f, w, h, tint );
		op.Angle = 0f;
		op.Texture = picture;
	}

	/// <summary>draw.SimpleText: <paramref name="across"/> 0 starts at x, 1 is centred on it, 2 ends there; <paramref name="down"/>
	/// 0 hangs from y, 1 is centred on it, 2 stands on it.</summary>
	public void Text( string text, float size, float x, float y, Color tint, int across = 0, int down = 1 )
	{
		if ( string.IsNullOrEmpty( text ) ) return;
		var left = across == 0 ? x : across == 1 ? x - 1000f : x - 2000f;
		var top = down == 0 ? y : down == 1 ? y - 100f : y - 200f;
		var op = Next( CapSgcOpKind.Text, left, top, 2000f, 200f, tint );
		op.Text = text;
		op.Angle = size * FontScale;
		op.Align = across == 0 ? down == 0 ? TextFlag.LeftTop : down == 1 ? TextFlag.LeftCenter : TextFlag.LeftBottom
			: across == 1 ? down == 0 ? TextFlag.CenterTop : down == 1 ? TextFlag.Center : TextFlag.CenterBottom
			: down == 0 ? TextFlag.RightTop : down == 1 ? TextFlag.RightCenter : TextFlag.RightBottom;
	}

	/// <summary>One symbol of the Milky Way ring, centred. CAP writes them with a font of glyphs.</summary>
	public void Glyph( char symbol, float size, float x, float y, Color tint )
	{
		var cell = CapGateRing.Glyph( symbol );
		if ( cell < 0 ) return;
		Next( CapSgcOpKind.Glyph, x - size * 0.5f, y - size * 0.5f, size, size, tint ).Angle = cell;
	}

	/// <summary>From one colour at the top to another at the bottom, or from left to right.</summary>
	public void Fade( float x, float y, float w, float h, Color from, Color to, bool across = false )
	{
		if ( w <= 0f || h <= 0f ) return;
		var op = Next( CapSgcOpKind.Fade, x, y, w, h, from );
		op.Other = to.WithAlpha( to.a * Alpha );
		op.Angle = across ? 1f : 0f;
	}

	/// <summary>
	/// GMod's gradient_down, solid at the bottom, seen through a slot: of a bar <paramref name="full"/> high whose top is at
	/// <paramref name="y"/>, only the part from <paramref name="top"/> to <paramref name="bottom"/>.
	/// </summary>
	public void Slot( float x, float y, float w, float full, float top, float bottom, Color tint )
	{
		top = MathF.Max( top, y );
		bottom = MathF.Min( bottom, y + full );
		if ( bottom <= top ) return;
		Fade( x, top, w, bottom - top, tint.WithAlpha( tint.a * (top - y) / full ), tint.WithAlpha( tint.a * (bottom - y) / full ) );
	}

	/// <summary>From here to <see cref="Pop"/>, 0,0 is at that place and everything is that much bigger. No <see cref="Clip"/> in between.</summary>
	public void Push( float x, float y, float scale ) => Next( CapSgcOpKind.Push, x, y, MathF.Max( scale, 0.001f ), 0f, Color.White );
	public void Pop( float x, float y, float scale ) => Next( CapSgcOpKind.Pop, x, y, MathF.Max( scale, 0.001f ), 0f, Color.White );

	/// <summary>render.SetScissorRect: only what falls in that rectangle, until the next one or <see cref="Unclip"/>.</summary>
	public void Clip( float x1, float y1, float x2, float y2 ) =>
		Next( CapSgcOpKind.Clip, x1, y1, MathF.Max( x2 - x1, 0.01f ), MathF.Max( y2 - y1, 0.01f ), Color.White );
	public void Unclip() => Next( CapSgcOpKind.Unclip, 0f, 0f, 0f, 0f, Color.White );

	/// <summary>Puts everything noted down on the picture. A clip can only be left by starting the painter again.</summary>
	public void Paint()
	{
		Target ??= Texture.CreateRenderTarget( "sgc screen", ImageFormat.RGBA8888, new Vector2( Width, Height ) * Fineness );
		var glyphs = Texture.Load( "materials/cap/glyphs_sg1.png" );
		var i = 0;
		var first = true;
		while ( first || i < _count )
		{
			using ( var p = Painter.Begin( Target ) )
			{
				if ( first ) p.Clear( Color.Black );
				first = false;
				p.Scale( Fineness );
				var clipped = false;
				while ( i < _count )
				{
					var o = _ops[i];
					if ( o.Kind == CapSgcOpKind.Clip && clipped ) break;
					i++;
					if ( o.Kind == CapSgcOpKind.Unclip ) break;
					if ( o.Kind == CapSgcOpKind.Clip )
					{
						clipped = true;
						p.Clip( new Rect( o.X, o.Y, o.W, o.H ) );
					}
					else if ( o.Kind == CapSgcOpKind.Rect )
					{
						p.Fill = o.Tint;
						p.Rect( new Rect( o.X, o.Y, o.W, o.H ) );
					}
					else if ( o.Kind == CapSgcOpKind.Line )
					{
						p.Stroke = new Stroke( o.Tint, o.Angle );
						p.Line( new Vector2( o.X, o.Y ), new Vector2( o.W, o.H ) );
					}
					else if ( o.Kind == CapSgcOpKind.Image )
					{
						p.Translate( o.X, o.Y );
						p.Rotate( -o.Angle );
						p.Texture( o.Texture, new Rect( -o.W * 0.5f, -o.H * 0.5f, o.W, o.H ), o.Tint );
						p.Rotate( o.Angle );
						p.Translate( -o.X, -o.Y );
					}
					else if ( o.Kind == CapSgcOpKind.Text )
					{
						p.TextStyle = new TextStyle( "Arial", o.Angle, o.Tint ).WithWeight( 800 ).WithAlignment( o.Align );
						p.Text( o.Text, new Rect( o.X, o.Y, o.W, o.H ) );
					}
					else if ( o.Kind == CapSgcOpKind.Glyph )
					{
						var cell = (int)o.Angle;
						p.Fill = Fill.Image( glyphs, o.Tint, width: o.W * 8f, height: o.H * 5f, offsetX: -o.W * (cell % 8), offsetY: -o.H * (cell / 8) );
						p.Rect( new Rect( o.X, o.Y, o.W, o.H ) );
					}
					else if ( o.Kind == CapSgcOpKind.Fade )
					{
						p.Fill = Fill.LinearGradient( new Vector2( o.X, o.Y ), o.Angle > 0f ? new Vector2( o.X + o.W, o.Y ) : new Vector2( o.X, o.Y + o.H ), o.Tint, o.Other );
						p.Rect( new Rect( o.X, o.Y, o.W, o.H ) );
					}
					else if ( o.Kind == CapSgcOpKind.Push )
					{
						p.Translate( o.X, o.Y );
						p.Scale( o.W );
					}
					else if ( o.Kind == CapSgcOpKind.Pop )
					{
						p.Scale( 1f / o.W );
						p.Translate( -o.X, -o.Y );
					}
				}
			}
		}
	}

	public void Dispose()
	{
		Target?.Dispose();
		Target = null;
	}

	/// <summary>As much of a text as fits in a width (TextEllipsis). Bold Arial is about 0.6 of its size wide.</summary>
	public static string Cut( string text, float width, float size )
	{
		var most = Math.Max( (int)(width / (size * FontScale * 0.6f)), 2 );
		return text.Length <= most ? text : text.Substring( 0, most - 1 ) + "...";
	}
}

/// <summary>Shows a picture on a <see cref="Sandbox.WorldPanel"/>.</summary>
[Hide]
public sealed class CapSgcDisplay : PanelComponent
{
	public Texture Picture { get; set; }

	/// <summary>A local child that shows what is drawn on <paramref name="canvas"/>, <paramref name="width"/> wide.</summary>
	public static GameObject Hang( GameObject parent, Vector3 at, float width, CapSgcCanvas canvas )
	{
		var glass = new GameObject( parent, true, "glass" ) { NetworkMode = NetworkMode.Never, Flags = GameObjectFlags.NotSaved, LocalPosition = at, LocalScale = width / 51.2f };
		glass.Components.Create<Sandbox.WorldPanel>().PanelSize = new Vector2( CapSgcCanvas.Width, CapSgcCanvas.Height ) * CapSgcCanvas.Fineness;
		canvas.Start();
		canvas.Paint();
		glass.Components.Create<CapSgcDisplay>().Picture = canvas.Target;
		return glass;
	}

	protected override void OnTreeFirstBuilt()
	{
		base.OnTreeFirstBuilt();
		var glass = Panel.AddChild( new Panel() );
		glass.Style.Width = Length.Percent( 100 );
		glass.Style.Height = Length.Percent( 100 );
		glass.Style.SetBackgroundImage( Picture );
	}
}
