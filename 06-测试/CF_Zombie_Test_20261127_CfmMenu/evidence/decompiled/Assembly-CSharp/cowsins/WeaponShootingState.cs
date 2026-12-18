using UnityEngine;
using UnityEngine.Events;

namespace cowsins;

public class WeaponShootingState : WeaponBaseState
{
	private WeaponController controller;

	private IPlayerMovementStateProvider movement;

	private IPlayerControlProvider playerControl;

	private InputManager inputManager;

	private Weapon_SO currentWeapon;

	private UnityEvent shootAction;

	private bool isPressToShoot;

	private bool isHoldAndRelease;

	private bool shootsOnStopFire;

	private float holdProgress;

	public WeaponShootingState(WeaponStates currentContext, WeaponStateFactory playerStateFactory)
		: base(currentContext, playerStateFactory)
	{
		controller = _ctx.WeaponController;
		movement = _ctx.PlayerMovement;
		playerControl = _ctx.PlayerControlProvider;
		inputManager = _ctx.Dependencies.InputManager;
		shootAction = new UnityEvent();
	}

	public override void EnterState()
	{
		holdProgress = 0f;
		currentWeapon = controller.Weapon;
		isPressToShoot = currentWeapon.shootMethod == ShootingMethod.Press;
		isHoldAndRelease = currentWeapon.shootMethod == ShootingMethod.HoldAndRelease;
		shootsOnStopFire = isPressToShoot || isHoldAndRelease;
		UpdateShootEventListeners();
		controller.settings.userEvents.OnUnholster.AddListener(UpdateShootEventListeners);
		if (!isPressToShoot)
		{
			inputManager.OnStopShoot += SwitchToDefault;
		}
		controller.IsShooting = true;
	}

	public override void UpdateState()
	{
		if (CanShoot())
		{
			shootAction?.Invoke();
		}
		HandleAiming();
		CheckSwitchState();
	}

	public override void FixedUpdateState()
	{
	}

	public override void ExitState()
	{
		controller.settings.userEvents.OnSelectWeapon.RemoveListener(UpdateShootEventListeners);
		if (isHoldAndRelease && holdProgress > 100f)
		{
			controller.shootBehaviour.Shoot();
		}
		if (!isPressToShoot)
		{
			inputManager.OnStopShoot -= SwitchToDefault;
		}
		controller.IsShooting = false;
	}

	public override void CheckSwitchState()
	{
		if ((shootsOnStopFire && !isHoldAndRelease) || !playerControl.IsControllable || !playerControl.ActionsControllable)
		{
			SwitchToDefault();
		}
		else
		{
			CheckReload();
		}
	}

	private void SwitchToDefault()
	{
		SwitchState(_factory.Default());
	}

	private bool CanShoot()
	{
		if (!controller || !controller.Weapon || !controller.Id || controller.weaponContext == null)
		{
			return false;
		}
		if (controller.Weapon.reloadStyle == ReloadingStyle.Overheat && controller.IsOverheated)
		{
			return false;
		}
		if (playerControl.ActionsControllable && playerControl.ShootingControllable && controller.weaponContext.CanShoot && (controller.Id.bulletsLeftInMagazine > 0 || controller.Weapon.shootStyle == ShootStyle.Melee))
		{
			if (!movement.CanShootWhileDashing || !movement.IsDashing)
			{
				return !movement.IsDashing;
			}
			return true;
		}
		return false;
	}

	private void CheckReload()
	{
		if (controller.Weapon != null && controller.Weapon.reloadStyle == ReloadingStyle.defaultReload)
		{
			if (CanReload())
			{
				SwitchState(_factory.Reload());
			}
		}
		else if (controller.IsOverheated)
		{
			SwitchState(_factory.Reload());
		}
	}

	private bool CanReload()
	{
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

	private void HandleAiming()
	{
		if (!playerControl.ActionsControllable)
		{
			controller.aimBehaviour?.Exit();
			return;
		}
		if (inputManager.Aiming && controller.Weapon.allowAim)
		{
			controller.aimBehaviour?.Tick();
		}
		CheckStopAim();
	}

	private void CheckStopAim()
	{
		if (!inputManager.Aiming)
		{
			controller.aimBehaviour?.Exit();
		}
	}

	private void UpdateShootEventListeners()
	{
		shootAction.RemoveAllListeners();
		ShootingMethod? shootingMethod = controller.Weapon?.shootMethod;
		if (shootingMethod.HasValue)
		{
			switch (shootingMethod.GetValueOrDefault())
			{
			case ShootingMethod.Press:
				shootAction.AddListener(PressShoot);
				break;
			case ShootingMethod.PressAndHold:
				shootAction.AddListener(PressHoldShoot);
				break;
			case ShootingMethod.HoldAndRelease:
				shootAction.AddListener(HoldAndReleaseShoot);
				break;
			case ShootingMethod.HoldUntilReady:
				shootAction.AddListener(HoldUntilReadyShoot);
				break;
			}
		}
	}

	private void PressShoot()
	{
		if (!_ctx.holding)
		{
			_ctx.holding = true;
			controller.shootBehaviour.Shoot();
		}
	}

	private void PressHoldShoot()
	{
		controller.shootBehaviour.Shoot();
	}

	private void HoldAndReleaseShoot()
	{
		if (holdProgress < 100f)
		{
			holdProgress += Time.deltaTime * controller.Weapon.holdProgressSpeed;
		}
	}

	private void HoldUntilReadyShoot()
	{
		holdProgress += Time.deltaTime * controller.Weapon.holdProgressSpeed;
		if (holdProgress > 100f)
		{
			controller.shootBehaviour.Shoot();
			holdProgress = 0f;
		}
	}
}
