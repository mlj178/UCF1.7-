using System.Collections.Generic;
using CFBots;
using UnityEngine;
using cowsins;

public static class CFArsenalUtility
{
	public static WeaponController Owner(Transform weapon)
	{
		WeaponController componentInParent = weapon.GetComponentInParent<WeaponController>();
		if ((bool)componentInParent)
		{
			return componentInParent;
		}
		WeaponController[] array = Object.FindObjectsByType<WeaponController>();
		foreach (WeaponController weaponController in array)
		{
			if ((bool)weaponController.WeaponHolder && weapon.IsChildOf(weaponController.WeaponHolder))
			{
				return weaponController;
			}
		}
		return null;
	}

	public static void Blast(Vector3 point, float radius, float damage, Transform owner, Weapon_SO sourceWeapon = null)
	{
		if (radius <= 0f || damage <= 0f)
		{
			return;
		}
		HashSet<IDamageable> hashSet = new HashSet<IDamageable>();
		HashSet<CFNanoActor> hashSet2 = new HashSet<CFNanoActor>();
		CFTeamMember cFTeamMember = (owner ? owner.GetComponentInParent<CFTeamMember>() : null);
		Collider[] array = Physics.OverlapSphere(point, radius);
		foreach (Collider collider in array)
		{
			CFNanoActor cFNanoActor = collider.GetComponent<CFNanoHitbox>()?.actor ?? collider.GetComponentInParent<CFNanoActor>();
			if ((bool)cFNanoActor && (bool)CFNanoMode.Active)
			{
				if (hashSet2.Add(cFNanoActor))
				{
					float amount = damage * Mathf.Clamp01(1f - Vector3.Distance(point, cFNanoActor.AimPoint) / radius);
					if (!Physics.Linecast(point, cFNanoActor.AimPoint, CFNanoBrain.WorldMask, QueryTriggerInteraction.Ignore))
					{
						cFNanoActor.ReceiveHit(amount, sourceWeapon, cFTeamMember ? cFTeamMember.GetComponent<CFNanoActor>() : null, CFHitZone.Chest, Vector3.Distance(point, cFNanoActor.AimPoint));
					}
				}
				continue;
			}
			CFBotAgent componentInParent = collider.GetComponentInParent<CFBotAgent>();
			object obj;
			if (!componentInParent)
			{
				obj = CowsinsUtilities.GatherDamageableParent(collider.transform) ?? collider.GetComponent<IDamageable>();
			}
			else
			{
				IDamageable damageable = componentInParent;
				obj = damageable;
			}
			IDamageable damageable2 = (IDamageable)obj;
			if (damageable2 != null && hashSet.Add(damageable2))
			{
				Vector3 vector = (componentInParent ? componentInParent.ChestPoint : collider.ClosestPoint(point));
				float damage2 = damage * Mathf.Clamp01(1f - Vector3.Distance(point, vector) / radius);
				if ((bool)componentInParent)
				{
					componentInParent.ReceiveExplosion(damage2, sourceWeapon, cFTeamMember, (vector - point).normalized);
				}
				else
				{
					DamageService.RequestDamage(damageable2, damage2, isHeadshot: false);
				}
			}
			Rigidbody attachedRigidbody = collider.attachedRigidbody;
			if ((bool)attachedRigidbody && !attachedRigidbody.isKinematic)
			{
				attachedRigidbody.AddExplosionForce(450f, point, radius, 1f);
			}
		}
	}
}
