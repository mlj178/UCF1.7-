using System;
using System.Linq;
using UnityEngine;

namespace CFBots;

public sealed class CFZombieSkillNoticeCatalog : ScriptableObject
{
	public Texture2D background;

	public Texture2D speedOverlay;

	public Texture2D speedBase;

	public Texture2D smokeOverlay;

	public CFZombieSkillNoticeEntry[] entries = Array.Empty<CFZombieSkillNoticeEntry>();

	private static CFZombieSkillNoticeCatalog cached;

	public static CFZombieSkillNoticeCatalog Load()
	{
		if (!cached)
		{
			return cached = Resources.Load<CFZombieSkillNoticeCatalog>("CFZombieSkillNotices");
		}
		return cached;
	}

	public CFZombieSkillNoticeEntry Find(int type, int slot)
	{
		return entries.FirstOrDefault((CFZombieSkillNoticeEntry e) => e.nanoType == type && e.slot == slot);
	}
}
