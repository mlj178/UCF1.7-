using UnityEngine;

namespace cowsins;

public class AimBehaviour
{
	private WeaponContext context;

	private InputManager inputManager;

	private IWeaponBehaviourProvider weaponBehaviour;

	private IWeaponReferenceProvider weaponReference;

	private IWeaponEventsProvider weaponEvents;

	private IPlayerMovementStateProvider playerMovement;

	private float aimingOutSpeed;

	private float aimingCamShakeMultiplier;

	private WeaponControllerSettings settings;

	private Weapon_SO weapon => weaponReference.Weapon;

	private WeaponIdentification id => weaponReference.Id;

	private Camera mainCamera => weaponReference.MainCamera;

	private Transform weaponHolder => context.WeaponHolder;

	public AimBehaviour(WeaponContext context)
	{
		this.context = context;
		inputManager = context.InputManager;
		weaponBehaviour = context.Dependencies.WeaponBehaviour;
		weaponReference = context.Dependencies.WeaponReference;
		weaponEvents = context.Dependencies.WeaponEvents;
		playerMovement = context.Dependencies.PlayerMovementState;
		settings = context.Settings;
		weaponEvents.Events.OnSwitchingWeapon.AddListener(ForceAimReset);
	}

	public void Tick()
	{
		if (!weaponBehaviour.IsAiming)
		{
			settings.userEvents.OnStartAim?.Invoke();
			aimingOutSpeed = ((weapon != null) ? id.aimSpeed : 2f);
			weaponEvents.Events.OnAimStart?.Invoke(aimingOutSpeed);
		}
		weaponBehaviour.IsAiming = true;
		aimingCamShakeMultiplier = weapon.camShakeAimMultiplier;
		float num = mainCamera.nearClipPlane + weapon.aimDistance;
		Vector3 vector = mainCamera.transform.position + mainCamera.transform.forward * num;
		Vector3 vector2 = Vector3.zero;
		Attachment current = id.AttachmentState.GetCurrent(AttachmentType.Scope);
		if ((bool)current)
		{
			Scope component = current.GetComponent<Scope>();
			vector2 = mainCamera.transform.TransformVector(component.aimingOffset);
		}
		Vector3 b = vector + vector2;
		if (!weapon.ignoreAimPoint)
		{
			id.aimPoint.position = Vector3.Lerp(id.aimPoint.position, b, id.aimSpeed * Time.deltaTime);
			id.aimPoint.localRotation = Quaternion.Lerp(id.aimPoint.localRotation, Quaternion.Euler(id.aimingRotation), id.aimSpeed * Time.deltaTime);
		}
		weaponEvents.Events.OnAiming?.Invoke();
		settings.userEvents.OnAiming?.Invoke();
	}

	public void Exit()
	{
		if (weaponBehaviour.IsAiming)
		{
			weaponBehaviour.IsAiming = false;
			settings.userEvents.OnStopAim?.Invoke();
			weaponEvents.Events.OnAimStop?.Invoke();
		}
		weaponBehaviour.IsAiming = false;
		aimingCamShakeMultiplier = 1f;
		if (!(id == null) && !(weapon == null))
		{
			if (!weapon.ignoreAimPoint)
			{
				id.aimPoint.localPosition = Vector3.Lerp(id.aimPoint.localPosition, id.originalAimPointPos, id.aimSpeed * Time.deltaTime);
				id.aimPoint.localRotation = Quaternion.Lerp(id.aimPoint.localRotation, Quaternion.Euler(id.originalAimPointRot), aimingOutSpeed * Time.deltaTime);
			}
			weaponHolder.localRotation = Quaternion.Lerp(weaponHolder.transform.localRotation, Quaternion.Euler(Vector3.zero), aimingOutSpeed * Time.deltaTime);
		}
	}

	public void ForceAimReset()
	{
		weaponBehaviour.IsAiming = false;
		if ((bool)weaponReference.Id?.aimPoint)
		{
			weaponReference.Id.aimPoint.localPosition = weaponReference.Id.originalAimPointPos;
			weaponReference.Id.aimPoint.localRotation = Quaternion.Euler(id.originalAimPointRot);
		}
		context.WeaponHolder.localRotation = Quaternion.Euler(Vector3.zero);
	}
}
