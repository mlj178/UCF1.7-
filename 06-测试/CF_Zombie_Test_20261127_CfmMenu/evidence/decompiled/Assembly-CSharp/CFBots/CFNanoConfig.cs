using System;
using UnityEngine;

namespace CFBots;

[Serializable]
public class CFNanoConfig
{
	public int unityRulesSchema = 1;

	public int zombieType = -1;

	public int heroSchema = 3;

	public int bots = 15;

	public int countdown = 23;

	public int seconds = 340;

	public int rounds = 5;

	public int initialZombies;

	public int heroThreshold = 2;

	public int startRole;

	public int species;

	public int heroChoice;

	public float zombieHP = 3500f;

	public float terminatorHP = 9000f;

	public float heroHP = 7500f;

	public float humanDamage = 1.5f;

	public float respawn = 4f;

	public float heroSelectionSeconds = 20f;

	public bool nativeHeroSelectionTiming;

	public bool originalRules = true;

	public bool nanoArmor;

	public bool supplies = true;

	public bool heroes = true;

	public float HeroSelectionDuration
	{
		get
		{
			if (!nativeHeroSelectionTiming)
			{
				return Mathf.Clamp(heroSelectionSeconds, 5f, 60f);
			}
			return 5f;
		}
	}

	public void Clamp()
	{
		heroSelectionSeconds = Mathf.Clamp(heroSelectionSeconds, 5f, 60f);
		heroChoice = Mathf.Clamp(heroChoice, -1, (CFNanoHeroCatalog.Load()?.Count ?? 0) - 1);
		bots = Mathf.Clamp(bots, 2, 64);
		countdown = Mathf.Clamp(countdown, 1, 60);
		seconds = Mathf.Clamp(seconds, 30, 900);
		rounds = Mathf.Clamp(rounds, 1, 15);
		initialZombies = Mathf.Clamp(initialZombies, 0, Mathf.Min(8, bots));
		heroThreshold = Mathf.Clamp(heroThreshold, 1, 3);
		startRole = Mathf.Clamp(startRole, 0, 2);
		species = Mathf.Clamp(species, 0, 2);
		zombieHP = Mathf.Clamp(zombieHP, 500f, 20000f);
		terminatorHP = Mathf.Clamp(terminatorHP, 2000f, 40000f);
		heroHP = Mathf.Clamp(heroHP, 1000f, 20000f);
		humanDamage = Mathf.Clamp(humanDamage, 0.5f, 4f);
		respawn = Mathf.Clamp(respawn, 1f, 10f);
	}

	public static CFNanoConfig Read()
	{
		CFNanoConfig cFNanoConfig = new CFNanoConfig();
		try
		{
			string text = PlayerPrefs.GetString("CF.Nano4.Settings", "{}");
			JsonUtility.FromJsonOverwrite(text, cFNanoConfig);
			if (!text.Contains("\"unityRulesSchema\""))
			{
				if (cFNanoConfig.countdown == 20)
				{
					cFNanoConfig.countdown = 23;
				}
				if (cFNanoConfig.seconds == 180)
				{
					cFNanoConfig.seconds = 340;
				}
				cFNanoConfig.unityRulesSchema = 1;
			}
			bool flag = text.Contains("\"heroSchema\"");
			if (!flag || cFNanoConfig.heroSchema < 3)
			{
				CFNanoHeroProfile[] array = CFNanoHeroCatalog.Load()?.profiles;
				CFNanoHeroKind legacyKind = (CFNanoHeroKind)cFNanoConfig.heroChoice;
				cFNanoConfig.heroChoice = (((!flag && cFNanoConfig.heroChoice == 10) || CFNanoHeroCatalog.IsRetired(legacyKind) || array == null) ? (-1) : Array.FindIndex(array, (CFNanoHeroProfile hero) => hero.kind == legacyKind));
				cFNanoConfig.heroSchema = 3;
			}
		}
		catch (ArgumentException)
		{
		}
		cFNanoConfig.Clamp();
		return cFNanoConfig;
	}

	public void Save()
	{
		Clamp();
		PlayerPrefs.SetString("CF.Nano4.Settings", JsonUtility.ToJson(this));
		PlayerPrefs.Save();
	}
}
