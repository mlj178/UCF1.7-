using System.Collections;
using UnityEngine;

namespace cowsins;

public class JumpMotion : MonoBehaviour
{
	[SerializeField]
	private PlayerDependencies playerDependencies;

	[SerializeField]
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

	private Coroutine motionCoroutine;

	private void OnEnable()
	{
		playerDependencies.PlayerMovementEvents.Events.OnJump.AddListener(OnJump);
		playerDependencies.PlayerMovementEvents.Events.OnLand.AddListener(OnLand);
	}

	private void OnJump()
	{
		if (motionCoroutine != null)
		{
			StopCoroutine(motionCoroutine);
		}
		motionCoroutine = StartCoroutine(ApplyMotion(jumpMotion));
	}

	private void OnLand()
	{
		if (motionCoroutine != null)
		{
			StopCoroutine(motionCoroutine);
		}
		motionCoroutine = StartCoroutine(ApplyMotion(groundedMotion));
	}

	private IEnumerator ApplyMotion(AnimationCurve motionCurve)
	{
		float motion = 0f;
		while (motion < 1f)
		{
			motion += Time.deltaTime * evaluationSpeed;
			float num = motionCurve.Evaluate(motion);
			base.transform.localPosition = Vector3.Lerp(base.transform.localPosition, new Vector3(0f, num, 0f) * distance, motion);
			base.transform.localRotation = Quaternion.Lerp(base.transform.localRotation, Quaternion.Euler(new Vector3(num * rotationAmount, 0f, 0f)), motion);
			yield return null;
		}
	}
}
