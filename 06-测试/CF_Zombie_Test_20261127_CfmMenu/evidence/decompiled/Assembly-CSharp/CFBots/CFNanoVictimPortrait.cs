using System.Collections.Generic;
using UnityEngine;

namespace CFBots;

public static class CFNanoVictimPortrait
{
	private static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

	private static bool Family(int type, int first, int width, ulong mask)
	{
		int num = type - first;
		if (num >= 0 && num < width)
		{
			return (mask & (ulong)(1L << num)) != 0;
		}
		return false;
	}

	public static string Key(int type)
	{
		if (Family(type, 40, 43, 4398083735553uL))
		{
			if (type == 82)
			{
				return "7ffa6c847760_Hero_Slot_EvilTerminator_Daji";
			}
			return "7ffa6c8486b0_Hero_Slot_PhotoN_01";
		}
		if (Family(type, 41, 58, 162692536572314049uL))
		{
			return type switch
			{
				98 => "7ffa6c8475f0_Hero_Slot_DemonTermintaor_Reaper", 
				95 => "7ffa6c847640_Hero_Slot_DemonTerminator_Festival", 
				_ => "7ffa6c8486e0_Hero_Slot_PhotoN_02", 
			};
		}
		if (Family(type, 42, 34, 8623490817uL))
		{
			if (type == 75)
			{
				return "7ffa6c847690_Hero_Slot_VoidTerminator_Anubis";
			}
			return "7ffa6c848710_Hero_Slot_PhotoN_03";
		}
		if (Family(type, 43, 55, 21955048485428225uL))
		{
			return type switch
			{
				71 => "7ffa6c8476d8_Hero_Slot_QueenTerminator_FA", 
				97 => "7ffa6c847df0_Hero_Slot_QueenTerminator_Festival", 
				_ => "7ffa6c848740_Hero_Slot_PhotoN_04", 
			};
		}
		if (Family(type, 56, 41, 1133871374343uL))
		{
			if (type == 96)
			{
				return "7ffa6c847e40_Hero_Slot_OutlawTerminator_Festival";
			}
			return "7ffa6c8485e8_Hero_Slot_PhotoN_05";
		}
		if (type >= 16 && type <= 18)
		{
			return "7ffa6c848618_Hero_Slot_PhotoN_00";
		}
		if (type < 28 || type > 30)
		{
			switch (type)
			{
			case 74:
			case 106:
				break;
			case 62:
			case 63:
			case 64:
				return "7ffa6c848678_Hero_Slot_PhotoN_07";
			default:
				switch (type)
				{
				case 70:
				case 76:
				case 77:
					return "7ffa6c848518_Hero_Slot_PhotoN_08";
				case 78:
				case 79:
				case 80:
				case 81:
					return "7ffa6c848550_Hero_Slot_PhotoN_07";
				default:
					if (type >= 83 && type <= 86)
					{
						return "7ffa6c848580_Hero_Slot_PhotoN_08";
					}
					if (type >= 99 && type <= 102)
					{
						return "7ffa6c8485b0_Hero_Slot_StellarTerminator";
					}
					return "7ffa6c848458_Hero_Slot_PhotoN_000";
				}
			}
		}
		return "7ffa6c848648_Hero_Slot_PhotoN_06";
	}

	public static Sprite Get(int type)
	{
		string text = Key(type);
		if (cache.TryGetValue(text, out var value) && (bool)value)
		{
			return value;
		}
		Texture2D texture2D = Resources.Load<Texture2D>("CFNanoKill/Zombies/" + text);
		if (!texture2D)
		{
			return null;
		}
		value = Sprite.Create(texture2D, new Rect(0f, 0f, texture2D.width, texture2D.height), new Vector2(0.5f, 0.5f), 100f);
		value.name = text;
		cache[text] = value;
		return value;
	}
}
