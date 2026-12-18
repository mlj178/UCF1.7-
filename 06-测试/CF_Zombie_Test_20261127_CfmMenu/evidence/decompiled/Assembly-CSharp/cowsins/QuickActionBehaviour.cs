using System.Collections;
using UnityEngine;

namespace cowsins;

public class QuickActionBehaviour
{
	private WeaponContext context;

	private InputManager inputManager;

	private IWeaponBehaviourProvider weaponBehaviour;

	private IWeaponReferenceProvider weaponReference;

	private IPlayerMovementStateProvider playerMovement;

	private IPlayerControlProvider playerControl;

	private IWeaponEventsProvider weaponEvents;

	private IPlayerMultipliers playerMultipliers;

	private WeaponControllerSettings settings;

	private Coroutine meleeCoroutine;

	private Coroutine reEnableMeleeCoroutine;

	private readonly Collider[] meleeHitColliders = new Collider[10];

	private Transform playerRoot;

	private Weapon_SO weapon => weaponReference.Weapon;

	private WeaponIdentification id => weaponReference.Id;

	private Camera mainCamera => weaponReference.MainCamera;

	private Transform weaponHolder => context.WeaponHolder;

	private MonoBehaviour CoroutineRunner => context.CoroutineRunner;

	public QuickActionBehaviour(WeaponContext context)
	{
		this.context = context;
		inputManager = context.InputManager;
		weaponBehaviour = context.Dependencies.WeaponBehaviour;
		weaponReference = context.Dependencies.WeaponReference;
		playerMovement = context.Dependencies.PlayerMovementState;
		playerControl = context.Dependencies.PlayerControl;
		weaponEvents = context.Dependencies.WeaponEvents;
		playerMultipliers = context.Dependencies.PlayerMultipliers;
		settings = context.Settings;
		weaponBehaviour.IsMeleeAvailable = true;
		playerRoot = context.Transform.root;
	}

	public bool CanExecute()
	{
		if (playerControl.IsControllable && playerControl.ActionsControllable && settings.canMelee && weaponBehaviour.IsMeleeAvailable)
		{
			return !playerMovement.IsClimbing;
		}
		return false;
	}

	public void SecondaryMeleeAttack()
	{
		weaponBehaviour.IsMeleeAvailable = false;
		settings.meleeObject.SetActive(value: true);
		if (meleeCoroutine != null)
		{
			CoroutineRunner.StopCoroutine(meleeCoroutine);
		}
		meleeCoroutine = CoroutineRunner.StartCoroutine(MeleeRoutine());
		weaponEvents.Events.OnSecondaryAttack?.Invoke(settings.meleeHeadBone);
		if (settings.meleeAudioClip != null && context.AudioSource != null)
		{
			context.AudioSource.PlayOneShot(settings.meleeAudioClip);
		}
	}

	private IEnumerator MeleeRoutine()
	{
		yield return new WaitForSeconds(settings.meleeDelay);
		Melee();
	}

	private void Melee()
	{
		settings.userEvents.OnSecondaryMelee?.Invoke();
		MeleeAttack(settings.meleeRange, settings.meleeAttackDamage);
		weaponEvents.Events.OnShootShake?.Invoke(settings.meleeCamShakeAmount * weaponBehaviour.AimingCamShakeMultiplier * weaponBehaviour.CrouchingCamShakeMultiplier);
	}

	public void FinishMelee()
	{
		settings.meleeObject.SetActive(value: false);
		if (reEnableMeleeCoroutine != null)
		{
			CoroutineRunner.StopCoroutine(reEnableMeleeCoroutine);
		}
		reEnableMeleeCoroutine = CoroutineRunner.StartCoroutine(ReEnableMeleeRoutine());
	}

	private IEnumerator ReEnableMeleeRoutine()
	{
		yield return new WaitForSeconds(settings.reEnableMeleeAfterAction);
		weaponBehaviour.IsMeleeAvailable = true;
	}

	private void MeleeAttack(float attackRange, float damage)
	{
		int num = Physics.OverlapSphereNonAlloc(((id != null) ? id.transform.position : context.Transform.position) + mainCamera.transform.parent.forward * attackRange / 2f, attackRange, meleeHitColliders, settings.hitLayer);
		float damage2 = damage * playerMultipliers.DamageMultiplier.Value;
		for (int i = 0; i < num; i++)
		{
			Collider collider = meleeHitColliders[i];
			if (CowsinsUtilities.IsDamageableHitbox(collider))
			{
				IDamageable damageable = CowsinsUtilities.GatherDamageableParent(collider.transform);
				if (damageable != null)
				{
					DamageService.RequestDamage(damageable, damage2, isHeadshot: false);
				}
				break;
			}
			if (collider.TryGetComponent<IDamageable>(out var component))
			{
				DamageService.RequestDamage(component, damage2, isHeadshot: false);
				break;
			}
		}
		if (Physics.Raycast(new Ray(mainCamera.transform.position, mainCamera.transform.forward), out var hitInfo, attackRange, settings.hitLayer))
		{
			weaponEvents.Events.OnHit?.Invoke(hitInfo.collider.gameObject.layer, 0f, hitInfo, arg3: false);
		}
	}
}
