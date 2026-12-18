using System;
using System.Linq;
using UnityEngine;

namespace CFBots;

public static class CFNanoMelee
{
	public struct TimedEvent
	{
		public float time;

		public string key;
	}

	public static CFSourceAnimation Clip(CFNanoActor actor, bool heavy, int combo)
	{
		CFZombieRuntime zombieRuntime = actor.ZombieRuntime;
		GameObject gameObject = (((object)zombieRuntime != null && zombieRuntime.Viper?.DaggerActive == true) ? actor.ZombieRuntime.Viper.DaggerHands : (actor.HeroRuntime?.ActiveHands ?? actor.HeroProfile?.hands ?? actor.ZombieStage?.hands ?? actor.Mode.assets.Hands(actor.Role, actor.Level, actor.Species)));
		CFNativeWeaponPlayer cFNativeWeaponPlayer = (gameObject ? gameObject.GetComponent<CFNativeWeaponPlayer>() : null);
		string name = ((!actor.HeroRuntime || !actor.HeroRuntime.BattleForm) ? (heavy ? "bigshot" : ((combo % 2 == 1) ? "combo_1" : "combo_2")) : (heavy ? "btlbigshot_0" : "combo_1_A"));
		if (!cFNativeWeaponPlayer || !cFNativeWeaponPlayer.motion)
		{
			return null;
		}
		return cFNativeWeaponPlayer.motion.animations.FirstOrDefault((CFSourceAnimation c) => c.name.Equals(name, StringComparison.OrdinalIgnoreCase)) ?? cFNativeWeaponPlayer.motion.animations.FirstOrDefault((CFSourceAnimation c) => (!heavy) ? c.name.StartsWith("combo", StringComparison.OrdinalIgnoreCase) : c.name.StartsWith("bigshot", StringComparison.OrdinalIgnoreCase));
	}

	private static float BaseRate(CFNanoActor a, bool heavy)
	{
		if (a.ZombieStage != null)
		{
			if (!heavy)
			{
				return a.ZombieStage.normalRate;
			}
			return a.ZombieStage.heavyRate;
		}
		if (a.HeroProfile != null)
		{
			return (heavy ? a.HeroProfile.heavyRate : a.HeroProfile.normalRate) * (a.HeroRuntime ? a.HeroRuntime.NezhaAnimationMultiplier : 1f);
		}
		if (a.Role == CFNanoRole.Terminator || a.Role == CFNanoRole.MasterTerminator)
		{
			if (!heavy)
			{
				return 1f;
			}
			return 1.5f;
		}
		if (a.Species == 1)
		{
			if (!heavy)
			{
				return 1.4f;
			}
			if (a.Level <= 1)
			{
				return 1.6f;
			}
			return 1.7f;
		}
		if (a.Species == 0)
		{
			if (!heavy)
			{
				return 1f;
			}
			return 0.9f;
		}
		return 1f;
	}

	private static float BaseDamage(CFNanoActor a, bool heavy)
	{
		if (a.ZombieStage == null)
		{
			if (a.HeroProfile == null)
			{
				return (a.Role != CFNanoRole.MasterTerminator) ? ((a.Role != CFNanoRole.Terminator) ? (heavy ? 2300 : 1000) : (heavy ? 2500 : 1500)) : (heavy ? 3000 : 2000);
			}
			return CFNanoOriginalRules.Melee(a, heavy, heavy ? a.HeroProfile.heavyDamage : a.HeroProfile.damage) * (a.HeroRuntime ? ((a.HeroRuntime.BattleForm ? 1.3f : 1f) * a.HeroRuntime.MeleePower) : 1f);
		}
		return CFNanoUnityRules.ZombieMelee(a, heavy, heavy ? a.ZombieStage.heavyDamage : a.ZombieStage.normalDamage) + (float)(a.ZombieStage.resource.StartsWith("QueenTerminator") ? ((a.ZombieRuntime?.AbsorbedCorpses ?? 0) * (heavy ? 1000 : 500)) : 0);
	}

	public static float Rate(CFNanoActor a, bool heavy)
	{
		return BaseRate(a, heavy) * (CFNanoUnityRoundRules.Of(a)?.AttackSpeed(a) ?? 1f);
	}

	public static float Damage(CFNanoActor a, bool heavy)
	{
		return CFNanoUnityRoundRules.Of(a)?.Melee(a, BaseDamage(a, heavy)) ?? BaseDamage(a, heavy);
	}

	public static float Reach(CFNanoActor a, bool heavy, float fallback = 3.4f)
	{
		return BaseReach(a, heavy, fallback) * (CFNanoUnityRoundRules.Of(a)?.Range(a) ?? 1f);
	}

	public static TimedEvent[] Events(CFSourceAnimation clip, float rate)
	{
		return (from e in clip.events.Select((string key, int i) => new TimedEvent
			{
				time = (float)clip.times[i] * 0.001f / Mathf.Max(0.01f, rate),
				key = (key ?? "")
			})
			where e.key.IndexOf("KnifeAttack", StringComparison.OrdinalIgnoreCase) >= 0 || e.key.IndexOf("ShotSound", StringComparison.OrdinalIgnoreCase) >= 0
			orderby e.time
			select e).ToArray();
	}

	private static float BaseReach(CFNanoActor a, bool heavy, float fallback = 3.4f)
	{
		if (a.ZombieStage != null)
		{
			if (!heavy)
			{
				return a.ZombieStage.normalReach;
			}
			return a.ZombieStage.heavyReach;
		}
		CFNanoHeroProfile heroProfile = a.HeroProfile;
		if (heroProfile != null && heroProfile.kind == CFNanoHeroKind.BlazeHeroNezha && (bool)a.GetComponent<CFNezhaSkills>())
		{
			return a.GetComponent<CFNezhaSkills>().AttackReach(heavy);
		}
		if (a.HeroProfile == null)
		{
			return fallback;
		}
		return a.HeroProfile.meleeReach;
	}

	public static AudioClip[] Swings(CFNanoActor a)
	{
		if (a.NanoType == 108)
		{
			CFLuBuRigPlayback cFLuBuRigPlayback = a.ZombieStage?.hands?.GetComponent<CFLuBuRigPlayback>();
			if ((bool)cFLuBuRigPlayback)
			{
				AudioClip[] swings = cFLuBuRigPlayback.swings;
				if (swings != null && swings.Length != 0)
				{
					return cFLuBuRigPlayback.swings;
				}
			}
		}
		CFNanoHeroProfile heroProfile = a.HeroProfile;
		if (heroProfile != null && heroProfile.kind == CFNanoHeroKind.GhostBlade && a.HeroRuntime.BattleForm)
		{
			CFWeaponSoundBinding cFWeaponSoundBinding = (a.HeroProfile.hands.GetComponent<CFWeaponSoundPlayer>()?.soundSet)?.bindings?.FirstOrDefault((CFWeaponSoundBinding b) => b.role == "GhostBattleAttack");
			if (cFWeaponSoundBinding != null && cFWeaponSoundBinding.clips?.Length > 0)
			{
				return cFWeaponSoundBinding.clips;
			}
		}
		CFNanoHeroProfile heroProfile2 = a.HeroProfile;
		if (heroProfile2 != null && heroProfile2.kind == CFNanoHeroKind.BlazeHeroNezha)
		{
			AudioClip[] array = a.GetComponent<CFNezhaSkills>()?.AttackSwings;
			if (array != null && array.Length != 0)
			{
				return array;
			}
		}
		CFNanoHeroProfile heroProfile3 = a.HeroProfile;
		if (heroProfile3 != null && heroProfile3.kind == CFNanoHeroKind.AsceticHero)
		{
			CFAsceticHeroData cFAsceticHeroData = CFAsceticHeroData.Load();
			if ((bool)cFAsceticHeroData)
			{
				return new AudioClip[1] { cFAsceticHeroData.lightSound };
			}
		}
		CFNanoNativeAssets native = a.Mode.Native;
		if (a.HeroProfile != null)
		{
			return a.HeroProfile.swings;
		}
		if (!native)
		{
			return a.Mode.assets.clawSwings;
		}
		if (a.Role == CFNanoRole.MasterTerminator)
		{
			return native.masterSwings;
		}
		if (a.Role == CFNanoRole.Terminator)
		{
			return native.termSwings;
		}
		if (a.Species == 1)
		{
			if (a.Level <= 1)
			{
				return native.hulkSwings;
			}
			return native.hulkUpSwings;
		}
		if (a.Species == 2)
		{
			if (a.Level <= 1)
			{
				return native.nurseSwings;
			}
			return native.nurseUpSwings;
		}
		return a.Mode.assets.clawSwings;
	}
}
