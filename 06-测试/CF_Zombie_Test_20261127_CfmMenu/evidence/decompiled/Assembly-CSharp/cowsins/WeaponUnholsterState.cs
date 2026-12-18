using UnityEngine;

namespace cowsins;

public class WeaponUnholsterState : WeaponBaseState
{
	private float timer;

	private float duration;

	private bool isDefaultReload;

	private IPlayerControlProvider playerControl;

	private WeaponController controller;

	private InputManager inputManager;

	public WeaponUnholsterState(WeaponStates currentContext, WeaponStateFactory playerStateFactory)
		: base(currentContext, playerStateFactory)
	{
		playerControl = _ctx.PlayerControlProvider;
		controller = _ctx.WeaponController;
		inputManager = _ctx.Dependencies.InputManager;
	}

	public sealed override void EnterState()
	{
		timer = 0f;
		isDefaultReload = controller.Weapon.reloadStyle == ReloadingStyle.defaultReload;
		duration = (controller.Weapon.overrideUnholsterTime ? controller.Weapon.unholsterTime : 0.5f);
	}

	public sealed override void UpdateState()
	{
		if (timer < duration)
		{
			timer += Time.deltaTime;
		}
		CheckSwitchState();
		if (!playerControl.IsControllable || !playerControl.ActionsControllable)
		{
			controller.aimBehaviour?.Exit();
		}
		else
		{
			controller.weaponInventoryBehaviour.HandleInventory();
		}
	}

	public sealed override void FixedUpdateState()
	{
	}

	public sealed override void ExitState()
	{
	}

	public sealed override void CheckSwitchState()
	{
		CFEngineWeaponBridge cFEngineWeaponBridge = ((controller.Id != null) ? controller.Id.GetComponent<CFEngineWeaponBridge>() : null);
		if ((cFEngineWeaponBridge != null) ? cFEngineWeaponBridge.DrawComplete : (timer >= duration))
		{
			SwitchState(_factory.Default());
		}
		if (controller.settings.allowReloadWhileUnholstering && isDefaultReload && CanSwitchToReload(controller))
		{
			SwitchState(_factory.Reload());
		}
	}

	private bool CanSwitchToReload(WeaponController controller)
	{
		if (controller.Weapon == null || controller.Id == null)
		{
			return false;
		}
		bool flag = controller.Id.bulletsLeftInMagazine <= 0;
		bool flag2 = controller.Id.bulletsLeftInMagazine < controller.Id.magazineSize;
		bool flag3 = controller.Id.totalBullets > 0;
		bool flag4 = controller.Weapon.shootStyle != ShootStyle.Melee;
		if (!(inputManager.Reloading && flag4 && flag2 && flag3))
		{
			return flag && controller.settings.autoReload && flag4 && flag3;
		}
		return true;
	}
}
