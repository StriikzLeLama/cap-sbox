// cap_ripple: a ring of bent air (CAP's refract_ring): what lies behind is seen shifted along the ring, nothing is lit or
// tinted. "Amount" is how much it bends (CapFxRipple in cap/weapons/CapWeapon.csx). On a flat square, UV 0 to 1.
import sbox.surface.v1;

[Translucent, Features( FeatureSet.Common ), VertexLayout( VertexLayout.Common ),
	ShaderFlag( "translucent" ), ShaderFlag( "bWantsFBCopyTexture" )]
public struct CapRippleSurface : ISurface
{
	[Engine( EngineResource.FrameBufferCopy )] Texture2D Behind;
	[Sampler( Filter.Bilinear, Address.Mirror )] SamplerState Mirror;
	[Group( "Translucent" ), Feature, Blend( BlendMode.Alpha )] bool UseTranslucent;
	[Attribute( "Amount" )] float g_flAmount = 0.1;

	public void Evaluate( SurfaceInput i, inout SurfaceOutput o )
	{
		float r = length( i.Uv.xy - 0.5 ) * 2.0;
		// A swell from 0.4 to 1 out, highest at 0.7: its slope bends the light one way inside and the other way outside
		float x = saturate( ( r - 0.4 ) / 0.6 );
		float slope = sin( x * 6.2831853 ) * sin( x * 3.1415927 );
		float2 way = float2( ddx( r ), ddy( r ) );
		way /= max( length( way ), 0.00001 );
		float2 uv = i.ScreenUv + way * slope * g_flAmount * 0.35 * float2( 0.6, 1.0 );
		o.Unlit = true;
		o.Emission = Behind.SampleLevel( Mirror, uv * i.FrameBufferUvScale, 0 ).rgb;
		o.Opacity = smoothstep( 0.0, 0.08, x ) * ( 1.0 - smoothstep( 0.92, 1.0, x ) );
	}

	public float4 Composite( float4 shaded, SurfaceOutput m, SurfaceInput i )
	{
		return float4( m.Emission, m.Opacity );
	}
}
