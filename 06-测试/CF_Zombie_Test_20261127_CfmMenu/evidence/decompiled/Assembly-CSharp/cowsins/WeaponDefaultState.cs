namespace cowsins;

public class WeaponDefaultState : WeaponBaseState
{
	private WeaponController weaponController;

	private IPlayerControlProvider playerControl;

	private IPlayerMovementStateProvider movement;

	private InteractManager interact;

	private InputManager inputManager;

	private bool holdingEmpty;

	public WeaponDefaultState(WeaponStates currentContext, WeaponStateFactory playerStateFactory)
		: base(currentContext, playerStateFactory)
	{
		weaponController = _ctx.WeaponController;
		playerControl = _ctx.PlayerControlProvider;
		interact = _ctx.InteractManager;
		movement = _ctx.PlayerMovement;
		inputManager = _ctx.Dependencies.InputManager;
	}

	public override void EnterState()
	{
		holdingEmpty = false;
		inputManager.OnInspect += SwitchToInspect;
		inputManager.OnMelee += SwitchToMelee;
		if (weaponController.attachmentsSystem != null)
		{
			inputManager.OnToggleFlashlight += weaponController.attachmentsSystem.ToggleFlashLight;
		}
	}

	public override void UpdateState()
	{
		if (playerControl == null || !playerControl.IsControllable || !playerControl.ActionsControllable)
		{
			weaponController.aimBehaviour?.Exit();
			return;
		}
		weaponController.weaponInventoryBehaviour.HandleInventory();
		if (!(weaponController.Weapon == null) && !(weaponController.Id == null) && !movement.IsClimbing)
		{
			CheckSwitchState();
			CheckAim();
		}
	}

	public override void FixedUpdateState()
	{
	}

	public override void ExitState()
	{
		inputManager.OnInspect -= SwitchToInspect;
		inputManager.OnMelee -= SwitchToMelee;
		inputManager.OnToggleFlashlight -= weaponController.attachmentsSystem.ToggleFlashLight;
	}

	public override void CheckSwitchState()
	{
		if (inputManager.Shooting)
		{
			if (weaponController.Weapon.audioSFX.emptyMagShoot != null && weaponController.Id.bulletsLeftInMagazine <= 0 && !holdingEmpty)
			{
				SoundManager.Instance.PlaySound(weaponController.Weapon.audioSFX.emptyMagShoot, 0f, 0.15f, randomPitch: true);
				holdingEmpty = true;
			}
			else if (CanSwitchToShoot(weaponController))
			{
				SwitchState(_factory.Shoot());
				return;
			}
		}
		else
		{
			holdingEmpty = false;
		}
		if (weaponController.Weapon.infiniteBullets)
		{
			return;
		}
		if (weaponController.Weapon.reloadStyle == ReloadingStyle.defaultReload)
		{
			if (CanSwitchToReload(weaponController))
			{
				SwitchState(_factory.Reload());
			}
		}
		else if (weaponController.IsOverheated)
		{
			SwitchState(_factory.Reload());
		}
	}

	private void CheckAim()
	{
		if (inputManager.Aiming && weaponController.Weapon.allowAim)
		{
			weaponController.aimBehaviour?.Tick();
		}
		CheckStopAim();
	}

	private void CheckStopAim()
	{
		if (!inputManager.Aiming)
		{
			weaponController.aimBehaviour?.Exit();
		}
	}

	private bool CanSwitchToShoot(WeaponController controller)
	{
		if (controller.Weapon.reloadStyle == ReloadingStyle.Overheat && controller.IsOverheated)
		{
			return false;
		}
		if (!_ctx.holding || controller.Weapon.shootMethod != ShootingMethod.Press)
		{
			return controller.Id.bulletsLeftInMagazine > 0;
		}
		return false;
	}

	private bool CanSwitchToReload(WeaponController controller)
	{
		if (!inputManager.Reloading || controller.Weapon.shootStyle == ShootStyle.Melee || controller.Id.bulletsLeftInMagazine >= controller.Id.magazineSize || controller.Id.totalBullets <= 0)
		{
			if (controller.Id.bulletsLeftInMagazine <= 0 && controller.settings.autoReload && controller.Weapon.shootStyle != ShootStyle.Melee && controller.Id.bulletsLeftInMagazine < controller.Id.magazineSize)
			{
				return controller.Id.totalBullets > 0;
			}
			return false;
		}
		return true;
	}

	private void SwitchToInspect()
	{
		if (playerControl.IsControllable && (bool)weaponController.Weapon && interact.CanInspect)
		{
			SwitchState(_factory.Inspect());
		}
	}

	private void SwitchToMelee()
	{
		if (weaponController.quickActionBehaviour.CanExecute())
		{
			SwitchState(_factory.Melee());
		}
	}
}
