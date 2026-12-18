using cowsins;

namespace CFBots;

public struct CFKillDetails
{
	public Weapon_SO weapon;

	public CFKillKind kind;

	public bool headshot;

	public bool goldHeadshot;

	public bool wallThrough;

	public static CFKillDetails Create(Weapon_SO weapon, bool head, bool gold, bool wall)
	{
		CFKillKind cFKillKind = CFKillKind.Gun;
		if ((bool)weapon)
		{
			if (weapon.shootStyle == ShootStyle.Melee)
			{
				cFKillKind = CFKillKind.Knife;
			}
			CFSpecialWeapon cFSpecialWeapon = (weapon.weaponObject ? weapon.weaponObject.GetComponent<CFSpecialWeapon>() : null);
			if ((bool)cFSpecialWeapon && cFSpecialWeapon.kind == CFSpecialKind.Grenade)
			{
				cFKillKind = CFKillKind.Grenade;
			}
			if ((bool)cFSpecialWeapon && cFSpecialWeapon.kind == CFSpecialKind.C4)
			{
				cFKillKind = CFKillKind.C4;
			}
		}
		bool flag = cFKillKind == CFKillKind.Gun;
		return new CFKillDetails
		{
			weapon = weapon,
			kind = cFKillKind,
			headshot = (flag && head),
			goldHeadshot = (flag && head && gold),
			wallThrough = (flag && wall)
		};
	}
}
