using System;
using System.Linq;
using UnityEngine;

namespace CFBots;

public sealed class CFNanoHeroWeaponHudArt : ScriptableObject
{
	[Serializable]
	public class Entry
	{
		public CFNanoHeroKind kind;

		public int form;

		public string displayName;

		public string sourceStem;

		public string evidence;

		public Texture2D background;

		public Texture2D line;

		public Texture2D effect;
	}

	public Entry[] entries = Array.Empty<Entry>();

	private static CFNanoHeroWeaponHudArt cached;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void Reset()
	{
		cached = null;
	}

	public static CFNanoHeroWeaponHudArt Load()
	{
		if (!cached)
		{
			return cached = Resources.Load<CFNanoHeroWeaponHudArt>("CFNanoHeroWeaponHudArt");
		}
		return cached;
	}

	public Entry Resolve(CFNanoHeroKind kind, int form)
	{
		return entries.FirstOrDefault((Entry e) => e.kind == kind && e.form == form) ?? entries.FirstOrDefault((Entry e) => e.kind == kind && e.form == 0);
	}
}
