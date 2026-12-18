namespace CFBots;

public static class CFNanoUnityRules
{
	private static readonly float[] hp = new float[10] { 9000f, 7000f, 9000f, 1400f, 9000f, 15000f, 13000f, 13000f, 0f, 14000f };

	private static readonly float[] light = new float[10] { 700f, 0f, 700f, 0f, 0f, 2000f, 2200f, 700f, 0f, 3500f };

	private static readonly float[] heavy = new float[10] { 1500f, 0f, 1500f, 0f, 0f, 5000f, 2700f, 7000f, 0f, 5000f };

	public static bool Enabled(CFNanoActor actor)
	{
		if ((bool)actor && (bool)actor.Mode)
		{
			return actor.Mode.config.originalRules;
		}
		return false;
	}

	public static bool HeroHP(CFNanoActor a, out float value)
	{
		int num = (int)(a?.HeroProfile?.kind ?? ((CFNanoHeroKind)(-1)));
		value = ((Enabled(a) && num >= 0 && num < hp.Length) ? hp[num] : 0f);
		return value > 0f;
	}

	public static bool Melee(CFNanoActor a, bool strong, out float value)
	{
		int num = (int)(a?.HeroProfile?.kind ?? ((CFNanoHeroKind)(-1)));
		value = ((!Enabled(a) || num < 0 || num >= light.Length) ? 0f : (strong ? heavy[num] : light[num]));
		return value > 0f;
	}

	public static int ZombieRole(CFNanoActor a)
	{
		return a?.ZombieStage?.resource switch
		{
			"RedNano" => 1, 
			"HulkNano" => 2, 
			"CrazyNano" => 3, 
			"AssassinNano" => 4, 
			"SmokeNano" => 5, 
			"JiangshiNano" => 6, 
			"PsychoNano" => 7, 
			"Terminator" => 8, 
			"GrandTerminator" => 9, 
			"ArmoredTerminator" => 10, 
			"DevilTerminator" => 11, 
			"ArchDevilTerminator" => 12, 
			"EvilTerminator" => 13, 
			"DemonTerminator" => 14, 
			"VoidTerminator" => 15, 
			"QueenTerminator" => 16, 
			"OutlawTerminator" => 17, 
			_ => -1, 
		};
	}

	public static int SkillCost(CFNanoActor a, int slot = 0)
	{
		return CFQQZombieRules.Cost(a, slot);
	}

	public static float Incoming(CFNanoActor a, float fallback)
	{
		return CFQQZombieRules.Shield(a, fallback);
	}

	public static float ZombieHealth(CFNanoActor a, float fallback)
	{
		int num = ZombieRole(a);
		if (!Enabled(a) || num < 1)
		{
			return fallback;
		}
		if (num <= 7)
		{
			return 4000f;
		}
		if (num <= 12)
		{
			return (a.Mode.Actors.Count > 16) ? 9000 : 8000;
		}
		return num switch
		{
			13 => 13000f, 
			14 => 16000f, 
			15 => 15000f, 
			17 => 14000f, 
			_ => fallback, 
		};
	}

	public static float ZombieMelee(CFNanoActor a, bool strong, float fallback)
	{
		int num = ZombieRole(a);
		if (!Enabled(a) || num < 1)
		{
			return fallback;
		}
		if (num <= 7)
		{
			return strong ? 1500 : 1000;
		}
		switch (num)
		{
		case 8:
		case 9:
		case 13:
			return strong ? 3000 : 2000;
		case 15:
			return strong ? 8000 : 2500;
		case 17:
			return strong ? 7500 : 2500;
		default:
			return strong ? 3500 : 2500;
		}
	}

	public static bool SkillTiming(CFNanoActor a, int slot, out float duration, out float cooldown)
	{
		return CFQQZombieRules.Timing(a, slot, out duration, out cooldown);
	}

	public static float Speed(CFNanoActor a, float fallback)
	{
		return CFQQZombieRules.Speed(a, fallback);
	}

	public static float ViewAlpha(CFNanoActor a, bool firstPerson)
	{
		if (!a || !a.Hidden)
		{
			return 1f;
		}
		if (a.ZombieStage?.resource == "CrazyNano")
		{
			if (!firstPerson)
			{
				if (a.ZombieStage.skillId != 119)
				{
					return 0.4f;
				}
				return 0.2f;
			}
			return 0.15f;
		}
		if (Enabled(a))
		{
			CFNanoHeroProfile heroProfile = a.HeroProfile;
			if (heroProfile != null && heroProfile.kind == CFNanoHeroKind.MasterHunter)
			{
				if (!firstPerson)
				{
					return 0f;
				}
				return 0.25f;
			}
		}
		CFZombieStage zombieStage = a.ZombieStage;
		if (zombieStage != null && zombieStage.BehaviorSkill == 77)
		{
			if (a.ZombieStage.skillId != 119)
			{
				return 0.4f;
			}
			return 0.2f;
		}
		if (!firstPerson)
		{
			return 0f;
		}
		return 0.22f;
	}
}
