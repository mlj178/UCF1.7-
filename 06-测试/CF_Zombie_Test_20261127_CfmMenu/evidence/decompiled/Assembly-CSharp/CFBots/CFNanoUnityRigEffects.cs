using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using cowsins;

namespace CFBots;

[DefaultExecutionOrder(1905)]
public sealed class CFNanoUnityRigEffects : MonoBehaviour
{
	public CFNanoActor actor;

	private CFNativeWeaponPlayer rig;

	private readonly List<GameObject> effects = new List<GameObject>();

	private bool initialized;

	private string sourceModel;

	private int nextSourceEvent;

	private CFNanoUnityHeroEvents.Event[] sourceEvents = Array.Empty<CFNanoUnityHeroEvents.Event>();

	public int SourceGroupsEmitted { get; private set; }

	public int AttachedCount => effects.Count((GameObject e) => e);

	public bool OwnsMasterEffects
	{
		get
		{
			if ((bool)actor)
			{
				CFNanoHeroProfile heroProfile = actor.HeroProfile;
				if (heroProfile != null && heroProfile.kind == CFNanoHeroKind.MasterHumanHero)
				{
					return CFNanoUnityRules.Enabled(actor);
				}
			}
			return false;
		}
	}

	public bool OwnsSourceEvents => CFNanoUnityHeroEvents.Owns(actor);

	public void Initialize(CFNanoActor value)
	{
		actor = value;
		rig = GetComponent<CFNativeWeaponPlayer>();
		sourceModel = CFNanoUnityHeroEvents.Model(actor);
		if (!OwnsMasterEffects)
		{
			CFNanoHeroProfile heroProfile = actor.HeroProfile;
			if ((heroProfile == null || heroProfile.kind != CFNanoHeroKind.AsceticHero) && !(sourceModel == "3495"))
			{
				return;
			}
		}
		CFHeroWeaponEffects component = GetComponent<CFHeroWeaponEffects>();
		if ((bool)component)
		{
			component.enabled = false;
		}
		CFMasterBladeEnergy component2 = GetComponent<CFMasterBladeEnergy>();
		if ((bool)component2)
		{
			component2.enabled = false;
		}
		CFMasterHeroPresentation component3 = GetComponent<CFMasterHeroPresentation>();
		if ((bool)component3)
		{
			component3.enabled = false;
		}
	}

	private void Start()
	{
		if (!actor || !rig)
		{
			return;
		}
		List<(string, string)> list = new List<(string, string)>();
		if (OwnsMasterEffects)
		{
			list.Add(("UnityMasterSwordR", "Bone_Weapon01"));
			list.Add(("UnityMasterSwordL", "Bone_Weapon02"));
		}
		else
		{
			CFNanoHeroProfile heroProfile = actor.HeroProfile;
			if (heroProfile != null && heroProfile.kind == CFNanoHeroKind.AsceticHero)
			{
				list.Add(("UnityAsceticL1", "FvARM-bone L Hand"));
				list.Add(("UnityAsceticL2", "FvARM-bone L Hand"));
				list.Add(("UnityAsceticR1", "FvARM-bone R Hand"));
				list.Add(("UnityAsceticR2", "FvARM-bone R ForeArm"));
			}
			else if (actor.ZombieStage?.resource == "EvilTerminator")
			{
				list.Add(("UnityEvilIdleR", "Bone01"));
				list.Add(("UnityEvilIdleL", "Bone02"));
			}
		}
		if (sourceModel != null)
		{
			foreach (CFNanoUnityHeroEvents.Aura item in CFNanoUnityHeroEvents.Load().auras.Where((CFNanoUnityHeroEvents.Aura a) => a.model == sourceModel))
			{
				list.Add((item.effect, item.bone));
			}
		}
		foreach (var item2 in list)
		{
			Transform transform = CFNanoUnityAttach.Bone(base.transform, item2.Item2);
			GameObject gameObject = CFNanoUnityFxAssets.Load()?.Find(item2.Item1);
			if (!transform || !gameObject)
			{
				Debug.LogWarning("[Unity Nano FX] Rig attachment missing " + item2.Item1 + " on " + item2.Item2);
				continue;
			}
			GameObject gameObject2 = UnityEngine.Object.Instantiate(gameObject, transform, worldPositionStays: false);
			Transform[] componentsInChildren = gameObject2.GetComponentsInChildren<Transform>(includeInactive: true);
			for (int num = 0; num < componentsInChildren.Length; num++)
			{
				componentsInChildren[num].gameObject.layer = 6;
			}
			ParticleSystem[] componentsInChildren2 = gameObject2.GetComponentsInChildren<ParticleSystem>(includeInactive: true);
			for (int num = 0; num < componentsInChildren2.Length; num++)
			{
				ParticleSystem.MainModule main = componentsInChildren2[num].main;
				main.scalingMode = ParticleSystemScalingMode.Hierarchy;
			}
			if (sourceModel == "3495")
			{
				gameObject2.AddComponent<CFBladeAuraEmitterFit>().Fit(transform);
			}
			effects.Add(gameObject2);
		}
		rig.SourceEvent += Event;
		rig.AnimationCycleStarted += Cycle;
		initialized = true;
		Cycle(rig.currentAnimation);
		Debug.Log("[Unity Nano FX] Rig attachments=" + AttachedCount + " class=" + (actor.HeroProfile?.kind.ToString() ?? actor.ZombieStage?.resource));
	}

	private void Cycle(string clip)
	{
		nextSourceEvent = 0;
		sourceEvents = ((sourceModel == null) ? Array.Empty<CFNanoUnityHeroEvents.Event>() : (from e in CFNanoUnityHeroEvents.Load().events
			where e.model == sourceModel && string.Equals(e.clip, clip, StringComparison.OrdinalIgnoreCase)
			orderby e.time
			select e).ToArray());
		EmitDue();
	}

	private void EmitDue()
	{
		if (!initialized || !actor || !actor.Alive || !rig)
		{
			return;
		}
		while (nextSourceEvent < sourceEvents.Length && rig.sourceTime + 1E-05f >= sourceEvents[nextSourceEvent].time)
		{
			CFNanoUnityHeroEvents.Event obj = sourceEvents[nextSourceEvent++];
			GameObject[] array = CFNanoUnityAttach.Group(actor, rig, sourceModel, obj.group);
			if (array.Length != 0)
			{
				SourceGroupsEmitted++;
				Debug.Log("[Unity Hero FX] " + sourceModel + " " + obj.clip + " time=" + obj.time + " group=" + obj.group + " items=" + array.Length);
			}
		}
	}

	private void LateUpdate()
	{
		if (!PauseMenu.isPaused)
		{
			EmitDue();
		}
	}

	private void Event(string key)
	{
		if (!initialized || !actor || !actor.Alive || !OwnsMasterEffects)
		{
			return;
		}
		if (key.StartsWith("slashskill"))
		{
			int num = ((key.Length > 10 && char.IsDigit(key[10])) ? (key[10] - 48) : 0);
			if (num > 0)
			{
				CFNanoUnityAttach.Group(actor, rig, "MasterHero", "MasterHero_skill_" + num.ToString("D2"));
			}
		}
		else if (key.StartsWith("KnifeAttack"))
		{
			string currentAnimation = rig.currentAnimation;
			bool flag = key.StartsWith("KnifeAttack2") || key.StartsWith("KnifeAttack_Bigshot");
			string text = currentAnimation switch
			{
				"bigshot" => flag ? "MasterHero_trail_bs02" : "MasterHero_trail_bs01", 
				"combo_2" => flag ? "MasterHero_trail_04" : "MasterHero_trail_02", 
				"combo_1" => flag ? "MasterHero_trail_03" : "MasterHero_trail_01", 
				_ => null, 
			};
			if (text != null)
			{
				CFNanoUnityAttach.Group(actor, rig, "MasterHero", text);
			}
		}
	}

	private void OnDestroy()
	{
		if ((bool)rig)
		{
			rig.SourceEvent -= Event;
			rig.AnimationCycleStarted -= Cycle;
		}
		foreach (GameObject effect in effects)
		{
			if ((bool)effect)
			{
				UnityEngine.Object.Destroy(effect);
			}
		}
	}
}
