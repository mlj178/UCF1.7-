using UnityEngine;

namespace CFBots;

public sealed class CFDemonDiveSlowDebuff : MonoBehaviour
{
	private float until;

	private float multiplier = 1f;

	public bool Active => Time.time < until;

	public float Multiplier
	{
		get
		{
			if (!Active)
			{
				return 1f;
			}
			return multiplier;
		}
	}

	public void Apply(float duration, float speedMultiplier)
	{
		until = Mathf.Max(until, Time.time + duration);
		multiplier = Mathf.Clamp(speedMultiplier, 0.05f, 1f);
	}

	private void Update()
	{
		CFNanoActor component = GetComponent<CFNanoActor>();
		if (!Active || !component || !component.Alive || !component.Mode || !component.Mode.Fighting)
		{
			Object.Destroy(this);
		}
	}
}
