// cap_horizon: a stargate's event horizon, a surface, unlit as CAP's. The water comes from a sheet of frames
// (tools/assets/flipbook.py) that melt into each other. What happens to it comes from its renderer's attributes
// (HorizonSurface in cap/stargate/Horizon.csx): it forms and collapses through a second sheet that holds only shapes,
// glows as it settles, goes grey when it is unstable, ripples where something went through, and is half seen through
// from behind.
import sbox.surface.v1;

[DepthWrite, Translucent, Features( FeatureSet.Common ), VertexLayout( VertexLayout.Common ), ShaderFlag( "translucent" )]
public struct CapHorizon : ISurface
{
	[Sampler( Filter.Trilinear, Address.Clamp )] SamplerState SheetFiltering;
	[Sampler( Filter.Trilinear, Address.Wrap )] SamplerState GlowFiltering;

	[Group( "Material", 10 ), TextureAttribute( "RepresentativeTexture" ), Srgb, Input( Inputs.Sheet, "Material", 10, 10 ), InputSpace( Inputs.Sheet, ColorSpace.Srgb ), Suffix( Inputs.Sheet, "_color" ), InputDefault( Inputs.Sheet, 0.1, 0.2, 0.6 ), Pack( TextureFormat.BC7 ), Channel( Mask.RGB, Inputs.Sheet )] Texture2D Sheet;
	[Input( Inputs.Shape, "Material", 10, 20 ), InputSpace( Inputs.Shape, ColorSpace.Linear ), Suffix( Inputs.Shape, "_mask" ), InputDefault( Inputs.Shape, 1.0 ), Pack( TextureFormat.ATI1N ), Channel( Mask.R, Inputs.Shape )] Texture2D Shape;
	[Srgb, Input( Inputs.Glow, "Material", 10, 30 ), InputSpace( Inputs.Glow, ColorSpace.Srgb ), Suffix( Inputs.Glow, "_color" ), InputDefault( Inputs.Glow, 1.0, 1.0, 1.0 ), Pack( TextureFormat.BC7 ), Channel( Mask.RGB, Inputs.Glow )] Texture2D Glow;

	[Group( "Translucent" ), Feature, Blend( BlendMode.Alpha )] bool UseTranslucent; // without it, it is drawn opaque

	[Group( "Flipbook", 20, 10 ), Range( 1, 16 )] float2 Cells = float2( 7, 7 );
	[Group( "Flipbook", 20, 20 ), Range( 1, 256 )] float Frames = 46;
	[Group( "Flipbook", 20, 30 ), Range( 0, 60 )] float Rate = 15;
	[Group( "Flipbook", 20, 40 ), Range( 0, 4 )] float Brightness = 1;

	// Its state
	[Attribute( "Forming" )] float g_flForming = 0.0;      // frame of the shapes: 0 whole, 17 gone
	[Attribute( "Turned" )] float g_flTurned = 0.0;        // radians the shapes are turned by
	[Attribute( "White" )] float g_flWhite = 0.0;          // nothing but light yet
	[Attribute( "Glowing" )] float g_flGlowing = 0.0;
	[Attribute( "Unstable" )] float g_flUnstable = 0.0;
	[Attribute( "Recolour" )] float g_flRecolour = 0.0;    // 1: the tint is the horizon's colour, not a filter over it
	[Attribute( "Facing" )] float3 g_vFacing = float3( 0, 0, 0 );
	[Attribute( "Ripple0" )] float4 g_vRipple0 = float4( 0, 0, 0, 0 ); // world position, and seconds since (0: none)
	[Attribute( "Ripple1" )] float4 g_vRipple1 = float4( 0, 0, 0, 0 );
	[Attribute( "Ripple2" )] float4 g_vRipple2 = float4( 0, 0, 0, 0 );
	[Attribute( "RippleSize" )] float g_flRippleSize = 60.0;

	/// The uv of a frame's texel, kept half a texel away from its neighbours
	static float2 Cell( float2 uv, float frame, float2 cells )
	{
		uv = clamp( uv, 0.004, 0.996 );
		return ( float2( fmod( frame, cells.x ), floor( frame / cells.x ) ) + uv ) / cells;
	}

	float3 Water( SurfaceInput i, float2 uv )
	{
		float at = fmod( i.Time * Rate, Frames );
		float frame = floor( at );
		float2 ddx = i.UvDdx / Cells;
		float2 ddy = i.UvDdy / Cells;
		float3 now = i.SampleGrad( Sheet, Cell( uv, frame, Cells ), ddx, ddy, SheetFiltering ).rgb;
		float3 next = i.SampleGrad( Sheet, Cell( uv, fmod( frame + 1, Frames ), Cells ), ddx, ddy, SheetFiltering ).rgb;
		return lerp( now, next, at - frame );
	}

	/// How the water leans at this pixel, from a ring that widens from where something went through
	float2 Ripple( SurfaceInput i, float4 ripple, inout float crest )
	{
		if ( ripple.w <= 0 || ripple.w >= 1.6 ) return 0;
		float3 away = i.Position - ripple.xyz;
		float from = length( away );
		float front = g_flRippleSize * ( 0.25 + 2.2 * ripple.w );
		float width = g_flRippleSize * ( 0.22 + 0.25 * ripple.w );
		float x = ( from - front ) / width;
		float wave = sin( x * 6.2832 ) * exp( -x * x ) * pow( 1.0 - ripple.w / 1.6, 1.5 );
		crest += wave;
		float3 along = away / max( from, 1.0 );
		return float2( dot( along, i.TangentU ), -dot( along, i.TangentV ) ) * wave * 0.045;
	}

	float Coverage( SurfaceInput i )
	{
		if ( g_flForming <= 0 ) return 1;
		float s, c;
		sincos( g_flTurned, s, c );
		float2 p = frac( i.Uv ) - 0.5; // Orlin's gate has it from 1 to 2
		float2 uv = float2( p.x * c - p.y * s, p.x * s + p.y * c ) + 0.5;
		float frame = min( floor( g_flForming ), 17 );
		float now = i.SampleLevel( Shape, Cell( uv, frame, float2( 5, 4 ) ), 0, SheetFiltering ).r;
		float next = frame >= 17 ? 0 : i.SampleLevel( Shape, Cell( uv, frame + 1, float2( 5, 4 ) ), 0, SheetFiltering ).r;
		return smoothstep( 0.25, 0.75, lerp( now, next, saturate( g_flForming - frame ) ) );
	}

	public void Evaluate( SurfaceInput i, inout SurfaceOutput o )
	{
		o.Unlit = true;
		bool behind = dot( i.Camera - i.Position, g_vFacing ) < 0;

		float crest = 0;
		float2 lean = Ripple( i, g_vRipple0, crest ) + Ripple( i, g_vRipple1, crest ) + Ripple( i, g_vRipple2, crest );
		float3 water = Water( i, frac( i.Uv ) + lean );
		water *= 1.0 + crest * 0.6;

		float grey = dot( water, float3( 0.3, 0.59, 0.11 ) );
		water = lerp( water, grey * 1.9, g_flUnstable );
		water = lerp( water * i.VertexTint.rgb, grey * 2.2 * i.VertexTint.rgb + grey * grey * 0.8, g_flRecolour );
		water *= Brightness;

		float3 glow = i.Sample( Glow, i.Uv + float2( 0, i.Time * 0.1 ), GlowFiltering ).rgb;
		water += glow * g_flGlowing;
		water = lerp( water, float3( 0.95, 1.0, 0.98 ) * 1.4, g_flWhite );

		o.Emission = water;
		o.Opacity = Coverage( i ) * i.VertexTint.a * ( behind && g_flWhite < 0.5 ? 0.6 : 1.0 );
		if ( o.Opacity < 0.01 ) discard; // the holes don't hide what is behind them
	}

	// As the texture is, whatever the light
	public float4 Composite( float4 shaded, SurfaceOutput m, SurfaceInput i )
	{
		return float4( m.Emission, m.Opacity );
	}
}
