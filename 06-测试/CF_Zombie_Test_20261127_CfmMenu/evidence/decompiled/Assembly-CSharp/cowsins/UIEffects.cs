using System.Collections;
using UnityEngine;

namespace cowsins;

public class UIEffects : MonoBehaviour
{
	private struct ContainerData
	{
		public RectTransform Transform;

		public Vector3 InitialPosition;

		public Quaternion InitialRotation;
	}

	[Title("References", true, 0f)]
	[SerializeField]
	private PlayerDependencies playerDependencies;

	[Tooltip("Assign all the UI containers to apply effects to")]
	[SerializeField]
	private RectTransform[] effectContainers;

	[SerializeField]
	[Title("UI SWAY", true, 0f)]
	[Header("Position")]
	private float amount = 0.02f;

	[SerializeField]
	private float maxAmount = 0.06f;

	[SerializeField]
	private float smoothAmount = 6f;

	[SerializeField]
	[Header("Tilt")]
	private float tiltAmount = 4f;

	[SerializeField]
	private float maxTiltAmount = 5f;

	[SerializeField]
	private float smoothTiltAmount = 12f;

	[SerializeField]
	[Title("JUMP MOTION", true, 0f, upMargin = 10f)]
	private AnimationCurve jumpMotion;

	[SerializeField]
	private AnimationCurve groundedMotion;

	[SerializeField]
	private float distance;

	[SerializeField]
	private float rotationAmount;

	[SerializeField]
	[Min(1f)]
	private float evaluationSpeed;

	private ContainerData[] containersData;

	private float InputX;

	private float InputY;

	private Vector3 swayPositionOffset = Vector3.zero;

	private Quaternion swayRotationOffset = Quaternion.identity;

	private Vector3 jumpPositionOffset = Vector3.zero;

	private Quaternion jumpRotationOffset = Quaternion.identity;

	private Coroutine jumpMotionCoroutine;

	private IPlayerControlProvider playerControl;

	private InputManager inputManager;

	private IPlayerMovementEventsProvider playerEvents;

	private void Start()
	{
		if (effectContainers != null)
		{
			containersData = new ContainerData[effectContainers.Length];
			for (int i = 0; i < effectContainers.Length; i++)
			{
				if (effectContainers[i] != null)
				{
					containersData[i] = new ContainerData
					{
						Transform = effectContainers[i],
						InitialPosition = effectContainers[i].localPosition,
						InitialRotation = effectContainers[i].localRotation
					};
				}
			}
		}
		playerControl = playerDependencies.PlayerControl;
		inputManager = playerDependencies.InputManager;
		playerEvents = playerDependencies.PlayerMovementEvents;
		playerEvents.Events.OnJump.AddListener(OnJump);
		playerEvents.Events.OnLand.AddListener(OnLand);
	}

	private void OnDestroy()
	{
		if (playerEvents != null && playerEvents.Events != null)
		{
			playerEvents.Events.OnJump.RemoveListener(OnJump);
			playerEvents.Events.OnLand.RemoveListener(OnLand);
		}
	}

	private void Update()
	{
		if (playerControl != null && !(inputManager == null))
		{
			if (playerControl.IsControllable)
			{
				SimpleSway();
			}
			ApplyCombinedTransform();
		}
	}

	private void SimpleSway()
	{
		CalculateSway();
		CalculateSwayOffsets();
	}

	private void CalculateSway()
	{
		InputX = (0f - inputManager.MouseX) / 10f - 2f * inputManager.ControllerX;
		InputY = (0f - inputManager.MouseY) / 10f - 2f * inputManager.ControllerY;
	}

	private void CalculateSwayOffsets()
	{
		float x = Mathf.Clamp(InputX * amount, 0f - maxAmount, maxAmount);
		float y = Mathf.Clamp(InputY * amount, -1f, 1f);
		swayPositionOffset = Vector3.Lerp(b: new Vector3(x, y, 0f), a: swayPositionOffset, t: Time.deltaTime * smoothAmount);
		float z = Mathf.Clamp(InputX * tiltAmount, 0f - maxTiltAmount, maxTiltAmount);
		Quaternion b = Quaternion.Euler(0f, 0f, z);
		swayRotationOffset = Quaternion.Slerp(swayRotationOffset, b, Time.deltaTime * smoothTiltAmount);
	}

	private void ApplyCombinedTransform()
	{
		if (containersData == null)
		{
			return;
		}
		for (int i = 0; i < containersData.Length; i++)
		{
			if (!(containersData[i].Transform == null))
			{
				Vector3 localPosition = containersData[i].InitialPosition + swayPositionOffset + jumpPositionOffset;
				Quaternion localRotation = containersData[i].InitialRotation * swayRotationOffset * jumpRotationOffset;
				containersData[i].Transform.localPosition = localPosition;
				containersData[i].Transform.localRotation = localRotation;
			}
		}
	}

	private void OnJump()
	{
		if (base.isActiveAndEnabled)
		{
			if (jumpMotionCoroutine != null)
			{
				StopCoroutine(jumpMotionCoroutine);
			}
			jumpMotionCoroutine = StartCoroutine(ApplyMotion(jumpMotion));
		}
	}

	private void OnLand()
	{
		if (base.isActiveAndEnabled)
		{
			if (jumpMotionCoroutine != null)
			{
				StopCoroutine(jumpMotionCoroutine);
			}
			jumpMotionCoroutine = StartCoroutine(ApplyMotion(groundedMotion));
		}
	}

	private IEnumerator ApplyMotion(AnimationCurve motionCurve)
	{
		float motion = 0f;
		while (motion < 1f)
		{
			motion += Time.deltaTime * evaluationSpeed;
			float num = motionCurve.Evaluate(motion);
			jumpPositionOffset = new Vector3(0f, num * distance, 0f);
			jumpRotationOffset = Quaternion.Euler(num * rotationAmount, 0f, 0f);
			yield return null;
		}
		jumpPositionOffset = Vector3.zero;
		jumpRotationOffset = Quaternion.identity;
	}
}
