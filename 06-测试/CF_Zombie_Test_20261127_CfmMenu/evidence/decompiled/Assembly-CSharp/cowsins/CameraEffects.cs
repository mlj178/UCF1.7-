using System.Collections;
using UnityEngine;

namespace cowsins;

public class CameraEffects : MonoBehaviour
{
	[SerializeField]
	[Header("SHARED REFERENCES")]
	private Transform playerCamera;

	[SerializeField]
	private Transform camShakeTarget;

	[SerializeField]
	[Header("TILT")]
	private float tiltSpeed;

	[SerializeField]
	private float tiltAmount;

	[SerializeField]
	[Tooltip("Maximum Head Bob")]
	private float headBobAmplitude = 0.2f;

	[SerializeField]
	[Tooltip("Speed to reach the Maximum Head Bob ( headBobAmplitude)")]
	private float headBobFrequency = 2f;

	[SerializeField]
	[Range(0f, 1f)]
	private float headBobCrouchMultiplier;

	[SerializeField]
	private bool useAdvancedHeadBob = true;

	[SerializeField]
	private Vector3 rotationMultiplier = new Vector3(1f, 0.5f, 0.5f);

	[SerializeField]
	private float translationSpeed = 10f;

	[SerializeField]
	private float rotationSpeed = 10f;

	[SerializeField]
	private Vector3 movementLimit = new Vector3(0.05f, 0.05f, 0.05f);

	[SerializeField]
	private Vector3 bobLimit = new Vector3(0.05f, 0.1f, 0f);

	[SerializeField]
	private float horizontalInclineMultiplier = 0.8f;

	[SerializeField]
	private float forwardInclineMultiplier = 1f;

	private Vector3 landingOffset = Vector3.zero;

	private Vector3 breathingOffset;

	private Quaternion breathingRotation = Quaternion.identity;

	private float bobSpeed;

	private Vector3 bobPos;

	private Vector3 bobRot;

	private Vector3 currentBobPos;

	private Quaternion currentBobRot = Quaternion.identity;

	[SerializeField]
	[Tooltip("Maximum Breathing Amount")]
	[Header("BREATHING EFFECT")]
	private float breathingAmplitude = 0.2f;

	[SerializeField]
	[Tooltip("Breathing Speed")]
	private float breathingFrequency = 2f;

	[SerializeField]
	[Tooltip("Enables Rotation for the Breathing Effect")]
	private bool applyBreathingRotation;

	[SerializeField]
	[Header("LAND CAMERA SHAKE")]
	private float landShakeIntensity;

	[SerializeField]
	private float landShakeDuration;

	[SerializeField]
	[Header("EXPLOSION CAMERA SHAKE")]
	private float explosionTraumaMultiplier = 10f;

	[SerializeField]
	private float explosionPower = 30f;

	[SerializeField]
	private float explosionMovementAmount = 1f;

	[SerializeField]
	private float explosionRotationAmount = 30f;

	private float trauma;

	private float power = 16f;

	private float movementAmount = 0.8f;

	private float rotationAmount = 17f;

	private float traumaDepthMag = 0.6f;

	private float traumaDecay = 1.3f;

	private float timeCounter;

	private Coroutine landingShakeRoutine;

	private IPlayerMovementStateProvider player;

	private IPlayerControlProvider playerControlProvider;

	private IWeaponEventsProvider weaponEvents;

	private Rigidbody rb;

	private InputManager inputManager;

	private Vector3 origPos;

	private Quaternion origRot;

	public float Trauma
	{
		get
		{
			return trauma;
		}
		set
		{
			trauma = Mathf.Clamp01(value);
		}
	}

	public void Initialize(PlayerDependencies playerDependencies)
	{
		player = playerDependencies.PlayerMovementState;
		playerControlProvider = playerDependencies.PlayerControl;
		weaponEvents = playerDependencies.WeaponEvents;
		rb = GetComponent<Rigidbody>();
		inputManager = playerDependencies.InputManager;
		playerDependencies.PlayerMovementEvents.Events.OnLand.AddListener(LandingShake);
		weaponEvents.Events.OnShootShake.AddListener(ShootShake);
	}

	private void OnEnable()
	{
		if (playerCamera == null)
		{
			CowsinsUtilities.LogErrorFormat("No <b><color=cyan>PlayerCamera</color></b> reference found in CameraEffects. Please assign this reference accordingly to fix this error.");
			return;
		}
		if (camShakeTarget == null)
		{
			CowsinsUtilities.LogErrorFormat("No <b><color=cyan>CamShakeTarget</color></b> reference found in CameraEffects. Please assign this reference accordingly to fix this error.");
			return;
		}
		origPos = playerCamera.localPosition;
		origRot = playerCamera.localRotation;
	}

	private void Update()
	{
		if (playerControlProvider != null && playerControlProvider.IsControllable && !(playerCamera == null) && !(camShakeTarget == null))
		{
			playerCamera.localPosition -= landingOffset + breathingOffset;
			playerCamera.localRotation *= Quaternion.Inverse(breathingRotation);
			breathingOffset = Vector3.zero;
			breathingRotation = Quaternion.identity;
			if (useAdvancedHeadBob)
			{
				playerCamera.localPosition -= currentBobPos;
				playerCamera.localRotation *= Quaternion.Inverse(currentBobRot);
			}
			UpdateTilt();
			UpdateHeadBob();
			UpdateBreathing();
			playerCamera.localPosition += landingOffset;
			HandleCamShake();
		}
	}

	private void UpdateTilt()
	{
		if (player.CurrentSpeed != 0f)
		{
			Quaternion b = CalculateTilt();
			playerCamera.localRotation = Quaternion.Lerp(playerCamera.localRotation, b, Time.deltaTime * tiltSpeed);
		}
	}

	private Quaternion CalculateTilt()
	{
		float x = inputManager.X;
		return Quaternion.Euler(new Vector3(inputManager.Y, 0f, 0f - x).normalized * tiltAmount);
	}

	private void UpdateHeadBob()
	{
		if (useAdvancedHeadBob)
		{
			AdvancedHeadBob();
		}
		else
		{
			SimpleHeadBob();
		}
	}

	private void SimpleHeadBob()
	{
		if (player.IsIdle || inputManager.Jumping)
		{
			playerCamera.localPosition = Vector3.Lerp(playerCamera.localPosition, origPos, Time.deltaTime * 2f);
			playerCamera.localRotation = Quaternion.Lerp(playerCamera.localRotation, origRot, Time.deltaTime * 2f);
			return;
		}
		float f = Time.timeSinceLevelLoad * headBobFrequency;
		float num = (player.IsCrouching ? (headBobAmplitude * headBobCrouchMultiplier) : headBobAmplitude);
		float num2 = num * Mathf.Sin(f) / 400f;
		float xAngle = num * Mathf.Cos(f) / 100f;
		playerCamera.position = new Vector3(playerCamera.position.x, playerCamera.position.y + num2, playerCamera.position.z);
		playerCamera.Rotate(xAngle, 0f, 0f, Space.Self);
	}

	private void AdvancedHeadBob()
	{
		if (player.IsIdle || inputManager.Jumping)
		{
			currentBobPos = Vector3.Lerp(currentBobPos, Vector3.zero, Time.deltaTime * translationSpeed);
			currentBobRot = Quaternion.Slerp(currentBobRot, Quaternion.identity, Time.deltaTime * rotationSpeed);
			playerCamera.localPosition += currentBobPos;
			playerCamera.localRotation *= currentBobRot;
			return;
		}
		bobSpeed += Time.deltaTime * (player.CurrentSpeed / 2f) + 0.01f;
		bobPos.x = Mathf.Cos(bobSpeed) * bobLimit.x - inputManager.X * movementLimit.x;
		bobPos.y = Mathf.Sin(bobSpeed) * bobLimit.y;
		if (player.CurrentSpeed > 0f)
		{
			bobPos.y -= rb.linearVelocity.y * movementLimit.y;
		}
		bobPos.z = 0f - inputManager.Y * movementLimit.z;
		bobRot.x = ((inputManager.X != 0f) ? (rotationMultiplier.x * Mathf.Sin(2f * bobSpeed)) : (rotationMultiplier.x * Mathf.Sin(2f * bobSpeed) / 2f));
		bobRot.y = ((inputManager.X != 0f) ? (rotationMultiplier.y * Mathf.Cos(bobSpeed)) : 0f);
		bobRot.z = ((inputManager.X != 0f) ? (rotationMultiplier.z * Mathf.Cos(bobSpeed) * inputManager.X) : 0f);
		bobRot.x += inputManager.Y * forwardInclineMultiplier;
		bobRot.z += inputManager.X * horizontalInclineMultiplier;
		currentBobPos = Vector3.Lerp(currentBobPos, bobPos, Time.deltaTime * translationSpeed);
		currentBobRot = Quaternion.Slerp(currentBobRot, Quaternion.Euler(bobRot), Time.deltaTime * rotationSpeed);
		playerCamera.localPosition += currentBobPos;
		playerCamera.localRotation *= currentBobRot;
	}

	private void UpdateBreathing()
	{
		float f = Time.timeSinceLevelLoad * breathingFrequency;
		float num = breathingAmplitude * Mathf.Sin(f) / 400f;
		float x = breathingAmplitude * Mathf.Cos(f) / 100f;
		breathingOffset = Vector3.up * num;
		playerCamera.localPosition += breathingOffset;
		if (applyBreathingRotation)
		{
			breathingRotation = Quaternion.Euler(x, 0f, 0f);
			playerCamera.localRotation *= breathingRotation;
		}
	}

	private float GetFloat(float seed)
	{
		return (Mathf.PerlinNoise(seed, timeCounter) - 0.5f) * 2f;
	}

	private Vector3 GetVec3()
	{
		return new Vector3(GetFloat(1f), GetFloat(10f), GetFloat(100f) * traumaDepthMag);
	}

	private void HandleCamShake()
	{
		if (Trauma > 0f)
		{
			timeCounter += Time.deltaTime * Mathf.Pow(Trauma, 0.3f) * power;
			Vector3 vector = GetVec3() * movementAmount * Trauma;
			camShakeTarget.localPosition = vector;
			camShakeTarget.localRotation = Quaternion.Euler(vector * rotationAmount);
			Trauma -= Time.deltaTime * traumaDecay * (Trauma + 0.3f);
		}
		else
		{
			Vector3 vector2 = Vector3.Lerp(camShakeTarget.localPosition, Vector3.zero, Time.deltaTime);
			camShakeTarget.localPosition = vector2;
			camShakeTarget.localRotation = Quaternion.Euler(vector2 * rotationAmount);
		}
	}

	public void Shake(float amount, float _power, float _movementAmount, float _rotationAmount)
	{
		Trauma = amount;
		power = _power;
		movementAmount = _movementAmount;
		rotationAmount = _rotationAmount;
	}

	public void ShootShake(float amount)
	{
		Trauma += amount;
		power = 20f;
		movementAmount = 0.8f;
		rotationAmount = 17f;
	}

	public void ExplosionShake(float distance)
	{
		Trauma += explosionTraumaMultiplier / distance;
		power = explosionPower;
		movementAmount = explosionMovementAmount;
		rotationAmount = explosionRotationAmount;
	}

	public void LandingShake()
	{
		if (landingShakeRoutine != null)
		{
			StopCoroutine(landingShakeRoutine);
		}
		landingShakeRoutine = StartCoroutine(LandingShakeRoutine(landShakeIntensity, landShakeDuration));
	}

	private IEnumerator LandingShakeRoutine(float intensity, float duration)
	{
		if (!(playerCamera == null))
		{
			float elapsed = 0f;
			while (elapsed < duration)
			{
				elapsed += Time.deltaTime;
				float num = elapsed / duration;
				float num2 = 16f * num * num * (1f - num) * (1f - num);
				float num3 = 1f;
				float num4 = num2 * num3 * (0f - intensity);
				Vector3 direction = Vector3.up * num4;
				Vector3 vector = playerCamera.parent.InverseTransformDirection(direction);
				landingOffset = vector;
				yield return null;
			}
			landingOffset = Vector3.zero;
		}
	}
}
