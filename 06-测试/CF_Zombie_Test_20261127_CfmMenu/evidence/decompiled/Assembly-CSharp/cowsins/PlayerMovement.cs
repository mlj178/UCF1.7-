using UnityEngine;

namespace cowsins;

[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(PlayerStates))]
[RequireComponent(typeof(CapsuleCollider))]
public class PlayerMovement : MonoBehaviour, IPlayerMovementStateProvider, IPlayerMovementEventsProvider
{
	public PlayerMovementSettings playerSettings = new PlayerMovementSettings();

	private PlayerOrientation orientation = new PlayerOrientation(Vector3.zero, Quaternion.identity);

	private PlayerDependencies playerDependencies;

	private Rigidbody rb;

	private CapsuleCollider playerCapsuleCollider;

	private PlayerStates playerStates;

	private InputManager inputManager;

	private const float extraGravityForce = 30.19f;

	public bool showCapsuleGroundCheckDebugInfo;

	public PlayerMovementEvents Events { get; private set; } = new PlayerMovementEvents();

	public PlayerOrientation Orientation
	{
		get
		{
			return orientation;
		}
		set
		{
			orientation = value;
		}
	}

	public bool IsIdle => CurrentPlanarVelocityMagnitude < 0.1f;

	public float CurrentSpeed { get; set; }

	public float CurrentVelocityMagnitude { get; private set; }

	public float CurrentPlanarVelocityMagnitude { get; private set; }

	public float RunSpeed => playerSettings.runSpeed;

	public float WalkSpeed => playerSettings.walkSpeed;

	public float CrouchSpeed => playerSettings.crouchSpeed;

	public bool Grounded { get; set; }

	public bool IsCrouching { get; set; }

	public bool IsSliding { get; set; }

	public bool IsClimbing { get; set; }

	public bool IsWallRunning { get; set; }

	public bool IsDashing { get; set; }

	public bool CanShootWhileDashing => playerSettings.canShootWhileDashing;

	public bool DamageProtectionWhileDashing => playerSettings.damageProtectionWhileDashing;

	public float NormalFOV => playerSettings.normalFOV;

	public float FadeFOVAmount => playerSettings.fadeFOVAmount;

	public float WallRunningFOV => playerSettings.wallrunningFOV;

	public float RunningFOV => playerSettings.runningFOV;

	public bool AlternateSprint => playerSettings.alternateSprint;

	public bool AlternateCrouch => playerSettings.alternateCrouch;

	public bool UsesStamina => playerSettings.usesStamina;

	public MovementContext movementContext { get; private set; }

	public StaminaBehaviour staminaBehaviour { get; private set; }

	public GroundDetectionBehaviour groundDetectionBehaviour { get; private set; }

	public SpeedLinesBehaviour speedLinesBehaviour { get; private set; }

	public FootstepsBehaviour footstepsBehaviour { get; private set; }

	public VelocityHandlerBehaviour velocityHandlerBehaviour { get; private set; }

	public BasicMovementBehaviour basicMovementBehaviour { get; private set; }

	public CameraLookBehaviour cameraLookBehaviour { get; private set; }

	public JumpBehaviour jumpBehaviour { get; private set; }

	public CrouchSlideBehaviour crouchSlideBehaviour { get; private set; }

	public DashBehaviour dashBehaviour { get; private set; }

	public WallBounceBehaviour wallBounceBehaviour { get; private set; }

	public ClimbLadderBehaviour climbLadderBehaviour { get; private set; }

	public WallRunBehaviour wallRunBehaviour { get; private set; }

	public GrapplingHookBehaviour grapplingHookBehaviour { get; private set; }

	private void OnEnable()
	{
		Events.OnRespawn.AddListener(TeleportPlayer);
	}

	private void OnDisable()
	{
		Events.OnRespawn.RemoveListener(TeleportPlayer);
	}

	private void OnDestroy()
	{
		cameraLookBehaviour?.Dispose();
		staminaBehaviour?.Dispose();
		jumpBehaviour?.Dispose();
		footstepsBehaviour?.Dispose();
		wallRunBehaviour?.Dispose();
		crouchSlideBehaviour?.Dispose();
		velocityHandlerBehaviour?.Dispose();
		groundDetectionBehaviour?.Dispose();
		speedLinesBehaviour?.Dispose();
	}

	private void Start()
	{
		GetDependencies();
		ConfigureRigidbody();
		playerSettings.events.OnSpawn.Invoke();
		inputManager.SetPlayerInputModes(playerSettings);
		InitializeBehaviours();
	}

	private void Update()
	{
		groundDetectionBehaviour?.Tick();
		jumpBehaviour?.Tick();
		staminaBehaviour?.Tick();
	}

	private void FixedUpdate()
	{
		if (movementContext == null)
		{
			GetDependencies();
			if (playerDependencies == null || playerDependencies.PlayerStats == null || inputManager == null)
			{
				return;
			}
			ConfigureRigidbody();
			InitializeBehaviours();
		}
		if (!(playerDependencies == null) && playerDependencies.PlayerStats != null && !playerDependencies.PlayerStats.IsDead)
		{
			if (!IsClimbing && !movementContext.IsPlayerOnSlope)
			{
				rb.AddForce(Vector3.down * 30.19f, ForceMode.Acceleration);
			}
			if (!rb.isKinematic)
			{
				UpdateVelocityState();
			}
		}
	}

	private void UpdateVelocityState()
	{
		Vector3 linearVelocity = Vector3.ClampMagnitude(rb.linearVelocity, playerSettings.maxSpeedAllowed);
		rb.linearVelocity = linearVelocity;
		CurrentVelocityMagnitude = linearVelocity.magnitude;
		CurrentPlanarVelocityMagnitude = new Vector2(linearVelocity.x, linearVelocity.z).magnitude;
	}

	private void GetDependencies()
	{
		TryGetComponent<PlayerDependencies>(out playerDependencies);
		TryGetComponent<Rigidbody>(out rb);
		TryGetComponent<PlayerStates>(out playerStates);
		TryGetComponent<CapsuleCollider>(out playerCapsuleCollider);
		inputManager = (playerDependencies ? playerDependencies.InputManager : null);
		ValidateReferences();
	}

	private void ValidateReferences()
	{
		if (playerSettings.playerCam == null)
		{
			CowsinsUtilities.LogWarning("PlayerCam is null in Player > PlayerMovement > Assignables. Skipping Camera Look", this);
		}
		if (playerSettings.cameraFOVManager == null)
		{
			CowsinsUtilities.LogWarning("CameraFOVManager is null in Player > PlayerMovement > Assignables.", this);
		}
		if (playerSettings.useSpeedLines && playerSettings.speedLines == null)
		{
			CowsinsUtilities.LogWarning("SpeedLines Particle Effect is null in Player > PlayerMovement > Assignables.", this);
		}
	}

	private void ConfigureRigidbody()
	{
		if (!(rb == null))
		{
			rb.freezeRotation = true;
			rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
			rb.interpolation = RigidbodyInterpolation.Interpolate;
			rb.linearDamping = 0f;
			rb.angularDamping = 0.05f;
		}
	}

	private void InitializeBehaviours()
	{
		movementContext = new MovementContext
		{
			Transform = base.transform,
			Rigidbody = rb,
			Capsule = playerCapsuleCollider,
			Camera = playerSettings.playerCam,
			WhatIsGround = playerSettings.whatIsGround,
			InputManager = inputManager,
			Settings = playerSettings,
			Dependencies = playerDependencies
		};
		groundDetectionBehaviour = new GroundDetectionBehaviour(movementContext);
		basicMovementBehaviour = new BasicMovementBehaviour(movementContext);
		velocityHandlerBehaviour = new VelocityHandlerBehaviour(movementContext);
		cameraLookBehaviour = new CameraLookBehaviour(movementContext);
		jumpBehaviour = new JumpBehaviour(movementContext);
		crouchSlideBehaviour = new CrouchSlideBehaviour(movementContext);
		dashBehaviour = new DashBehaviour(movementContext);
		wallBounceBehaviour = new WallBounceBehaviour(movementContext);
		climbLadderBehaviour = new ClimbLadderBehaviour(movementContext);
		wallRunBehaviour = new WallRunBehaviour(movementContext);
		grapplingHookBehaviour = new GrapplingHookBehaviour(movementContext);
		staminaBehaviour = new StaminaBehaviour(movementContext);
		footstepsBehaviour = new FootstepsBehaviour(movementContext);
		speedLinesBehaviour = new SpeedLinesBehaviour(movementContext);
	}

	private void OnCollisionEnter(Collision collision)
	{
		if (collision.gameObject.CompareTag("Weapons"))
		{
			Physics.IgnoreCollision(collision.collider, playerCapsuleCollider);
		}
	}

	public void TeleportPlayer(Vector3 position, Quaternion rotation, bool resetStamina, bool resetDashes)
	{
		if (!(rb == null) && playerSettings != null)
		{
			rb.position = position;
			if (playerSettings.playerCam != null)
			{
				playerSettings.playerCam.rotation = rotation;
			}
			if (resetStamina)
			{
				staminaBehaviour?.ResetStamina();
			}
			if (resetDashes)
			{
				dashBehaviour?.ResetDashes();
			}
			playerStates?.ForceChangeState(playerStates._States.Default());
		}
	}
}
