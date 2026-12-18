using UnityEngine;
using cowsins;

public class StaminaBehaviour
{
	private PlayerMovementSettings playerSettings;

	private float currentStamina;

	private float lastStaminaValue = -1f;

	private MovementContext context;

	private InputManager inputManager;

	private IPlayerMovementStateProvider playerMovement;

	private IPlayerMovementEventsProvider playerEvents;

	private IPlayerStatsProvider playerStatsProvider;

	private IPlayerControlProvider playerControl;

	private Rigidbody rb;

	public StaminaBehaviour(MovementContext context)
	{
		playerSettings = context.Settings;
		this.context = context;
		ResetStamina();
		inputManager = context.InputManager;
		playerControl = context.Dependencies.PlayerControl;
		playerStatsProvider = context.Dependencies.PlayerStats;
		playerMovement = context.Dependencies.PlayerMovementState;
		playerEvents = context.Dependencies.PlayerMovementEvents;
		rb = context.Rigidbody;
		playerEvents.Events.OnSlideStart.AddListener(ConsumeSlideStamina);
		playerEvents.Events.OnDashStart.AddListener(ConsumeDashStamina);
		playerEvents.Events.OnJump.AddListener(ConsumeJumpStamina);
	}

	public void Dispose()
	{
		playerEvents.Events.OnSlideStart.RemoveListener(ConsumeSlideStamina);
		playerEvents.Events.OnDashStart.RemoveListener(ConsumeDashStamina);
		playerEvents.Events.OnJump.RemoveListener(ConsumeJumpStamina);
	}

	public void Tick()
	{
		if (!CanExecute())
		{
			return;
		}
		float deltaTime = Time.deltaTime;
		float x = inputManager.X;
		float y = inputManager.Y;
		_ = currentStamina;
		if (currentStamina >= playerSettings.minStaminaRequiredToRun)
		{
			context.EnoughStaminaToRun = true;
			context.EnoughStaminaToJump = true;
		}
		if (currentStamina < playerSettings.maxStamina)
		{
			if (playerMovement.CurrentSpeed <= playerMovement.WalkSpeed || playerMovement.CurrentSpeed < playerMovement.RunSpeed)
			{
				currentStamina += deltaTime * playerSettings.staminaRegenMultiplier;
			}
		}
		float magnitude = new Vector3(rb.GetLinearVelocity().x, 0f, rb.GetLinearVelocity().z).magnitude;
		if (playerMovement.CurrentSpeed == playerMovement.RunSpeed && context.EnoughStaminaToRun && !playerMovement.IsWallRunning && magnitude > 0.1f)
		{
			ConsumeStamina(deltaTime);
		}
		currentStamina = Mathf.Clamp(currentStamina, 0f, playerSettings.maxStamina);
		if (Mathf.Abs(currentStamina - lastStaminaValue) > 0.01f)
		{
			playerEvents.Events.OnStaminaChanged?.Invoke(currentStamina, playerSettings.maxStamina);
			lastStaminaValue = currentStamina;
		}
	}

	public bool CanExecute()
	{
		if (playerSettings.usesStamina && !playerStatsProvider.IsDead)
		{
			return playerControl.IsControllable;
		}
		return false;
	}

	private void TryConsumeStamina(float? amount)
	{
		if (amount.HasValue)
		{
			ConsumeStamina(amount.Value);
		}
	}

	public void ConsumeStamina(float amount)
	{
		if (CanExecute())
		{
			currentStamina = Mathf.Max(currentStamina - amount, 0f);
			if (currentStamina <= 0f)
			{
				context.EnoughStaminaToRun = false;
				context.EnoughStaminaToJump = false;
				currentStamina = 0f;
				playerEvents.Events.OnStaminaDepleted?.Invoke();
			}
		}
	}

	public void ResetStamina()
	{
		currentStamina = playerSettings.maxStamina;
		lastStaminaValue = -1f;
		context.EnoughStaminaToRun = true;
		context.EnoughStaminaToJump = true;
	}

	private void ConsumeSlideStamina()
	{
		ConsumeStamina(playerSettings.staminaLossOnSlide);
	}

	private void ConsumeDashStamina()
	{
		ConsumeStamina(playerSettings.staminaLossOnDash);
	}

	private void ConsumeJumpStamina()
	{
		ConsumeStamina(playerSettings.staminaLossOnJump);
	}
}
