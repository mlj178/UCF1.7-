namespace cowsins;

public class PlayerJumpState : PlayerBaseState
{
	private IPlayerStatsProvider statsProvider;

	private IPlayerControlProvider playerControl;

	public PlayerJumpState(PlayerStates currentContext, PlayerStateFactory playerStateFactory)
		: base(currentContext, playerStateFactory)
	{
		statsProvider = _ctx.PlayerStatsProvider;
		playerControl = _ctx.PlayerControlProvider;
	}

	public sealed override void EnterState()
	{
		base.playerMovement.jumpBehaviour.Enter();
		base.inputManager.OnStartGrapple += base.StartGrapple;
		base.inputManager.OnStopGrapple += base.StopGrapple;
		statsProvider.AddOnDieListener(base.SwitchToDie);
	}

	public sealed override void UpdateState()
	{
		CheckSwitchState();
		if (playerControl.IsControllable)
		{
			if (playerControl.CameraControllable)
			{
				base.playerMovement.cameraLookBehaviour?.Tick();
			}
			base.playerMovement.wallBounceBehaviour?.Tick();
			base.playerMovement.crouchSlideBehaviour?.CheckUnCrouch();
		}
	}

	public sealed override void FixedUpdateState()
	{
		if (playerControl.IsControllable)
		{
			base.playerMovement.basicMovementBehaviour?.Movement();
			base.playerMovement.wallRunBehaviour?.FixedTick();
		}
	}

	public sealed override void ExitState()
	{
		base.inputManager.OnStartGrapple -= base.StartGrapple;
		base.inputManager.OnStopGrapple -= base.StopGrapple;
		statsProvider.RemoveOnDieListener(base.SwitchToDie);
	}

	public sealed override void CheckSwitchState()
	{
		if (base.playerMovement.wallBounceBehaviour != null)
		{
			base.playerMovement.wallBounceBehaviour?.Tick();
			if (base.playerMovement.wallBounceBehaviour.CanExecute())
			{
				base.playerMovement.wallBounceBehaviour?.Enter();
				base.playerMovement.playerSettings.events.OnWallBounce.Invoke();
			}
		}
		if (base.playerMovement.climbLadderBehaviour.CanExecute())
		{
			SwitchState(_factory.Climb());
		}
		else if (base.inputManager.Jumping && base.playerMovement.jumpBehaviour.CanExecuteDoubleJump())
		{
			SwitchState(_factory.Jump());
		}
		else if ((base.playerMovement.Grounded && !base.playerMovement.movementContext.HasJumped) || base.playerMovement.IsWallRunning)
		{
			SwitchState(_factory.Default());
		}
		else if (base.inputManager.Dashing && base.playerMovement.dashBehaviour.CanExecute())
		{
			SwitchState(_factory.Dash());
		}
		else if (base.playerMovement.playerSettings.allowCrouchWhileJumping && base.playerMovement.crouchSlideBehaviour.CanExecute())
		{
			SwitchState(_factory.Crouch());
		}
		else if (base.playerMovement.playerSettings.allowGrapple)
		{
			base.playerMovement.grapplingHookBehaviour?.Tick();
		}
	}
}
