using System.Collections;
using UnityEngine;

namespace cowsins;

public class WeaponEffects : MonoBehaviour
{
	[SerializeField]
	private Transform weaponEffectsTransform;

	private IPlayerControlProvider playerControlProvider;

	private IPlayerMovementStateProvider playerMovementProvider;

	private IPlayerMovementEventsProvider playerMovementEvents;

	private IWeaponBehaviourProvider weaponController;

	private Rigidbody rb;

	private InputManager inputManager;

	private Vector3 basePosition;

	private Quaternion baseRotation;

	private Vector3 currentBobPos;

	private Vector3 currentJumpPos;

	private Quaternion currentBobRot;

	private Quaternion currentJumpRot;

	[Header("Bobbing")]
	[SerializeField]
	private Vector3 rotationMultiplier;

	[SerializeField]
	private float translationSpeed;

	[SerializeField]
	private float rotationSpeed;

	[SerializeField]
	private Vector3 movementLimit;

	[SerializeField]
	private Vector3 bobLimit;

	[SerializeField]
	private float aimingMultiplier = 1f;

	[SerializeField]
	private float horizontalInclineMultiplier = 1f;

	[SerializeField]
	private float forwardInclineMultiplier = 1f;

	private float bobSpeed;

	private Vector3 bobPos;

	private Vector3 bobRot;

	[Header("Jump Motion")]
	[SerializeField]
	private AnimationCurve jumpMotion;

	[SerializeField]
	private AnimationCurve groundedMotion;

	[SerializeField]
	private float jumpTranslationSpeed;

	[SerializeField]
	private float jumpRotationSpeed;

	[SerializeField]
	private float jumpMotionDistance = 1f;

	[SerializeField]
	private float jumpMotionRotationAmount = 10f;

	[SerializeField]
	[Min(1f)]
	private float evaluationSpeed = 5f;

	private Coroutine jumpCoroutine;

	private Vector3 jumpOffsetPosition;

	private Quaternion jumpOffsetRotation;

	private void Start()
	{
		if (weaponEffectsTransform == null)
		{
			Debug.LogError("WeaponEffects: weaponEffectsTransform is not assigned in the inspector!", this);
			base.enabled = false;
			return;
		}
		basePosition = weaponEffectsTransform.localPosition;
		baseRotation = weaponEffectsTransform.localRotation;
		currentBobPos = Vector3.zero;
		currentJumpPos = Vector3.zero;
		currentBobRot = Quaternion.identity;
		currentJumpRot = Quaternion.identity;
	}

	public void Initialize(PlayerDependencies playerDependencies)
	{
		playerControlProvider = playerDependencies.PlayerControl;
		playerMovementProvider = playerDependencies.PlayerMovementState;
		playerMovementEvents = playerDependencies.PlayerMovementEvents;
		weaponController = playerDependencies.WeaponBehaviour;
		rb = GetComponent<Rigidbody>();
		inputManager = playerDependencies.InputManager;
		playerMovementEvents.Events.OnJump.AddListener(OnJump);
		playerMovementEvents.Events.OnLand.AddListener(OnLand);
	}

	private void OnDisable()
	{
		if (playerMovementEvents != null)
		{
			playerMovementEvents.Events.OnJump.RemoveListener(OnJump);
			playerMovementEvents.Events.OnLand.RemoveListener(OnLand);
		}
		if (jumpCoroutine != null)
		{
			StopCoroutine(jumpCoroutine);
			jumpCoroutine = null;
		}
	}

	private void OnJump()
	{
		PlayJumpMotion(jumpMotion);
	}

	private void OnLand()
	{
		PlayJumpMotion(groundedMotion);
	}

	private void PlayJumpMotion(AnimationCurve motionCurve)
	{
		if (jumpCoroutine != null)
		{
			StopCoroutine(jumpCoroutine);
		}
		ResetJumpMotion();
		jumpCoroutine = StartCoroutine(ApplyJumpMotion(motionCurve));
	}

	private IEnumerator ApplyJumpMotion(AnimationCurve motionCurve)
	{
		float time = 0f;
		yield return null;
		while (time < 1f)
		{
			time += Time.unscaledDeltaTime * evaluationSpeed;
			float num = motionCurve.Evaluate(time);
			jumpOffsetPosition = new Vector3(0f, num * jumpMotionDistance, 0f);
			jumpOffsetRotation = Quaternion.Euler(num * jumpMotionRotationAmount, 0f, 0f);
			yield return null;
		}
		jumpOffsetPosition = Vector3.zero;
		jumpOffsetRotation = Quaternion.identity;
	}

	private void ResetJumpMotion()
	{
		jumpOffsetPosition = Vector3.zero;
		jumpOffsetRotation = Quaternion.identity;
	}

	private void Update()
	{
		if (playerControlProvider == null)
		{
			return;
		}
		if (playerControlProvider.IsControllable)
		{
			if (playerMovementProvider.Grounded || playerMovementProvider.IsWallRunning)
			{
				UpdateBobbing();
			}
		}
		else
		{
			bobPos = Vector3.zero;
			bobRot = Vector3.zero;
		}
		ApplyCombinedEffects();
	}

	private void UpdateBobbing()
	{
		bool grounded = playerMovementProvider.Grounded;
		bool isWallRunning = playerMovementProvider.IsWallRunning;
		bool flag = grounded || isWallRunning;
		float x = inputManager.X;
		float y = inputManager.Y;
		bool flag2 = !Mathf.Approximately(x, 0f);
		bool num = !Mathf.Approximately(y, 0f);
		bobSpeed += Time.unscaledDeltaTime * (grounded ? (playerMovementProvider.CurrentVelocityMagnitude / 2f) : 1f) + 0.01f;
		float num2 = Mathf.Sin(bobSpeed);
		float num3 = Mathf.Sin(2f * bobSpeed);
		float num4 = Mathf.Cos(bobSpeed);
		bobPos.x = num4 * bobLimit.x * (float)(flag ? 1 : 0) - x * movementLimit.x;
		bobPos.y = num2 * bobLimit.y;
		if (flag)
		{
			bobPos.y -= rb.linearVelocity.y * movementLimit.y;
		}
		bobPos.z = (0f - y) * movementLimit.z;
		bobRot.x = (flag2 ? (rotationMultiplier.x * num3) : (rotationMultiplier.x * num3 / 2f));
		bobRot.y = (flag2 ? (rotationMultiplier.y * num4) : 0f);
		bobRot.z = (flag2 ? (rotationMultiplier.z * num4 * x) : 0f);
		if (flag2)
		{
			bobRot.z += horizontalInclineMultiplier * x;
		}
		if (num)
		{
			bobRot.x += forwardInclineMultiplier * y;
		}
		float num5 = (weaponController.IsAiming ? aimingMultiplier : 1f);
		bobPos *= num5;
		bobRot *= num5;
	}

	private void ApplyCombinedEffects()
	{
		currentBobPos = Vector3.Lerp(currentBobPos, bobPos, Time.unscaledDeltaTime * translationSpeed);
		currentBobRot = Quaternion.Slerp(currentBobRot, Quaternion.Euler(bobRot), Time.unscaledDeltaTime * rotationSpeed);
		currentJumpPos = Vector3.Lerp(currentJumpPos, jumpOffsetPosition, Time.unscaledDeltaTime * jumpTranslationSpeed);
		currentJumpRot = Quaternion.Slerp(currentJumpRot, jumpOffsetRotation, Time.unscaledDeltaTime * jumpRotationSpeed);
		Vector3 vector = currentBobPos + currentJumpPos;
		Vector3 localPosition = basePosition + vector;
		Quaternion localRotation = baseRotation * currentBobRot * currentJumpRot;
		weaponEffectsTransform.localPosition = localPosition;
		weaponEffectsTransform.localRotation = localRotation;
	}
}
