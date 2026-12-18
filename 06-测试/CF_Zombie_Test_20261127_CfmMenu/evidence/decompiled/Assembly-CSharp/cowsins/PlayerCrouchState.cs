namespace cowsins;

public class PlayerCrouchState : PlayerBaseState
{
	private IPlayerControlProvider playerControlProvider;

	private IPlayerStatsProvider statsProvider;

	private bool enteredWhileAirborne;

	public PlayerCrouchState(PlayerStates currentContext, PlayerStateFactory playerStateFactory)
		: base(currentContext, playerStateFactory)
	{
		statsProvider = _ctx.PlayerStatsProvider;
		playerControlProvider = _ctx.PlayerControlProvider;
	}

	public sealed override void EnterState()
	{
		enteredWhileAirborne = !base.playerMovement.Grounded;
		base.playerMovement.crouchSlideBehaviour?.Enter();
		statsProvider.AddOnDieListener(base.SwitchToDie);
	}

	public sealed override void UpdateState()
	{
		if (playerControlProvider.IsControllable)
		{
			base.playerMovement.crouchSlideBehaviour?.HandleCrouch();
			if (playerControlProvider.CameraControllable)
			{
				base.playerMovement.cameraLookBehaviour?.Tick();
			}
			CheckSwitchState();
		}
	}

	public sealed override void FixedUpdateState()
	{
		if (playerControlProvider.IsControllable)
		{
			base.playerMovement.basicMovementBehaviour?.Movement();
			base.playerMovement.crouchSlideBehaviour?.FixedTick();
			base.playerMovement.footstepsBehaviour?.FootSteps();
			base.playerMovement.speedLinesBehaviour?.Tick();
		}
	}

	public sealed override void ExitState()
	{
		base.playerMovement.crouchSlideBehaviour?.Exit();
		statsProvider.RemoveOnDieListener(base.SwitchToDie);
	}

	public sealed override void CheckSwitchState()
	{
		if (base.inputManager.Jumping && base.playerMovement.playerSettings.canJumpWhileCrouching && base.playerMovement.jumpBehaviour.CanExecute())
		{
			SwitchState(_factory.Jump());
		}
		if (base.inputManager.Dashing && base.playerMovement.dashBehaviour.CanExecute())
		{
			SwitchState(_factory.Dash());
		}
		if (enteredWhileAirborne && base.playerMovement.Grounded)
		{
			enteredWhileAirborne = false;
		}
		if (!enteredWhileAirborne && !base.playerMovement.Grounded && !base.playerMovement.IsSliding)
		{
			SwitchState(_factory.Default());
		}
		else if (base.playerMovement.crouchSlideBehaviour.CheckUnCrouch())
		{
			SwitchState(_factory.Default());
		}
	}
}
