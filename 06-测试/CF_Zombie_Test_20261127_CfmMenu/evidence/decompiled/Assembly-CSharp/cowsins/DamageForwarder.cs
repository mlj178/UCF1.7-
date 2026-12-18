using UnityEngine;

namespace cowsins;

public class DamageForwarder : MonoBehaviour
{
	[Tooltip("The actual stats component that should receive damage. If null, it will search the root on Awake.")]
	public PlayerStats targetStats;

	private void Awake()
	{
		if (targetStats == null)
		{
			targetStats = GetComponentInParent<PlayerStats>();
			if (targetStats == null && base.transform.root != null)
			{
				targetStats = base.transform.root.GetComponentInChildren<PlayerStats>();
			}
		}
	}
}
