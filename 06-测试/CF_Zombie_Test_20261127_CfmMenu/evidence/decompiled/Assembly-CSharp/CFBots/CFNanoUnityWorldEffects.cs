using System;
using System.Collections.Generic;
using System.Linq;
using CFZombiePort;
using UnityEngine;

namespace CFBots;

[DefaultExecutionOrder(1925)]
public sealed class CFNanoUnityWorldEffects : MonoBehaviour
{
	public CFNanoActor actor;

	private bool initialized;

	private string model;

	private string lastClip;

	private float clipAt;

	private float previousClock;

	private CFCharacterPlayer animation;

	private int nextEvent;

	private CFNanoUnityFxAssets.WorldEvent[] events = Array.Empty<CFNanoUnityFxAssets.WorldEvent>();

	private readonly List<(CFNanoUnityFxAssets.Attachment data, GameObject effect)> effects = new List<(CFNanoUnityFxAssets.Attachment, GameObject)>();

	public int VisibleCount => effects.Count(((CFNanoUnityFxAssets.Attachment data, GameObject effect) e) => (bool)e.effect && e.effect.activeInHierarchy);

	public int BoundCount => effects.Count(((CFNanoUnityFxAssets.Attachment data, GameObject effect) e) => e.effect);

	private string Model()
	{
		if (actor.HeroProfile != null)
		{
			return actor.HeroProfile.kind switch
			{
				CFNanoHeroKind.HumanBoss => "HumanBoss", 
				CFNanoHeroKind.WomanHumanBoss => "WomanHumanBoss", 
				CFNanoHeroKind.GhostBlade => "GhostBlade", 
				CFNanoHeroKind.MasterHumanHero => "MasterHumanHero", 
				CFNanoHeroKind.MasterHunter => "MasterHunter", 
				CFNanoHeroKind.MechanicHero => "MechanicHero", 
				CFNanoHeroKind.AsceticHero => "AsceticHero", 
				_ => null, 
			};
		}
		string text = actor.ZombieStage?.resource;
		switch (text)
		{
		case "RedNano":
			return (actor.Level >= 3) ? "NanoGhost_2" : null;
		case "HulkNano":
			return (actor.Level >= 3) ? "Hulk_2" : null;
		case "CrazyNano":
			return (actor.Level >= 3) ? "Nurse_2" : null;
		case "PsychoNano":
			return (actor.Level >= 3) ? "Psycho_2" : null;
		case "Terminator":
		case "DemonTerminator":
		case "GrandTerminator":
		case "EvilTerminator":
		case "VoidTerminator":
			return text;
		default:
			return null;
		}
	}

	private void Start()
	{
		InitializePreview();
	}

	public void InitializePreview()
	{
		if (initialized || !actor || (actor.IsPlayer && !CFZombieThirdPerson.IsViewing(actor)) || !CFNanoUnityRules.Enabled(actor))
		{
			return;
		}
		animation = GetComponent<CFCharacterPlayer>();
		model = Model();
		if (model == null)
		{
			base.enabled = false;
			return;
		}
		initialized = true;
		foreach (CFNanoUnityFxAssets.Attachment item in CFNanoUnityFxAssets.Load().attachments.Where((CFNanoUnityFxAssets.Attachment d) => d.model == model))
		{
			Transform transform = CFNanoUnityAttach.Bone(base.transform, item.node);
			if (!transform)
			{
				Debug.LogWarning("[Unity Nano FX] World bone missing " + model + "/" + item.node);
				continue;
			}
			GameObject gameObject = CFNanoUnityAttach.Spawn(item.effect, transform, item.offset, item.euler, firstPerson: false);
			if ((bool)gameObject)
			{
				effects.Add((item, gameObject));
				gameObject.SetActive(value: false);
			}
		}
		Debug.Log("[Unity Nano FX] 3P " + model + " bindings=" + effects.Count);
	}

	private void PlayGroup(string name)
	{
		CFNanoUnityFxAssets.Group obj = CFNanoUnityFxAssets.Load().groups.FirstOrDefault((CFNanoUnityFxAssets.Group g) => g.name == name);
		if (obj == null)
		{
			return;
		}
		CFNanoUnityFxAssets.GroupItem[] items = obj.items;
		foreach (CFNanoUnityFxAssets.GroupItem groupItem in items)
		{
			Transform transform = CFNanoUnityAttach.Socket(base.transform, model, groupItem.socket, firstPerson: false);
			if ((bool)transform)
			{
				GameObject gameObject = CFNanoUnityAttach.Spawn(groupItem.effect, transform, groupItem.offset, groupItem.euler, firstPerson: false);
				if ((bool)gameObject)
				{
					CFNanoUnityAttach.GroupScale(gameObject, groupItem.size);
					gameObject.AddComponent<CFNanoUnityFxLifetime>().Initialize(actor, 3f);
				}
			}
		}
		Debug.Log("[Unity Nano FX] 3P group " + name);
	}

	private void LateUpdate()
	{
		if (!actor)
		{
			return;
		}
		if (actor.IsPlayer && !CFZombieThirdPerson.IsViewing(actor))
		{
			foreach (var effect in effects)
			{
				if ((bool)effect.effect && effect.effect.activeSelf)
				{
					effect.effect.SetActive(value: false);
				}
			}
			return;
		}
		string clip = actor.Visual?.CurrentClip;
		float num = (animation ? animation.TimeSeconds : (Time.time - clipAt));
		if (clip != lastClip || num < previousClock - 0.01f)
		{
			lastClip = clip;
			clipAt = Time.time;
			nextEvent = 0;
			events = (from e in CFNanoUnityFxAssets.Load().worldEvents
				where e.model == model && string.Equals(e.clip, clip, StringComparison.OrdinalIgnoreCase)
				orderby e.time
				select e).ToArray();
		}
		while (actor.Alive && nextEvent < events.Length && num >= events[nextEvent].time)
		{
			PlayGroup(events[nextEvent++].group);
		}
		previousClock = num;
		foreach (var effect2 in effects)
		{
			if ((bool)effect2.effect)
			{
				bool flag = actor.Alive && actor.Mode.Fighting && (!effect2.data.oro || actor.Level >= 3) && CFNanoUnityRules.ViewAlpha(actor, firstPerson: false) >= 0.999f;
				if (effect2.effect.activeSelf != flag)
				{
					effect2.effect.SetActive(flag);
				}
			}
		}
	}
}
