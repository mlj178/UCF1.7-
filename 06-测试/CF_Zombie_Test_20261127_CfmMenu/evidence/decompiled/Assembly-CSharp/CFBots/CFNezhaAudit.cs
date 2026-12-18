using System;
using System.Linq;
using UnityEngine;

namespace CFBots;

public static class CFNezhaAudit
{
	public static object SourceContract()
	{
		CFWeaponMotion motion = CFNanoHeroCatalog.Load().Get(17).hands.GetComponent<CFNativeWeaponPlayer>().motion;
		CFHeroFxLibrary lib = CFHeroFxLibrary.Load();
		string[] array = new string[9] { "pv_n_hero_nezha_spear_fire_idle", "pv_n_hero_nezha_spear_fire_combo1", "pv_n_hero_nezha_spear_fire_combo2", "pv_n_hero_nezha_spear_fire_bigshot", "3rd_n_hero_nezha_combustion_start", "3rd_n_hero_nezha_combustion_loop", "3rd_n_hero_nezha_combustion_debuff", "3rd_n_hero_nezha_blazewave_projectile", "3rd_n_hero_nezha_blazewave_hit" }.Where((string n) => lib.Find(n) == null).ToArray();
		CFNezhaSkillAssets cFNezhaSkillAssets = CFNezhaSkillAssets.Load();
		return new
		{
			pass = (array.Length == 0 && (bool)cFNezhaSkillAssets && (bool)cFNezhaSkillAssets.waveShot && (bool)cFNezhaSkillAssets.waveImpact),
			missing = array,
			skillAnimations = (from a in motion.animations
				where a.name.StartsWith("Skill_")
				select new
				{
					name = a.name,
					duration = (float)a.times.Last() * 0.001f,
					events = (from x in a.events.Select((string e, int i) => new
						{
							time = a.times[i],
							e = e
						})
						where !string.IsNullOrWhiteSpace(x.e)
						select x).ToArray()
				}).ToArray(),
			combustionSeconds = 4f,
			cooldown = 10f,
			chargeMin = 0.3f,
			chargeMax = 2f,
			waveSpeed = 7f,
			waveDistance = 30f,
			waveShot = ((!cFNezhaSkillAssets) ? null : cFNezhaSkillAssets.waveShot?.name),
			waveImpact = ((!cFNezhaSkillAssets) ? null : cFNezhaSkillAssets.waveImpact?.name)
		};
	}

	public static object LiveStateContract()
	{
		if (!Application.isPlaying)
		{
			throw new InvalidOperationException("Play Mode required");
		}
		CFNanoMode cFNanoMode = UnityEngine.Object.FindAnyObjectByType<CFNanoMode>();
		CFNanoActor actor = (cFNanoMode ? cFNanoMode.PlayerActor : null);
		if ((bool)actor)
		{
			CFNanoHeroProfile heroProfile = actor.HeroProfile;
			if (heroProfile != null && heroProfile.kind == CFNanoHeroKind.BlazeHeroNezha)
			{
				CFNanoHeroRuntime heroRuntime = actor.HeroRuntime;
				CFNezhaSkills component = actor.GetComponent<CFNezhaSkills>();
				if (!component)
				{
					throw new Exception("Nezha skill owner absent");
				}
				float skillReadyAt = actor.SkillReadyAt;
				component.ResetState();
				component.DiagnosticsNoDamage = true;
				try
				{
					bool flag = component.UseCombustion() && component.Burning && Mathf.Abs(component.CombustionRemaining - 4f) < 0.001f && Mathf.Abs(heroRuntime.MeleePower - 1.2f) < 0.001f;
					component.AdvanceSkills(4f);
					bool flag2 = !component.Burning && Mathf.Abs(heroRuntime.MeleePower - 0.8f) < 0.001f;
					component.AdvanceSkills(1f);
					bool flag3 = Mathf.Abs(heroRuntime.MeleePower - 1f) < 0.001f;
					component.ResetState();
					bool num = component.BeginBlazeWave();
					component.AdvanceSkills(0.299f);
					bool flag4 = num && component.Charging && component.WavesEmitted == 0;
					component.AdvanceSkills(0.002f);
					bool flag5 = !component.Charging && component.WavesEmitted == 0;
					actor.GetComponent<CFNanoHands>().Native.Advance(0.034f);
					int num2 = UnityEngine.Object.FindObjectsByType<CFNezhaWave>().Count((CFNezhaWave w) => w.owner == actor && w.gameObject.activeInHierarchy);
					bool flag6 = component.WavesEmitted == 3 && num2 == 3;
					float lastWaveSourceTime = component.LastWaveSourceTime;
					component.ResetState();
					bool flag7 = UnityEngine.Object.FindObjectsByType<CFNezhaWave>().All((CFNezhaWave w) => w.owner != actor || !w.gameObject.activeInHierarchy);
					bool flag8 = component.UseFinalCombustion() && Mathf.Abs(component.CombustionRemaining - 5f) < 0.001f;
					return new
					{
						pass = (flag && flag2 && flag3 && flag4 && flag5 && flag6 && flag7 && flag8),
						buff = flag,
						end = flag2,
						recovered = flag3,
						held = flag4,
						release = flag5,
						marker = flag6,
						waves = num2,
						cleaned = flag7,
						final = flag8,
						launchSourceTime = lastWaveSourceTime
					};
				}
				finally
				{
					component.ResetState();
					component.DiagnosticsNoDamage = false;
					actor.SkillReadyAt = skillReadyAt;
				}
			}
		}
		throw new InvalidOperationException("Select Nezha and close all menus first");
	}
}
