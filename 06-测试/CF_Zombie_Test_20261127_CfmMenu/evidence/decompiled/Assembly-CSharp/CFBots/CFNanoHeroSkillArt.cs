using System;
using System.Linq;
using UnityEngine;

namespace CFBots;

[CreateAssetMenu(menuName = "CF/Nano Hero skill HUD art")]
public sealed class CFNanoHeroSkillArt : ScriptableObject
{
	[Serializable]
	public class Skill
	{
		public string name;

		public string key;

		public string sourcePath;

		public string sourceVariantPath;

		public Texture2D iconAtlas;

		public Texture2D ultimateAtlas;

		public CFHeroSkillAction action;

		public bool nativeRoleBindingVerified;

		public string mappingEvidence;
	}

	[Serializable]
	public class Entry
	{
		public CFNanoHeroKind kind;

		public Skill[] skills = Array.Empty<Skill>();
	}

	public Entry[] heroes = Array.Empty<Entry>();

	public Texture2D gauge;

	public Texture2D gaugeBackground;

	public Texture2D keyF;

	public Texture2D keyR;

	private static CFNanoHeroSkillArt cached;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void Clear()
	{
		cached = null;
	}

	public static CFNanoHeroSkillArt Load()
	{
		if (!cached)
		{
			return cached = Resources.Load<CFNanoHeroSkillArt>("CFNanoHeroSkillArt");
		}
		return cached;
	}

	public Entry Hero(CFNanoHeroKind kind)
	{
		return heroes.FirstOrDefault((Entry e) => e.kind == kind);
	}
}
