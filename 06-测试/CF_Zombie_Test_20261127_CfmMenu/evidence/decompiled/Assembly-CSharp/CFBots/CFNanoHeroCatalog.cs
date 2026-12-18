using System;
using System.Collections;
using UnityEngine;

namespace CFBots;

public class CFNanoHeroCatalog : ScriptableObject
{
	public CFNanoHeroProfile[] profiles = Array.Empty<CFNanoHeroProfile>();

	private static CFNanoHeroCatalog cached;

	private static ResourceRequest loading;

	public const int RandomChoice = -1;

	public int Count => profiles.Length;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetCache()
	{
		cached = null;
		loading = null;
	}

	public static CFNanoHeroCatalog Load()
	{
		if (!cached)
		{
			cached = Resources.Load<CFNanoHeroCatalog>("CFNanoHeroes");
		}
		return cached;
	}

	public static IEnumerator Preload()
	{
		if (!cached)
		{
			if (loading == null)
			{
				loading = Resources.LoadAsync<CFNanoHeroCatalog>("CFNanoHeroes");
			}
			yield return loading;
			cached = loading.asset as CFNanoHeroCatalog;
			loading = null;
		}
	}

	public static bool IsRetired(CFNanoHeroKind kind)
	{
		switch (kind)
		{
		case CFNanoHeroKind.MasterHunterDragon:
		case CFNanoHeroKind.MasterHunterPhantom:
		case CFNanoHeroKind.MasterHeroTerracotta:
		case CFNanoHeroKind.HeroVeteran:
			return true;
		default:
			return false;
		}
	}

	public CFNanoHeroProfile Get(int index)
	{
		if (profiles.Length != 0)
		{
			return profiles[Mathf.Clamp(index, 0, profiles.Length - 1)];
		}
		return null;
	}
}
