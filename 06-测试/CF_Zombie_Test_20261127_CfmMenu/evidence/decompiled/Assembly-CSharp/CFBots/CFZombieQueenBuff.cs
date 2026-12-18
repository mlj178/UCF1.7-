using UnityEngine;

namespace CFBots;

public sealed class CFZombieQueenBuff : MonoBehaviour
{
	private CFNanoActor actor;

	private float added;

	private float speedBonus;

	private int selfStacks;

	public float MoveMultiplier
	{
		get
		{
			if (!actor || !actor.Alive || !actor.Zombie)
			{
				return 1f;
			}
			return 1f + speedBonus;
		}
	}

	public int FinalSelfStacks => selfStacks;

	public float AddedMaxHP => added;

	private void AddHealth(CFNanoActor a, float amount, bool capCurrentHP = true)
	{
		float num = (capCurrentHP ? Mathf.Max(0f, Mathf.Min(amount, 60000f - a.HP)) : amount);
		added += num;
		a.MaxHP += num;
		a.HP += num;
		a.SyncHealth();
	}

	public void Apply(CFNanoActor a)
	{
		if ((bool)a && a.Alive && a.Zombie)
		{
			actor = a;
			AddHealth(a, 1500f);
			speedBonus = Mathf.Min(0.9f, speedBonus + 0.1f);
			a.ApplyPlayerLocomotion(force: true);
		}
	}

	public bool ApplyFinalSelf(CFNanoActor a)
	{
		if (!a || !a.Alive || a.NanoType != 68 || selfStacks >= 5)
		{
			return false;
		}
		actor = a;
		selfStacks++;
		AddHealth(a, 500f, capCurrentHP: false);
		speedBonus = Mathf.Min(0.5f, speedBonus + 0.1f);
		a.ApplyPlayerLocomotion(force: true);
		return true;
	}

	private void Update()
	{
		if (!actor || !actor.Alive || !actor.Zombie || !actor.Mode.Fighting)
		{
			Expire();
		}
	}

	public void Expire()
	{
		if ((bool)actor && added > 0f)
		{
			actor.MaxHP = Mathf.Max(1f, actor.MaxHP - added);
			actor.HP = Mathf.Min(actor.HP, actor.MaxHP);
		}
		added = (speedBonus = 0f);
		selfStacks = 0;
		if ((bool)actor)
		{
			actor.SyncHealth();
			actor.ApplyPlayerLocomotion(force: true);
		}
		Object.Destroy(this);
	}
}
