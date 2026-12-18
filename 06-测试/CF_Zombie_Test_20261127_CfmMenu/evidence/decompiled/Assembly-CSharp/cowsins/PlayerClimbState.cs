using UnityEngine;

namespace cowsins;

public class PlayerClimbState : PlayerBaseState
{
	private Rigidbody rb;

	private IPlayerControlProvider playerControlProvider;

	private IPlayerStatsProvider statsProvider;

	public PlayerClimbState(PlayerStates currentContext, PlayerStateFactory playerStateFactory)
		: base(currentContext, playerStateFactory)
	{
		rb = _ctx.Rigidbody;
		playerControlProvider = _ctx.PlayerControlProvider;
		statsProvider = _ctx.PlayerStatsProvider;
	}

	public sealed override void EnterState()
	{
		base.playerMovement.climbLadderBehaviour?.Enter();
		base.playerMovement.playerSettings.events.OnStartClimb.Invoke();
		base.playerMovement.speedLinesBehaviour.StopSpeedlines();
		statsProvider.AddOnDieListener(base.SwitchToDie);
	}

	public sealed override void UpdateState()
	{
		if (playerControlProvider.IsControllable)
		{
			base.playerMovement.climbLadderBehaviour?.Tick();
			if (playerControlProvider.CameraControllable)
			{
				base.playerMovement.cameraLookBehaviour?.VerticalLook();
			}
			CheckSwitchState();
		}
	}

	public sealed override void FixedUpdateState()
	{
	}

	public sealed override void ExitState()
	{
		base.playerMovement.playerSettings.events.OnEndClimb.Invoke();
		base.playerMovement.climbLadderBehaviour?.Exit();
		statsProvider.RemoveOnDieListener(base.SwitchToDie);
	}

	public sealed override void CheckSwitchState()
	{
		bool grounded = base.playerMovement.Grounded;
		if (base.inputManager.Jumping)
		{
			SwitchState(_factory.Default());
		}
		else if (grounded && base.inputManager.Y < -0.01f)
		{
			SwitchState(_factory.Default());
		}
		else if (base.playerMovement.climbLadderBehaviour.DetectTopLadder() && base.inputManager.Y > 0.01f)
		{
			base.playerMovement.climbLadderBehaviour?.ApplyForcesOnTopReached();
			SwitchState(_factory.Default());
		}
		else if (base.playerMovement.climbLadderBehaviour.DetectBottomLadder() && base.inputManager.Y < -0.01f)
		{
			SwitchState(_factory.Default());
		}
	}
}
