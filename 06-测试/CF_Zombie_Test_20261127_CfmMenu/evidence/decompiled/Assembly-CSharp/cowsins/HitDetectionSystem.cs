using CFBots;
using UnityEngine;

namespace cowsins;

public class HitDetectionSystem
{
	private WeaponContext context;

	private InputManager inputManager;

	private IWeaponReferenceProvider weaponReference;

	private IWeaponEventsProvider weaponEvents;

	private IPlayerMovementStateProvider playerMovement;

	private WeaponControllerSettings settings;

	private Weapon_SO weapon => weaponReference.Weapon;

	private WeaponIdentification id => weaponReference.Id;

	private Camera mainCamera => weaponReference.MainCamera;

	private Transform weaponHolder => context.WeaponHolder;

	public HitDetectionSystem(WeaponContext context, WeaponControllerSettings settings)
	{
		this.settings = settings;
		foreach (WeaponControllerSettings.ImpactEffectEntry impact in this.settings.impactEffects.impacts)
		{
			if (impact.impact != null)
			{
				PoolManager.Instance.RegisterPool(impact.impact, PoolManager.Instance.WeaponEffectsSize);
			}
		}
		if (this.settings.impactEffects.defaultImpact != null)
		{
			PoolManager.Instance.RegisterPool(this.settings.impactEffects.defaultImpact, PoolManager.Instance.WeaponEffectsSize);
		}
		this.context = context;
		inputManager = context.InputManager;
		weaponReference = context.Dependencies.WeaponReference;
		weaponEvents = context.Dependencies.WeaponEvents;
		playerMovement = context.Dependencies.PlayerMovementState;
		context.Dependencies.WeaponEvents.Events.OnHit.AddListener(Hit);
	}

	public void Hit(int layer, float damage, RaycastHit h, bool damageTarget)
	{
		if (weapon == null || h.collider == null)
		{
			return;
		}
		settings.userEvents.OnHit?.Invoke();
		weaponEvents.Events.OnInstantiateBulletHoleImpact?.Invoke(layer, h);
		if (!damageTarget)
		{
			return;
		}
		CFNanoHitbox component = h.collider.GetComponent<CFNanoHitbox>();
		if ((bool)component && (bool)CFNanoMode.Active)
		{
			component.actor.ReceiveHit(damage, weapon, CFNanoMode.Active.PlayerActor, component.zone, Vector3.Distance(mainCamera.transform.position, h.point));
			return;
		}
		CFBotHitbox component2 = h.collider.GetComponent<CFBotHitbox>();
		if ((bool)component2 && (bool)component2.bot)
		{
			if (component2.head)
			{
				settings.userEvents.OnCriticalHit?.Invoke();
			}
			CFTeamMember componentInParent = context.Transform.GetComponentInParent<CFTeamMember>();
			component2.bot.ReceiveWeaponHit(damage, weapon, component2, componentInParent, Vector3.Distance(mainCamera.transform.position, h.point), (h.point - mainCamera.transform.position).normalized, CFShotContext.ThroughWall);
			return;
		}
		Transform transform = h.collider.transform;
		float num = damage * GetDistanceDamageReduction(transform);
		if (transform.CompareTag("Critical"))
		{
			settings.userEvents.OnCriticalHit?.Invoke();
			IDamageable damageable = CowsinsUtilities.GatherDamageableParent(transform);
			if (damageable != null)
			{
				DamageService.RequestDamage(damageable, num * weapon.criticalDamageMultiplier, isHeadshot: true);
			}
		}
		else if (transform.CompareTag("BodyShot"))
		{
			IDamageable damageable2 = CowsinsUtilities.GatherDamageableParent(transform);
			if (damageable2 != null)
			{
				DamageService.RequestDamage(damageable2, num, isHeadshot: false);
			}
		}
		else
		{
			IDamageable damageable3 = CowsinsUtilities.GatherDamageableParent(transform);
			if (damageable3 != null)
			{
				DamageService.RequestDamage(damageable3, num, isHeadshot: false);
			}
		}
	}

	private float GetDistanceDamageReduction(Transform target)
	{
		if (!weapon.applyDamageReductionBasedOnDistance)
		{
			return 1f;
		}
		if (Vector3.Distance(target.position, context.Transform.position) > weapon.minimumDistanceToApplyDamageReduction)
		{
			return weapon.minimumDistanceToApplyDamageReduction / Vector3.Distance(target.position, context.Transform.position) * weapon.damageReductionMultiplier;
		}
		return 1f;
	}
}
