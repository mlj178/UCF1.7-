using UnityEngine;
using cowsins;

namespace CFBots;

public sealed class CFZombieSweepDamage : MonoBehaviour
{
	private CFNanoActor owner;

	private CFNanoActor target;

	private float left;

	private float until;

	private float tick;

	public void Initialize(CFNanoActor from, CFNanoActor to, float damage)
	{
		owner = from;
		target = to;
		left = damage;
		until = Time.time + 5f;
		tick = Time.time + 0.2f;
	}

	private void Update()
	{
		if (!owner || !target || !target.Alive || !target.Mode.Fighting)
		{
			Object.Destroy(this);
		}
		else if (!PauseMenu.isPaused)
		{
			if (Time.time >= tick)
			{
				tick = Time.time + 0.2f;
				float num = Mathf.Min(left, left / Mathf.Max(1f, Mathf.Ceil((until - Time.time) / 0.2f)));
				left -= num;
				target.Hurt(num, owner, knife: true, head: false);
			}
			if (Time.time >= until || left <= 0f)
			{
				Object.Destroy(this);
			}
		}
	}
}
