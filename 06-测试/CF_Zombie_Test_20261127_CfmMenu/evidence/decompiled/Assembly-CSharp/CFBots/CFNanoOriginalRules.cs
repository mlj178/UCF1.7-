using UnityEngine;

namespace CFBots;

public static class CFNanoOriginalRules
{
	private static readonly float[] power = new float[31]
	{
		3.4f, 3.5f, 3.6f, 3.7f, 3.8f, 3.9f, 4f, 4.2f, 4.4f, 4.6f,
		4.8f, 5f, 5.2f, 5.4f, 5.6f, 5.8f, 6f, 6.2f, 6.4f, 6.6f,
		6.6f, 6.6f, 6.6f, 6.6f, 6.6f, 6.6f, 6.6f, 6.6f, 6.6f, 6.6f,
		6.6f
	};

	private static readonly Vector2Int[] initial = new Vector2Int[30]
	{
		new Vector2Int(0, 0),
		new Vector2Int(0, 1),
		new Vector2Int(0, 1),
		new Vector2Int(0, 1),
		new Vector2Int(1, 1),
		new Vector2Int(1, 1),
		new Vector2Int(1, 1),
		new Vector2Int(2, 1),
		new Vector2Int(2, 1),
		new Vector2Int(2, 1),
		new Vector2Int(2, 1),
		new Vector2Int(2, 1),
		new Vector2Int(2, 1),
		new Vector2Int(2, 1),
		new Vector2Int(2, 1),
		new Vector2Int(2, 1),
		new Vector2Int(2, 2),
		new Vector2Int(2, 2),
		new Vector2Int(2, 2),
		new Vector2Int(3, 2),
		new Vector2Int(3, 2),
		new Vector2Int(3, 2),
		new Vector2Int(3, 2),
		new Vector2Int(3, 2),
		new Vector2Int(3, 2),
		new Vector2Int(3, 2),
		new Vector2Int(3, 2),
		new Vector2Int(3, 2),
		new Vector2Int(3, 2),
		new Vector2Int(3, 2)
	};

	public static bool Enabled(CFNanoActor a)
	{
		if ((bool)a && (bool)a.Mode)
		{
			return a.Mode.config.originalRules;
		}
		return false;
	}

	private static float Read(CFNanoHeroKind kind, int field)
	{
		return kind switch
		{
			CFNanoHeroKind.HumanBoss => field switch
			{
				4 => 0f, 
				3 => 0f, 
				2 => 1700f, 
				1 => 800f, 
				0 => 11500f, 
				_ => 0f, 
			}, 
			CFNanoHeroKind.Savior => field switch
			{
				4 => 0f, 
				3 => 0f, 
				2 => 2000f, 
				1 => 1400f, 
				0 => 7000f, 
				_ => 0f, 
			}, 
			CFNanoHeroKind.WomanHumanBoss => field switch
			{
				4 => 0f, 
				3 => 0f, 
				2 => 4000f, 
				1 => 1400f, 
				0 => 7000f, 
				_ => 0f, 
			}, 
			CFNanoHeroKind.GhostBlade => field switch
			{
				4 => 0f, 
				3 => 0f, 
				2 => 7500f, 
				1 => 3000f, 
				0 => 14000f, 
				_ => 0f, 
			}, 
			CFNanoHeroKind.DevilHunter => field switch
			{
				4 => 0f, 
				3 => 0f, 
				2 => 2000f, 
				1 => 1400f, 
				0 => 7000f, 
				_ => 0f, 
			}, 
			CFNanoHeroKind.MasterHumanHero => field switch
			{
				4 => 0f, 
				3 => 0f, 
				2 => 5000f, 
				1 => 1500f, 
				0 => 15000f, 
				_ => 0f, 
			}, 
			CFNanoHeroKind.MasterHunter => field switch
			{
				4 => 0f, 
				3 => 0f, 
				2 => 2500f, 
				1 => 1800f, 
				0 => 12000f, 
				_ => 0f, 
			}, 
			CFNanoHeroKind.AsceticHero => field switch
			{
				4 => 5f, 
				3 => 12f, 
				2 => 7500f, 
				1 => 700f, 
				0 => 13000f, 
				_ => 0f, 
			}, 
			CFNanoHeroKind.MysticHero => field switch
			{
				4 => 7f, 
				3 => 11f, 
				2 => 8000f, 
				1 => 3500f, 
				0 => 14000f, 
				_ => 14f, 
			}, 
			CFNanoHeroKind.MechanicHero => field switch
			{
				4 => 18f, 
				3 => 20f, 
				2 => 5000f, 
				1 => 3000f, 
				0 => 12000f, 
				_ => 10f, 
			}, 
			CFNanoHeroKind.MasterHunterDragon => field switch
			{
				4 => 0f, 
				3 => 0f, 
				2 => 1300f, 
				1 => 500f, 
				0 => 6000f, 
				_ => 0f, 
			}, 
			CFNanoHeroKind.TopMasterHero => field switch
			{
				4 => 0f, 
				3 => 0f, 
				2 => 1300f, 
				1 => 500f, 
				0 => 9000f, 
				_ => 0f, 
			}, 
			CFNanoHeroKind.SubtletyHero => field switch
			{
				4 => 0f, 
				3 => 0f, 
				2 => 1300f, 
				1 => 500f, 
				0 => 7000f, 
				_ => 0f, 
			}, 
			CFNanoHeroKind.MechanicWomanHero => field switch
			{
				4 => 18f, 
				3 => 20f, 
				2 => 5500f, 
				1 => 3300f, 
				0 => 12840f, 
				_ => 10f, 
			}, 
			CFNanoHeroKind.MasterHeroAssassin => field switch
			{
				4 => 0f, 
				3 => 0f, 
				2 => 5000f, 
				1 => 1650f, 
				0 => 13000f, 
				_ => 0f, 
			}, 
			CFNanoHeroKind.MasterHeroTerracotta => field switch
			{
				4 => 0f, 
				3 => 0f, 
				2 => 5000f, 
				1 => 1650f, 
				0 => 13000f, 
				_ => 0f, 
			}, 
			CFNanoHeroKind.BlazeHeroNezha => field switch
			{
				4 => 0f, 
				3 => 0f, 
				2 => 8000f, 
				1 => 3000f, 
				0 => 14000f, 
				_ => 0f, 
			}, 
			CFNanoHeroKind.AsceticHeroSavageFist => field switch
			{
				4 => 5f, 
				3 => 12f, 
				2 => 5000f, 
				1 => 1650f, 
				0 => 13000f, 
				_ => 0f, 
			}, 
			CFNanoHeroKind.HumanHeroTerminator => field switch
			{
				4 => 0f, 
				3 => 0f, 
				2 => 5000f, 
				1 => 2500f, 
				0 => 0f, 
				_ => 0f, 
			}, 
			_ => 0f, 
		};
	}

	public static float HeroHP(CFNanoActor a)
	{
		if (CFNanoUnityRules.HeroHP(a, out var value))
		{
			return value;
		}
		float num = ((a.HeroProfile != null && Enabled(a)) ? Read(a.HeroProfile.kind, 0) : 0f);
		if (!(num > 0f))
		{
			return a.Mode.config.heroHP;
		}
		return num;
	}

	public static float Melee(CFNanoActor a, bool heavy, float fallback)
	{
		if (CFNanoUnityRules.Melee(a, heavy, out var value))
		{
			return value;
		}
		float num = ((a.HeroProfile != null && Enabled(a)) ? Read(a.HeroProfile.kind, (!heavy) ? 1 : 2) : 0f);
		if (!(num > 0f))
		{
			return fallback;
		}
		return num;
	}

	public static float Cooldown(CFNanoActor a, float fallback)
	{
		float num = ((a.HeroProfile != null && Enabled(a)) ? Read(a.HeroProfile.kind, 3) : 0f);
		if (!(num > 0f))
		{
			return fallback;
		}
		return num;
	}

	public static float SkillDuration(CFNanoActor a, float fallback)
	{
		float num = ((a.HeroProfile != null && Enabled(a)) ? Read(a.HeroProfile.kind, 4) : 0f);
		if (!(num > 0f))
		{
			return fallback;
		}
		return num;
	}

	public static float UtilityCooldown(CFNanoActor a, float fallback)
	{
		float num = ((a.HeroProfile != null && Enabled(a)) ? Read(a.HeroProfile.kind, 5) : 0f);
		if (!(num > 0f))
		{
			return fallback;
		}
		return num;
	}

	public static float ShieldAmount(CFNanoActor a, float fallback)
	{
		if (Enabled(a))
		{
			CFNanoHeroProfile heroProfile = a.HeroProfile;
			if (heroProfile == null || heroProfile.kind != CFNanoHeroKind.AsceticHero)
			{
				CFNanoHeroProfile heroProfile2 = a.HeroProfile;
				if (heroProfile2 == null || heroProfile2.kind != CFNanoHeroKind.AsceticHeroSavageFist)
				{
					return fallback;
				}
				return 4000f;
			}
			return 7000f;
		}
		return fallback;
	}

	public static float ShieldBoomDamage(CFNanoActor a, float fallback)
	{
		if (Enabled(a))
		{
			CFNanoHeroProfile heroProfile = a.HeroProfile;
			if (heroProfile == null || heroProfile.kind != CFNanoHeroKind.AsceticHero)
			{
				CFNanoHeroProfile heroProfile2 = a.HeroProfile;
				if (heroProfile2 == null || heroProfile2.kind != CFNanoHeroKind.AsceticHeroSavageFist)
				{
					return fallback;
				}
				return 5000f;
			}
			return 2500f;
		}
		return fallback;
	}

	public static float ShieldBoomRange(CFNanoActor a, float fallback)
	{
		if (Enabled(a))
		{
			CFNanoHeroProfile heroProfile = a.HeroProfile;
			if (heroProfile == null || heroProfile.kind != CFNanoHeroKind.AsceticHero)
			{
				CFNanoHeroProfile heroProfile2 = a.HeroProfile;
				if (heroProfile2 == null || heroProfile2.kind != CFNanoHeroKind.AsceticHeroSavageFist)
				{
					goto IL_0037;
				}
			}
			return 13f;
		}
		goto IL_0037;
		IL_0037:
		return fallback;
	}

	public static float TurretRange(CFNanoActor a)
	{
		int num;
		if (!Enabled(a))
		{
			num = 24;
		}
		else
		{
			CFNanoHeroProfile heroProfile = a.HeroProfile;
			num = ((heroProfile != null && heroProfile.kind == CFNanoHeroKind.MechanicWomanHero) ? 17 : 20);
		}
		return num;
	}

	public static float TurretDamage(CFNanoActor a)
	{
		return Enabled(a) ? 200 : 240;
	}

	public static float TurretInterval(CFNanoActor a)
	{
		if (!Enabled(a))
		{
			return 0.16f;
		}
		return 0.2f;
	}

	public static float FreezeDuration(CFNanoActor a)
	{
		if (Enabled(a))
		{
			CFNanoHeroProfile heroProfile = a.HeroProfile;
			if (heroProfile != null && heroProfile.kind == CFNanoHeroKind.MysticHero)
			{
				return 7f;
			}
		}
		return 2.5f;
	}

	public static float Respawn(CFNanoActor a)
	{
		if (!Enabled(a))
		{
			return a.Mode.config.respawn;
		}
		return 1f;
	}

	public static float HumanPower(int lostHumans)
	{
		return power[Mathf.Clamp(lostHumans, 0, power.Length - 1)];
	}

	public static Vector2Int InitialZombies(int population)
	{
		return new Vector2Int((population >= 8) ? ((population < 20) ? 1 : Mathf.CeilToInt((float)population * 2f / 30f)) : 0, (population <= 16) ? 1 : Mathf.CeilToInt((float)population * 2f / 30f));
	}
}
