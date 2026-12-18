using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace CFBots;

public static class CFNezhaCompletionAudit
{
	public static object ChargeLoopContract()
	{
		if (!Application.isPlaying)
		{
			throw new Exception("Play Mode required");
		}
		GameObject gameObject = UnityEngine.Object.Instantiate(CFNanoHeroCatalog.Load().Get(17).hands);
		try
		{
			CFNativeWeaponPlayer component = gameObject.GetComponent<CFNativeWeaponPlayer>();
			CFHeroWeaponEffects component2 = gameObject.GetComponent<CFHeroWeaponEffects>();
			component.Play("Skill_1");
			component.Advance(0.699f);
			bool nezhaChargeLoopActive = component2.NezhaChargeLoopActive;
			component.Advance(0.002f);
			bool nezhaChargeLoopActive2 = component2.NezhaChargeLoopActive;
			component.Play("Skill_2", repeat: true);
			component.Advance(1.85f);
			CFHeroFxPlayback[] componentsInChildren = gameObject.GetComponentsInChildren<CFHeroFxPlayback>();
			for (int i = 0; i < componentsInChildren.Length; i++)
			{
				componentsInChildren[i].Advance(0.6f);
			}
			bool nezhaChargeLoopActive3 = component2.NezhaChargeLoopActive;
			int num = (from p in gameObject.GetComponentsInChildren<CFHeroFxPlayback>()
				where p.repeat
				select p).Sum((CFHeroFxPlayback p) => p.GetComponentsInChildren<Renderer>().Length);
			component.Play("Skill_3");
			bool nezhaChargeLoopActive4 = component2.NezhaChargeLoopActive;
			return new
			{
				pass = (!nezhaChargeLoopActive && nezhaChargeLoopActive2 && nezhaChargeLoopActive3 && !nezhaChargeLoopActive4 && num > 0),
				before700 = nezhaChargeLoopActive,
				after700 = nezhaChargeLoopActive2,
				held1850 = nezhaChargeLoopActive3,
				afterRelease = nezhaChargeLoopActive4,
				rendered = num
			};
		}
		finally
		{
			gameObject.SetActive(value: false);
			UnityEngine.Object.Destroy(gameObject);
		}
	}

	public static object SoundMarkers()
	{
		if (!Application.isPlaying)
		{
			throw new Exception("Play Mode required");
		}
		CFNanoMode cFNanoMode = UnityEngine.Object.FindAnyObjectByType<CFNanoMode>();
		CFNanoActor cFNanoActor = (cFNanoMode ? cFNanoMode.PlayerActor : null);
		List<string> roles;
		if ((bool)cFNanoActor)
		{
			CFNanoHeroProfile heroProfile = cFNanoActor.HeroProfile;
			if (heroProfile != null && heroProfile.kind == CFNanoHeroKind.BlazeHeroNezha)
			{
				cFNanoActor.GetComponent<CFNezhaSkills>().AdvanceSkills(0f);
				CFNativeWeaponPlayer native = cFNanoActor.GetComponent<CFNanoHands>().Native;
				CFWeaponSoundPlayer component = native.GetComponent<CFWeaponSoundPlayer>();
				roles = new List<string>();
				component.SoundTriggered += Seen;
				try
				{
					native.Play("Skill_1");
					native.Advance(0.034f);
					native.Play("Skill_2");
					native.Advance(0.034f);
					native.Play("Skill_3");
					native.Advance(0.034f);
					return new
					{
						pass = (roles.Count((string r) => r == "Extra01SoundName") == 1 && roles.Count((string r) => r == "Extra02SoundName") == 1 && roles.Count((string r) => r == "Extra03SoundName") == 1),
						roles = roles.ToArray()
					};
				}
				finally
				{
					component.SoundTriggered -= Seen;
					native.Play("idle_0", repeat: true);
				}
			}
		}
		throw new Exception("Select Nezha first");
		void Seen(string role, AudioClip clip)
		{
			roles.Add(role);
		}
	}

	public static object ResourceObligations()
	{
		CFHeroFxTimeline[] array = CFHeroFxLibrary.Load().timelines.Where((CFHeroFxTimeline t) => t.name.Contains("hero_nezha")).ToArray();
		CFNezhaSkillAssets cFNezhaSkillAssets = CFNezhaSkillAssets.Load();
		return new
		{
			pass = ((bool)cFNezhaSkillAssets && cFNezhaSkillAssets.normalSwings.Length == 3 && cFNezhaSkillAssets.burningSwings.Length == 3 && (bool)cFNezhaSkillAssets.selectBurning),
			timelines = array.Length,
			normalSwings = (cFNezhaSkillAssets ? cFNezhaSkillAssets.normalSwings.Length : 0),
			burningSwings = (cFNezhaSkillAssets ? cFNezhaSkillAssets.burningSwings.Length : 0),
			selectBurning = ((!cFNezhaSkillAssets) ? null : cFNezhaSkillAssets.selectBurning?.name),
			missingMaterials = (from x in array.SelectMany((CFHeroFxTimeline t) => t.keys.Select((CFHeroFxKey k, int i) => new
				{
					timeline = t.name,
					key = i,
					kind = k.kind,
					missing = (k.kind != "CamJitter" && !k.material)
				}))
				where x.missing
				select x).ToArray(),
			ignoredKinds = (from k in array.SelectMany((CFHeroFxTimeline t) => t.keys)
				where k.kind == "CamJitter"
				select k.kind).ToArray()
		};
	}
}
