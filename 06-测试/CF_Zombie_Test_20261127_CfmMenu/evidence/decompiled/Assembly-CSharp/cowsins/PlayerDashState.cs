using UnityEngine;

namespace cowsins;

public class PlayerDashState : PlayerBaseState
{
	private Rigidbody rb;

	private float dashTimer;

	private Vector2 input;

	public PlayerDashState(PlayerStates currentContext, PlayerStateFactory playerStateFactory, Vector2 inp)
		: base(currentContext, playerStateFactory)
	{
		rb = _ctx.Rigidbody;
		input = inp;
	}

	public sealed override void EnterState()
	{
		dashTimer = base.playerMovement.playerSettings.dashDuration;
		base.playerMovement.dashBehaviour?.Enter(input);
		base.playerMovement.playerSettings.cameraFOVManager.ForceAddFOV(0f - base.playerMovement.playerSettings.fovToAddOnDash);
		base.playerMovement.playerSettings.events.OnStartDash.Invoke();
	}

	public sealed override void UpdateState()
	{
		base.playerMovement.playerSettings.events.OnDashing?.Invoke();
		base.playerMovement.dashBehaviour?.Tick();
		CheckSwitchState();
	}

	public sealed override void FixedUpdateState()
	{
	}

	public sealed override void ExitState()
	{
		base.playerMovement.dashBehaviour?.Exit();
	}

	public sealed override void CheckSwitchState()
	{
		dashTimer -= Time.deltaTime;
		if (dashTimer <= 0f || !base.playerMovement.IsDashing)
		{
			SwitchState(_factory.Default());
		}
	}
}
