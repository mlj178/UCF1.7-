using System.Collections;
using UnityEngine;

namespace cowsins;

public class GroundDetectionBehaviour
{
	private MovementContext context;

	private Rigidbody rb;

	private InputManager inputManager;

	private IPlayerMovementStateProvider playerMovement;

	private IPlayerMovementEventsProvider playerEvents;

	private CapsuleCollider playerCapsuleCollider;

	private PlayerMovementSettings playerSettings;

	private Vector3 playerScale;

	private Coroutine ungroundCoroutine;

	private MonoBehaviour coroutineRunner;

	private float jumpIgnoreDuration = 0.2f;

	private float jumpTimer;

	private bool prevHasJumped;

	private bool cancellingGrounded;

	private PlayerOrientation orientation => playerMovement?.Orientation;

	private float maxSlopeAngle => playerSettings.maxSlopeAngle;

	public GroundDetectionBehaviour(MovementContext context)
	{
		this.context = context;
		rb = context.Rigidbody;
		inputManager = context.InputManager;
		playerMovement = context.Dependencies.PlayerMovementState;
		playerEvents = context.Dependencies.PlayerMovementEvents;
		playerSettings = context.Settings;
		playerCapsuleCollider = context.Capsule;
		coroutineRunner = context.Transform.GetComponent<MonoBehaviour>();
		playerScale = context.Transform.localScale;
		playerEvents.Events.OnJump.AddListener(NegateCancellingGrounded);
	}

	public void Dispose()
	{
		playerEvents.Events.OnJump.RemoveListener(NegateCancellingGrounded);
	}

	public void Tick()
	{
		if (context.HasJumped && !prevHasJumped)
		{
			jumpTimer = jumpIgnoreDuration;
		}
		if (jumpTimer > 0f)
		{
			jumpTimer -= Time.deltaTime;
		}
		prevHasJumped = context.HasJumped;
		if (IsSliding())
		{
			playerMovement.IsSliding = true;
		}
		RaycastHit hit;
		bool flag = PerformGroundCheck(out hit);
		context.IsPlayerOnSlope = IsPlayerOnSlope(hit, flag);
		context.SlopeHit = hit;
		bool grounded = playerMovement.Grounded;
		bool flag2 = UpdateGroundedState(flag, grounded);
		if (flag2 != grounded)
		{
			if (flag2)
			{
				HandleLanding();
			}
			else
			{
				HandleLeavingGround();
			}
		}
		playerMovement.Grounded = flag2;
	}

	private bool UpdateGroundedState(bool foundGroundThisFrame, bool wasGrounded)
	{
		if (context.HasJumped && rb.GetLinearVelocity().y > 0.1f && jumpTimer > 0f)
		{
			if (wasGrounded && !cancellingGrounded)
			{
				cancellingGrounded = true;
				if (ungroundCoroutine == null)
				{
					ungroundCoroutine = coroutineRunner.StartCoroutine(StopGroundedCoroutine());
				}
			}
			return false;
		}
		if (foundGroundThisFrame)
		{
			if (ungroundCoroutine != null)
			{
				coroutineRunner.StopCoroutine(ungroundCoroutine);
				ungroundCoroutine = null;
				cancellingGrounded = false;
			}
			if (!wasGrounded)
			{
				return true;
			}
			if (wasGrounded)
			{
				return true;
			}
		}
		else if (wasGrounded && !cancellingGrounded)
		{
			cancellingGrounded = true;
			if (ungroundCoroutine == null)
			{
				ungroundCoroutine = coroutineRunner.StartCoroutine(StopGroundedCoroutine());
			}
		}
		return wasGrounded;
	}

	private void HandleLanding()
	{
		context.HasJumped = false;
		cancellingGrounded = false;
		playerEvents.Events.OnLand?.Invoke();
		playerSettings.events.OnLand.Invoke();
		SoundManager.Instance.PlaySound(playerSettings.sounds.landSFX, 0f, 0f, randomPitch: false);
	}

	private void HandleLeavingGround()
	{
		context.CoyoteTimer = context.CoyoteJumpTime;
		cancellingGrounded = false;
	}

	private void ResetGroundingState()
	{
		playerMovement.Grounded = true;
		cancellingGrounded = false;
		if (ungroundCoroutine != null)
		{
			coroutineRunner.StopCoroutine(ungroundCoroutine);
			ungroundCoroutine = null;
		}
	}

	private IEnumerator StopGroundedCoroutine()
	{
		yield return new WaitForSeconds(0.1f);
		if (!PerformGroundCheck(out var _))
		{
			playerMovement.Grounded = false;
			context.CoyoteTimer = context.CoyoteJumpTime;
		}
		cancellingGrounded = false;
		ungroundCoroutine = null;
	}

	private bool IsPlayerOnSlope(RaycastHit hit, bool isGrounded)
	{
		if (isGrounded)
		{
			float num = Vector3.Angle(Vector3.up, hit.normal);
			if (num < maxSlopeAngle)
			{
				return num != 0f;
			}
			return false;
		}
		return false;
	}

	private bool IsSliding()
	{
		if (playerMovement.IsCrouching)
		{
			return rb.GetLinearVelocity().magnitude > playerMovement.WalkSpeed;
		}
		return false;
	}

	private void NegateCancellingGrounded()
	{
		cancellingGrounded = false;
	}

	private bool PerformGroundCheck(out RaycastHit hit)
	{
		Vector3 vector = playerCapsuleCollider.transform.TransformPoint(playerCapsuleCollider.center);
		float y = context.Transform.localScale.y;
		float num = playerCapsuleCollider.height * y;
		float num2 = playerCapsuleCollider.radius * 0.8f;
		float num3 = Mathf.Max(0f, num * 0.5f - num2);
		Vector3 point = vector - Vector3.up * num3;
		Vector3 vector2 = vector + Vector3.up * num3;
		float num4 = 0.1f;
		point += Vector3.up * num4;
		Vector3 point2 = vector2 + Vector3.up * num4;
		float maxDistance = Mathf.Max(playerSettings.groundCheckDistance * y, 0.2f) + num4;
		Vector3 origin = vector + Vector3.up * num4;
		if (Physics.CapsuleCast(point2, point, num2, Vector3.down, out hit, maxDistance, context.WhatIsGround) && CowsinsUtilities.IsFloor(hit.normal, maxSlopeAngle))
		{
			if (Physics.Raycast(origin, Vector3.down, out var hitInfo, maxDistance, context.WhatIsGround) && CowsinsUtilities.IsFloor(hitInfo.normal, maxSlopeAngle) && Vector3.Angle(Vector3.up, hitInfo.normal) > Vector3.Angle(Vector3.up, hit.normal))
			{
				hit = hitInfo;
			}
			return true;
		}
		if (Physics.Raycast(origin, Vector3.down, out hit, maxDistance, context.WhatIsGround))
		{
			return CowsinsUtilities.IsFloor(hit.normal, maxSlopeAngle);
		}
		return false;
	}
}
