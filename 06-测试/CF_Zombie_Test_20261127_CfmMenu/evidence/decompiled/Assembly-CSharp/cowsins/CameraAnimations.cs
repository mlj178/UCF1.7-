using UnityEngine;

namespace cowsins;

public class CameraAnimations : MonoBehaviour
{
	[SerializeField]
	private InteractManager interactManager;

	[SerializeField]
	private float rotationResetSpeed = 2f;

	private Transform target;

	private Quaternion referenceRotation;

	private void OnEnable()
	{
		interactManager.userEvents.onDrop.AddListener(ResetTarget);
	}

	private void OnDisable()
	{
		interactManager.userEvents.onDrop.RemoveListener(ResetTarget);
	}

	private void Update()
	{
		if (target == null)
		{
			base.transform.localRotation = Quaternion.Lerp(base.transform.localRotation, Quaternion.Euler(Vector3.zero), Time.deltaTime * rotationResetSpeed);
			return;
		}
		Quaternion localRotation = Quaternion.Inverse(referenceRotation) * target.localRotation;
		base.transform.localRotation = localRotation;
	}

	public void SetTarget(Transform target)
	{
		this.target = target;
		referenceRotation = ((target != null) ? target.localRotation : Quaternion.Euler(Vector3.zero));
	}

	public void ResetTarget(Pickeable pickeable)
	{
		SetTarget(null);
	}
}
