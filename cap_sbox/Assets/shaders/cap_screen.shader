// cap_screen: a small screen, showing the picture its script draws ("Screen") as it is, whatever the light.
import sbox.surface.v1;

public struct CapScreen : ISurface
{
	[Sampler( Filter.Trilinear, Address.Clamp )] SamplerState ScreenFiltering;

	[Attribute( "Screen" )] Texture2D g_tScreen;

	public void Evaluate( SurfaceInput i, inout SurfaceOutput o )
	{
		o.Unlit = true;
	}

	public float4 Composite( float4 shaded, SurfaceOutput m, SurfaceInput i )
	{
		// from screen colours to the scene's: by eye, between what the scene brightens and what 2.2 darkens
		return float4( pow( saturate( g_tScreen.SampleLevel( ScreenFiltering, i.Uv, 0 ).rgb ), 1.6 ), 1.0 );
	}
}
