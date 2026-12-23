// cap_wormhole: the inside of a wormhole, for whoever travels through one (ElsewhereTrip in cap/stargate/Elsewhere.csx).
// Drawn on any flat piece right in front of a camera that looks along +X: a tunnel of blue light that winds and streams
// past, worked out from the direction of each pixel. Stands for CAP's effects/tp_eyefx pictures, which are Half-Life 2's.
import sbox.surface.v1;

[DepthWrite, Features( FeatureSet.Common ), VertexLayout( VertexLayout.Common )]
public struct CapWormhole : ISurface
{
	[Attribute( "Age" )] float g_flAge = 1.0; // seconds in there

	static float Hash( float2 p )
	{
		float3 q = frac( float3( p.x, p.y, p.x ) * 0.1031 );
		q += dot( q, q.yzx + 33.33 );
		return frac( ( q.x + q.y ) * q.z );
	}

	/// Noise that closes on itself every "around" cells of x
	static float Noise( float2 x, float around )
	{
		float2 p = floor( x );
		float2 f = frac( x );
		f = f * f * ( 3.0 - 2.0 * f );
		float left = p.x - around * floor( p.x / around );
		float right = p.x + 1.0 - around * floor( ( p.x + 1.0 ) / around );
		return lerp( lerp( Hash( float2( left, p.y ) ), Hash( float2( right, p.y ) ), f.x ),
			lerp( Hash( float2( left, p.y + 1.0 ) ), Hash( float2( right, p.y + 1.0 ) ), f.x ), f.y );
	}

	public void Evaluate( SurfaceInput i, inout SurfaceOutput o )
	{
		float3 way = normalize( i.Position - i.Camera );
		float2 at = way.yz / max( way.x, 0.05 );
		float t = g_flAge;

		// It winds: the far end wanders, the walls beside us don't
		float near = length( at );
		float2 bend = float2( sin( t * 0.9 ) + 0.5 * sin( t * 2.1 ), cos( t * 0.7 ) + 0.4 * sin( t * 1.7 ) ) * 0.22;
		at -= bend * exp( -near * 1.6 );

		float from = max( length( at ), 0.001 );
		float turn = atan2( at.y, at.x ) / 6.28318 + 0.5;
		float deep = 1.0 / from;
		turn = frac( turn + deep * 0.035 + t * 0.05 );

		// Streaks along the walls, and clouds between them
		float streaks = Noise( float2( turn * 48.0, deep * 0.9 + t * 7.0 ), 48.0 ) * 0.6 + Noise( float2( turn * 96.0, deep * 1.7 + t * 11.0 ), 96.0 ) * 0.4;
		float clouds = Noise( float2( turn * 10.0, deep * 1.3 + t * 3.0 ), 10.0 ) * 0.65 + Noise( float2( turn * 20.0, deep * 2.6 + t * 4.5 ), 20.0 ) * 0.35;
		float rings = pow( 0.5 + 0.5 * sin( deep * 3.0 + t * 9.0 + clouds * 4.0 ), 6.0 );

		float3 light = lerp( float3( 0.0, 0.015, 0.09 ), float3( 0.03, 0.22, 0.75 ), clouds );
		light += float3( 0.25, 0.6, 1.0 ) * pow( streaks, 4.0 ) * 1.6;
		light += float3( 0.1, 0.35, 0.8 ) * rings * 0.35;
		light *= saturate( 0.35 + from * 1.1 );
		light += float3( 0.6, 0.85, 1.0 ) * exp( -from * 7.0 ) * ( 0.9 + 0.2 * sin( t * 13.0 ) );

		o.Unlit = true;
		o.Emission = light;
	}

	public float4 Composite( float4 shaded, SurfaceOutput m, SurfaceInput i )
	{
		return float4( m.Emission, 1.0 );
	}
}
