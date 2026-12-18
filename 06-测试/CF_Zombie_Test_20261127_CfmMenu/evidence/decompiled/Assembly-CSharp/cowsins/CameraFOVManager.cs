using UnityEngine;

namespace cowsins;

public class CameraFOVManager : MonoBehaviour
{
	private float normalFOV;

	private float wallrunningFOV;

	private float runningFOV;

	private Camera cam;

	private IPlayerMovementStateProvider playerMovement;

	private IWeaponReferenceProvider weaponReference;

	private IWeaponBehaviourProvider weaponBehaviour;

	private IWeaponEventsProvider weaponEvents;

	private float targetFOV;

	private float lerpSpeed;

	public void Initialize(PlayerDependencies playerDependencies)
	{
		cam = GetComponent<Camera>();
		playerMovement = playerDependencies.PlayerMovementState;
		weaponReference = playerDependencies.WeaponReference;
		weaponBehaviour = playerDependencies.WeaponBehaviour;
		weaponEvents = playerDependencies.WeaponEvents;
		normalFOV = playerMovement.NormalFOV;
		wallrunningFOV = playerMovement.WallRunningFOV;
		runningFOV = playerMovement.RunningFOV;
		targetFOV = normalFOV;
		cam.fieldOfView = normalFOV;
		playerDependencies.PlayerMovementEvents.Events.OnWallRunStart.AddListener(SetFOVToWallrun);
		playerDependencies.PlayerMovementEvents.Events.OnWallRunStop.AddListener(SetFOVToNormal);
		weaponEvents.Events.OnAimStop.AddListener(OnAimStop);
		weaponEvents.Events.OnAimStart.AddListener(OnAimStart);
		weaponEvents.Events.OnShootApplyFOV.AddListener(ForceAddFOV);
		weaponEvents.Events.OnSelectWeapon.AddListener(SetFOVOnUnholster);
	}

	private void Update()
	{
		CFScopedView cFScopedView = CurrentCFScope();
		if ((bool)cFScopedView && cFScopedView.ZoomLevel > 0)
		{
			SetImmediate(cFScopedView.TargetFOV);
		}
		else
		{
			cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, targetFOV, Time.deltaTime * lerpSpeed);
		}
	}

	private CFScopedView CurrentCFScope()
	{
		if (!(weaponReference?.Id))
		{
			return null;
		}
		return weaponReference.Id.GetComponent<CFScopedView>();
	}

	public void SetImmediate(float fov)
	{
		targetFOV = fov;
		cam.fieldOfView = fov;
	}

	private bool AllowChangeFOV()
	{
		if (weaponBehaviour.IsAiming)
		{
			return weaponReference.Weapon != null;
		}
		return false;
	}

	public void SetFOV(float fov, float speed)
	{
		if (!AllowChangeFOV())
		{
			targetFOV = fov;
			lerpSpeed = speed;
		}
	}

	public void SetFOV(float? fov)
	{
		if (!AllowChangeFOV())
		{
			targetFOV = fov.Value;
			lerpSpeed = playerMovement.FadeFOVAmount;
		}
	}

	public void ForceAddFOV(float fov)
	{
		if (!CurrentCFScope() || CurrentCFScope().ZoomLevel <= 0)
		{
			cam.fieldOfView -= fov;
			lerpSpeed = playerMovement.FadeFOVAmount;
		}
	}

	public void SetFOVToNormal()
	{
		SetFOV(normalFOV);
	}

	public void SetFOVToWallrun()
	{
		SetFOV(wallrunningFOV);
	}

	public void SetFOVToRun()
	{
		SetFOV(runningFOV);
	}

	private void OnAimStart(float aimingOutSpeed)
	{
		Weapon_SO weapon = weaponReference.Weapon;
		if (!(weapon == null))
		{
			CFScopedView cFScopedView = CurrentCFScope();
			if ((bool)cFScopedView)
			{
				SetImmediate(cFScopedView.TargetFOV);
			}
			else
			{
				SetFOV(weapon.aimingFOV, aimingOutSpeed);
			}
		}
	}

	private void OnAimStop()
	{
		if ((bool)CurrentCFScope())
		{
			SetImmediate(playerMovement.NormalFOV);
		}
		else
		{
			SetFOV(playerMovement.IsWallRunning ? playerMovement.WallRunningFOV : playerMovement.NormalFOV);
		}
	}

	private void SetFOVOnUnholster()
	{
		SetFOV((weaponBehaviour.IsAiming && weaponReference.Weapon != null) ? weaponReference.Weapon.aimingFOV : playerMovement.NormalFOV);
	}
}
