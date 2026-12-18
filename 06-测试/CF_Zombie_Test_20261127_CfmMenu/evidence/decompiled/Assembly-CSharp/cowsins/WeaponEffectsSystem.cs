using CFBots;
using UnityEngine;

namespace cowsins;

public class WeaponEffectsSystem
{
	private WeaponContext context;

	private IWeaponReferenceProvider weaponReference;

	private IWeaponEventsProvider weaponEvents;

	private readonly GameObject[] sharedImpactPrefabs = new GameObject[5];

	private WeaponControllerSettings settings;

	public WeaponEffectsSystem(WeaponContext context, WeaponControllerSettings settings)
	{
		this.context = context;
		weaponReference = context.Dependencies.WeaponReference;
		weaponEvents = context.Dependencies.WeaponEvents;
		weaponEvents.Events.OnShootSpawnEffects.AddListener(SpawnBulletShells);
		weaponEvents.Events.OnUnholster.AddListener(RegisterWeaponPools);
		weaponEvents.Events.OnInstantiateBulletHoleImpact.AddListener(HandleBulletHoleImpacts);
		this.settings = settings;
	}

	private void RegisterWeaponPools(bool prop, bool prop2)
	{
		RegisterWeaponPools();
	}

	public void RegisterWeaponPools()
	{
		if (weaponReference.Weapon == null)
		{
			return;
		}
		BulletHoleImpact bulletHoleImpact = weaponReference.Weapon.bulletHoleImpact;
		foreach (BulletHoleImpactEntry item in bulletHoleImpact.bulletHoleImpact)
		{
			if (item.bulletHoleImpact != null)
			{
				PoolManager.Instance.RegisterPool(item.bulletHoleImpact, PoolManager.Instance.WeaponEffectsSize);
			}
		}
		if (bulletHoleImpact.defaultImpact != null)
		{
			PoolManager.Instance.RegisterPool(bulletHoleImpact.defaultImpact, PoolManager.Instance.WeaponEffectsSize);
		}
		if (weaponReference.Weapon.showBulletShells && weaponReference.Weapon.shootStyle != ShootStyle.Melee && weaponReference.Weapon.bulletGraphics != null)
		{
			PoolManager.Instance.RegisterPool(weaponReference.Weapon.bulletGraphics.gameObject, PoolManager.Instance.BulletGraphicsSize);
		}
	}

	public void SpawnBulletShells()
	{
		if (weaponReference.Weapon == null)
		{
			return;
		}
		bool flag = CFCasingEffects.Emit(weaponReference.Id, weaponReference.MainCamera, context.Transform);
		Transform[] firePoint = context.firePoint;
		foreach (Transform transform in firePoint)
		{
			if (flag || !weaponReference.Weapon.showBulletShells || weaponReference.Weapon.shootStyle == ShootStyle.Melee || !(weaponReference.Weapon.bulletGraphics != null))
			{
				continue;
			}
			Transform transform2 = ((weaponReference.Id.shellEjectPoint != null) ? weaponReference.Id.shellEjectPoint : transform);
			GameObject fromPool = PoolManager.Instance.GetFromPool(weaponReference.Weapon.bulletGraphics.gameObject, transform2.position, Quaternion.identity);
			Rigidbody component = fromPool.GetComponent<Rigidbody>();
			component.mass = 0.008f;
			component.linearVelocity = Vector3.zero;
			component.angularVelocity = Vector3.zero;
			Collider[] componentsInChildren = fromPool.GetComponentsInChildren<Collider>();
			foreach (Collider collider in componentsInChildren)
			{
				Collider[] componentsInChildren2 = context.Transform.GetComponentsInChildren<Collider>();
				foreach (Collider collider2 in componentsInChildren2)
				{
					Physics.IgnoreCollision(collider, collider2, ignore: true);
				}
			}
			float num = Random.Range(-15f, 15f);
			Vector3 force = weaponReference.MainCamera.transform.right * 5f + weaponReference.MainCamera.transform.up * 5f;
			component.AddTorque(weaponReference.MainCamera.transform.right * num, ForceMode.Impulse);
			component.AddForce(force, ForceMode.VelocityChange);
		}
		if (weaponReference.Weapon.timeBetweenShots == 0f)
		{
			SoundManager.Instance.PlaySound(weaponReference.Id.GetFireSFX(), 0f, weaponReference.Weapon.pitchVariationFiringSFX, randomPitch: true);
		}
	}

	private void HandleBulletHoleImpacts(int layer, RaycastHit h)
	{
		if (h.collider == null || (bool)h.collider.GetComponentInParent<CFTeamMember>() || (bool)h.collider.GetComponentInParent<CFDetachedPiece>() || CowsinsUtilities.GatherDamageableParent(h.collider.transform) != null)
		{
			return;
		}
		Quaternion rotation = Quaternion.LookRotation(h.normal);
		Vector3 point = h.point;
		GameObject fromPool = PoolManager.Instance.GetFromPool(settings.impactEffects.GetImpactForLayer(layer), point, Quaternion.identity);
		GameObject gameObject = ((Mathf.Abs(h.normal.y) < 0.6f) ? PoolManager.Instance.GetFromPool(weaponReference.Weapon.bulletHoleImpact.GetBulletHoleForLayer(layer), point, Quaternion.identity) : null);
		if (!(h.collider == null))
		{
			if (fromPool != null)
			{
				fromPool.transform.rotation = rotation;
				fromPool.transform.SetParent(h.collider.transform, worldPositionStays: true);
			}
			if (gameObject != null)
			{
				gameObject.transform.rotation = rotation;
				gameObject.transform.SetParent(h.collider.transform, worldPositionStays: true);
			}
		}
	}
}
