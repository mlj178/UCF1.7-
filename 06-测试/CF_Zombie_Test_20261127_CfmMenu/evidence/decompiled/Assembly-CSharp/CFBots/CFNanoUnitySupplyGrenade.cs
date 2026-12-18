using UnityEngine;
using cowsins;

namespace CFBots;

public static class CFNanoUnitySupplyGrenade
{
	public static bool Give(CFNanoActor a, bool stun)
	{
		if (!a || a.Role != CFNanoRole.Soldier)
		{
			return false;
		}
		Weapon_SO weapon_SO = CFNanoUnitySupplyAssets.Find(stun ? "StunGrenade2" : "Grenade-Nano4T");
		if (weapon_SO == null)
		{
			Debug.LogWarning("[Unity Nano4T] Missing supply weapon " + (stun ? "2977 StunGrenade2" : "3017 Grenade-Nano4T"));
			return false;
		}
		a.GiveHeavyWeapon(weapon_SO);
		return true;
	}
}
