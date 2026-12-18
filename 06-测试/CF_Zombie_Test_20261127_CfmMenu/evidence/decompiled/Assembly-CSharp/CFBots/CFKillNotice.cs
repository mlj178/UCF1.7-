using UnityEngine;
using cowsins;

namespace CFBots;

public struct CFKillNotice
{
	public string killer;

	public string victim;

	public CFTeam killerTeam;

	public CFTeam victimTeam;

	public bool hasKiller;

	public bool headshot;

	public Weapon_SO weapon;

	public Sprite iconOverride;
}
