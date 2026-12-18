using UnityEngine;

namespace cowsins;

public class PlayerDefaultState : PlayerBaseState
{
	private IPlayerStatsProvider statsProvider;

	private IPlayerControlProvider playerControlProvider;

	private float ladderExitTime = -1f;

	private const float ladderExitCooldown = 0.3f;

	public PlayerDefaultState(PlayerStates currentContext, PlayerStateFactory playerStateFactory)
		: base(currentContext, playerStateFactory)
	{
		statsProvider = _ctx.PlayerStatsProvider;
		playerControlProvider = _ctx.PlayerControlProvider;
	}

	public sealed override void EnterState()
	{
		base.inputManager.OnJump += SwitchToJumpState;
		base.inputManager.OnDash += SwitchToDashState;
		base.inputManager.OnStartGrapple += base.StartGrapple;
		base.inputManager.OnStopGrapple += base.StopGrapple;
		statsProvider.AddOnDieListener(base.SwitchToDie);
		if (base.playerMovement.IsClimbing)
		{
			ladderExitTime = Time.time;
		}
	}

	public sealed override void UpdateState()
	{
		if (playerControlProvider.IsControllable && playerControlProvider.CameraControllable)
		{
			base.playerMovement.cameraLookBehaviour.Tick();
		}
		if (playerControlProvider.IsControllable)
		{
			base.playerMovement.footstepsBehaviour?.FootSteps();
			if (base.playerMovement.playerSettings.allowGrapple)
			{
				base.playerMovement.grapplingHookBehaviour?.Tick();
			}
			base.playerMovement.crouchSlideBehaviour?.CheckUnCrouch();
			CheckSwitchState();
		}
	}

	public sealed override void FixedUpdateState()
	{
		base.playerMovement.basicMovementBehaviour?.Movement();
		base.playerMovement.wallRunBehaviour?.FixedTick();
	}

	public sealed override void ExitState()
	{
		base.inputManager.OnJump -= SwitchToJumpState;
		base.inputManager.OnDash -= SwitchToDashState;
		base.inputManager.OnStartGrapple -= base.StartGrapple;
		base.inputManager.OnStopGrapple -= base.StopGrapple;
		statsProvider.RemoveOnDieListener(base.SwitchToDie);
	}

	public sealed override void CheckSwitchState()
	{
		if (Time.time - ladderExitTime > 0.3f && base.playerMovement.climbLadderBehaviour.CanExecute())
		{
			SwitchState(_factory.Climb());
		}
		if (base.playerMovement.crouchSlideBehaviour.CanExecute())
		{
			SwitchState(_factory.Crouch());
		}
	}

	public void SwitchToJumpState()
	{
		if (base.playerMovement.jumpBehaviour.CanExecute())
		{
			SwitchState(_factory.Jump());
		}
	}

	public void SwitchToDashState()
	{
		if (base.playerMovement.dashBehaviour.CanExecute())
		{
			SwitchState(_factory.Dash());
		}
	}
}
