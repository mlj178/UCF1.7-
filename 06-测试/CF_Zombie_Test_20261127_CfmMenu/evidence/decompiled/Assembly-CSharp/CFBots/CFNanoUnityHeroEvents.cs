using System;
using System.Linq;
using UnityEngine;

namespace CFBots;

public static class CFNanoUnityHeroEvents
{
	[Serializable]
	public class Event
	{
		public string model;

		public string clip;

		public string group;

		public float time;
	}

	[Serializable]
	public class Aura
	{
		public string model;

		public string effect;

		public string bone;
	}

	[Serializable]
	public class Data
	{
		public Event[] events = Array.Empty<Event>();

		public Aura[] auras = Array.Empty<Aura>();
	}

	private static Data cached;

	public static Data Load()
	{
		if (cached != null)
		{
			return cached;
		}
		TextAsset textAsset = Resources.Load<TextAsset>("CFNanoHeroFXBindings");
		return cached = (textAsset ? JsonUtility.FromJson<Data>(textAsset.text) : new Data());
	}

	public static string Model(CFNanoActor actor)
	{
		if (!actor || !CFNanoUnityRules.Enabled(actor))
		{
			return null;
		}
		return actor.HeroProfile?.kind switch
		{
			CFNanoHeroKind.GhostBlade => "GhostBlade", 
			CFNanoHeroKind.MasterHunter => "3495", 
			CFNanoHeroKind.AsceticHero => "AsceticHero", 
			_ => null, 
		};
	}

	public static bool Owns(CFNanoActor actor)
	{
		if (Model(actor) != null)
		{
			return Load().events.Any((Event e) => e.model == Model(actor));
		}
		return false;
	}
}
