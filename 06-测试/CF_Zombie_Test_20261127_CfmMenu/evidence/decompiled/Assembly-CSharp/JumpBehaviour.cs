using UnityEngine;
using cowsins;

public class JumpBehaviour
{
	private MovementContext context;

	private InputManager inputManager;

	private Rigidbody rb;

	private IPlayerMovementStateProvider playerMovement;

	private IPlayerMovementEventsProvider playerEvents;

	private IFallHeightProvider fallHeightProvider;

	private IPlayerControlProvider playerControl;

	private bool isJumpAvailable;

	private PlayerMovementSettings playerSettings;

	private bool wallOpposite;

	private float jumpCooldownTimer;

	private bool isCoyoteJumpAvailable;

	private PlayerOrientation orientation => playerMovement.Orientation;

	public int jumpCount { get; private set; }

	public JumpBehaviour(MovementContext context)
	{
		this.context = context;
		rb = context.Rigidbody;
		inputManager = context.InputManager;
		playerSettings = context.Settings;
		playerMovement = context.Dependencies.PlayerMovementState;
		playerEvents = context.Dependencies.PlayerMovementEvents;
		fallHeightProvider = context.Dependencies.FallHeight;
		playerControl = context.Dependencies.PlayerControl;
		isJumpAvailable = true;
		jumpCount = playerSettings.maxJumps;
		playerEvents.Events.OnLand.AddListener(ResetJumpCount);
		playerEvents.Events.OnWallRunStart.AddListener(ResetJumpsOnWallJump);
		playerEvents.Events.OnWallBounceStart.AddListener(ResetJumpsOnWallBounce);
		playerEvents.Events.OnGrappleStart.AddListener(ResetJumpsOnGrapple);
	}

	public void Dispose()
	{
		playerEvents.Events.OnLand.RemoveListener(ResetJumpCount);
		playerEvents.Events.OnWallRunStart.RemoveListener(ResetJumpsOnWallJump);
		playerEvents.Events.OnWallBounceStart.RemoveListener(ResetJumpsOnWallBounce);
		playerEvents.Events.OnGrappleStart.RemoveListener(ResetJumpsOnGrapple);
	}

	public void Enter()
	{
		if (!(rb == null))
		{
			jumpCooldownTimer = playerSettings.jumpCooldown;
			jumpCount--;
			isJumpAvailable = false;
			context.HasJumped = true;
			Vector3 linearVelocity = rb.GetLinearVelocity();
			linearVelocity.y = 0f;
			rb.SetLinearVelocity(linearVelocity);
			if (playerSettings.doubleJumpResetsFallDamage)
			{
				fallHeightProvider?.SetFallHeight(context.Transform.position.y);
			}
			if (playerMovement.IsWallRunning)
			{
				playerEvents.Events.OnWallJump?.Invoke();
			}
			else
			{
				Jump();
			}
			SoundManager.Instance.PlaySound(playerSettings.sounds.jumpSFX, 0f, 0f, randomPitch: false);
			playerSettings.events.OnJump.Invoke();
			playerEvents.Events.OnJump?.Invoke();
		}
	}

	public void Tick()
	{
		if (!isJumpAvailable)
		{
			jumpCooldownTimer -= Time.deltaTime;
			if (jumpCooldownTimer <= 0f)
			{
				isJumpAvailable = true;
			}
		}
		if (playerSettings.canCoyote)
		{
			if (playerMovement.Grounded)
			{
				context.CoyoteTimer = context.CoyoteJumpTime;
				context.HasJumped = false;
			}
			else
			{
				context.CoyoteTimer -= Time.deltaTime;
			}
			isCoyoteJumpAvailable = !playerMovement.Grounded && context.CoyoteTimer > 0f && isJumpAvailable;
		}
		if (playerMovement.Grounded && isJumpAvailable)
		{
			jumpCount = playerSettings.maxJumps;
		}
	}

	public bool CanExecute()
	{
		bool flag = playerSettings.canCoyote && isCoyoteJumpAvailable;
		bool enoughStaminaToJump = context.EnoughStaminaToJump;
		bool flag2 = jumpCount > 0;
		bool flag3 = (enoughStaminaToJump && (playerMovement.Grounded || flag || context.IsPlayerOnSlope)) || playerMovement.IsWallRunning || (flag2 && playerSettings.maxJumps > 1 && enoughStaminaToJump);
		return playerSettings.allowJump && flag2 && playerControl.IsControllable && playerControl.IsMovementControllable && isJumpAvailable && flag3;
	}

	public bool CanExecuteDoubleJump()
	{
		bool enoughStaminaToJump = context.EnoughStaminaToJump;
		bool num = jumpCount > 0;
		bool isWallRunning = playerMovement.IsWallRunning;
		bool flag = (num && playerSettings.maxJumps > 1 && enoughStaminaToJump) || (isWallRunning && enoughStaminaToJump);
		return isJumpAvailable && flag;
	}

	private void Jump()
	{
		float x = inputManager.X;
		float y = inputManager.Y;
		rb.AddForce(Vector3.up * playerSettings.jumpForce, ForceMode.Impulse);
		if (!playerMovement.Grounded && playerSettings.directionalJumpMethod != PlayerMovementSettings.DirectionalJumpMethod.None && playerSettings.maxJumps > 1 && !wallOpposite)
		{
			if (Vector3.Dot(rb.GetLinearVelocity(), new Vector3(x, 0f, y)) > 0.5f)
			{
				rb.SetLinearVelocity(rb.GetLinearVelocity() / 2f);
			}
			if (playerSettings.directionalJumpMethod == PlayerMovementSettings.DirectionalJumpMethod.InputBased)
			{
				rb.AddForce(orientation.Right * x * playerSettings.directionalJumpForce, ForceMode.Impulse);
				rb.AddForce(orientation.Forward * y * playerSettings.directionalJumpForce, ForceMode.Impulse);
			}
			if (playerSettings.directionalJumpMethod == PlayerMovementSettings.DirectionalJumpMethod.ForwardMovement)
			{
				rb.AddForce(orientation.Forward * Mathf.Abs(y) * playerSettings.directionalJumpForce, ForceMode.VelocityChange);
			}
		}
	}

	private void ResetJumpCount()
	{
		jumpCount = playerSettings.maxJumps;
		context.HasJumped = false;
	}

	private void ResetJumpsOnWallJump()
	{
		if (playerSettings.resetJumpsOnWallrun)
		{
			jumpCount = playerSettings.maxJumps;
		}
	}

	private void ResetJumpsOnWallBounce()
	{
		if (playerSettings.resetJumpsOnWallBounce)
		{
			jumpCount = playerSettings.maxJumps - 1;
		}
	}

	private void ResetJumpsOnGrapple()
	{
		if (playerSettings.resetJumpsOnGrapple)
		{
			jumpCount = playerSettings.maxJumps;
		}
	}
}
