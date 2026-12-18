using UnityEngine;

namespace CFBots;

[DefaultExecutionOrder(1800)]
public sealed class CFBladeFxFollow : MonoBehaviour
{
	public Transform target;

	private void LateUpdate()
	{
		if (!target)
		{
			Object.Destroy(base.gameObject);
		}
		else
		{
			base.transform.SetPositionAndRotation(target.position, target.rotation);
		}
	}
}
