using System.Collections;
using UnityEngine;

namespace cowsins;

public class CrouchTilt : MonoBehaviour
{
	[SerializeField]
	private PlayerDependencies playerDependencies;

	[Tooltip("Rotation desired when crouching")]
	[SerializeField]
	private Vector3 tiltRot;

	[Tooltip("Rotation desired when crouching")]
	[SerializeField]
	private Vector3 tiltPosOffset;

	[Tooltip("Tilting / Rotation velocity")]
	[SerializeField]
	private float tiltSpeed;

	private IWeaponBehaviourProvider wp;

	private Quaternion origRot;

	private Vector3 origPos;

	private Coroutine tiltCoroutine;

	private bool isCrouching;

	private void Start()
	{
		wp = playerDependencies.WeaponBehaviour;
		origRot = base.transform.localRotation;
		origPos = base.transform.localPosition;
		if (playerDependencies.PlayerMovementState != null)
		{
			isCrouching = playerDependencies.PlayerMovementState.IsCrouching;
		}
		playerDependencies.PlayerMovementEvents.Events.OnCrouchStart.AddListener(StartCrouch);
		playerDependencies.PlayerMovementEvents.Events.OnCrouchStop.AddListener(StopCrouch);
		if (wp is IWeaponEventsProvider weaponEventsProvider)
		{
			weaponEventsProvider.Events.OnAimStart.AddListener(OnAimStart);
			weaponEventsProvider.Events.OnAimStop.AddListener(OnAimStop);
		}
	}

	private void OnDisable()
	{
		if (playerDependencies != null && playerDependencies.PlayerMovementEvents != null)
		{
			playerDependencies.PlayerMovementEvents.Events.OnCrouchStart.RemoveListener(StartCrouch);
			playerDependencies.PlayerMovementEvents.Events.OnCrouchStop.RemoveListener(StopCrouch);
		}
		if (wp is IWeaponEventsProvider weaponEventsProvider)
		{
			weaponEventsProvider.Events.OnAimStart.RemoveListener(OnAimStart);
			weaponEventsProvider.Events.OnAimStop.RemoveListener(OnAimStop);
		}
	}

	private void StartCrouch()
	{
		isCrouching = true;
		if (!wp.IsAiming)
		{
			StartTilting(tiltRot, origPos + tiltPosOffset);
		}
	}

	private void StopCrouch()
	{
		isCrouching = false;
		StartTilting(origRot.eulerAngles, origPos);
	}

	private void OnAimStart(float fov)
	{
		if (isCrouching)
		{
			StartTilting(origRot.eulerAngles, origPos);
		}
	}

	private void OnAimStop()
	{
		if (isCrouching)
		{
			StartTilting(tiltRot, origPos + tiltPosOffset);
		}
	}

	private void StartTilting(Vector3 targetRotation, Vector3 targetPosition)
	{
		if (tiltCoroutine != null)
		{
			StopCoroutine(tiltCoroutine);
		}
		tiltCoroutine = StartCoroutine(TiltRoutine(targetRotation, targetPosition));
	}

	private IEnumerator TiltRoutine(Vector3 targetRotation, Vector3 targetPosition)
	{
		while (Quaternion.Angle(base.transform.localRotation, Quaternion.Euler(targetRotation)) > 0.1f || Vector3.Distance(base.transform.localPosition, targetPosition) > 0.01f)
		{
			base.transform.localRotation = Quaternion.Lerp(base.transform.localRotation, Quaternion.Euler(targetRotation), Time.deltaTime * tiltSpeed);
			base.transform.localPosition = Vector3.Lerp(base.transform.localPosition, targetPosition, Time.deltaTime * tiltSpeed);
			yield return null;
		}
	}
}
