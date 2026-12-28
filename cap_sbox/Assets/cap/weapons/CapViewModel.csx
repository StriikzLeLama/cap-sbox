// View model for CAP's v_ models (reference/cap_resources/models/...).
// CAP (C) the CAP team, CC BY-NC-SA 4.0.
//
// CAP's v_ models are Source view models: arms baked in, origin at the eye, and plain sequences
// (draw, idle, fire...) instead of an anim graph. Sandbox's ViewModel only sets anim graph parameters,
// so this one plays the sequences itself: draw when taken out, the attack sequence when the weapon says it fires
// (OnAttack, or CapWeapon.PlayShot), reload while reloading, then idle.

public sealed class CapViewModel : ViewModel
{
	[Property] public string DrawSequence { get; set; } = "draw";
	[Property] public string IdleSequence { get; set; } = "idle";
	[Property] public string AttackSequence { get; set; }
	[Property] public string Attack2Sequence { get; set; }
	[Property] public string ReloadSequence { get; set; } = "reload";
	/// <summary>The next attack is the secondary one.</summary>
	public bool Alternate { get; set; }

	/// <summary>CAP's deploy sound, played when taken out (heard by the holder).</summary>
	[Property] public string DrawSound { get; set; }

	/// <summary>The hand of a model that has none: it holds the model's first bone, at its place in the prefab.</summary>
	[Property] public GameObject Hand { get; set; }

	/// <summary>The bone that carries the muzzle, for a model whose own muzzle doesn't follow the gun as it fires.</summary>
	[Property] public string MuzzleBone { get; set; }

	Rotation _turn;
	float _depth = 1f;
	string _stays;
	TimeSince _made;

	protected override void OnStart()
	{
		base.OnStart();
		_made = 0;
		if ( !Renderer.IsValid() ) return;
		_turn = Renderer.LocalRotation;
		if ( MuzzleGameObject is null && Renderer.GetAttachment( "muzzle" ) is not null )
			MuzzleGameObject = _muzzle = new GameObject( GameObject, true, "muzzle" ) { Flags = GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked };
		CapFx.Sound( DrawSound, WorldPosition );
		if ( Hand.IsValid() )
		{
			Renderer.CreateBoneObjects = true;
			Hand.SetParent( Renderer.GetBoneObject( 0 ), false );
		}
		if ( DrawSequence is null ) Play( IdleSequence, true );
		else Play( DrawSequence, false );
	}

	// Where the model's muzzle is seen. Its own attachment object would be scaled twice (see Unsquash)
	GameObject _muzzle;
	Vector3? _onBone;

	protected override void OnPreRender()
	{
		Unsquash();
		if ( !_muzzle.IsValid() || !Renderer.IsValid() || Renderer.GetAttachment( "muzzle" ) is not { } at ) return;
		_muzzle.WorldRotation = at.Rotation;
		_muzzle.WorldPosition = at.Position;
		if ( string.IsNullOrEmpty( MuzzleBone ) || !Renderer.TryGetBoneTransform( MuzzleBone, out Transform bone ) ) return;
		// Where it is on that bone at rest
		if ( _onBone is null && Renderer.Sequence.Name == IdleSequence ) _onBone = bone.PointToLocal( at.Position );
		if ( _onBone is { } place ) _muzzle.WorldPosition = bone.PointToWorld( place );
	}

	/// <summary>
	/// Sandbox gives the item its own field of view by scaling this object along the line of sight. CAP's models face
	/// another way (+Y), and s&box applies a parent's scale to a child's own axes whatever its rotation: they came out
	/// squashed in width. This turns and scales the model as that depth scale should have done.
	/// </summary>
	void Unsquash()
	{
		var depth = WorldScale.x;
		if ( !Renderer.IsValid() || depth < 0.01f || MathF.Abs( depth - _depth ) < 0.0001f ) return;
		_depth = depth;
		var x = Deepen( _turn * Vector3.Forward );
		var ahead = Deepen( _turn * Vector3.Left );
		var up = Deepen( _turn * Vector3.Up );
		var way = ahead.Normal;
		Renderer.LocalRotation = Rotation.LookAt( way, up - way * Vector3.Dot( up, way ) ) * Rotation.FromYaw( -90f );
		Renderer.LocalScale = new Vector3( x.Length / depth, ahead.Length, up.Length );
	}

	Vector3 Deepen( Vector3 v ) => v.WithX( v.x * _depth );

	protected override void OnUpdate()
	{
		if ( !Renderer.IsValid() || _stays is not null ) return;
		if ( Renderer.Sequence.Name != IdleSequence && Renderer.Sequence.IsFinished ) Play( IdleSequence, true );
	}

	/// <summary>Plays <paramref name="sequence"/> and stays in its last picture instead of going back to idle (the closed
	/// staff). Null: draws again, and idles. To be called each frame with what it should be.</summary>
	public void Stay( string sequence )
	{
		if ( _stays == sequence || !Renderer.IsValid() ) return;
		_stays = sequence;
		Play( sequence ?? DrawSequence, false );
		// Made again meanwhile (back from the third person): it was closed already
		if ( sequence is not null && _made < 0.2f ) Renderer.Sequence.Time = Renderer.Sequence.Duration;
	}

	public override void OnAttack( Vector3? hitPoint = null, Vector3? origin = null )
	{
		Play( Alternate && !string.IsNullOrEmpty( Attack2Sequence ) ? Attack2Sequence : AttackSequence, false );
		Alternate = false;
	}

	public override void OnReloadStart()
	{
		// CAP's remotes put the hand away to reload and have no idle to bring it back
		if ( !string.IsNullOrEmpty( IdleSequence ) ) Play( ReloadSequence, false );
	}
	public override void OnReloadCancel() => Play( IdleSequence, true );
	public override void OnReloadFinish() { }
	public override void OnDryFire() { }

	public void Play( string name, bool loop )
	{
		if ( string.IsNullOrEmpty( name ) || !Renderer.IsValid() || !Renderer.Sequence.SequenceNames.Contains( name ) ) return;
		Renderer.Sequence.Looping = loop;
		Renderer.Sequence.Name = name;
		Renderer.Sequence.Time = 0;
	}
}
