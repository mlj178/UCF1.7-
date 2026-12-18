using UnityEngine;

namespace cowsins;

public class PlayerControl : MonoBehaviour, IPlayerControlProvider
{
	private bool controllable = true;

	private bool movementControllable = true;

	private bool cameraControllable = true;

	private bool actionsControllable = true;

	private bool shootingControllable = true;

	private IPlayerStatsProvider playerStatusProvider;

	public bool IsControllable => controllable;

	public bool IsMovementControllable => movementControllable;

	public bool CameraControllable => cameraControllable;

	public bool ActionsControllable => actionsControllable;

	public bool ShootingControllable => shootingControllable;

	private void Awake()
	{
		playerStatusProvider = GetComponent<IPlayerStatsProvider>();
		GrantControl();
	}

	public void GrantCameraControl()
	{
		cameraControllable = true;
	}

	public void LoseCameraControl()
	{
		cameraControllable = false;
	}

	public void GrantControl()
	{
		controllable = true;
		GrantMovementControl();
		GrantCameraControl();
		GrantActionsControl();
		GrantShootingControl();
	}

	public void LoseControl()
	{
		controllable = false;
		LoseMovementControl();
		LoseCameraControl();
		LoseActionsControl();
		LoseShootingControl();
	}

	public void ToggleControl()
	{
		controllable = !controllable;
	}

	public void CheckIfCanGrantControl()
	{
		if (!PauseMenu.isPaused)
		{
			IPlayerStatsProvider playerStatsProvider = playerStatusProvider;
			if (playerStatsProvider == null || !playerStatsProvider.IsDead)
			{
				GrantControl();
			}
		}
	}

	public void GrantMovementControl()
	{
		movementControllable = true;
	}

	public void LoseMovementControl()
	{
		movementControllable = false;
	}

	public void ToggleMovementControl()
	{
		movementControllable = !movementControllable;
	}

	public void GrantActionsControl()
	{
		actionsControllable = true;
	}

	public void LoseActionsControl()
	{
		actionsControllable = false;
	}

	public void ToggleActionsControl()
	{
		actionsControllable = !actionsControllable;
	}

	public void GrantShootingControl()
	{
		shootingControllable = true;
	}

	public void LoseShootingControl()
	{
		shootingControllable = false;
	}

	public void ToggleShootingControl()
	{
		shootingControllable = !shootingControllable;
	}
}
