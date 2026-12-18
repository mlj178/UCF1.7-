using System.Collections;
using UnityEngine;
using cowsins;

public class DashBehaviour
{
	private MovementContext context;

	private Rigidbody rb;

	private IPlayerMovementStateProvider playerMovement;

	private IPlayerMovementEventsProvider playerEvents;

	private IPlayerControlProvider playerControl;

	private PlayerMovementSettings playerSettings;

	public int currentDashes;

	private Vector2 input;

	private Transform playerCam;

	private MonoBehaviour CoroutineRunner;

	private PlayerOrientation orientation => playerMovement.Orientation;

	public DashBehaviour(MovementContext context)
	{
		this.context = context;
		rb = context.Rigidbody;
		playerMovement = context.Dependencies.PlayerMovementState;
		playerEvents = context.Dependencies.PlayerMovementEvents;
		playerControl = context.Dependencies.PlayerControl;
		CoroutineRunner = context.Transform.GetComponent<MonoBehaviour>();
		playerSettings = context.Settings;
		playerCam = context.Camera;
		if (playerSettings.canDash && !playerSettings.infiniteDashes)
		{
			playerEvents.Events.OnInitializeDash?.Invoke(playerSettings.amountOfDashes);
			currentDashes = playerSettings.amountOfDashes;
		}
	}

	public void Enter(Vector2 input)
	{
		this.input = input;
		playerMovement.IsDashing = true;
		rb.useGravity = true;
		if (!playerSettings.infiniteDashes)
		{
			currentDashes--;
			playerEvents.Events.OnDashUsed?.Invoke(currentDashes);
			CallRegainDash();
		}
		playerEvents.Events.OnDashStart?.Invoke();
		SoundManager.Instance.PlaySound(playerSettings.sounds.dashSFX, 0f, 0f, randomPitch: false);
	}

	public void Tick()
	{
		Vector3 properDirection = GetProperDirection();
		rb.AddForce(properDirection * playerSettings.dashForce * Time.deltaTime, ForceMode.Impulse);
		Vector3 linearVelocity = rb.GetLinearVelocity();
		linearVelocity.y = 0f;
		rb.SetLinearVelocity(linearVelocity);
		playerEvents.Events.OnDashing?.Invoke();
	}

	public void Exit()
	{
		playerMovement.IsDashing = false;
		rb.useGravity = true;
		playerSettings.events.OnEndDash?.Invoke();
	}

	public bool CanExecute()
	{
		if (playerControl.IsControllable && playerControl.IsMovementControllable && playerSettings.canDash)
		{
			if (!playerSettings.infiniteDashes)
			{
				if (currentDashes > 0)
				{
					return !playerSettings.infiniteDashes;
				}
				return false;
			}
			return true;
		}
		return false;
	}

	private Vector3 GetProperDirection()
	{
		Vector3 result = Vector3.zero;
		switch (playerSettings.dashMethod)
		{
		case PlayerMovementSettings.DashMethod.ForwardAlways:
			result = orientation.Forward;
			break;
		case PlayerMovementSettings.DashMethod.Free:
			result = playerCam.forward;
			break;
		case PlayerMovementSettings.DashMethod.InputBased:
			result = ((input.x == 0f && input.y == 0f) ? orientation.Forward : CameraBasedInput());
			break;
		}
		return result;
	}

	private Vector3 CameraBasedInput()
	{
		Vector3 forward = playerCam.transform.forward;
		Vector3 right = playerCam.transform.right;
		forward.y = 0f;
		right.y = 0f;
		forward.Normalize();
		right.Normalize();
		return forward * input.y + right * input.x;
	}

	public void CallRegainDash()
	{
		CoroutineRunner.StartCoroutine(RegainDashAfterDelay(playerSettings.dashCooldown));
	}

	private IEnumerator RegainDashAfterDelay(float delay)
	{
		yield return new WaitForSeconds(delay);
		RegainDash();
	}

	private void RegainDash()
	{
		currentDashes++;
		playerEvents.Events.OnDashGained?.Invoke(currentDashes);
	}

	public void ResetDashes()
	{
		currentDashes = playerSettings.amountOfDashes;
	}
}
