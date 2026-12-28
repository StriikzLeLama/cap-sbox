using System;
using System.Collections.Generic;
using System.Linq;
using Sandbox;

/// <summary>
/// Lets Sandbox's own guns, explosions and fire reach a CAP machine. They only hurt an IDamageable, which scripts can't
/// implement. A Prop without a model is one: it draws nothing, collides with nothing and never breaks. This puts one on
/// the machine and hands it each hit that no shield stopped. Host only, neither saved nor sent to anyone.
/// </summary>
[Title( "CAP Hull" ), Icon( "security" ), Hide]
public sealed class CapHull : Component, Global.IExplosionEvents
{
	const float Endless = 10000000f;

	Prop _prop;
	Action<DamageInfo> _hit;
	Func<Vector3, Vector3> _nearest;
	Vector3 _blast;
	TimeSince _sinceBlast = 10f;

	/// <summary>Host: <paramref name="hit"/> gets what hurts <paramref name="go"/>. <paramref name="nearest"/> is the point
	/// of it a blast reaches first, when that isn't the one of its bounds.</summary>
	public static void Add( GameObject go, Action<DamageInfo> hit, Func<Vector3, Vector3> nearest = null )
	{
		if ( !Networking.IsHost || !go.IsValid() || go.Components.Get<Prop>( FindMode.EverythingInSelf ).IsValid() ) return;
		var hull = go.Components.Create<CapHull>( false );
		hull.Flags |= ComponentFlags.NotSaved | ComponentFlags.NotNetworked;
		hull.Setup( hit, nearest );
		hull.Enabled = true;
	}

	/// <summary>Host: takes it off again, from what only needed it for a while.</summary>
	public static void Remove( GameObject go )
	{
		if ( !go.IsValid() || go.Components.Get<CapHull>( FindMode.EverythingInSelf ) is not { } hull ) return;
		hull._prop?.Destroy();
		hull.Destroy();
	}

	/// <summary>Is <paramref name="c"/> what stands in for a CAP machine, and not a real prop?</summary>
	public static bool Is( Component c ) => c is Prop prop && prop.Model is null;

	public void Setup( Action<DamageInfo> hit, Func<Vector3, Vector3> nearest )
	{
		_hit = hit;
		_nearest = nearest;
		_prop = Components.Create<Prop>( false );
		_prop.Flags |= ComponentFlags.NotSaved | ComponentFlags.NotNetworked;
		_prop.Health = Endless;
		_prop.OnPropTakeDamage = d => Take( d );
		_prop.Enabled = true;
	}

	void Take( DamageInfo d )
	{
		_prop.Health = Endless;
		// Any prop gets this from a knock, by its weight: 15000 for a Jumper that lands hard. Ships have CAP's own crash
		// rule (CapFlightVehicle.CheckCrash), and CAP's other machines don't mind a fall.
		if ( d.Tags.Contains( DamageTags.Impact ) ) return;
		// Sandbox's blast measures to the middle of the machine, so that a rocket on a wing does nothing: Blast does it.
		if ( _sinceBlast < 0.5f && d.Tags.Contains( DamageTags.Explosion ) && d.Origin.Distance( _blast ) < 1f ) return;
		if ( !CapShield.Stops( GameObject, d ) ) _hit( d );
	}

	/// <summary>Host: an explosion, weaker with the distance to the nearest point of the machine.</summary>
	public void Blast( Vector3 position, float radius, float damage, GameObject attacker, GameObject source )
	{
		if ( radius <= 0f || source == GameObject || !_prop.IsValid() ) return;
		var near = _nearest is null ? GameObject.GetBounds().ClosestPoint( position ) : _nearest( position );
		var part = 1f - near.Distance( position ) / radius;
		if ( part <= 0f ) return;
		var dmg = new DamageInfo( damage * part, attacker, source ) { Origin = position, Position = near };
		dmg.Tags.Add( DamageTags.Explosion );
		_sinceBlast = 10f;
		(_prop as Component.IDamageable).OnDamage( dmg );
	}

	void Global.IExplosionEvents.OnExplode( ExplosionEvent e )
	{
		_blast = e.Position;
		_sinceBlast = 0f;
	}

	void Global.IExplosionEvents.OnExploded( ExplosionEvent e, GameObject explosion ) => Blast( e.Position, e.Radius, e.Damage, e.Attacker, e.Source );
}
