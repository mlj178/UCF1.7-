using System;
using UnityEngine;
using cowsins;

public class WallRunBehaviour
{
	private MovementContext context;

	private Rigidbody rb;

	private InputManager inputManager;

	private IPlayerMovementStateProvider playerMovement;

	private IPlayerMovementEventsProvider playerEvents;

	private IPlayerControlProvider playerControl;

	private IPlayerMultipliers playerMultipliers;

	public bool wallRight;

	private Vector3 wallNormal;

	private RaycastHit wallLeftHit;

	private RaycastHit wallRightHit;

	private Vector3 wallDirection;

	private float wallRunTimer;

	private PlayerMovementSettings playerSettings;

	public bool wallLeft => context.WallLeft;

	private PlayerOrientation orientation => playerMovement.Orientation;

	public WallRunBehaviour(MovementContext context)
	{
		this.context = context;
		rb = context.Rigidbody;
		inputManager = context.InputManager;
		playerMovement = context.Dependencies.PlayerMovementState;
		playerEvents = context.Dependencies.PlayerMovementEvents;
		playerControl = context.Dependencies.PlayerControl;
		playerMultipliers = context.Dependencies.PlayerMultipliers;
		playerSettings = context.Settings;
		playerEvents.Events.OnWallJump.AddListener(WallRunJump);
		PlayerMovementEvents events = playerEvents.Events;
		events.CanWallBounce = (Func<bool>)Delegate.Combine(events.CanWallBounce, new Func<bool>(CheckHeight));
	}

	public void Dispose()
	{
		playerEvents.Events.OnWallJump.RemoveListener(WallRunJump);
		PlayerMovementEvents events = playerEvents.Events;
		events.CanWallBounce = (Func<bool>)Delegate.Remove(events.CanWallBounce, new Func<bool>(CheckHeight));
	}

	public void Enter()
	{
		playerMovement.IsWallRunning = true;
		wallRunTimer = playerSettings.wallRunDuration;
		playerEvents.Events.OnWallRunStart?.Invoke();
		playerSettings.events.OnStartWallRun.Invoke();
		rb.SetLinearVelocity(new Vector3(rb.GetLinearVelocity().x, 0f, rb.GetLinearVelocity().z));
		rb.AddForce(wallDirection, ForceMode.Impulse);
	}

	public void FixedTick()
	{
		if (CanExecute())
		{
			CheckWalls();
			Vector3 vector = (wallRight ? wallRightHit.normal : (wallLeft ? wallLeftHit.normal : Vector3.zero));
			Vector3 vector2 = new Vector3(rb.GetLinearVelocity().x, 0f, rb.GetLinearVelocity().z);
			float num = ((Vector3.Cross(vector, Vector3.up).magnitude > 0f) ? Vector3.ProjectOnPlane(vector2, vector).magnitude : vector2.magnitude);
			if (inputManager.Y > 0f && (wallLeft || wallRight) && (!wallLeft || !wallRight) && CheckHeight() && playerMovement.CurrentSpeed * playerMultipliers.WeightMultiplier.Value > playerMovement.WalkSpeed && !playerMovement.Grounded && num > 1.5f)
			{
				WallRun();
			}
			else
			{
				Exit();
			}
		}
	}

	public void Exit()
	{
		if (playerMovement.IsWallRunning)
		{
			playerEvents.Events.OnWallRunStop?.Invoke();
			playerSettings.events.OnStopWallRun.Invoke();
			rb.AddForce(wallNormal * playerSettings.stopWallRunningImpulse, ForceMode.Impulse);
		}
		playerMovement.IsWallRunning = false;
		if (!playerMovement.IsClimbing && !context.IsPlayerOnSlope)
		{
			rb.useGravity = true;
		}
	}

	public bool CanExecute()
	{
		if (playerControl.IsControllable && playerControl.IsMovementControllable)
		{
			return playerSettings.canWallRun;
		}
		return false;
	}

	private void WallRun()
	{
		wallNormal = (wallRight ? wallRightHit.normal : wallLeftHit.normal);
		wallDirection = Vector3.Cross(wallNormal, context.Transform.up).normalized * 10f;
		if ((orientation.Forward - wallDirection).magnitude > (orientation.Forward + wallDirection).magnitude)
		{
			wallDirection = -wallDirection;
		}
		if (OppositeVectors() < -0.5f)
		{
			Exit();
		}
		if (playerSettings.cancelWallRunMethod == PlayerMovementSettings.CancelWallRunMethod.Timer)
		{
			wallRunTimer -= Time.deltaTime;
			if (wallRunTimer <= 0f)
			{
				rb.AddForce(wallNormal * playerSettings.stopWallRunningImpulse, ForceMode.Impulse);
				Exit();
			}
		}
		if (!playerMovement.IsWallRunning)
		{
			Enter();
		}
		rb.useGravity = playerSettings.useGravity;
		if (rb.GetLinearVelocity().y < 0f)
		{
			if (playerSettings.useGravity)
			{
				rb.AddForce(context.Transform.up * playerSettings.wallrunGravityCounterForce, ForceMode.Force);
			}
			else
			{
				rb.SetLinearVelocity(new Vector3(rb.GetLinearVelocity().x, 0f, rb.GetLinearVelocity().z));
			}
		}
		rb.SetLinearVelocity(Vector3.ClampMagnitude(rb.GetLinearVelocity(), playerSettings.maxWallRunSpeed));
		if (Vector3.ProjectOnPlane(new Vector3(rb.GetLinearVelocity().x, 0f, rb.GetLinearVelocity().z), wallNormal).magnitude > 1.5f && (!wallRight || !(inputManager.X < 0f)) && (!wallLeft || !(inputManager.X > 0f)))
		{
			rb.AddForce(-wallNormal * 100f, ForceMode.Force);
		}
		rb.AddForce(wallDirection, ForceMode.Force);
	}

	private void WallRunJump()
	{
		rb.AddForce(context.Transform.up * playerSettings.upwardsWallJumpForce);
		rb.AddForce(wallNormal * playerSettings.normalWallJumpForce, ForceMode.Impulse);
	}

	private void CheckWalls()
	{
		context.WallLeft = Physics.Raycast(context.Transform.position, -orientation.Right, out wallLeftHit, 0.8f, playerSettings.whatIsWallRunWall);
		wallRight = Physics.Raycast(context.Transform.position, orientation.Right, out wallRightHit, 0.8f, playerSettings.whatIsWallRunWall);
	}

	private bool CheckHeight()
	{
		return !Physics.Raycast(context.Transform.position, Vector3.down, playerSettings.wallMinimumHeight, playerSettings.whatIsWallRunWall);
	}

	private float OppositeVectors()
	{
		return Vector3.Dot(wallDirection, orientation.Forward);
	}
}
