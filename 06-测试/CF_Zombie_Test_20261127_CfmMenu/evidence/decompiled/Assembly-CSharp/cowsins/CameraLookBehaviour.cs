using CFBots;
using UnityEngine;
using cowsins.Settings;

namespace cowsins;

public class CameraLookBehaviour
{
	private MovementContext context;

	private InputManager inputManager;

	private Rigidbody rb;

	private Transform camera;

	private IPlayerMovementStateProvider playerMovement;

	private IPlayerMovementEventsProvider playerEvents;

	private IWeaponBehaviourProvider weaponBehaviourProvider;

	private IWeaponReferenceProvider weaponReference;

	private IWeaponRecoilProvider weaponRecoil;

	private PlayerMovementSettings playerSettings;

	private float cameraPitch;

	private float cameraYaw;

	private float cameraRoll;

	private float recoilPitchApplied;

	private float recoilYawApplied;

	private Vector2 cfCameraApplied;

	private WeaponIdentification cfCachedId;

	private CFRecoil cfRecoil;

	private float currentSensX;

	private float currentSensY;

	private float currentControllerSensX;

	private float currentControllerSensY;

	private bool invertYLook;

	private bool invertYLookController;

	private Transform currentAimAssistTarget;

	private float targetLockTimer;

	private PlayerOrientation orientation => playerMovement.Orientation;

	public CameraLookBehaviour(MovementContext context)
	{
		this.context = context;
		rb = context.Rigidbody;
		camera = context.Camera;
		inputManager = context.InputManager;
		playerMovement = context.Dependencies.PlayerMovementState;
		playerEvents = context.Dependencies.PlayerMovementEvents;
		weaponBehaviourProvider = context.Dependencies.WeaponBehaviour;
		weaponReference = context.Dependencies.WeaponReference;
		weaponRecoil = context.Dependencies.WeaponRecoil;
		playerSettings = context.Settings;
		GatherSensitivityValues();
		if (GameSettingsManager.Instance != null)
		{
			GameSettingsManager.Instance.OnSettingsLoaded += GatherSensitivityValues;
			GameSettingsManager.Instance.OnSettingsReset += GatherSensitivityValues;
			GameSettingsManager.Instance.OnSettingsApplied += GatherSensitivityValues;
		}
	}

	public void Dispose()
	{
		if (GameSettingsManager.Instance != null)
		{
			GameSettingsManager.Instance.OnSettingsLoaded -= GatherSensitivityValues;
			GameSettingsManager.Instance.OnSettingsReset -= GatherSensitivityValues;
			GameSettingsManager.Instance.OnSettingsApplied -= GatherSensitivityValues;
		}
	}

	public void Tick()
	{
		if (camera == null)
		{
			return;
		}
		int sensYInverted = ((!invertYLook) ? 1 : (-1));
		int sensYInvertedController = (invertYLookController ? 1 : (-1));
		float num = (weaponBehaviourProvider.IsAiming ? playerSettings.aimingSensitivityMultiplier : 1f) * CFNanoHeroRuntime.LocalMouseScale;
		if ((bool)weaponReference.Id)
		{
			CFScopedView component = weaponReference.Id.GetComponent<CFScopedView>();
			if ((bool)component)
			{
				num *= component.MouseSensitivityScale;
			}
		}
		float num2 = inputManager.GatherRawMouseX(currentSensX, currentControllerSensX);
		float num3 = inputManager.GatherRawMouseY(sensYInverted, sensYInvertedController, currentSensY, currentControllerSensY);
		float num4 = num2 * num;
		float num5 = num3 * num;
		if (cfCachedId != weaponReference.Id)
		{
			cfCachedId = weaponReference.Id;
			cfRecoil = (cfCachedId ? cfCachedId.GetComponent<CFRecoil>() : null);
		}
		CFHeroGunRecoil component2 = context.Dependencies.GetComponent<CFHeroGunRecoil>();
		if (((bool)component2 && component2.Active) || ((bool)cfRecoil && cfRecoil.Equipped))
		{
			Vector2 appliedCameraDegrees = (((bool)component2 && component2.Active) ? component2.CameraDegrees : cfRecoil.CameraDegrees);
			cameraYaw = camera.rotation.eulerAngles.y + num4 + appliedCameraDegrees.y - cfCameraApplied.y;
			cameraPitch += 0f - num5 + appliedCameraDegrees.x - cfCameraApplied.x;
			cfCameraApplied = appliedCameraDegrees;
			if ((bool)cfRecoil && cfRecoil.Equipped)
			{
				cfRecoil.AppliedCameraDegrees = appliedCameraDegrees;
			}
			recoilYawApplied = (recoilPitchApplied = 0f);
		}
		else
		{
			if (cfCameraApplied != Vector2.zero)
			{
				camera.rotation = Quaternion.Euler(camera.eulerAngles.x, camera.eulerAngles.y - cfCameraApplied.y, camera.eulerAngles.z);
				cameraPitch -= cfCameraApplied.x;
				cfCameraApplied = Vector2.zero;
			}
			bool isRecoilRecovering = weaponRecoil.IsRecoilRecovering;
			float num6 = (isRecoilRecovering ? 0f : (weaponRecoil.RecoilYawOffset * Time.deltaTime));
			float num7 = (isRecoilRecovering ? 0f : (weaponRecoil.RecoilPitchOffset * Time.deltaTime));
			recoilYawApplied = Compensate(recoilYawApplied, num4);
			recoilPitchApplied = Compensate(recoilPitchApplied, 0f - num5);
			recoilYawApplied += num6;
			recoilPitchApplied += num7;
			float num8 = 0f;
			float num9 = 0f;
			if (isRecoilRecovering)
			{
				float num10 = 1f - Mathf.Exp((0f - weaponRecoil.RecoilRecoverySpeed) * Time.deltaTime);
				num8 = recoilYawApplied * num10;
				num9 = recoilPitchApplied * num10;
				recoilYawApplied -= num8;
				recoilPitchApplied -= num9;
			}
			cameraYaw = camera.rotation.eulerAngles.y + num4 + num6 - num8;
			cameraPitch += 0f - num5 + num7 - num9;
		}
		cameraPitch = Mathf.Clamp(cameraPitch, 0f - playerSettings.maxCameraAngle, playerSettings.maxCameraAngle);
		CalculateCameraRoll();
		ApplyCameraRotation();
		HandleAimAssist();
	}

	private static float Compensate(float applied, float input)
	{
		if (applied * input >= 0f)
		{
			return applied;
		}
		if (!(applied > 0f))
		{
			return Mathf.Min(0f, applied + input);
		}
		return Mathf.Max(0f, applied + input);
	}

	public void VerticalLook()
	{
		if (PauseMenu.isPaused || !playerSettings.allowVerticalLookWhileClimbing)
		{
			return;
		}
		int sensYInverted = ((!invertYLook) ? 1 : (-1));
		int sensYInvertedController = ((!invertYLookController) ? 1 : (-1));
		float num = (weaponBehaviourProvider.IsAiming ? playerSettings.aimingSensitivityMultiplier : 1f) * CFNanoHeroRuntime.LocalMouseScale;
		if ((bool)weaponReference.Id)
		{
			CFScopedView component = weaponReference.Id.GetComponent<CFScopedView>();
			if ((bool)component)
			{
				num *= component.MouseSensitivityScale;
			}
		}
		float num2 = inputManager.GatherRawMouseY(sensYInverted, sensYInvertedController, currentSensY, currentControllerSensY) * num;
		cameraPitch -= num2;
		cameraPitch = Mathf.Clamp(cameraPitch, 0f - playerSettings.maxCameraAngle, playerSettings.maxCameraAngle);
		ApplyCameraRotation();
	}

	private void ApplyCameraRotation()
	{
		camera.rotation = Quaternion.Euler(cameraPitch, cameraYaw, cameraRoll);
		orientation.UpdateOrientation(context.Rigidbody.transform.position, cameraYaw);
	}

	private void CalculateCameraRoll()
	{
		if (playerMovement.IsWallRunning)
		{
			cameraRoll = (context.WallLeft ? Mathf.Lerp(cameraRoll, 0f - playerSettings.wallrunCameraTiltAmount, Time.deltaTime * playerSettings.cameraTiltTransitionSpeed) : Mathf.Lerp(cameraRoll, playerSettings.wallrunCameraTiltAmount, Time.deltaTime * playerSettings.cameraTiltTransitionSpeed));
		}
		else if (playerMovement.IsCrouching && playerMovement.CurrentSpeed >= playerMovement.WalkSpeed && playerEvents.Events.InvokeAllowSlide() && !context.HasJumped)
		{
			cameraRoll = Mathf.Lerp(cameraRoll, playerSettings.slidingCameraTiltAmount, Time.deltaTime * playerSettings.cameraTiltTransitionSpeed);
		}
		else
		{
			cameraRoll = Mathf.Lerp(cameraRoll, 0f, Time.deltaTime * playerSettings.cameraTiltTransitionSpeed);
		}
	}

	private void HandleAimAssist()
	{
		if (!playerSettings.applyAimAssist || (playerSettings.assistOnlyWithWeapons && weaponReference.Weapon == null))
		{
			return;
		}
		if (playerSettings.assistOnlyWhenAiming && !weaponBehaviourProvider.IsAiming)
		{
			currentAimAssistTarget = null;
			return;
		}
		Transform transform = null;
		if (currentAimAssistTarget != null && targetLockTimer > 0f)
		{
			float num = Vector3.Distance(currentAimAssistTarget.position, rb.transform.position);
			float num2 = Vector3.Angle(to: (GetTargetAimPoint(currentAimAssistTarget) - camera.position).normalized, from: camera.forward);
			if (num <= playerSettings.maximumDistanceToAssistAim && num2 <= playerSettings.aimAssistActivationAngle * 2f)
			{
				transform = currentAimAssistTarget;
				targetLockTimer -= Time.deltaTime;
			}
			else
			{
				currentAimAssistTarget = null;
				targetLockTimer = 0f;
			}
		}
		if (transform == null)
		{
			transform = AimAssistHit();
			if (!(transform != null))
			{
				currentAimAssistTarget = null;
				return;
			}
			currentAimAssistTarget = transform;
			targetLockTimer = playerSettings.targetLockDuration;
		}
		float num3 = Vector3.Distance(transform.position, rb.transform.position);
		Vector3 normalized = (GetTargetAimPoint(transform) - camera.position).normalized;
		float num4 = Vector3.Angle(camera.forward, normalized);
		if (num4 > playerSettings.aimAssistActivationAngle)
		{
			currentAimAssistTarget = null;
			return;
		}
		float num5 = 1f - Mathf.Clamp01(num3 / playerSettings.maximumDistanceToAssistAim);
		float num6 = 1f - Mathf.Clamp01(num4 / playerSettings.aimAssistActivationAngle);
		if (playerSettings.aimAssistFalloffCurve != null && playerSettings.aimAssistFalloffCurve.keys.Length != 0)
		{
			num5 = playerSettings.aimAssistFalloffCurve.Evaluate(num3 / playerSettings.maximumDistanceToAssistAim);
		}
		float num7 = num5 * num6;
		if (num7 > 0.01f)
		{
			Quaternion b = Quaternion.LookRotation(normalized);
			camera.rotation = Quaternion.Slerp(camera.rotation, b, Time.deltaTime * playerSettings.aimAssistSpeed * num7);
			Vector3 eulerAngles = camera.rotation.eulerAngles;
			cameraYaw = eulerAngles.y;
			cameraPitch = eulerAngles.x;
			if (cameraPitch > 180f)
			{
				cameraPitch -= 360f;
			}
		}
	}

	private Transform AimAssistHit()
	{
		float radius = ((weaponReference.Weapon != null) ? ((float)weaponReference.Weapon.bulletRange) : 40f);
		Collider[] array = Physics.OverlapSphere(camera.position, radius, LayerMask.GetMask("Enemy"));
		if (array.Length == 0)
		{
			return null;
		}
		Transform result = null;
		float num = float.MaxValue;
		Collider[] array2 = array;
		foreach (Collider collider in array2)
		{
			Vector3 targetAimPoint = GetTargetAimPoint(collider.transform);
			int layerMask = (int)playerSettings.whatIsGround & ~LayerMask.GetMask("Enemy");
			if (Physics.Linecast(camera.position, targetAimPoint, out var _, layerMask))
			{
				continue;
			}
			Vector3 vector = Camera.main.WorldToViewportPoint(targetAimPoint);
			if (vector.z < 0f || vector.x < 0f || vector.x > 1f || vector.y < 0f || vector.y > 1f)
			{
				continue;
			}
			Vector3 normalized = (targetAimPoint - camera.position).normalized;
			float num2 = Vector3.Angle(camera.forward, normalized);
			if (!(num2 > playerSettings.aimAssistActivationAngle))
			{
				float num3 = Vector3.Distance(camera.position, targetAimPoint);
				float num4 = num2 + num3 * 0.05f;
				if (num4 < num)
				{
					num = num4;
					result = collider.transform;
				}
			}
		}
		return result;
	}

	private Vector3 GetTargetAimPoint(Transform target)
	{
		if (target.TryGetComponent<Collider>(out var component))
		{
			Vector3 center = component.bounds.center;
			float num = component.bounds.extents.y * playerSettings.aimAssistHeightMultiplier;
			return new Vector3(center.x, center.y + num, center.z);
		}
		return target.position + Vector3.up * playerSettings.aimAssistDefaultHeightOffset;
	}

	private void GatherSensitivityValues()
	{
		GameSettingsManager instance = GameSettingsManager.Instance;
		if ((bool)instance)
		{
			currentSensX = instance.Controls.MouseSensitivityX.Value;
			currentSensY = instance.Controls.MouseSensitivityY.Value;
			currentControllerSensX = instance.Controls.ControllerSensitivityX.Value;
			currentControllerSensY = instance.Controls.ControllerSensitivityY.Value;
			invertYLook = instance.Controls.InvertY.Value;
			invertYLookController = instance.Controls.InvertYController.Value;
		}
		else
		{
			currentSensX = playerSettings.sensitivityX;
			currentSensY = playerSettings.sensitivityY;
			currentControllerSensX = playerSettings.controllerSensitivityX;
			currentControllerSensY = playerSettings.controllerSensitivityY;
			invertYLook = playerSettings.invertYSensitivity;
			invertYLookController = playerSettings.invertYControllerSensitivity;
		}
	}
}
