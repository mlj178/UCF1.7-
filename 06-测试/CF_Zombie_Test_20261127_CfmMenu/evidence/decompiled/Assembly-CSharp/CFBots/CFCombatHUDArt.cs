using System;
using System.Collections.Generic;
using UnityEngine;
using cowsins;

namespace CFBots;

public class CFCombatHUDArt : ScriptableObject
{
	[Serializable]
	public class Glyph
	{
		public Weapon_SO weapon;

		public Sprite sprite;
	}

	public Sprite radarMask;

	public Sprite radarFrame;

	public Sprite radarBG;

	public Sprite teammate;

	public Sprite teammateFar;

	public Sprite teammateTop;

	public Sprite teammateBottom;

	public Sprite teammateDead;

	public Sprite headshot;

	public Glyph[] weaponGlyphs;

	private Dictionary<Weapon_SO, Sprite> icons;

	public Sprite Icon(Weapon_SO weapon)
	{
		if (!weapon)
		{
			return CFClassicMatchArt.Load().skull;
		}
		if (icons == null)
		{
			icons = new Dictionary<Weapon_SO, Sprite>();
			Glyph[] array = weaponGlyphs;
			foreach (Glyph glyph in array)
			{
				if ((bool)glyph.weapon && (bool)glyph.sprite)
				{
					icons[glyph.weapon] = glyph.sprite;
				}
			}
		}
		if (icons.TryGetValue(weapon, out var value))
		{
			return value;
		}
		CFDamageRules.Profile profile = CFDamageRules.Find(weapon);
		if (profile == null || !icons.TryGetValue(profile.weapon, out value))
		{
			return weapon.icon;
		}
		return value;
	}

	public static CFCombatHUDArt Load()
	{
		return Resources.Load<CFCombatHUDArt>("CFCombatHUDPresentation");
	}
}
