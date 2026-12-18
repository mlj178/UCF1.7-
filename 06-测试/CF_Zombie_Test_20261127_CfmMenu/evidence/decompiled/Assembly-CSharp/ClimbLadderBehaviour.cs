using UnityEngine;
using cowsins;

public class ClimbLadderBehaviour
{
	private MovementContext context;

	private Rigidbody rb;

	private InputManager inputManager;

	private IPlayerMovementStateProvider playerMovement;

	private IPlayerMovementEventsProvider playerEvents;

	private IWeaponReferenceProvider weaponReference;

	private IPlayerControlProvider playerControl;

	private PlayerMovementSettings playerSettings;

	private LayerMask ladderMask;

	private PlayerOrientation orientation => playerMovement.Orientation;

	public ClimbLadderBehaviour(MovementContext context)
	{
		this.context = context;
		rb = context.Rigidbody;
		inputManager = context.InputManager;
		playerMovement = context.Dependencies.PlayerMovementState;
		playerEvents = context.Dependencies.PlayerMovementEvents;
		weaponReference = context.Dependencies.WeaponReference;
		playerControl = context.Dependencies.PlayerControl;
		playerSettings = context.Settings;
		ladderMask = LayerMask.GetMask("Ladder");
	}

	public void Enter()
	{
		rb.useGravity = false;
		playerMovement.IsClimbing = true;
		rb.SetLinearVelocity(Vector3.zero);
	}

	public void Tick()
	{
		HandleClimbMovement();
	}

	public void Exit()
	{
		playerMovement.IsClimbing = false;
		rb.useGravity = true;
		playerEvents.Events.OnClimbStop?.Invoke(true);
	}

	public bool CanExecute()
	{
		if (playerControl.IsControllable && playerControl.IsMovementControllable)
		{
			return DetectLadders();
		}
		return false;
	}

	public bool DetectLadders()
	{
		if (!playerSettings.canClimb)
		{
			return false;
		}
		bool grounded = playerMovement.Grounded;
		bool flag = Physics.Raycast(context.Transform.position, orientation.Forward, playerSettings.maxLadderDetectionDistance, ladderMask);
		if (grounded && flag)
		{
			if (inputManager.Y > 0.01f)
			{
				if (playerSettings.ladderMovementMode != PlayerMovementSettings.LadderMovementMode.WSOnly && GetCameraPitch() > 40f)
				{
					return false;
				}
				playerEvents.Events.OnClimbStart?.Invoke(true);
				return true;
			}
			return false;
		}
		if (!grounded)
		{
			if (inputManager.Y < -0.01f && flag)
			{
				playerEvents.Events.OnClimbStart?.Invoke(true);
				return true;
			}
			if (inputManager.Y > 0.01f && IsLookingDown() && flag)
			{
				playerEvents.Events.OnClimbStart?.Invoke(true);
				return true;
			}
			if (Mathf.Abs(inputManager.X) > 0.01f && IsLookingDown())
			{
				Vector3 movementDirection = GetMovementDirection();
				if (Physics.Raycast(context.Transform.position, movementDirection, playerSettings.maxLadderDetectionDistance * 1.5f, ladderMask))
				{
					playerEvents.Events.OnClimbStart?.Invoke(true);
					return true;
				}
			}
		}
		return false;
	}

	public bool DetectTopLadder()
	{
		if (!playerSettings.canClimb)
		{
			return false;
		}
		bool num = !Physics.Raycast(context.Transform.position, orientation.Forward, playerSettings.maxLadderDetectionDistance, ladderMask);
		bool flag = !Physics.Raycast(context.Transform.position + Vector3.up * 0.5f, orientation.Forward, playerSettings.maxLadderDetectionDistance, ladderMask);
		return num && flag;
	}

	public bool DetectBottomLadder()
	{
		return Physics.Raycast(context.Transform.position, Vector3.down, 0.6f, context.WhatIsGround);
	}

	public void ApplyForcesOnTopReached()
	{
		rb.SetLinearVelocity(Vector3.zero);
		rb.AddForce(context.Transform.up * playerSettings.topReachedUpperForce, ForceMode.Impulse);
		rb.AddForce(orientation.Forward * playerSettings.topReachedForwardForce, ForceMode.Impulse);
	}

	public void HandleClimbMovement()
	{
		if (PauseMenu.isPaused)
		{
			return;
		}
		float num = inputManager.Y;
		switch (playerSettings.ladderMovementMode)
		{
		case PlayerMovementSettings.LadderMovementMode.LookBased:
			num = GetLookBasedClimbInput(num);
			break;
		case PlayerMovementSettings.LadderMovementMode.Combined:
			if (num > 0f)
			{
				num = GetLookBasedClimbInput(num);
			}
			break;
		}
		if (Physics.Raycast(context.Transform.position, context.Transform.up, 2f, context.WhatIsGround) && num > 0f)
		{
			num = 0f;
		}
		if (DetectBottomLadder() && num < 0f)
		{
			num = 0f;
		}
		if (Mathf.Abs(num) > 0.01f)
		{
			Vector3 b = context.Transform.position + context.Transform.up * num * playerSettings.climbSpeed * Time.deltaTime;
			rb.MovePosition(Vector3.Lerp(context.Transform.position, b, 0.5f));
			rb.SetLinearVelocity(Vector3.zero);
		}
		else
		{
			rb.SetLinearVelocity(Vector3.zero);
		}
	}

	private float GetLookBasedClimbInput(float currentInput)
	{
		if (currentInput <= 0.01f)
		{
			return 0f;
		}
		float cameraPitch = GetCameraPitch();
		if (cameraPitch > 40f)
		{
			return -1f;
		}
		_ = -40f;
		return 1f;
	}

	private bool IsMovingTowardLadder()
	{
		if (!(Mathf.Abs(inputManager.X) > 0.01f))
		{
			return Mathf.Abs(inputManager.Y) > 0.01f;
		}
		return true;
	}

	private bool IsLookingDown()
	{
		return GetCameraPitch() > 25f;
	}

	private Vector3 GetMovementDirection()
	{
		return (orientation.Forward * inputManager.Y + orientation.Right * inputManager.X).normalized;
	}

	private float GetCameraPitch()
	{
		float num = weaponReference.MainCamera.transform.eulerAngles.x;
		if (num > 180f)
		{
			num -= 360f;
		}
		return num;
	}
}
