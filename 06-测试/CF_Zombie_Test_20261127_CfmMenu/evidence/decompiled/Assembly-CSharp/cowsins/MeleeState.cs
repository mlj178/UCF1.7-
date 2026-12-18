using UnityEngine;

namespace cowsins;

public class MeleeState : WeaponBaseState
{
	private WeaponController controller;

	private WeaponAnimator weaponAnimator;

	private float timer;

	private bool isSwitchQueued;

	private Animator meleeObject;

	private float animationDuration;

	public MeleeState(WeaponStates currentContext, WeaponStateFactory playerStateFactory)
		: base(currentContext, playerStateFactory)
	{
		controller = _ctx.WeaponController;
		weaponAnimator = _ctx.WeaponAnimator;
		meleeObject = controller.settings.meleeObject.GetComponent<Animator>();
	}

	public sealed override void EnterState()
	{
		timer = 0f;
		isSwitchQueued = false;
		controller.quickActionBehaviour.SecondaryMeleeAttack();
		if (controller.Id != null)
		{
			controller.Id.gameObject.SetActive(value: false);
		}
	}

	public sealed override void UpdateState()
	{
		controller.aimBehaviour?.Exit();
		CheckSwitchState();
	}

	public sealed override void FixedUpdateState()
	{
	}

	public sealed override void ExitState()
	{
		if (controller.Id != null)
		{
			controller.Id.gameObject.SetActive(value: true);
			_ctx.WeaponAnimator.SetParentConstraintSource(controller.Id.HeadBone);
		}
		_ctx.WeaponAnimator.HolsterMotionObject.Play("MeleeShowWeapon", 0, 0f);
	}

	public sealed override void CheckSwitchState()
	{
		timer += Time.deltaTime;
		animationDuration = meleeObject.GetCurrentAnimatorStateInfo(0).length;
		if (!isSwitchQueued && timer >= animationDuration + controller.settings.meleeDelay)
		{
			controller.quickActionBehaviour.FinishMelee();
			SwitchState(_factory.Default());
			isSwitchQueued = true;
		}
	}
}
