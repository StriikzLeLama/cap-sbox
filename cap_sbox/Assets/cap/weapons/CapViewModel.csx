// View model for CAP's v_ models (reference/cap_resources/models/...).
// CAP (C) the CAP team, CC BY-NC-SA 4.0.
//
// CAP's v_ models are Source view models: arms baked in, origin at the eye, and plain sequences
// (draw, idle, fire...) instead of an anim graph. Sandbox's ViewModel only sets anim graph parameters,
// so this one plays the sequences itself: draw when taken out, the attack sequence on fire, then idle.

public sealed class CapViewModel : ViewModel
{
	[Property] public string DrawSequence { get; set; } = "draw";
	[Property] public string IdleSequence { get; set; } = "idle";
	[Property] public string AttackSequence { get; set; }
	[Property] public string Attack2Sequence { get; set; }
	/// <summary>CAP's deploy sound, played when taken out (heard by the holder).</summary>
	[Property] public string DrawSound { get; set; }

	protected override void OnStart()
	{
		base.OnStart();
		if ( !Renderer.IsValid() ) return;
		MuzzleGameObject ??= Renderer.GetAttachmentObject( "muzzle" );
		CapFx.Sound( DrawSound, WorldPosition );
		if ( DrawSequence is null ) Play( IdleSequence, true );
		else Play( DrawSequence, false );
	}

	protected override void OnUpdate()
	{
		if ( !Renderer.IsValid() ) return;
		// ponytail: input polling, not weapon events; the CAP weapons don't call OnAttack.
		if ( Input.Pressed( "attack1" ) ) Play( AttackSequence, false );
		else if ( Input.Pressed( "attack2" ) ) Play( Attack2Sequence, false );
		else if ( Renderer.Sequence.Name != IdleSequence && Renderer.Sequence.IsFinished ) Play( IdleSequence, true );
	}

	public void Play( string name, bool loop )
	{
		if ( string.IsNullOrEmpty( name ) ) return;
		Renderer.Sequence.Looping = loop;
		Renderer.Sequence.Name = name;
		Renderer.Sequence.Time = 0;
	}
}
