using System;
using UnityEngine;
using cowsins;

public class CrouchSlideBehaviour
{
	private MovementContext context;

	private Rigidbody rb;

	private InputManager inputManager;

	private IPlayerMovementStateProvider playerMovement;

	private IPlayerMovementEventsProvider playerEvents;

	private IPlayerControlProvider playerControl;

	private PlayerMovementSettings playerSettings;

	private Vector3 playerScale;

	private bool canUnCrouch;

	private float slideTimer;

	private Vector3 slideDirection = Vector3.zero;

	private float slideBoostRemaining;

	private bool isBoosting;

	private float slideAirborneTimer;

	private const float slideAirborneTolerance = 0.25f;

	private PlayerOrientation orientation => playerMovement.Orientation;

	public Vector3 crouchScale { get; private set; } = new Vector3(1f, 0.5f, 1f);

	public CrouchSlideBehaviour(MovementContext context)
	{
		this.context = context;
		rb = context.Rigidbody;
		inputManager = context.InputManager;
		playerMovement = context.Dependencies.PlayerMovementState;
		playerEvents = context.Dependencies.PlayerMovementEvents;
		playerControl = context.Dependencies.PlayerControl;
		playerSettings = context.Settings;
		playerScale = context.Transform.localScale;
		PlayerMovementEvents events = playerEvents.Events;
		events.AllowSlide = (Func<bool>)Delegate.Combine(events.AllowSlide, new Func<bool>(AllowSliding));
	}

	public void Dispose()
	{
		PlayerMovementEvents events = playerEvents.Events;
		events.AllowSlide = (Func<bool>)Delegate.Remove(events.AllowSlide, new Func<bool>(AllowSliding));
	}

	public void Enter()
	{
		if (!playerSettings.allowCrouch)
		{
			return;
		}
		playerMovement.IsCrouching = true;
		playerSettings.events.OnCrouch.Invoke();
		playerEvents.Events.OnCrouchStart?.Invoke();
		SoundManager.Instance.PlaySound(playerSettings.sounds.startCrouchSFX, 0f, 0f, randomPitch: false);
		if (rb.GetLinearVelocity().magnitude >= playerMovement.WalkSpeed && playerMovement.CurrentSpeed > playerMovement.WalkSpeed && playerMovement.Grounded && playerSettings.allowSliding && !context.HasJumped)
		{
			Vector3 vector = new Vector3(rb.GetLinearVelocity().x, 0f, rb.GetLinearVelocity().z);
			if (vector.magnitude > 0.1f)
			{
				slideDirection = vector.normalized;
			}
			else
			{
				slideDirection = Vector3.ProjectOnPlane(orientation.Forward, Vector3.up).normalized;
			}
			slideBoostRemaining = Mathf.Max(0.0001f, playerSettings.slideBoostDuration);
			isBoosting = true;
			slideTimer = playerSettings.slideDuration;
			playerSettings.events.OnSlideStart.Invoke();
			playerEvents.Events.OnSlideStart?.Invoke();
			SoundManager.Instance.PlaySound(playerSettings.sounds.slideSFX, 0f, 0f, randomPitch: false);
		}
	}

	public void Tick()
	{
		Transform transform = context.Transform;
		if (!inputManager.Crouching)
		{
			playerMovement.IsCrouching = false;
			transform.localScale = Vector3.MoveTowards(transform.localScale, playerScale, Time.deltaTime * playerSettings.crouchTransitionSpeed);
		}
		else if (playerMovement.IsCrouching || isBoosting)
		{
			transform.localScale = Vector3.MoveTowards(transform.localScale, crouchScale, Time.deltaTime * playerSettings.crouchTransitionSpeed * 1.5f);
		}
	}

	public void FixedTick()
	{
		if (!playerMovement.IsSliding)
		{
			return;
		}
		if (!playerMovement.Grounded)
		{
			slideAirborneTimer += Time.fixedDeltaTime;
			if (slideAirborneTimer > 0.25f)
			{
				EndSlide();
			}
			return;
		}
		slideAirborneTimer = 0f;
		if (context.IsPlayerOnSlope && !context.HasJumped)
		{
			rb.SetLinearVelocity(Vector3.ProjectOnPlane(rb.GetLinearVelocity(), context.SlopeHit.normal));
		}
		else if (rb.GetLinearVelocity().y > 0f)
		{
			Vector3 linearVelocity = rb.GetLinearVelocity();
			linearVelocity.y = 0f;
			rb.SetLinearVelocity(linearVelocity);
		}
		if (isBoosting && slideBoostRemaining > 0f)
		{
			float fixedDeltaTime = Time.fixedDeltaTime;
			float num = playerSettings.slideForce * fixedDeltaTime / Mathf.Max(playerSettings.slideBoostDuration, fixedDeltaTime);
			rb.AddForce(slideDirection * num, ForceMode.Acceleration);
			slideBoostRemaining -= fixedDeltaTime;
			if (slideBoostRemaining <= 0f)
			{
				isBoosting = false;
			}
		}
		Vector3 vector = orientation.Forward * inputManager.Y + orientation.Right * inputManager.X;
		vector.y = 0f;
		if (vector.sqrMagnitude > 0.0001f)
		{
			Vector3 force = vector.normalized * playerSettings.acceleration * playerSettings.slideSteerMultiplier * Time.fixedDeltaTime;
			rb.AddForce(force, ForceMode.Acceleration);
		}
		slideTimer -= Time.fixedDeltaTime;
		Vector3 vector2 = new Vector3(rb.GetLinearVelocity().x, 0f, rb.GetLinearVelocity().z);
		if (slideTimer <= 0f || vector2.magnitude < playerSettings.slideStopSpeed)
		{
			EndSlide();
		}
	}

	public void Exit()
	{
		playerEvents.Events.OnCrouchStop?.Invoke();
		playerSettings.events.OnStopCrouch?.Invoke();
		SoundManager.Instance.PlaySound(playerSettings.sounds.stopCrouchSFX, 0f, 0f, randomPitch: false);
		EndSlide();
	}

	public bool CanExecute()
	{
		if (inputManager.Crouching && !playerMovement.IsWallRunning && playerSettings.allowCrouch && (playerMovement.Grounded || (!playerMovement.Grounded && playerSettings.allowCrouchWhileJumping)) && playerControl.IsControllable)
		{
			return playerControl.IsMovementControllable;
		}
		return false;
	}

	public void HandleCrouch()
	{
		if (inputManager.Crouching)
		{
			context.Transform.localScale = Vector3.MoveTowards(context.Transform.localScale, crouchScale, Time.deltaTime * playerSettings.crouchTransitionSpeed * 1.5f);
		}
		playerMovement.IsCrouching = true;
		playerEvents.Events.OnCrouching?.Invoke();
	}

	public bool CheckUnCrouch()
	{
		if (!inputManager.Crouching)
		{
			RaycastHit hitInfo;
			bool flag = Physics.Raycast(context.Transform.position, context.Transform.up, out hitInfo, playerSettings.roofCheckDistance, context.WhatIsGround);
			canUnCrouch = !flag;
			if (canUnCrouch)
			{
				Tick();
				if (context.Transform.localScale == playerScale)
				{
					return true;
				}
			}
		}
		return false;
	}

	private bool AllowSliding()
	{
		return playerSettings.allowSliding;
	}

	private void EndSlide()
	{
		if (playerMovement.IsSliding)
		{
			slideAirborneTimer = 0f;
			playerMovement.IsSliding = false;
			playerSettings.events.OnStopCrouch?.Invoke();
			Vector3 linearVelocity = rb.GetLinearVelocity();
			Vector3 vector = new Vector3(linearVelocity.x, 0f, linearVelocity.z);
			rb.SetLinearVelocity(new Vector3((vector.magnitude > 0f) ? (vector.normalized.x * Mathf.Max(0f, vector.magnitude * 0.6f)) : 0f, linearVelocity.y, (vector.magnitude > 0f) ? (vector.normalized.z * Mathf.Max(0f, vector.magnitude * 0.6f)) : 0f));
		}
	}
}
