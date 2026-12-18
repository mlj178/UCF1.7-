using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace CFBots;

public class CFHeroFxLibrary : ScriptableObject
{
	public CFHeroFxTimeline[] timelines = Array.Empty<CFHeroFxTimeline>();

	private Dictionary<string, CFHeroFxTimeline> index;

	private static CFHeroFxLibrary cached;

	private static ResourceRequest loading;

	public CFHeroFxTimeline Find(string name)
	{
		if (string.IsNullOrWhiteSpace(name))
		{
			return null;
		}
		if (index == null)
		{
			index = new Dictionary<string, CFHeroFxTimeline>(StringComparer.OrdinalIgnoreCase);
			CFHeroFxTimeline[] array = timelines;
			foreach (CFHeroFxTimeline cFHeroFxTimeline in array)
			{
				if (cFHeroFxTimeline != null && !string.IsNullOrWhiteSpace(cFHeroFxTimeline.name))
				{
					index[cFHeroFxTimeline.name.Trim()] = cFHeroFxTimeline;
				}
			}
		}
		if (!index.TryGetValue(name.Trim(), out var value))
		{
			return null;
		}
		return value;
	}

	private void OnEnable()
	{
		index = null;
	}

	private void OnValidate()
	{
		index = null;
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetCache()
	{
		cached = null;
		loading = null;
	}

	public static IEnumerator Preload()
	{
		if (!cached)
		{
			if (loading == null)
			{
				loading = Resources.LoadAsync<CFHeroFxLibrary>("CFHeroWeaponFX");
			}
			yield return loading;
			cached = loading.asset as CFHeroFxLibrary;
			loading = null;
		}
	}

	public static CFHeroFxLibrary Load()
	{
		if (!cached)
		{
			return cached = Resources.Load<CFHeroFxLibrary>("CFHeroWeaponFX");
		}
		return cached;
	}
}
