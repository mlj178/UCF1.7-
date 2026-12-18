using UnityEngine;

namespace CFBots;

public static class CFHeroDashMotion
{
	public static float Move(Rigidbody body, Vector3 direction, float distance)
	{
		float num = distance;
		RaycastHit[] array = body.SweepTestAll(direction, distance + 0.03f, QueryTriggerInteraction.Ignore);
		for (int i = 0; i < array.Length; i++)
		{
			RaycastHit raycastHit = array[i];
			if ((bool)raycastHit.collider && ((1 << raycastHit.collider.gameObject.layer) & CFNanoBrain.WorldMask) != 0 && !(Vector3.Dot(raycastHit.normal, direction) >= -0.05f))
			{
				num = Mathf.Min(num, Mathf.Max(0f, raycastHit.distance - 0.03f));
			}
		}
		if (num > 0f)
		{
			body.MovePosition(body.position + direction * num);
		}
		return num;
	}
}
