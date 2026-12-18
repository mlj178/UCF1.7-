using System.Collections.Generic;
using UnityEngine;

namespace CFQQWorkshop;

[RequireComponent(typeof(BoxCollider))]
public sealed class CFSourceLadder : MonoBehaviour
{
	private static readonly HashSet<CFSourceLadder> active = new HashSet<CFSourceLadder>();

	private BoxCollider volume;

	private void OnEnable()
	{
		volume = GetComponent<BoxCollider>();
		active.Add(this);
	}

	private void OnDisable()
	{
		active.Remove(this);
	}

	public static bool Contains(Vector3 position)
	{
		foreach (CFSourceLadder item in active)
		{
			Vector3 vector = item.transform.InverseTransformPoint(position) - item.volume.center;
			Vector3 vector2 = item.volume.size * 0.5f + Vector3.one * 0.25f;
			if (Mathf.Abs(vector.x) <= vector2.x && Mathf.Abs(vector.y) <= vector2.y && Mathf.Abs(vector.z) <= vector2.z)
			{
				return true;
			}
		}
		return false;
	}
}
