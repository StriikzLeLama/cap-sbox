// cap_dissolve: what the zat's third shot takes apart (CAP's zat_disintegrate): the thing turns to blue energy and is
// eaten away from hole to hole, their edges burning. "Gone" goes from 0 to 1 (CapDissolve in cap/weapons/Zat.csx).
import sbox.surface.v1;

[DepthWrite, Features( FeatureSet.Common ), VertexLayout( VertexLayout.Common )]
public struct CapDissolveSurface : ISurface
{
	[Attribute( "Gone" )] float g_flGone = 0.0;

	static float Hash( float3 p )
	{
		p = frac( p * 0.3183 + 0.1 );
		p *= 17.0;
		return frac( p.x * p.y * p.z * ( p.x + p.y + p.z ) );
	}

	static float Noise( float3 x )
	{
		float3 p = floor( x );
		float3 f = frac( x );
		f = f * f * ( 3.0 - 2.0 * f );
		return lerp( lerp( lerp( Hash( p ), Hash( p + float3( 1, 0, 0 ) ), f.x ), lerp( Hash( p + float3( 0, 1, 0 ) ), Hash( p + float3( 1, 1, 0 ) ), f.x ), f.y ),
			lerp( lerp( Hash( p + float3( 0, 0, 1 ) ), Hash( p + float3( 1, 0, 1 ) ), f.x ), lerp( Hash( p + float3( 0, 1, 1 ) ), Hash( p + float3( 1, 1, 1 ) ), f.x ), f.y ), f.z );
	}

	public void Evaluate( SurfaceInput i, inout SurfaceOutput o )
	{
		float left = Noise( i.Position * 0.18 ) * 0.65 + Noise( i.Position * 0.7 + 31.0 ) * 0.35 - g_flGone * 1.1 + 0.05;
		if ( left < 0 ) discard;
		float edge = 1.0 - smoothstep( 0.0, 0.1, left );
		float rim = pow( 1.0 - saturate( dot( i.Normal, i.View ) ), 2.0 );
		float veins = pow( 1.0 - abs( Noise( i.Position * 0.35 + float3( 0, 0, i.Time * 3.0 ) ) * 2.0 - 1.0 ), 6.0 );
		o.Unlit = true;
		o.Emission = float3( 0.01, 0.06, 0.25 ) * ( 0.4 + rim * 1.5 ) + float3( 0.05, 0.25, 0.7 ) * veins * 0.6 + float3( 0.3, 0.65, 1.0 ) * edge;
	}

	// As it is, whatever the light
	public float4 Composite( float4 shaded, SurfaceOutput m, SurfaceInput i )
	{
		return float4( m.Emission, 1.0 );
	}
}
