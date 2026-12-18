using System;
using UnityEngine;
using cowsins;

namespace CFBots;

public sealed class CFNanoUnitySupplyAssets : ScriptableObject
{
	public Weapon_SO[] weapons = Array.Empty<Weapon_SO>();

	public static Weapon_SO Find(string key)
	{
		CFNanoUnitySupplyAssets cFNanoUnitySupplyAssets = Resources.Load<CFNanoUnitySupplyAssets>("CFNanoUnitySupply");
		if (!cFNanoUnitySupplyAssets)
		{
			return null;
		}
		return Array.Find(cFNanoUnitySupplyAssets.weapons, (Weapon_SO w) => (bool)w && w.name.IndexOf(key, StringComparison.OrdinalIgnoreCase) >= 0);
	}
}
