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
	bool _turned;
	float _depth = 1f;
	// Asked for while the model wasn't drawn: played as soon as it is
	string _next;
	bool _nextLoops;
	string _stays;
	TimeSince _made;
	bool _begun;

	protected override void OnStart()
	{
		base.OnStart();
		_made = 0;
		_begun = true;
		if ( !Renderer.IsValid() ) return;
		if ( MuzzleGameObject is null && Renderer.GetAttachment( "muzzle" ) is not null )
			MuzzleGameObject = _muzzle = new GameObject( GameObject, true, "muzzle" ) { Flags = GameObjectFlags.NotSaved | GameObjectFlags.NotNetworked };
		CapFx.Sound( DrawSound, WorldPosition );
		if ( Hand.IsValid() )
		{
			Renderer.CreateBoneObjects = true;
			Hand.SetParent( Renderer.GetBoneObject( 0 ), false );
			_grip = Hand.LocalPosition;
		}
		if ( DrawSequence is null ) Play( IdleSequence, true );
		else Play( DrawSequence, false );
	}

	// Where the model's muzzle is seen. Its own attachment object would be scaled twice (see Unsquash)
	GameObject _muzzle;
	Vector3? _onBone;
	// Where the hand is on its bone
	Vector3 _grip;

	protected override void OnPreRender()
	{
		Unsquash();
		if ( _begun ) Grip();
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
	/// squashed in width. This turns and scales the model as that depth scale should have done. It can come before OnStart:
	/// a weapon taken out with the keys is drawn first.
	/// </summary>
	void Unsquash()
	{
		var depth = WorldScale.x;
		if ( !Renderer.IsValid() || depth < 0.01f || MathF.Abs( depth - _depth ) < 0.0001f ) return;
		_depth = depth;
		if ( !_turned ) _turn = Renderer.LocalRotation;
		_turned = true;
		var x = Deepen( _turn * Vector3.Forward );
		var ahead = Deepen( _turn * Vector3.Left );
		var up = Deepen( _turn * Vector3.Up );
		var way = ahead.Normal;
		Renderer.LocalRotation = Rotation.LookAt( way, up - way * Vector3.Dot( up, way ) ) * Rotation.FromYaw( -90f );
		Renderer.LocalScale = new Vector3( x.Length / depth, ahead.Length, up.Length );
	}

	/// <summary>Keeps the hand on the model as it is drawn: the depth scale would bend its place along the bone's own axes,
	/// and squash it.</summary>
	void Grip()
	{
		if ( !Hand.IsValid() || !Renderer.IsValid() || Hand.Parent == GameObject ) return;
		var bone = Hand.Parent.LocalTransform;
		Hand.WorldScale = Vector3.One;
		Hand.WorldPosition = Renderer.WorldTransform.PointToWorld( bone.Position + bone.Rotation * _grip );
	}

	Vector3 Deepen( Vector3 v ) => v.WithX( v.x * _depth );

	protected override void OnUpdate()
	{
		if ( !Drawn ) return;
		if ( _next is not null ) Play( _next, _nextLoops );
		if ( _stays is not null ) return;
		if ( Renderer.Sequence.Name != IdleSequence && Renderer.Sequence.IsFinished ) Play( IdleSequence, true );
	}

	/// <summary>Plays <paramref name="sequence"/> and stays in its last picture instead of going back to idle (the closed
	/// staff). Null: draws again, and idles. To be called each frame with what it should be.</summary>
	public void Stay( string sequence )
	{
		if ( !_begun || _stays == sequence || !Drawn ) return;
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

	/// <summary>A renderer that is off has no sequence: reading its time fails.</summary>
	bool Drawn => Renderer.IsValid() && Renderer.SceneObject.IsValid();

	public void Play( string name, bool loop )
	{
		if ( string.IsNullOrEmpty( name ) || !Renderer.IsValid() ) return;
		_next = null;
		if ( !Drawn ) { _next = name; _nextLoops = loop; return; }
		if ( !Renderer.Sequence.SequenceNames.Contains( name ) ) return;
		Renderer.Sequence.Looping = loop;
		Renderer.Sequence.Name = name;
		Renderer.Sequence.Time = 0;
	}
}
