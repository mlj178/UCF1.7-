using UnityEngine;

namespace CFBots;

public sealed class CFZombieRoarDebuff : MonoBehaviour
{
	private CFNanoActor actor;

	private float slowEnd;

	private float fearEnd;

	private float multiplier;

	private bool fearApplied;

	public float Multiplier
	{
		get
		{
			if (!(Time.time < slowEnd))
			{
				return 1f;
			}
			return multiplier;
		}
	}

	public void Apply(CFNanoActor a, float slowDuration, float slowMultiplier, float fearDuration)
	{
		actor = a;
		slowEnd = Time.time + slowDuration;
		fearEnd = slowEnd + fearDuration;
		multiplier = Mathf.Clamp01(slowMultiplier);
		fearApplied = false;
		a.ApplyPlayerLocomotion(force: true);
	}

	private void Update()
	{
		if (!actor || !actor.Alive)
		{
			Object.Destroy(this);
			return;
		}
		if (!fearApplied && Time.time >= slowEnd)
		{
			fearApplied = true;
			actor.UnityFearUntil = Mathf.Max(actor.UnityFearUntil, fearEnd);
		}
		actor.ApplyPlayerLocomotion();
		if (Time.time >= fearEnd)
		{
			Object.Destroy(this);
		}
	}
}
