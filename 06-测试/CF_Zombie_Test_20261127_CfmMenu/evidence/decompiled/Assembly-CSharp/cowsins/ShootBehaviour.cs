using UnityEngine;

namespace cowsins;

public class ShootBehaviour
{
	private WeaponContext context;

	private InputManager inputManager;

	private IWeaponBehaviourProvider weaponBehaviour;

	private IWeaponReferenceProvider weaponReference;

	private IWeaponEventsProvider weaponEvents;

	private IPlayerMovementStateProvider playerMovement;

	private IPlayerMultipliers playerMultipliers;

	private PlayerDependencies playerDependencies;

	private WeaponControllerSettings settings;

	private Coroutine _allowShootCoroutine;

	private Weapon_SO weapon => weaponReference.Weapon;

	private WeaponIdentification id => weaponReference.Id;

	private Camera mainCamera => weaponReference.MainCamera;

	private Transform weaponHolder => context.WeaponHolder;

	public ShootBehaviour(WeaponContext context)
	{
		this.context = context;
		playerDependencies = context.Dependencies;
		inputManager = context.InputManager;
		weaponBehaviour = context.Dependencies.WeaponBehaviour;
		weaponReference = context.Dependencies.WeaponReference;
		weaponEvents = context.Dependencies.WeaponEvents;
		playerMovement = context.Dependencies.PlayerMovementState;
		playerMultipliers = context.Dependencies.PlayerMultipliers;
		settings = context.Settings;
		context.CanShoot = true;
		weaponEvents.Events.OnEquipWeapon.AddListener(SetShootingStyle);
		weaponEvents.Events.OnReduceAmmo.AddListener(ReduceAmmo);
		weaponEvents.Events.OnSelectWeapon.AddListener(CancelAllowShoot);
		weaponEvents.Events.OnWeaponCooling.AddListener(CancelAllowShoot);
	}

	public void Shoot()
	{
		if (!weaponBehaviour.IsReloading)
		{
			id?.Shoot(weaponEvents.Events.RequestSpread(), playerMultipliers.DamageMultiplier.Value, weaponBehaviour.AimingCamShakeMultiplier * weaponBehaviour.CrouchingCamShakeMultiplier);
		}
	}

	public void ReduceAmmo()
	{
		id?.ReduceAmmo();
		weaponEvents.Events.OnAmmoChanged?.Invoke(settings.autoReload);
	}

	public void SetShootingStyle(WeaponIdentification id)
	{
		if (weapon == null)
		{
			return;
		}
		CFSpecialWeapon component = id.GetComponent<CFSpecialWeapon>();
		if ((bool)component)
		{
			CFSpecialShootStyle cFSpecialShootStyle = new CFSpecialShootStyle(component, playerDependencies);
			cFSpecialShootStyle.SetOnShootEvent(OnShootHitscanProjectile);
			id.SetShootStyle(cFSpecialShootStyle);
			return;
		}
		switch ((int)weapon.shootStyle)
		{
		case 0:
		{
			HitscanShootStyle hitscanShootStyle = new HitscanShootStyle(playerDependencies, settings.hitLayer);
			hitscanShootStyle.SetOnShootEvent(OnShootHitscanProjectile);
			id.SetShootStyle(hitscanShootStyle);
			break;
		}
		case 1:
		{
			ProjectileShootStyle projectileShootStyle = new ProjectileShootStyle(playerDependencies);
			projectileShootStyle.SetOnShootEvent(OnShootHitscanProjectile);
			id.SetShootStyle(projectileShootStyle);
			break;
		}
		case 2:
		{
			MeleeShootStyle meleeShootStyle = new MeleeShootStyle(playerDependencies, settings.hitLayer);
			meleeShootStyle.SetOnShootEvent(OnShoot);
			id.SetShootStyle(meleeShootStyle);
			break;
		}
		case 3:
		{
			CustomShootStyle customShootStyle = new CustomShootStyle(playerDependencies, settings);
			customShootStyle.SetOnShootEvent(OnShoot);
			id.SetShootStyle(customShootStyle);
			break;
		}
		}
	}

	private void OnShoot()
	{
		settings.userEvents.OnShoot?.Invoke();
		if (weapon.applyFOVEffectOnShooting)
		{
			weaponEvents.Events.OnShootApplyFOV?.Invoke(0f - weapon.FOVValueToSubtract);
		}
		weaponEvents.Events.OnShootShake?.Invoke(weapon.camShakeAmount * weaponBehaviour.AimingCamShakeMultiplier * weaponBehaviour.CrouchingCamShakeMultiplier);
	}

	private void OnShootHitscanProjectile()
	{
		if (weapon == null)
		{
			return;
		}
		if (weapon.timeBetweenShots > 0f)
		{
			ReduceAmmo();
		}
		weaponEvents.Events.OnShootShake?.Invoke(weapon.camShakeAmount * weaponBehaviour.AimingCamShakeMultiplier * weaponBehaviour.CrouchingCamShakeMultiplier);
		if (weapon.useProceduralShot)
		{
			ProceduralShot.Instance.Shoot(weapon.proceduralShotPattern);
		}
		if (weapon.applyFOVEffectOnShooting)
		{
			float num = (weaponBehaviour.IsAiming ? weapon.AimingFOVValueToSubtract : weapon.FOVValueToSubtract);
			weaponEvents.Events.OnShootApplyFOV?.Invoke(0f - num);
		}
		Transform[] firePoint = context.firePoint;
		foreach (Transform transform in firePoint)
		{
			if (id.muzzleVFX != null)
			{
				PoolManager.Instance.GetFromPool(id.muzzleVFX, transform.position, mainCamera.transform.rotation).transform.SetParent(mainCamera.transform);
			}
		}
		CowsinsUtilities.ForcePlayAnim(id.GetCurrentShotAnimation(), id.Animator);
		if (weapon.timeBetweenShots > float.Epsilon)
		{
			SoundManager.Instance.PlaySound(id.GetFireSFX(), 0f, weapon.pitchVariationFiringSFX, randomPitch: true);
		}
		settings.userEvents.OnShoot.Invoke();
		weaponEvents.Events.OnShootHitscanProjectile?.Invoke();
	}

	public void CancelAllowShoot()
	{
		if (_allowShootCoroutine != null)
		{
			context.CoroutineRunner.StopCoroutine(_allowShootCoroutine);
			_allowShootCoroutine = null;
		}
	}
}
