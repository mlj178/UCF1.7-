using UnityEngine;
using cowsins;

public class VelocityHandlerBehaviour
{
	private MovementContext context;

	private Rigidbody rb;

	private InputManager inputManager;

	private IPlayerMovementStateProvider playerMovement;

	private IPlayerMovementEventsProvider playerMovementEvents;

	private IWeaponReferenceProvider weaponReference;

	private IWeaponBehaviourProvider weaponBehaviour;

	private IWeaponBehaviourProvider weaponController;

	private IWeaponEventsProvider weaponEvents;

	private IPlayerControlProvider playerControl;

	private PlayerMovementSettings playerSettings;

	private PlayerOrientation orientation => playerMovement?.Orientation;

	public VelocityHandlerBehaviour(MovementContext context)
	{
		this.context = context;
		rb = context.Rigidbody;
		inputManager = context.InputManager;
		playerMovement = context.Dependencies.PlayerMovementState;
		playerMovementEvents = context.Dependencies.PlayerMovementEvents;
		weaponReference = context.Dependencies.WeaponReference;
		weaponBehaviour = context.Dependencies.WeaponBehaviour;
		weaponController = context.Dependencies.WeaponBehaviour;
		weaponEvents = context.Dependencies.WeaponEvents;
		playerControl = context.Dependencies.PlayerControl;
		playerSettings = context.Settings;
		playerMovementEvents.Events.OnMovingToIdle.AddListener(HandleIdle);
		playerMovementEvents.Events.OnIdleToMove.AddListener(HandleMoving);
		playerMovementEvents.Events.OnCrouching.AddListener(HandleCrouching);
		playerMovementEvents.Events.OnCrouchStop.AddListener(HandleMoving);
		inputManager.OnSprintPressed += HandleSprintStart;
		inputManager.OnSprintReleased += HandleIdle;
		inputManager.OnMoveInputChanged += HandleMoving;
		inputManager.OnShoot += HandleShootStart;
		inputManager.OnStopShoot += HandleShootStop;
		playerMovementEvents.Events.OnStaminaDepleted.AddListener(HandleStaminaDepleted);
		weaponEvents.Events.OnAimStart.AddListener(HandleAimStart);
		weaponEvents.Events.OnAimStop.AddListener(HandleAimStop);
	}

	public void Dispose()
	{
		playerMovementEvents.Events.OnMovingToIdle.RemoveListener(HandleIdle);
		playerMovementEvents.Events.OnIdleToMove.RemoveListener(HandleMoving);
		playerMovementEvents.Events.OnCrouching.RemoveListener(HandleCrouching);
		playerMovementEvents.Events.OnCrouchStop.RemoveListener(HandleMoving);
		inputManager.OnSprintPressed -= HandleSprintStart;
		inputManager.OnSprintReleased -= HandleIdle;
		inputManager.OnMoveInputChanged -= HandleMoving;
		inputManager.OnShoot -= HandleShootStart;
		inputManager.OnStopShoot -= HandleShootStop;
		playerMovementEvents.Events.OnStaminaDepleted.RemoveListener(HandleStaminaDepleted);
		weaponEvents.Events.OnAimStart.RemoveListener(HandleAimStart);
		weaponEvents.Events.OnAimStop.RemoveListener(HandleAimStop);
	}

	private void HandleAimStart(float prop)
	{
		if (!(weaponReference.Weapon == null))
		{
			if (weaponReference.Weapon.setMovementSpeedWhileAiming)
			{
				playerMovement.CurrentSpeed = weaponReference.Weapon.movementSpeedWhileAiming;
			}
			else
			{
				playerMovement.CurrentSpeed = (playerSettings.autoRun ? playerMovement.RunSpeed : playerMovement.WalkSpeed);
			}
		}
	}

	private void HandleAimStop()
	{
		if (inputManager.Sprinting)
		{
			HandleSprintStart();
		}
		else
		{
			HandleIdle();
		}
	}

	private void HandleIdle()
	{
		if (!playerMovement.IsCrouching || !(playerMovement.CurrentSpeed > playerMovement.CrouchSpeed))
		{
			playerMovement.CurrentSpeed = playerMovement.WalkSpeed;
			SetFOVToNormal();
		}
	}

	private void HandleMoving()
	{
		if (!weaponBehaviour.IsAiming && !playerMovement.IsCrouching)
		{
			if (inputManager.Sprinting || playerSettings.autoRun)
			{
				HandleSprintStart();
			}
			else
			{
				HandleIdle();
			}
		}
	}

	private void HandleSprintStart()
	{
		if (playerSettings.alternateCrouch && playerMovement.IsCrouching)
		{
			inputManager.ForceUncrouch();
		}
		if (context.EnoughStaminaToRun && !weaponBehaviour.IsAiming && !playerMovement.IsCrouching)
		{
			if (CanSprint())
			{
				playerMovement.CurrentSpeed = playerMovement.RunSpeed;
				SetFOVToSprint();
				playerSettings.events.OnSprint?.Invoke();
			}
			else
			{
				HandleIdle();
			}
		}
	}

	private void HandleShootStart()
	{
		if (!(weaponReference.Weapon == null))
		{
			HandleMoving();
		}
	}

	private void HandleShootStop()
	{
		if (!(weaponReference.Weapon == null))
		{
			HandleMoving();
		}
	}

	private void HandleCrouching()
	{
		if (inputManager.Crouching)
		{
			playerMovement.CurrentSpeed = Mathf.MoveTowards(playerMovement.CurrentSpeed, playerMovement.CrouchSpeed, Time.deltaTime * playerSettings.crouchTransitionSpeed);
		}
	}

	private void HandleStaminaDepleted()
	{
		if (playerMovement.CurrentSpeed >= playerMovement.RunSpeed)
		{
			HandleIdle();
		}
	}

	private bool CanSprint()
	{
		bool flag = inputManager.Y > 0f;
		bool flag2 = inputManager.Y < 0f;
		bool flag3 = inputManager.X != 0f;
		if (inputManager.Shooting && weaponReference.Weapon != null && !playerSettings.canRunWhileShooting && playerMovement.Grounded)
		{
			return false;
		}
		if (flag2 && !playerSettings.canRunBackwards)
		{
			return false;
		}
		if (flag3 && !flag && !playerSettings.canRunSideways)
		{
			return false;
		}
		if (flag || flag3 || flag2)
		{
			return playerControl.IsControllable;
		}
		return false;
	}

	private void SetFOVToNormal()
	{
		context.Dependencies.CameraFOVManager?.SetFOVToNormal();
	}

	private void SetFOVToSprint()
	{
		context.Dependencies.CameraFOVManager?.SetFOVToRun();
	}
}
