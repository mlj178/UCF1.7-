using System;
using UnityEngine;
using cowsins;

public class BasicMovementBehaviour
{
	private MovementContext context;

	private Rigidbody rb;

	private InputManager inputManager;

	private IPlayerMovementStateProvider playerMovement;

	private IPlayerMovementEventsProvider playerEvents;

	private IPlayerControlProvider playerControl;

	private IWeaponReferenceProvider weaponReference;

	private IWeaponBehaviourProvider weaponController;

	private IPlayerMultipliers playerMultipliers;

	private Vector3 moveDirection;

	private PlayerMovementSettings playerSettings;

	private CapsuleCollider playerCapsuleCollider;

	private const float frictionThreshold = 0.1f;

	private const float slopeGravityMultiplier = 150f;

	private const float extraGravityMultiplier = 10f;

	private bool wasMovingLastFrame;

	private PlayerOrientation orientation => playerMovement?.Orientation;

	public BasicMovementBehaviour(MovementContext context)
	{
		this.context = context;
		rb = context.Rigidbody;
		inputManager = context.InputManager;
		playerMovement = context.Dependencies.PlayerMovementState;
		playerEvents = context.Dependencies.PlayerMovementEvents;
		playerControl = context.Dependencies.PlayerControl;
		weaponReference = context.Dependencies.WeaponReference;
		weaponController = context.Dependencies.WeaponBehaviour;
		playerMultipliers = context.Dependencies.PlayerMultipliers;
		playerSettings = context.Settings;
		playerCapsuleCollider = context.Capsule;
	}

	public void Movement()
	{
		if (!playerControl.IsMovementControllable || !playerControl.IsControllable || !inputManager.enabled || PauseMenu.isPaused)
		{
			if (playerMovement.Grounded)
			{
				rb.SetLinearVelocity(Vector3.zero);
			}
			return;
		}
		if (!context.IsPlayerOnSlope)
		{
			rb.AddForce(Vector3.down * Time.fixedDeltaTime * 10f);
		}
		Vector2 mag = FindVelRelativeToLook();
		FrictionForce(inputManager.X, inputManager.Y, mag);
		LimitDiagonalVelocity();
		Vector3 vector = new Vector3(rb.GetLinearVelocity().x, 0f, rb.GetLinearVelocity().z);
		bool flag = playerSettings.allowSliding && playerMovement.IsCrouching && (vector.magnitude >= playerMovement.CrouchSpeed || (context.IsPlayerOnSlope && rb.GetLinearVelocity().magnitude > playerMovement.CrouchSpeed));
		if (flag && !playerSettings.allowMoveWhileSliding)
		{
			return;
		}
		float num = ((!playerMovement.Grounded) ? playerSettings.controlAirborne : 1f);
		float num2 = playerSettings.acceleration * Time.deltaTime * num;
		if (flag && !playerSettings.allowMoveWhileSliding)
		{
			num2 *= 0f;
		}
		CalculateMoveDirection();
		CallEvents();
		num2 *= (context.IsPlayerOnSlope ? 2f : 1f);
		num2 *= (flag ? playerSettings.slideSteerMultiplier : 1f);
		ApplyAirCameraInfluence();
		float num3 = num2 / rb.mass * Time.fixedDeltaTime;
		Vector3 vector2 = rb.GetLinearVelocity() + moveDirection * num3;
		Vector3 vector3 = new Vector3(vector2.x, 0f, vector2.z);
		float num4 = playerMovement.CurrentSpeed * playerMultipliers.WeightMultiplier.Value;
		if (vector3.magnitude > num4)
		{
			vector3 = vector3.normalized * num4;
			vector2.x = vector3.x;
			vector2.z = vector3.z;
		}
		if (context.IsPlayerOnSlope && !context.HasJumped)
		{
			Vector3 velocity = Vector3.ProjectOnPlane(rb.GetLinearVelocity(), context.SlopeHit.normal) + moveDirection * num3;
			float num5 = (flag ? Mathf.Max(num4, playerMovement.RunSpeed * 1.5f) : num4);
			if (velocity.magnitude > num5)
			{
				velocity = velocity.normalized * num5;
			}
			rb.SetLinearVelocity(velocity);
		}
		else
		{
			float y = ((playerMovement.Grounded && !context.HasJumped && rb.GetLinearVelocity().y <= 0f) ? Mathf.Min(rb.GetLinearVelocity().y, 0f) : rb.GetLinearVelocity().y);
			rb.SetLinearVelocity(new Vector3(vector2.x, y, vector2.z));
		}
	}

	private void CalculateMoveDirection()
	{
		if (context.IsPlayerOnSlope)
		{
			moveDirection = GetSlopeDirection();
			if (moveDirection.magnitude == 0f && !context.HasJumped)
			{
				rb.SetLinearVelocity(Vector3.zero);
			}
		}
		else
		{
			moveDirection = (orientation.Forward * inputManager.Y + orientation.Right * inputManager.X).normalized;
		}
	}

	private void ApplyAirCameraInfluence()
	{
		if (!playerSettings.allowAirCameraInfluence || playerMovement.Grounded || !(inputManager.Y > 0.1f))
		{
			return;
		}
		Vector3 normalized3;
		if (context.Camera != null)
		{
			Vector3 normalized = Vector3.ProjectOnPlane(context.Camera.forward, Vector3.up).normalized;
			Vector3 normalized2 = Vector3.ProjectOnPlane(context.Camera.right, Vector3.up).normalized;
			normalized3 = (normalized * inputManager.Y + normalized2 * inputManager.X).normalized;
		}
		else
		{
			Vector3 vector = orientation.Forward * inputManager.Y + orientation.Right * inputManager.X;
			if (vector.sqrMagnitude < 0.0001f)
			{
				vector = orientation.Forward;
			}
			normalized3 = vector.normalized;
		}
		float speed = playerMovement.RunSpeed * playerMultipliers.WeightMultiplier.Value;
		AirAccelerate(normalized3, speed, playerSettings.airCameraInfluenceAmount);
	}

	private void AirAccelerate(Vector3 dir, float speed, float accel)
	{
		Vector3 linearVelocity = rb.GetLinearVelocity();
		float num = Vector3.Dot(new Vector3(linearVelocity.x, 0f, linearVelocity.z), dir);
		float num2 = speed - num;
		if (!(num2 <= 0f))
		{
			float num3 = accel * Time.fixedDeltaTime * speed;
			if (num3 > num2)
			{
				num3 = num2;
			}
			Vector3 vector = linearVelocity + dir * num3;
			rb.SetLinearVelocity(new Vector3(vector.x, linearVelocity.y, vector.z));
		}
	}

	private void CallEvents()
	{
		bool flag = moveDirection.magnitude > 0.1f;
		if (flag && !wasMovingLastFrame)
		{
			playerEvents.Events.OnIdleToMove?.Invoke();
		}
		else if (!flag && wasMovingLastFrame)
		{
			playerEvents.Events.OnMovingToIdle?.Invoke();
		}
		if (moveDirection.magnitude > 0.1f)
		{
			playerEvents.Events.OnMoving?.Invoke();
			playerSettings.events.OnMoving?.Invoke();
		}
		else
		{
			playerEvents.Events.OnIdle?.Invoke();
			playerSettings.events.OnIdle?.Invoke();
		}
		wasMovingLastFrame = flag;
	}

	private void LimitDiagonalVelocity()
	{
		Vector3 vector = new Vector3(rb.GetLinearVelocity().x, 0f, rb.GetLinearVelocity().z);
		float num = playerMovement.CurrentSpeed * playerMultipliers.WeightMultiplier.Value;
		if (vector.magnitude > num)
		{
			vector = vector.normalized * num;
			rb.SetLinearVelocity(new Vector3(vector.x, rb.GetLinearVelocity().y, vector.z));
		}
	}

	private Vector2 FindVelRelativeToLook()
	{
		Vector3 vector = Quaternion.Euler(0f, 0f - orientation.Yaw, 0f) * rb.GetLinearVelocity();
		return new Vector2(vector.x, vector.z);
	}

	private Vector3 GetSlopeDirection()
	{
		return Vector3.ProjectOnPlane(orientation.Forward * inputManager.Y + orientation.Right * inputManager.X, context.SlopeHit.normal).normalized;
	}

	private void FrictionForce(float x, float y, Vector2 mag)
	{
		if (!playerMovement.Grounded || inputManager.Jumping || context.HasJumped)
		{
			return;
		}
		Vector3 vector = new Vector3(rb.GetLinearVelocity().x, 0f, rb.GetLinearVelocity().z);
		bool flag = playerSettings.allowSliding && playerMovement.IsCrouching && (vector.magnitude >= playerMovement.CrouchSpeed || (context.IsPlayerOnSlope && rb.GetLinearVelocity().magnitude > playerMovement.CrouchSpeed));
		if (!flag || playerSettings.applyFrictionForceOnSliding)
		{
			float num = (flag ? playerSettings.slideFrictionForceAmount : playerSettings.controlsResponsiveness);
			float num2 = playerSettings.acceleration * Time.fixedDeltaTime * num / rb.mass;
			if ((Math.Abs(mag.x) > 0.1f && Math.Abs(x) < 0.5f) || (mag.x < -0.1f && x > 0f) || (mag.x > 0.1f && x < 0f))
			{
				float value = num2 * Time.fixedDeltaTime * (0f - mag.x);
				value = Mathf.Clamp(value, 0f - Mathf.Abs(mag.x), Mathf.Abs(mag.x));
				rb.SetLinearVelocity(rb.GetLinearVelocity() + orientation.Right * value);
			}
			if ((Math.Abs(mag.y) > 0.1f && Math.Abs(y) < 0.05f) || (mag.y < -0.1f && y > 0f) || (mag.y > 0.1f && y < 0f))
			{
				float value2 = num2 * Time.fixedDeltaTime * (0f - mag.y);
				value2 = Mathf.Clamp(value2, 0f - Mathf.Abs(mag.y), Mathf.Abs(mag.y));
				rb.SetLinearVelocity(rb.GetLinearVelocity() + orientation.Forward * value2);
			}
		}
	}
}
