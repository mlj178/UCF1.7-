using UnityEngine;

namespace CFBots;

public sealed class CFZombieFxSocket : MonoBehaviour
{
	public Transform target;

	private void LateUpdate()
	{
		if ((bool)target)
		{
			base.transform.SetPositionAndRotation(target.position, target.rotation);
		}
	}
}
