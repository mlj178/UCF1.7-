using UnityEngine;

namespace cowsins;

public class MoveCamera : MonoBehaviour
{
	[Tooltip("Reference to our Camera Head Transform, that defines the placement of our Camera")]
	[SerializeField]
	private Transform cameraHead;

	private void Update()
	{
		base.transform.position = cameraHead.transform.position;
	}
}
