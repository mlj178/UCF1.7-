using UnityEngine;
using cowsins;

namespace CFBots;

public class CFBotHitbox : MonoBehaviour, IDamageable
{
	public CFBotAgent bot;

	public bool head;

	public CFHitZone zone = CFHitZone.Chest;

	public CFHitZone Zone
	{
		get
		{
			if (!head)
			{
				return zone;
			}
			return CFHitZone.Head;
		}
	}

	public float Health
	{
		get
		{
			if (!bot)
			{
				return 0f;
			}
			return bot.Health;
		}
	}

	public float Shield
	{
		get
		{
			if (!bot)
			{
				return 0f;
			}
			return bot.Shield;
		}
	}

	public bool IsDead
	{
		get
		{
			if ((bool)bot)
			{
				return bot.IsDead;
			}
			return true;
		}
	}

	public void Damage(float damage, bool isHeadshot)
	{
		if ((bool)bot)
		{
			bot.Damage(damage, head || isHeadshot, this);
		}
	}
}
