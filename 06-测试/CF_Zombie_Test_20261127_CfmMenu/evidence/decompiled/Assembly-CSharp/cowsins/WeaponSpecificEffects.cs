using System;
using System.Collections;
using UnityEngine;

namespace cowsins;

public class WeaponSpecificEffects : MonoBehaviour
{
	[Serializable]
	public enum SwayMethod
	{
		Simple,
		PivotBased
	}

	public SwayMethod swayMethod;

	private Action sway;

	[Header("Position")]
	[SerializeField]
	private float amount = 0.02f;

	[SerializeField]
	private float maxAmount = 0.06f;

	[SerializeField]
	private float smoothAmount = 6f;

	[Header("Tilting")]
	[SerializeField]
	private float tiltAmount = 4f;

	[SerializeField]
	private float maxTiltAmount = 5f;

	[SerializeField]
	private float smoothTiltAmount = 12f;

	private Vector3 initialPosition;

	private Quaternion initialRotation;

	private float InputX;

	private float InputY;

	private float playerMultiplier;

	[SerializeField]
	private Transform pivot;

	[SerializeField]
	private float swaySpeed;

	[SerializeField]
	private Vector2 swayMovementAmount;

	[SerializeField]
	private Vector2 swayRotationAmount;

	[SerializeField]
	private float swayTiltAmount;

	[SerializeField]
	private Vector3 tiltRot;

	[SerializeField]
	private Vector3 tiltPosOffset;

	[SerializeField]
	private float tiltSpeed = 8f;

	private Vector3 originalLocalPos;

	private Quaternion originalLocalRot;

	private Coroutine tiltCoroutine;

	private IPlayerMovementStateProvider playerMovement;

	private IWeaponBehaviourProvider weaponController;

	private IPlayerControlProvider playerControl;

	private IPlayerMovementEventsProvider playerMovementEvents;

	private IWeaponEventsProvider weaponEvents;

	private InputManager inputManager;

	private IWeaponReferenceProvider weaponReferences;

	private const float MOUSE_SWAY_DIVISOR = 10f;

	private const float CONTROLLER_SWAY_MULTIPLIER = 2f;

	private const float AIMING_TILT_MULTIPLIER = 5f;

	private const float DEFAULT_TILT_MULTIPLIER = 1f;

	private const float ROTATION_THRESHOLD = 0.1f;

	private const float POSITION_THRESHOLD = 0.01f;

	private void Start()
	{
		if (swayMethod == SwayMethod.Simple)
		{
			initialPosition = base.transform.localPosition;
			initialRotation = base.transform.localRotation;
			sway = SimpleSway;
		}
		else
		{
			sway = PivotSway;
		}
		originalLocalRot = base.transform.localRotation;
		originalLocalPos = base.transform.localPosition;
	}

	public void Initialize(PlayerDependencies playerDependencies)
	{
		Dispose();
		weaponReferences = playerDependencies.WeaponReference;
		playerMovement = playerDependencies.PlayerMovementState;
		weaponController = playerDependencies.WeaponBehaviour;
		playerControl = playerDependencies.PlayerControl;
		inputManager = playerDependencies.InputManager;
		playerMovementEvents = playerDependencies.PlayerMovementEvents;
		weaponEvents = playerDependencies.WeaponEvents;
		playerMovementEvents.Events.OnCrouchStart.AddListener(HandleCrouch);
		playerMovementEvents.Events.OnCrouchStop.AddListener(HandleUnCrouch);
		weaponEvents.Events.OnUnholster.AddListener(HandleCrouchOnUnholster);
		weaponEvents.Events.OnAimStart.AddListener(OnAimStart);
		weaponEvents.Events.OnAimStop.AddListener(OnAimStop);
	}

	public void Dispose()
	{
		if (playerMovementEvents != null)
		{
			playerMovementEvents.Events.OnCrouchStart.RemoveListener(HandleCrouch);
			playerMovementEvents.Events.OnCrouchStop.RemoveListener(HandleUnCrouch);
		}
		if (weaponEvents != null)
		{
			weaponEvents.Events.OnUnholster.RemoveListener(HandleCrouchOnUnholster);
			weaponEvents.Events.OnAimStart.RemoveListener(OnAimStart);
			weaponEvents.Events.OnAimStop.RemoveListener(OnAimStop);
		}
		if (tiltCoroutine != null)
		{
			StopCoroutine(tiltCoroutine);
			tiltCoroutine = null;
		}
	}

	private void Update()
	{
		if (playerControl != null && !(inputManager == null) && weaponController != null && playerControl.IsControllable)
		{
			sway?.Invoke();
		}
	}

	private void SimpleSway()
	{
		CalculateSway();
		MoveSway();
		TiltSway();
	}

	private void CalculateSway()
	{
		InputX = (0f - inputManager.MouseX) / 10f - 2f * inputManager.ControllerX;
		InputY = (0f - inputManager.MouseY) / 10f - 2f * inputManager.ControllerY;
		if (weaponController.IsAiming)
		{
			playerMultiplier = 5f;
		}
		else
		{
			playerMultiplier = 1f;
		}
	}

	private void MoveSway()
	{
		float x = Mathf.Clamp(InputX * amount, 0f - maxAmount, maxAmount) / playerMultiplier;
		float y = Mathf.Clamp(InputY * amount, -1f, 1f) / playerMultiplier;
		Vector3 vector = new Vector3(x, y, 0f);
		base.transform.localPosition = Vector3.Lerp(base.transform.localPosition, vector + initialPosition, Time.fixedDeltaTime * smoothAmount * playerMultiplier);
	}

	private void TiltSway()
	{
		float z = Mathf.Clamp(InputX * tiltAmount, 0f - maxTiltAmount, maxTiltAmount) / playerMultiplier;
		Quaternion quaternion = Quaternion.Euler(0f, 0f, z);
		base.transform.localRotation = Quaternion.Lerp(base.transform.localRotation, quaternion * initialRotation, Time.fixedDeltaTime * smoothTiltAmount * playerMultiplier);
	}

	private void PivotSway()
	{
		HandleSwayLocation();
		HandleSwayRotation();
	}

	private void HandleSwayRotation()
	{
		Camera camera = weaponReferences?.MainCamera;
		if ((bool)camera && (bool)pivot)
		{
			Vector3 right = camera.transform.right;
			right.y = 0f;
			right.Normalize();
			base.transform.RotateAround(pivot.position, new Vector3(0f, 1f, 0f), Time.fixedDeltaTime * swayRotationAmount.x * (0f - inputManager.MouseX));
			base.transform.RotateAround(pivot.position, right, Time.fixedDeltaTime * swayRotationAmount.y * inputManager.MouseY);
			Quaternion quaternion = Quaternion.Lerp(base.transform.localRotation, Quaternion.Euler(new Vector3(base.transform.localRotation.eulerAngles.x, base.transform.localRotation.eulerAngles.y, inputManager.MouseX * swayTiltAmount)), Time.deltaTime * swaySpeed);
			quaternion = Quaternion.Lerp(base.transform.localRotation, Quaternion.Euler(Vector3.zero), Time.deltaTime * swaySpeed);
			base.transform.localRotation = quaternion;
		}
	}

	private void HandleSwayLocation()
	{
		Vector3 b = new Vector3(0f - inputManager.MouseX, inputManager.MouseY, 0f) / 100f;
		b.x = Mathf.Clamp(b.x, -1f, 1f) * swayMovementAmount.x;
		b.y = Mathf.Clamp(b.y, -1f, 1f) * swayMovementAmount.y;
		base.transform.localPosition = Vector3.Lerp(base.transform.localPosition, b, swaySpeed * Time.deltaTime);
	}

	private void HandleCrouchOnUnholster(bool prop, bool prop2)
	{
		if (playerMovement.IsCrouching)
		{
			HandleCrouch();
		}
	}

	private void HandleCrouch()
	{
		if (!weaponController.IsAiming)
		{
			StartCrouchTilt(tiltRot, originalLocalPos + tiltPosOffset);
		}
	}

	private void HandleUnCrouch()
	{
		StartCrouchTilt(originalLocalRot.eulerAngles, originalLocalPos);
	}

	private void OnAimStart(float fov)
	{
		if (playerMovement.IsCrouching)
		{
			StartCrouchTilt(originalLocalRot.eulerAngles, originalLocalPos);
		}
	}

	private void OnAimStop()
	{
		if (playerMovement.IsCrouching)
		{
			StartCrouchTilt(tiltRot, originalLocalPos + tiltPosOffset);
		}
	}

	private void StartCrouchTilt(Vector3 targetRot, Vector3 targetPos)
	{
		if (base.gameObject.activeInHierarchy)
		{
			if (tiltCoroutine != null)
			{
				StopCoroutine(tiltCoroutine);
			}
			tiltCoroutine = StartCoroutine(TiltRoutine(targetRot, targetPos));
		}
	}

	private IEnumerator TiltRoutine(Vector3 targetRotation, Vector3 targetPosition)
	{
		Quaternion targetQuat = Quaternion.Euler(targetRotation);
		while (Quaternion.Angle(base.transform.localRotation, targetQuat) > 0.1f || Vector3.Distance(base.transform.localPosition, targetPosition) > 0.01f)
		{
			base.transform.localRotation = Quaternion.Lerp(base.transform.localRotation, targetQuat, Time.deltaTime * tiltSpeed);
			base.transform.localPosition = Vector3.Lerp(base.transform.localPosition, targetPosition, Time.deltaTime * tiltSpeed);
			yield return null;
		}
		base.transform.localRotation = targetQuat;
		base.transform.localPosition = targetPosition;
		tiltCoroutine = null;
	}
}
