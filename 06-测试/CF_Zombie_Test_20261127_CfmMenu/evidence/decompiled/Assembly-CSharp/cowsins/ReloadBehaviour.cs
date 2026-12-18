using System.Collections;
using UnityEngine;

namespace cowsins;

public class ReloadBehaviour
{
	private delegate IEnumerator Reload();

	private WeaponContext context;

	private InputManager inputManager;

	private IWeaponBehaviourProvider weaponBehaviour;

	private IWeaponReferenceProvider weaponReference;

	private IWeaponEventsProvider weaponEvents;

	private IPlayerMovementStateProvider playerMovement;

	private float coolSpeed;

	private WeaponControllerSettings settings;

	private Reload reload;

	private Coroutine activeReloadCoroutine;

	private bool reloadAnimationStarted;

	private Weapon_SO weapon => weaponReference.Weapon;

	private WeaponIdentification id => weaponReference.Id;

	private Camera mainCamera => weaponReference.MainCamera;

	private Transform weaponHolder => context.WeaponHolder;

	private AudioSource audioSource => ((WeaponController)weaponReference).AudioSource;

	public ReloadBehaviour(WeaponContext context)
	{
		this.context = context;
		inputManager = context.InputManager;
		weaponBehaviour = context.Dependencies.WeaponBehaviour;
		weaponReference = context.Dependencies.WeaponReference;
		weaponEvents = context.Dependencies.WeaponEvents;
		playerMovement = context.Dependencies.PlayerMovementState;
		settings = context.Settings;
		weaponEvents.Events.OnEquipWeapon.AddListener(OnWeaponEquipped);
		weaponEvents.Events.OnSwitchingWeapon.AddListener(StopReload);
		weaponEvents.Events.OnReleaseWeapon.AddListener(StopReload);
		inputManager.OnShoot += CheckPerShellReloadCancellation;
		inputManager.OnDrop += CheckDropCancellation;
	}

	private void CheckDropCancellation()
	{
		if (!(weapon == null) && weaponBehaviour.IsReloading && weapon.allowCancelReload)
		{
			StopReload();
		}
	}

	private void CheckPerShellReloadCancellation()
	{
		if (weaponBehaviour.IsReloading && !(id == null) && id.bulletsLeftInMagazine > 0)
		{
			CFEngineWeaponBridge component = id.GetComponent<CFEngineWeaponBridge>();
			if (component != null && component.UsesPerShellReload)
			{
				StopReload();
			}
		}
	}

	public void StartReload()
	{
		activeReloadCoroutine = context.CoroutineRunner.StartCoroutine(reload());
	}

	public void StopReload()
	{
		if (activeReloadCoroutine != null)
		{
			if (context.CoroutineRunner != null)
			{
				context.CoroutineRunner.StopCoroutine(activeReloadCoroutine);
			}
			activeReloadCoroutine = null;
		}
		if (audioSource != null && audioSource.isPlaying)
		{
			audioSource.Stop();
		}
		if (reloadAnimationStarted)
		{
			weaponEvents.Events.OnCancelReload.Invoke();
			reloadAnimationStarted = false;
		}
		weaponBehaviour.IsReloading = false;
		context.CanShoot = true;
	}

	public IEnumerator DefaultReload()
	{
		weaponBehaviour.IsReloading = true;
		context.CanShoot = false;
		WeaponIdentification reloadingId = id;
		CFEngineWeaponBridge cfAnimation = id.GetComponent<CFEngineWeaponBridge>();
		settings.userEvents.onStartReload.Invoke();
		yield return new WaitForSeconds((settings.autoReload && id.bulletsLeftInMagazine <= 0) ? settings.autoReloadDelay : 0.1f);
		if (audioSource != null)
		{
			audioSource.clip = ((id.bulletsLeftInMagazine == 0) ? weapon.audioSFX.emptyMagReload : weapon.audioSFX.reload);
			audioSource.pitch = 1f;
			audioSource.PlayDelayed(0.1f);
		}
		reloadAnimationStarted = true;
		weaponEvents.Events.OnStartReload.Invoke();
		float seconds = ((id.bulletsLeftInMagazine == 0) ? id.emptyReloadTime : id.reloadTime);
		if (cfAnimation != null)
		{
			yield return new WaitUntil(() => !cfAnimation || cfAnimation.ReloadComplete || !weaponBehaviour.IsReloading || id != reloadingId);
		}
		else
		{
			yield return new WaitForSeconds(seconds);
		}
		if (id != reloadingId || !weaponBehaviour.IsReloading)
		{
			yield break;
		}
		context.CanShoot = true;
		reloadAnimationStarted = false;
		if (!weaponBehaviour.IsReloading)
		{
			yield break;
		}
		weaponBehaviour.IsReloading = false;
		bool flag = cfAnimation != null && cfAnimation.ReloadsPerShell;
		if (!flag && weapon != null && !weapon.limitedMagazines)
		{
			id.bulletsLeftInMagazine = id.magazineSize;
		}
		else if (!flag && weapon != null)
		{
			if (id.totalBullets > id.magazineSize)
			{
				id.totalBullets -= id.magazineSize - id.bulletsLeftInMagazine;
				id.bulletsLeftInMagazine = id.magazineSize;
			}
			else if (id.totalBullets == id.magazineSize)
			{
				id.totalBullets -= id.magazineSize - id.bulletsLeftInMagazine;
				id.bulletsLeftInMagazine = id.magazineSize;
			}
			else if (id.totalBullets < id.magazineSize)
			{
				int bulletsLeftInMagazine = id.bulletsLeftInMagazine;
				if (id.bulletsLeftInMagazine + id.totalBullets <= id.magazineSize)
				{
					id.bulletsLeftInMagazine += id.totalBullets;
					if (id.totalBullets - (id.magazineSize - bulletsLeftInMagazine) >= 0)
					{
						id.totalBullets -= id.magazineSize - bulletsLeftInMagazine;
					}
					else
					{
						id.totalBullets = 0;
					}
				}
				else
				{
					int num = id.magazineSize - id.bulletsLeftInMagazine;
					id.bulletsLeftInMagazine += num;
					if (id.totalBullets - num >= 0)
					{
						id.totalBullets -= num;
					}
					else
					{
						id.totalBullets = 0;
					}
				}
			}
		}
		weaponEvents.Events.OnAmmoChanged?.Invoke(settings.autoReload);
		settings.userEvents.OnFinishReload.Invoke();
		weaponEvents.Events.OnFinishReload.Invoke();
	}

	public IEnumerator OverheatReload()
	{
		context.CanShoot = false;
		float waitTime = weapon.cooledPercentageAfterOverheat;
		weaponEvents.Events.OnWeaponCooling?.Invoke();
		yield return new WaitUntil(() => id.heatRatio <= waitTime);
		weaponEvents.Events.OnAmmoChanged?.Invoke(settings.autoReload);
		settings.userEvents.OnFinishReload.Invoke();
		weaponBehaviour.IsReloading = false;
		context.CanShoot = true;
	}

	public void HandleHeatRatio()
	{
		if (!(weapon == null) && !(id == null) && id.magazineSize != 0 && weapon.reloadStyle != ReloadingStyle.defaultReload && !(id.heatRatio <= 0f))
		{
			id.heatRatio -= Time.deltaTime * coolSpeed;
			if (id.heatRatio > 1f)
			{
				id.heatRatio = 1f;
			}
			if (id.heatRatio < 0f)
			{
				id.heatRatio = 0f;
			}
			if (id.heatRatio <= weapon.cooledPercentageAfterOverheat)
			{
				id.isOverheated = false;
			}
			weaponEvents.Events.OnAmmoChanged?.Invoke(settings.autoReload);
		}
	}

	public void UpdateReloadUI()
	{
		if (!(weapon == null))
		{
			bool infiniteBullets = weapon.infiniteBullets;
			bool flag = weapon.reloadStyle == ReloadingStyle.Overheat;
			weaponEvents.Events.OnReloadUIChanged?.Invoke(!infiniteBullets && !flag, flag && !infiniteBullets);
		}
	}

	public void SetupReloadMethods()
	{
		if (!(weapon == null))
		{
			if (weapon.reloadStyle == ReloadingStyle.defaultReload)
			{
				reload = DefaultReload;
				return;
			}
			reload = OverheatReload;
			coolSpeed = weapon.coolSpeed;
		}
	}

	private void OnWeaponEquipped(WeaponIdentification id)
	{
		SetupReloadMethods();
		UpdateReloadUI();
	}
}
