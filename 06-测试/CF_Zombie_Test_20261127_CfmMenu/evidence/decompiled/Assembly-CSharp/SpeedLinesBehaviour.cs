using UnityEngine;
using cowsins;

public class SpeedLinesBehaviour
{
	private Rigidbody rb;

	private IPlayerMovementStateProvider playerMovement;

	private IPlayerMovementEventsProvider playerEvents;

	private PlayerMovementSettings playerSettings;

	private float lastVelocityMagnitude = -1f;

	private bool isSpeedLinesActive;

	public SpeedLinesBehaviour(MovementContext context)
	{
		rb = context.Rigidbody;
		playerMovement = context.Dependencies.PlayerMovementState;
		playerEvents = context.Dependencies.PlayerMovementEvents;
		playerSettings = context.Settings;
		playerEvents.Events.OnMoving.AddListener(Tick);
		playerEvents.Events.OnDashing.AddListener(Tick);
		playerEvents.Events.OnIdle.AddListener(StopSpeedlines);
	}

	public void Dispose()
	{
		playerEvents.Events.OnMoving.RemoveListener(Tick);
		playerEvents.Events.OnDashing.RemoveListener(Tick);
		playerEvents.Events.OnIdle.RemoveListener(StopSpeedlines);
	}

	public void Tick()
	{
		ParticleSystem speedLines = playerSettings.speedLines;
		if (!CanExecute())
		{
			return;
		}
		if (!playerSettings.useSpeedLines || PauseMenu.isPaused || playerMovement.IsClimbing)
		{
			if (isSpeedLinesActive)
			{
				speedLines.Stop();
				isSpeedLinesActive = false;
			}
			return;
		}
		float magnitude = rb.GetLinearVelocity().magnitude;
		if (Mathf.Abs(magnitude - lastVelocityMagnitude) > lastVelocityMagnitude * 0.05f)
		{
			lastVelocityMagnitude = magnitude;
			bool flag = magnitude >= playerSettings.minSpeedToUseSpeedLines;
			if (flag && !isSpeedLinesActive)
			{
				speedLines.Play();
				isSpeedLinesActive = true;
			}
			else if (!flag && isSpeedLinesActive)
			{
				speedLines.Stop();
				isSpeedLinesActive = false;
			}
			if (isSpeedLinesActive)
			{
				ParticleSystem.EmissionModule emission = speedLines.emission;
				float num = ((magnitude > playerMovement.RunSpeed) ? 200 : 70);
				emission.rateOverTime = num * playerSettings.speedLinesAmount;
			}
		}
	}

	public bool CanExecute()
	{
		return playerSettings.speedLines != null;
	}

	public void StopSpeedlines()
	{
		if (playerSettings.speedLines != null)
		{
			playerSettings.speedLines.Stop();
			isSpeedLinesActive = false;
			lastVelocityMagnitude = -1f;
		}
	}
}
