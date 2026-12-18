using System;
using System.Collections;
using CFBots;
using UnityEngine;

namespace cowsins;

public class MeleeShootStyle : IShootStyle
{
	private Weapon_SO weapon;

	private WeaponIdentification id;

	private PlayerDependencies playerDependencies;

	private IWeaponEventsProvider weaponEvents;

	private Transform[] firePoint;

	private Camera mainCamera;

	private LayerMask hitLayer;

	private bool canShoot = true;

	private Transform playerRoot;

	public event Action onShoot;

	public MeleeShootStyle(PlayerDependencies playerDependencies, LayerMask hitLayer)
	{
		this.playerDependencies = playerDependencies;
		IWeaponReferenceProvider weaponReference = playerDependencies.WeaponReference;
		weaponEvents = playerDependencies.WeaponEvents;
		weapon = weaponReference.Weapon;
		id = weaponReference.Id;
		firePoint = id.FirePoint;
		mainCamera = weaponReference.MainCamera;
		this.hitLayer = hitLayer;
		playerRoot = playerDependencies.transform.root;
	}

	public void Shoot(float spread, float damageMultiplier, float shakeMultiplier)
	{
		if (canShoot)
		{
			playerDependencies.StartCoroutine(HandleMeleeShotCoroutine(damageMultiplier, shakeMultiplier));
		}
	}

	private IEnumerator HandleMeleeShotCoroutine(float damageMultiplier, float shakeMultiplier)
	{
		canShoot = false;
		Animator animator = id.Animator;
		CowsinsUtilities.ForcePlayAnim(id.GetCurrentShotAnimation(), animator);
		SoundManager.Instance.PlaySound(id.GetFireSFX(), 0f, weapon.pitchVariationFiringSFX, randomPitch: true);
		if (!(weapon == null))
		{
			float seconds = weapon.hitDelay;
			if (weapon.hitDelays != null && weapon.hitDelays.Length > id.CurrentShotIndex)
			{
				seconds = weapon.hitDelays[id.CurrentShotIndex];
			}
			yield return new WaitForSeconds(seconds);
			Melee(weapon, 0f, damageMultiplier);
			playerDependencies.StartCoroutine(AllowShootAfterDelay(weapon.attackRate));
			this.onShoot?.Invoke();
		}
	}

	private void Melee(Weapon_SO weapon, float spread, float damageMultiplier)
	{
		Collider[] array = Physics.OverlapSphere(((id != null) ? id.transform.position : playerDependencies.transform.position) + mainCamera.transform.parent.forward * weapon.attackRange / 2f, weapon.attackRange, hitLayer);
		float damage = weapon.damagePerHit * damageMultiplier;
		Collider[] array2 = array;
		foreach (Collider collider in array2)
		{
			if (collider.transform.root == playerRoot)
			{
				continue;
			}
			CFBotAgent componentInParent = collider.GetComponentInParent<CFBotAgent>();
			if ((bool)componentInParent)
			{
				CFTeamMember component = playerDependencies.GetComponent<CFTeamMember>();
				if (!componentInParent.IsDead && (!component || component.team != componentInParent.member.team))
				{
					Vector3 vector = componentInParent.ChestPoint - mainCamera.transform.position;
					if (!(Vector3.Dot(vector.normalized, mainCamera.transform.forward) < 0.2f) && (!Physics.Raycast(mainCamera.transform.position, vector.normalized, out var hitInfo, vector.magnitude, hitLayer, QueryTriggerInteraction.Ignore) || !(hitInfo.collider.GetComponentInParent<CFBotAgent>() != componentInParent)))
					{
						componentInParent.ReceiveWeaponHit(damage, weapon, null, component, vector.magnitude, vector.normalized);
						break;
					}
				}
				continue;
			}
			if (CowsinsUtilities.IsDamageableHitbox(collider))
			{
				IDamageable damageable = CowsinsUtilities.GatherDamageableParent(collider.transform);
				if (damageable != null)
				{
					DamageService.RequestDamage(damageable, damage, isHeadshot: false);
				}
				break;
			}
			IDamageable component2 = collider.GetComponent<IDamageable>();
			if (component2 != null)
			{
				DamageService.RequestDamage(component2, damage, isHeadshot: false);
				break;
			}
		}
		if (Physics.Raycast(new Ray(mainCamera.transform.position, mainCamera.transform.forward), out var hitInfo2, weapon.attackRange, hitLayer))
		{
			weaponEvents.Events.OnHit?.Invoke(hitInfo2.collider.gameObject.layer, 0f, hitInfo2, arg3: false);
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
