using System;
using System.Collections;
using CFBots;
using UnityEngine;

namespace cowsins;

public class HitscanShootStyle : IShootStyle
{
	private Weapon_SO weapon;

	private WeaponIdentification id;

	private PlayerDependencies playerDependencies;

	private IWeaponReferenceProvider weaponReference;

	private IWeaponEventsProvider weaponEvents;

	private IPlayerMultipliers multipliers;

	private Transform[] firePoint;

	private Camera mainCamera;

	private LayerMask hitLayer;

	private bool canShoot = true;

	private CFRecoil cfRecoil;

	public Coroutine shootingCoroutine;

	public Coroutine allowShootCoroutine;

	private Transform playerRoot;

	public event Action onShoot;

	public HitscanShootStyle(PlayerDependencies playerDependencies, LayerMask hitLayer)
	{
		this.playerDependencies = playerDependencies;
		weaponReference = playerDependencies.WeaponReference;
		weaponEvents = playerDependencies.WeaponEvents;
		weapon = weaponReference.Weapon;
		id = weaponReference.Id;
		cfRecoil = id.GetComponent<CFRecoil>();
		multipliers = playerDependencies.PlayerMultipliers;
		firePoint = id.FirePoint;
		mainCamera = weaponReference.MainCamera;
		this.hitLayer = hitLayer;
		playerRoot = playerDependencies.transform.root;
	}

	public void Shoot(float spread, float damageMultiplier, float shakeMultiplier)
	{
		if (canShoot)
		{
			HandleHitscanProjectileShot(spread);
		}
	}

	private void HandleHitscanProjectileShot(float spread)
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
				HitscanShot(spread);
			}
			yield break;
		}
		for (int i = 0; i < weapon.bulletsPerFire; i++)
		{
			if (weapon == null)
			{
				break;
			}
			HitscanShot(spread, weapon.timeBetweenShots > 0f || i == 0);
			if (weapon.timeBetweenShots > 0f)
			{
				yield return new WaitForSeconds(weapon.timeBetweenShots);
			}
		}
	}

	private void HitscanShot(float spread, bool notifyShot = true)
	{
		if (notifyShot)
		{
			this.onShoot?.Invoke();
		}
		Vector3 vector = (((bool)cfRecoil && cfRecoil.Equipped) ? cfRecoil.ShotDirection(mainCamera.transform) : CowsinsUtilities.GetSpreadDirection(spread, mainCamera.transform));
		Vector3 vector2 = mainCamera.transform.position;
		float num = weapon.bulletRange;
		float num2 = Mathf.Max(0f, id.penetrationAmount);
		Vector3 end = vector2 + vector * num;
		bool flag = false;
		bool flag2 = false;
		RaycastHit hit = default(RaycastHit);
		for (int i = 0; i < 4; i++)
		{
			if (!(num > 0f))
			{
				break;
			}
			RaycastHit[] array = Physics.RaycastAll(vector2, vector, num, hitLayer, QueryTriggerInteraction.Ignore);
			Array.Sort(array, (RaycastHit a, RaycastHit b) => a.distance.CompareTo(b.distance));
			bool flag3 = false;
			RaycastHit raycastHit = default(RaycastHit);
			RaycastHit[] array2 = array;
			for (int num3 = 0; num3 < array2.Length; num3++)
			{
				RaycastHit raycastHit2 = array2[num3];
				if (!(raycastHit2.collider.transform.root == playerRoot))
				{
					raycastHit = raycastHit2;
					flag3 = true;
					break;
				}
			}
			if (!flag3)
			{
				break;
			}
			flag2 = true;
			hit = raycastHit;
			end = raycastHit.point;
			using (new CFShotContext.Scope(flag))
			{
				weaponEvents.Events.OnHit?.Invoke(raycastHit.collider.gameObject.layer, id.damage * multipliers.DamageMultiplier.Value * (flag ? weapon.penetrationDamageReduction : 1f), raycastHit, arg3: true);
			}
			if (num2 <= 0.002f || (bool)raycastHit.collider.GetComponentInParent<CFTeamMember>())
			{
				break;
			}
			if (!raycastHit.collider.Raycast(new Ray(raycastHit.point + vector * (num2 + 0.004f), -vector), out var hitInfo, num2 + 0.006f))
			{
				if (!(raycastHit.collider is MeshCollider))
				{
					break;
				}
				num = Mathf.Min(num - raycastHit.distance, num2);
				vector2 = raycastHit.point + vector * 0.004f;
				num2 = 0f;
				flag = true;
				end = vector2 + vector * Mathf.Max(0f, num);
				continue;
			}
			float num4 = Vector3.Dot(hitInfo.point - raycastHit.point, vector);
			if (num4 < 0.002f || num4 > num2)
			{
				break;
			}
			num -= raycastHit.distance + num4 + 0.004f;
			num2 -= num4;
			vector2 = hitInfo.point + vector * 0.004f;
			flag = true;
			end = vector2 + vector * Mathf.Max(0f, num);
		}
		if ((bool)cfRecoil)
		{
			CFShotVisuals.Emit(id, mainCamera, vector, end, notifyShot);
		}
		else
		{
			if (!flag2 || !weapon.bulletTrail)
			{
				return;
			}
			Transform[] array3 = firePoint;
			foreach (Transform transform in array3)
			{
				if ((bool)transform)
				{
					TrailRenderer component = PoolManager.Instance.GetFromPool(weapon.bulletTrail.gameObject, transform.position, Quaternion.identity).GetComponent<TrailRenderer>();
					playerDependencies.StartCoroutine(SpawnTrail(component, hit));
				}
			}
		}
	}

	private IEnumerator SpawnTrail(TrailRenderer trail, RaycastHit hit)
	{
		float time = 0f;
		Vector3 startPos = trail.transform.position;
		GameObject prefab = ((weapon.bulletTrail != null) ? weapon.bulletTrail.gameObject : null);
		while (time < 1f)
		{
			trail.transform.position = Vector3.Lerp(startPos, hit.point, time);
			time += Time.deltaTime / trail.time;
			yield return null;
		}
		trail.transform.position = hit.point;
		PoolManager.Instance.ReturnToPool(trail.gameObject, prefab);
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
