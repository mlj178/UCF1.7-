using UnityEngine;

namespace cowsins;

public class WeaponInspectState : WeaponBaseState
{
	private readonly WeaponController weaponController;

	private readonly WeaponAnimator weaponAnimator;

	private readonly InteractManager interactManager;

	private readonly IPlayerControlProvider playerControlProvider;

	private readonly IPlayerMovementStateProvider playerMovementStateProvider;

	private readonly IInteractEventsProvider interactEventsProvider;

	private readonly InputManager inputManager;

	private float timer;

	private const float MinInspectTime = 1f;

	public WeaponInspectState(WeaponStates currentContext, WeaponStateFactory playerStateFactory)
		: base(currentContext, playerStateFactory)
	{
		PlayerDependencies dependencies = _ctx.Dependencies;
		playerMovementStateProvider = _ctx.PlayerMovement;
		weaponController = _ctx.WeaponController;
		weaponAnimator = _ctx.WeaponAnimator;
		interactManager = _ctx.InteractManager;
		playerControlProvider = _ctx.PlayerControlProvider;
		interactEventsProvider = dependencies.InteractEvents;
		inputManager = dependencies.InputManager;
	}

	public sealed override void EnterState()
	{
		timer = 0f;
		weaponAnimator.InitializeInspection();
		interactManager.ToggleInspectionState(state: true);
		if (interactManager.RealtimeAttachmentCustomization)
		{
			interactEventsProvider.Events.OnStartRealtimeInspection?.Invoke(interactManager.DisplayCurrentAttachmentsOnly);
		}
		inputManager.OnInspect += SwitchToDefault;
	}

	public sealed override void UpdateState()
	{
		if (interactManager.RealtimeAttachmentCustomization)
		{
			playerControlProvider.LoseControl();
		}
		if (timer <= 1f)
		{
			timer += Time.deltaTime;
		}
		weaponController.aimBehaviour?.Exit();
		CheckSwitchState();
	}

	public sealed override void FixedUpdateState()
	{
	}

	public sealed override void ExitState()
	{
		interactManager.ToggleInspectionState(state: false);
		weaponAnimator.DisableInspection();
		playerControlProvider.CheckIfCanGrantControl();
		UIEvents.onEnableAttachmentUI?.Invoke(null);
		interactManager.Events.OnStopInspect?.Invoke();
		inputManager.OnInspect -= SwitchToDefault;
	}

	public sealed override void CheckSwitchState()
	{
		if (!(timer < 1f) && ((inputManager.Shooting && !interactManager.RealtimeAttachmentCustomization) || playerMovementStateProvider.CurrentSpeed == playerMovementStateProvider.RunSpeed))
		{
			SwitchState(_factory.Default());
		}
	}

	private void SwitchToDefault()
	{
		if (!(timer < 1f))
		{
			SwitchState(_factory.Default());
		}
	}
}
