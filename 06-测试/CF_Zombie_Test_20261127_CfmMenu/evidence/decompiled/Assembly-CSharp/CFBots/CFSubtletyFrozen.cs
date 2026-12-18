using UnityEngine;

namespace CFBots;

public sealed class CFSubtletyFrozen : MonoBehaviour
{
	private CFNanoActor actor;

	private int hits;

	private int limit;

	public int Hits => hits;

	public void Initialize(CFNanoActor a, int count)
	{
		actor = a;
		limit = count;
		hits = 0;
	}

	public void ReceiveHit()
	{
		CFMysticIcePrison component = GetComponent<CFMysticIcePrison>();
		if (!actor || !component || component.Effect?.timeline.name != "3rd_n_subtlyhero_dart_ice_grenade_loop")
		{
			Object.Destroy(this);
		}
		else if (++hits >= limit)
		{
			actor.FrozenUntil = 0f;
			Object.Destroy(this);
		}
	}

	private void Update()
	{
		if (!actor || !actor.Alive || !actor.Zombie || Time.time >= actor.FrozenUntil)
		{
			Object.Destroy(this);
		}
	}
}
