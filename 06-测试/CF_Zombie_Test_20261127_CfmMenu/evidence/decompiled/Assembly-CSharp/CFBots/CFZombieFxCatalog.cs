using System;
using System.Linq;
using UnityEngine;

namespace CFBots;

public sealed class CFZombieFxCatalog : ScriptableObject
{
	public CFZombieFxProfile[] profiles = Array.Empty<CFZombieFxProfile>();

	private static CFZombieFxCatalog cached;

	public static CFZombieFxCatalog Load()
	{
		if (!cached)
		{
			return cached = Resources.Load<CFZombieFxCatalog>("CFZombieFxCatalog");
		}
		return cached;
	}

	public CFZombieFxProfile Get(int type)
	{
		return profiles.FirstOrDefault((CFZombieFxProfile p) => p.nanoType == type);
	}
}
