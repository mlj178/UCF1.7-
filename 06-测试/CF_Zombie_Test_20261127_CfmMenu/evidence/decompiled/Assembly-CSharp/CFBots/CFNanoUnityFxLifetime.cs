using UnityEngine;

namespace CFBots;

public sealed class CFNanoUnityFxLifetime : MonoBehaviour
{
	private CFNanoActor actor;

	private CFNanoRole role;

	private int type;

	private int hero;

	private int round;

	private float end;

	public void Initialize(CFNanoActor a, float seconds)
	{
		actor = a;
		role = a.Role;
		type = a.NanoType;
		hero = a.HeroIndex;
		round = a.Mode.Round;
		end = Time.time + Mathf.Max(0.05f, seconds);
	}

	private void Update()
	{
		if (!actor || !actor.Alive || !actor.Mode.Fighting || actor.Mode.Round != round || actor.Role != role || actor.NanoType != type || actor.HeroIndex != hero || Time.time >= end)
		{
			Object.Destroy(base.gameObject);
		}
	}
}
