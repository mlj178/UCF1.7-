using System;
using System.Collections.Generic;
using UnityEngine;
using cowsins;

namespace CFBots;

[CreateAssetMenu(menuName = "CF/Combat damage balance")]
public class CFDamageRules : ScriptableObject
{
	[Serializable]
	public class Profile
	{
		public string name;

		public string category;

		public Weapon_SO weapon;

		public Weapon_SO[] aliases;

		[Range(0f, 1f)]
		public float armorPenetration = 0.7f;

		public float head = 4f;

		public float abdomen = 1.1f;

		public float arm = 0.8f;

		public float hand = 0.65f;

		public float leg = 0.65f;

		public float foot = 0.5f;

		public float falloffStart = 20f;

		public float falloffEnd = 80f;

		[Range(0f, 1f)]
		public float minimumDamage = 0.8f;

		public float Zone(CFHitZone zone)
		{
			return zone switch
			{
				CFHitZone.Head => head, 
				CFHitZone.Abdomen => abdomen, 
				CFHitZone.Arm => arm, 
				CFHitZone.Hand => hand, 
				CFHitZone.Leg => leg, 
				CFHitZone.Foot => foot, 
				_ => 1f, 
			};
		}

		public float Range(float distance)
		{
			return Mathf.Lerp(1f, minimumDamage, Mathf.InverseLerp(falloffStart, Mathf.Max(falloffStart + 0.01f, falloffEnd), Mathf.Max(0f, distance)));
		}
	}

	public struct Result
	{
		public float raw;

		public float health;

		public float armor;

		public float rangeFactor;

		public CFHitZone zone;
	}

	public Profile[] weapons;

	private static CFDamageRules instance;

	private static Dictionary<Weapon_SO, Profile> lookup;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void Reset()
	{
		instance = null;
		lookup = null;
	}

	public static Profile Find(Weapon_SO weapon)
	{
		if (!weapon)
		{
			return null;
		}
		if (lookup == null)
		{
			lookup = new Dictionary<Weapon_SO, Profile>();
			instance = Resources.Load<CFDamageRules>("CFDamageBalance");
			if ((bool)instance && instance.weapons != null)
			{
				Profile[] array = instance.weapons;
				foreach (Profile profile in array)
				{
					if ((bool)profile.weapon)
					{
						lookup[profile.weapon] = profile;
					}
					if (profile.aliases == null)
					{
						continue;
					}
					Weapon_SO[] aliases = profile.aliases;
					foreach (Weapon_SO weapon_SO in aliases)
					{
						if ((bool)weapon_SO)
						{
							lookup[weapon_SO] = profile;
						}
					}
				}
			}
		}
		lookup.TryGetValue(weapon, out var value);
		return value;
	}

	public static bool Protected(CFHitZone zone, bool vest, bool helmet)
	{
		if (zone != CFHitZone.Head)
		{
			if (vest)
			{
				if (zone != CFHitZone.Chest)
				{
					return zone == CFHitZone.Abdomen;
				}
				return true;
			}
			return false;
		}
		return helmet;
	}

	public static Result Evaluate(Weapon_SO weapon, float damage, CFHitZone zone, float distance, float armor, bool vest, bool helmet)
	{
		if (!float.IsFinite(damage) || damage <= 0f)
		{
			return new Result
			{
				zone = zone
			};
		}
		Profile profile = Find(weapon);
		float b = profile?.Zone(zone) ?? (zone switch
		{
			CFHitZone.Foot => 0.5f, 
			CFHitZone.Leg => 0.65f, 
			CFHitZone.Hand => 0.65f, 
			CFHitZone.Arm => 0.8f, 
			CFHitZone.Abdomen => 1.1f, 
			CFHitZone.Head => weapon ? weapon.criticalDamageMultiplier : 2f, 
			_ => 1f, 
		});
		float num = profile?.Range(distance) ?? 1f;
		if (profile == null && (bool)weapon && weapon.applyDamageReductionBasedOnDistance && distance > weapon.minimumDistanceToApplyDamageReduction)
		{
			num = Mathf.Clamp01(weapon.minimumDistanceToApplyDamageReduction / Mathf.Max(0.01f, distance) * weapon.damageReductionMultiplier);
		}
		return Mitigate(damage * Mathf.Max(0f, b) * num, zone, profile?.armorPenetration ?? 0.7f, armor, vest, helmet, num);
	}

	public static Result Mitigate(float raw, CFHitZone zone, float penetration, float armor, bool vest, bool helmet, float range = 1f)
	{
		raw = (float.IsFinite(raw) ? Mathf.Max(0f, raw) : 0f);
		float num = (Protected(zone, vest, helmet) ? Mathf.Min(Mathf.Max(0f, armor), raw * (1f - Mathf.Clamp01(penetration))) : 0f);
		return new Result
		{
			raw = raw,
			health = raw - num,
			armor = num,
			rangeFactor = range,
			zone = zone
		};
	}
}
