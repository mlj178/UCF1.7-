using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Events;

namespace cowsins;

public class CustomShootStyle : IShootStyle
{
	private PlayerDependencies playerDependencies;

	private Weapon_SO weapon;

	private WeaponIdentification id;

	private WeaponControllerSettings settings;

	private UnityEvent customMethod;

	private bool canShoot = true;

	public event Action onShoot;

	public event Action<int, float, RaycastHit, bool> onHit;

	public CustomShootStyle(PlayerDependencies playerDependencies, WeaponControllerSettings settings)
	{
		this.playerDependencies = playerDependencies;
		weapon = playerDependencies.WeaponReference.Weapon;
		id = playerDependencies.WeaponReference.Id;
		this.settings = settings;
		SelectCustomShotMethod();
	}

	public void Shoot(float spread, float damageMultiplier, float shakeMultiplier)
	{
		if (canShoot)
		{
			customMethod?.Invoke();
			this.onShoot?.Invoke();
			if (!weapon.continuousFire)
			{
				canShoot = false;
				playerDependencies.StartCoroutine(AllowShootAfterDelay(id.fireRate));
			}
		}
	}

	private void SelectCustomShotMethod()
	{
		for (int i = 0; i < settings.customPrimaryShot.Length; i++)
		{
			if (settings.customPrimaryShot[i].weapon == weapon)
			{
				customMethod = settings.customPrimaryShot[i].OnShoot;
				return;
			}
		}
		CowsinsUtilities.LogError("<b><color=yellow>Appropriate weapon ScriptableObject not found!</color></b> Please configure the <b><color=cyan>Weapon ScriptableObject</color></b> and assign a suitable method in the <b><color=green>Custom Shot Array (Events tab)</color></b> to fix this error.");
	}

	private IEnumerator AllowShootAfterDelay(float delay)
	{
		yield return new WaitForSeconds(delay);
		canShoot = true;
	}

	public void SetOnShootEvent(Action @event)
	{
		this.onShoot = @event;
	}
}
