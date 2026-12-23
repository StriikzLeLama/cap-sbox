// cap_flipbook: a lit surface whose picture moves, for the few of CAP's materials with an "AnimatedTexture" proxy: the
// frames come from one sheet (tools/assets/flipbook.py), one after the other. Where the mask is white it gives its own
// light, as Source's $selfillum.
import sbox.surface.v1;

[DepthWrite, Features( FeatureSet.Common ), VertexLayout( VertexLayout.Common )]
public struct CapFlipbook : ISurface
{
	[Sampler( Filter.Trilinear, Address.Clamp )] SamplerState SheetFiltering;
	[Sampler( Filter.Trilinear, Address.Wrap )] SamplerState LightFiltering;

	[Group( "Material", 10 ), TextureAttribute( "RepresentativeTexture" ), Srgb, Input( Inputs.Sheet, "Material", 10, 10 ), InputSpace( Inputs.Sheet, ColorSpace.Srgb ), Suffix( Inputs.Sheet, "_color" ), InputDefault( Inputs.Sheet, 0.5, 0.5, 0.5 ), Pack( TextureFormat.BC7 ), Channel( Mask.RGB, Inputs.Sheet )] Texture2D Sheet;
	[Input( Inputs.Light, "Material", 10, 20 ), InputSpace( Inputs.Light, ColorSpace.Linear ), Suffix( Inputs.Light, "_mask" ), InputDefault( Inputs.Light, 1.0 ), Pack( TextureFormat.ATI1N ), Channel( Mask.R, Inputs.Light )] Texture2D Light;

	[Group( "Flipbook", 20, 10 ), Range( 1, 16 )] float2 Cells = float2( 4, 3 );
	[Group( "Flipbook", 20, 20 ), Range( 1, 256 )] float Frames = 11;
	[Group( "Flipbook", 20, 30 ), Range( 0, 60 )] float Rate = 6;
	[Group( "Flipbook", 20, 40 ), Range( 0, 1 )] float Rough = 0.6;

	public void Evaluate( SurfaceInput i, inout SurfaceOutput o )
	{
		float frame = floor( fmod( i.Time * Rate, Frames ) );
		// kept off the edge of its cell, where the next frame would show
		float2 uv = clamp( frac( i.Uv ), 0.004, 0.996 );
		uv = ( float2( fmod( frame, Cells.x ), floor( frame / Cells.x ) ) + uv ) / Cells;
		float3 colour = i.SampleGrad( Sheet, uv, i.UvDdx / Cells, i.UvDdy / Cells, SheetFiltering ).rgb * i.VertexTint.rgb;
		float light = i.Sample( Light, i.Uv, LightFiltering ).r;
		o.Albedo = colour * ( 1.0 - light );
		o.Emission = colour * light;
		o.Roughness = Rough;
	}
}
