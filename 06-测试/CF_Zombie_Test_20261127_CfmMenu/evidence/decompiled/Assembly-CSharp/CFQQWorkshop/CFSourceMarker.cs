using UnityEngine;

namespace CFQQWorkshop;

public sealed class CFSourceMarker : MonoBehaviour
{
	public string sourceClass;

	public string sourceName;

	public Vector3 sourcePosition;

	public Vector3 dimensions;

	private void OnDrawGizmosSelected()
	{
		Gizmos.color = ((sourceClass == "GameStartPoint") ? Color.cyan : Color.yellow);
		if (dimensions.sqrMagnitude > 0f)
		{
			Gizmos.DrawWireCube(base.transform.position, dimensions * 2f);
			return;
		}
		Gizmos.DrawWireSphere(base.transform.position, 0.35f);
		Gizmos.DrawLine(base.transform.position, base.transform.position + base.transform.forward * 2f);
	}
}
