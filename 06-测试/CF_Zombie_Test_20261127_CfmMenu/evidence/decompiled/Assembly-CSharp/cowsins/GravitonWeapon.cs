using UnityEngine;

namespace cowsins;

public class GravitonWeapon : MonoBehaviour
{
	[SerializeField]
	private Transform playerCamera;

	[SerializeField]
	private float maxDistance;

	[SerializeField]
	private LayerMask hitLayer;

	[SerializeField]
	private float lerpSpeed;

	private RaycastHit obj;

	public void Graviton()
	{
		Ray ray = new Ray(playerCamera.position, playerCamera.forward);
		if (Physics.Raycast(ray, out var hitInfo, maxDistance, hitLayer))
		{
			obj = hitInfo;
		}
		if (!(obj.transform == null) && (!(obj.transform != null) || !(Vector3.Distance(obj.transform.position, base.transform.position) > maxDistance * 2f)))
		{
			obj.transform.position = Vector3.Lerp(obj.transform.position, ray.GetPoint(maxDistance), lerpSpeed * Time.deltaTime);
		}
	}
}
