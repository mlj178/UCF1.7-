using System;
using System.Collections;
using UnityEngine;

namespace cowsins;

public class ProjectileShootStyle : IShootStyle
{
	private PlayerDependencies playerDependencies;

	private IWeaponReferenceProvider weaponReference;

	private IPlayerMultipliers multipliers;

	private IWeaponEventsProvider weaponEvents;

	private Transform[] firePoint;

	private Weapon_SO weapon;

	private WeaponIdentification id;

	private Camera mainCamera;

	private bool canShoot = true;

	public Coroutine shootingCoroutine;

	public Coroutine allowShootCoroutine;

	public event Action onShoot;

	public event Action<int, float, RaycastHit, bool> onHit;

	public ProjectileShootStyle(PlayerDependencies playerDependencies)
	{
		this.playerDependencies = playerDependencies;
		weaponReference = playerDependencies.WeaponReference;
		weapon = weaponReference.Weapon;
		id = weaponReference.Id;
		multipliers = playerDependencies.PlayerMultipliers;
		weaponEvents = playerDependencies.WeaponEvents;
		mainCamera = weaponReference.MainCamera;
		firePoint = id.FirePoint;
	}

	public void Shoot(float spread, float damageMultiplier, float shakeMultiplier)
	{
		if (canShoot)
		{
			HandleProjectileShot(spread);
		}
	}

	private void HandleProjectileShot(float spread)
	{
		if (!(weapon == null))
		{
			canShoot = false;
			shootingCoroutine = playerDependencies.StartCoroutine(HandleShooting(spread));
			if (allowShootCoroutine != null)
			{
				playerDependencies.StopCoroutine(allowShootCoroutine);
				allowShootCoroutine = null;
			}
			playerDependencies.StartCoroutine(AllowShootAfterDelay(id.fireRate));
			weaponEvents.Events.OnShootSpawnEffects?.Invoke();
		}
	}

	private IEnumerator HandleShooting(float spread)
	{
		if (weapon.shootStyle == ShootStyle.Projectile)
		{
			yield return new WaitForSeconds(weapon.shootDelay);
		}
		if (weapon.timeBetweenShots == 0f)
		{
			weaponEvents.Events.OnReduceAmmo?.Invoke();
		}
		if (weapon.bulletsPerFire == 1)
		{
			if (!(weapon == null))
			{
				ProjectileShoot(spread);
			}
			yield break;
		}
		for (int i = 0; i < weapon.bulletsPerFire; i++)
		{
			if (weapon == null)
			{
				break;
			}
			ProjectileShoot(spread);
			if (weapon.timeBetweenShots > 0f)
			{
				yield return new WaitForSeconds(weapon.timeBetweenShots);
			}
		}
	}

	private void ProjectileShoot(float spread)
	{
		this.onShoot?.Invoke();
		Vector3 spreadDirection = CowsinsUtilities.GetSpreadDirection(spread, mainCamera.transform);
		Ray ray = new Ray(mainCamera.transform.position, spreadDirection);
		RaycastHit hitInfo;
		Vector3 destination = ((Physics.Raycast(ray, out hitInfo) && !hitInfo.transform.CompareTag("Player")) ? hitInfo.point : ray.GetPoint(50f));
		if (weapon.projectile == null || weapon.projectile?.GetComponent<IBullet>() == null)
		{
			Debug.LogWarning("Projectile is not set for " + weapon._name);
			return;
		}
		Transform[] array = firePoint;
		foreach (Transform transform in array)
		{
			GameObject gameObject = UnityEngine.Object.Instantiate(weapon.projectile.gameObject, transform.position, transform.transform.rotation);
			IBullet component = gameObject.GetComponent<IBullet>();
			if (weapon.explosionOnHit)
			{
				component.ExplosionVFX = weapon.explosionVFX;
			}
			component.HurtsPlayer = weapon.hurtsPlayer;
			component.ExplosionOnHit = weapon.explosionOnHit;
			component.ExplosionRadius = weapon.explosionRadius;
			component.ExplosionForce = weapon.explosionForce;
			component.CriticalMultiplier = weapon.criticalDamageMultiplier;
			component.Destination = destination;
			component.Player = playerDependencies.transform;
			component.Speed = weapon.speed;
			if (gameObject.TryGetComponent<Rigidbody>(out var component2))
			{
				component2.isKinematic = !weapon.projectileUsesGravity;
			}
			component.Damage = id.damage * multipliers.DamageMultiplier.Value;
			component.Duration = weapon.bulletDuration;
		}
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
