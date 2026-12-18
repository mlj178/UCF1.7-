using System;
using UnityEngine;

namespace CFBots;

public sealed class CFCharacterRoster : ScriptableObject
{
	[Serializable]
	public sealed class Side
	{
		public CFBotAgent bot;

		public CFPlayerLegModel legs;

		public CFArmModelSkin arms;

		public Material armMaterial;

		public Material handMaterial;

		public Sprite hpBackground;

		public Sprite hpFill;

		public Sprite hpLine;
	}

	[Serializable]
	public sealed class Entry
	{
		public string id;

		public string label;

		public Side gr;

		public Side bl;

		public Side For(CFTeam team)
		{
			if (team != CFTeam.GR)
			{
				return bl;
			}
			return gr;
		}
	}

	public Entry[] entries = Array.Empty<Entry>();

	private static CFCharacterRoster cached;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void Reset()
	{
		cached = null;
	}

	public static CFCharacterRoster Load()
	{
		if (!cached)
		{
			cached = Resources.Load<CFCharacterRoster>("CFCharacterRoster");
		}
		return cached;
	}

	public Entry Find(string id)
	{
		Entry[] array = entries;
		foreach (Entry entry in array)
		{
			if (entry.id == id)
			{
				return entry;
			}
		}
		if (entries.Length == 0)
		{
			return null;
		}
		return entries[0];
	}

	public static Entry Selected(CFTeam team)
	{
		CFCharacterRoster cFCharacterRoster = Load();
		if (!cFCharacterRoster)
		{
			return null;
		}
		return cFCharacterRoster.Find((team == CFTeam.GR) ? CFGameSession.CharacterGR : CFGameSession.CharacterBL);
	}

	public static Side SelectedSide(CFTeam team)
	{
		return Selected(team)?.For(team);
	}

	public static Entry BotEntry(CFTeam team, int index)
	{
		CFCharacterRoster cFCharacterRoster = Load();
		if (!cFCharacterRoster || cFCharacterRoster.entries.Length == 0)
		{
			return null;
		}
		return cFCharacterRoster.entries[Mathf.Abs(index) % cFCharacterRoster.entries.Length];
	}

	public static string BotLabel(CFTeam team, int index)
	{
		Entry entry = BotEntry(team, index);
		if (entry == null || !(entry.id != "default"))
		{
			if (team != CFTeam.GR)
			{
				return "OMOH";
			}
			return "SWAT";
		}
		return entry.label;
	}
}
