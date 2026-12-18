using UnityEngine;

namespace CFBots;

public static class CFQQZombieRules
{
	public static int Cost(CFNanoActor a, int slot = 0)
	{
		CFZombieStage cFZombieStage = (a ? a.ZombieStage : null);
		if (cFZombieStage == null)
		{
			return 0;
		}
		if (cFZombieStage.nanoType == 108)
		{
			return cFZombieStage.skillCost;
		}
		if (cFZombieStage.resource.StartsWith("VoidTerminator"))
		{
			return 0;
		}
		if (cFZombieStage.resource.StartsWith("OutlawTerminator"))
		{
			return 1000;
		}
		if (cFZombieStage.resource == "ArmoredTerminator" && slot == 0)
		{
			return 0;
		}
		if (cFZombieStage.resource.StartsWith("QueenTerminator"))
		{
			if (slot != 0)
			{
				return 500;
			}
			return 1000;
		}
		if (cFZombieStage.BehaviorSkill == 94)
		{
			return 1200;
		}
		if (cFZombieStage.BehaviorSkill == 121 || cFZombieStage.BehaviorSkill == 125)
		{
			return 0;
		}
		return cFZombieStage.skillCost;
	}

	public static bool Timing(CFNanoActor a, int slot, out float duration, out float cooldown)
	{
		duration = 0f;
		cooldown = 10f;
		CFZombieStage cFZombieStage = (a ? a.ZombieStage : null);
		if (cFZombieStage == null)
		{
			return false;
		}
		if (cFZombieStage.resource == "ArmoredTerminator")
		{
			duration = ((slot == 0) ? 1 : 3);
			return true;
		}
		if (cFZombieStage.resource == "DevilTerminator" && slot == 0)
		{
			cooldown = 8f;
			return true;
		}
		if (cFZombieStage.BehaviorSkill == 77)
		{
			duration = 5f;
			return true;
		}
		switch (cFZombieStage.skillId)
		{
		case 3:
			duration = 6f;
			cooldown = 10f;
			return true;
		case 10:
			duration = 2f;
			cooldown = 8f;
			return true;
		case 56:
			duration = 4f;
			cooldown = 10f;
			return true;
		case 89:
			duration = 10f;
			cooldown = 5f;
			return true;
		case 110:
			duration = 4f;
			cooldown = 10f;
			return true;
		case 112:
			duration = 4f;
			cooldown = 10f;
			return true;
		case 111:
			duration = 4f;
			cooldown = 10f;
			return true;
		case 113:
			duration = 4f;
			cooldown = 10f;
			return true;
		case 114:
			duration = 6f;
			cooldown = 10f;
			return true;
		case 116:
			duration = 6f;
			cooldown = 10f;
			return true;
		case 117:
			duration = 10f;
			cooldown = 5f;
			return true;
		case 118:
			duration = 3f;
			cooldown = 10f;
			return true;
		default:
			return false;
		}
	}

	public static float Speed(CFNanoActor a, float fallback)
	{
		CFZombieStage cFZombieStage = (a ? a.ZombieStage : null);
		if (cFZombieStage == null)
		{
			return fallback;
		}
		if (cFZombieStage.resource == "ArmoredTerminator")
		{
			return 1.2f;
		}
		switch (cFZombieStage.skillId)
		{
		case 110:
		case 111:
			return 1.1f;
		case 112:
		case 113:
			return 1.2f;
		case 10:
		case 118:
			return 1.13f;
		case 77:
			return 1.05f;
		case 119:
			return 1.08f;
		default:
			return fallback;
		}
	}

	public static float Shield(CFNanoActor a, float fallback)
	{
		CFZombieStage cFZombieStage = (a ? a.ZombieStage : null);
		if (cFZombieStage == null)
		{
			return fallback;
		}
		if (cFZombieStage.resource == "ArmoredTerminator")
		{
			return 0.6f;
		}
		if (cFZombieStage.resource == "Terminator" || cFZombieStage.resource == "GrandTerminator" || cFZombieStage.resource == "DevilTerminator")
		{
			return 0.03f;
		}
		return fallback;
	}

	public static float ActiveIncoming(CFNanoActor a)
	{
		if (!a || !a.ZombieRuntime || Time.time >= a.ZombieRuntime.ActiveUntil)
		{
			return 1f;
		}
		return a.ZombieStage?.skillId switch
		{
			111 => 0.85f, 
			113 => 0.7f, 
			_ => 1f, 
		};
	}
}
