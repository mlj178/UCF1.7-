using CFBots;
using UnityEngine;
using cowsins;

[DefaultExecutionOrder(-1200)]
[RequireComponent(typeof(PlayerMovement))]
public class CFClassicMovement : MonoBehaviour
{
	private float idleHoldDisabledUntil;

	private bool holdingGround;

	private RigidbodyConstraints freeConstraints;

	private readonly Collider[] stuckColliders = new Collider[12];

	private Vector3 stuckPosition;

	private float stuckSince;

	private float nextStuckCheck;

	private Rigidbody stepBody;

	private CapsuleCollider stepCapsule;

	private PlayerControl stepControl;

	private PlayerMovementEvents stepEvents;

	private float lastStepJump = -10f;

	private float stepSupportUntil;

	private float stairSequenceUntil;

	public const float GroundJumpForce = 22f;

	private PlayerMovement movement;

	private InputManager input;

	public bool IsStepping => Time.time < stepSupportUntil;

	public void SuspendIdleHold(float seconds)
	{
		idleHoldDisabledUntil = Mathf.Max(idleHoldDisabledUntil, Time.time + seconds);
		ReleaseGroundHold();
	}

	private void ReleaseGroundHold()
	{
		if (holdingGround && (bool)stepBody)
		{
			stepBody.constraints = freeConstraints;
			holdingGround = false;
		}
	}

	private void StabilizeIdle()
	{
		if (!stepBody || !input || !stepCapsule)
		{
			return;
		}
		if (Time.time < idleHoldDisabledUntil)
		{
			ReleaseGroundHold();
			return;
		}
		Vector3 linearVelocity = stepBody.linearVelocity;
		if (movement.Grounded && !input.Jumping && Time.time - lastStepJump > 0.3f && Mathf.Abs(input.X) + Mathf.Abs(input.Y) < 0.01f && new Vector2(linearVelocity.x, linearVelocity.z).sqrMagnitude < 0.25f && stepControl.IsMovementControllable && !PauseMenu.isPaused)
		{
			if (!holdingGround)
			{
				freeConstraints = stepBody.constraints;
				holdingGround = true;
				stepBody.linearVelocity = new Vector3(0f, linearVelocity.y, 0f);
				stepBody.constraints = freeConstraints | RigidbodyConstraints.FreezePositionX | RigidbodyConstraints.FreezePositionZ;
			}
		}
		else
		{
			ReleaseGroundHold();
		}
		if (Time.time < nextStuckCheck)
		{
			return;
		}
		nextStuckCheck = Time.time + 0.2f;
		if (!(Mathf.Abs(input.X) + Mathf.Abs(input.Y) > 0.1f) || !movement.Grounded || !stepControl.IsMovementControllable || PauseMenu.isPaused || (stepBody.position - stuckPosition).sqrMagnitude > 0.015f)
		{
			stuckPosition = stepBody.position;
			stuckSince = Time.time;
		}
		else
		{
			if (Time.time - stuckSince < 0.6f)
			{
				return;
			}
			Bounds bounds = stepCapsule.bounds;
			float num = Mathf.Min(bounds.extents.x, bounds.extents.z);
			Vector3 point = bounds.center + Vector3.up * (bounds.extents.y - num);
			Vector3 point2 = bounds.center - Vector3.up * (bounds.extents.y - num);
			int num2 = Physics.OverlapCapsuleNonAlloc(point, point2, num, stuckColliders, CFNanoBrain.WorldMask, QueryTriggerInteraction.Ignore);
			Vector3 zero = Vector3.zero;
			for (int i = 0; i < num2; i++)
			{
				Collider collider = stuckColliders[i];
				if ((bool)collider && !collider.attachedRigidbody && !(collider == stepCapsule) && Physics.ComputePenetration(stepCapsule, stepCapsule.transform.position, stepCapsule.transform.rotation, collider, collider.transform.position, collider.transform.rotation, out var direction, out var distance) && distance > 0.01f && Mathf.Abs(direction.y) < 0.7f)
				{
					zero += direction * (distance + 0.005f);
				}
			}
			if (zero.sqrMagnitude > 0.0001f)
			{
				ReleaseGroundHold();
				stepBody.position += Vector3.ClampMagnitude(zero, 0.15f);
				stuckPosition = stepBody.position;
				stuckSince = Time.time;
			}
		}
	}

	private void OnDisable()
	{
		ReleaseGroundHold();
	}

	private void InitializeSteps()
	{
		stepBody = GetComponent<Rigidbody>();
		stepCapsule = GetComponent<CapsuleCollider>();
		stepControl = GetComponent<PlayerControl>();
		stepEvents = GetComponent<PlayerDependencies>().PlayerMovementEvents.Events;
		stepEvents.OnJump.AddListener(MarkedStepJump);
	}

	private void MarkedStepJump()
	{
		lastStepJump = Time.time;
		stepSupportUntil = 0f;
	}

	private void OnDestroy()
	{
		if (stepEvents != null)
		{
			stepEvents.OnJump.RemoveListener(MarkedStepJump);
		}
	}

	private void WalkSteps()
	{
		if (!stepBody || !stepCapsule || !input || !stepControl.IsMovementControllable || PauseMenu.isPaused || Time.time - lastStepJump < 0.25f || (!movement.Grounded && !IsStepping) || (stepBody.linearVelocity.y > 2f && !IsStepping))
		{
			return;
		}
		Vector3 vector = movement.Orientation.Forward * input.Y + movement.Orientation.Right * input.X;
		vector.y = 0f;
		if (vector.sqrMagnitude < 0.01f)
		{
			return;
		}
		vector.Normalize();
		float num = stepCapsule.height * Mathf.Abs(base.transform.lossyScale.y);
		float num2 = stepCapsule.radius * Mathf.Max(Mathf.Abs(base.transform.lossyScale.x), Mathf.Abs(base.transform.lossyScale.z));
		Vector3 vector2 = base.transform.TransformVector(stepCapsule.center);
		Vector3 vector3 = stepBody.position + vector2 - Vector3.up * (num * 0.5f);
		float num3 = num2 + 0.22f;
		RaycastHit hitInfo;
		bool flag = Physics.Raycast(vector3 + Vector3.up * 0.055f, vector, out hitInfo, num3, CFNanoBrain.WorldMask, QueryTriggerInteraction.Ignore) && hitInfo.normal.y < 0.3f;
		if (!flag && !IsStepping)
		{
			return;
		}
		Vector3 vector4 = vector3 + vector * (flag ? (hitInfo.distance + 0.045f) : num3);
		if (!CFStairGeometry.NearbyFloor(vector4, out var floor))
		{
			return;
		}
		float num4 = floor.y - vector3.y;
		if (num4 < 0.015f || num4 > 0.62f)
		{
			return;
		}
		bool flag2 = Time.time < stairSequenceUntil;
		for (int i = 1; i <= 4; i++)
		{
			if (Physics.Raycast(vector4 + vector * ((float)i * 0.18f) + Vector3.up * 1.36f, Vector3.down, out var hitInfo2, 1.64f, CFNanoBrain.WorldMask, QueryTriggerInteraction.Ignore) && hitInfo2.normal.y > 0.7f && hitInfo2.point.y - floor.y > 0.12f && hitInfo2.point.y - floor.y <= 0.64f)
			{
				flag2 = true;
			}
		}
		if (Physics.Raycast(vector3 - vector * 0.72f + Vector3.up * 0.15f, Vector3.down, out var hitInfo3, 0.97f, CFNanoBrain.WorldMask, QueryTriggerInteraction.Ignore) && hitInfo3.normal.y > 0.7f && vector3.y - hitInfo3.point.y > 0.15f && vector3.y - hitInfo3.point.y < 0.67f)
		{
			flag2 = true;
		}
		if ((!(num4 > 0.35f) || flag2) && CFStairGeometry.CapsuleClear(vector3 + Vector3.up * (num4 + 0.025f), num2, num) && !Physics.Raycast(vector3 + Vector3.up * (num - 0.05f), Vector3.up, num4 + 0.1f, CFNanoBrain.WorldMask, QueryTriggerInteraction.Ignore))
		{
			float num5 = Mathf.Min(num4 + 0.015f, Mathf.Max(3.5f, movement.CurrentSpeed * 0.9f) * Time.fixedDeltaTime);
			Vector3 linearVelocity = stepBody.linearVelocity;
			stepBody.MovePosition(stepBody.position + Vector3.up * num5);
			linearVelocity.y = 0f;
			stepBody.linearVelocity = linearVelocity;
			stepSupportUntil = Time.time + 0.18f;
			if (flag2)
			{
				stairSequenceUntil = Time.time + 0.4f;
			}
		}
	}

	private void Awake()
	{
		movement = GetComponent<PlayerMovement>();
		PlayerMovementSettings playerSettings = movement.playerSettings;
		playerSettings.autoRun = false;
		playerSettings.runSpeed = playerSettings.walkSpeed;
		playerSettings.runningFOV = playerSettings.normalFOV;
		playerSettings.allowSliding = false;
		playerSettings.allowJump = true;
		playerSettings.jumpForce = 22f;
		playerSettings.maxJumps = 1;
		playerSettings.directionalJumpMethod = PlayerMovementSettings.DirectionalJumpMethod.None;
		playerSettings.canWallRun = false;
		playerSettings.canWallBounce = false;
		playerSettings.canDash = false;
	}

	private void Start()
	{
		input = GetComponent<PlayerDependencies>().InputManager;
		InitializeSteps();
	}

	private void Update()
	{
		if ((bool)input)
		{
			input.Sprinting = false;
		}
	}

	private void FixedUpdate()
	{
		if ((bool)input)
		{
			input.Sprinting = false;
		}
		WalkSteps();
		StabilizeIdle();
	}
}
