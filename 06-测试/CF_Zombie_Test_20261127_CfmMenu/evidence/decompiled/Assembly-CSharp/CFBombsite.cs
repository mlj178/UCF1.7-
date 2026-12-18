using UnityEngine;

public class CFBombsite : MonoBehaviour
{
	public float radius = 5f;

	public static bool Contains(Vector3 position)
	{
		CFBombsite[] array = Object.FindObjectsByType<CFBombsite>();
		foreach (CFBombsite cFBombsite in array)
		{
			Vector3 vector = position - cFBombsite.transform.position;
			vector.y = 0f;
			if (vector.sqrMagnitude <= cFBombsite.radius * cFBombsite.radius)
			{
				return true;
			}
		}
		return false;
	}
}
