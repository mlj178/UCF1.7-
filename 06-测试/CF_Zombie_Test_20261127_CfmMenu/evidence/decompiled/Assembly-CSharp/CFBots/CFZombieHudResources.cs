using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace CFBots;

public static class CFZombieHudResources
{
	[Serializable]
	private class Entry
	{
		public int weaponIndex;

		public string sprite;
	}

	[Serializable]
	private class Index
	{
		public Entry[] entries;
	}

	private static Index index;

	private static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void Reset()
	{
		foreach (Sprite value in cache.Values)
		{
			if ((bool)value)
			{
				UnityEngine.Object.Destroy(value);
			}
		}
		cache.Clear();
		index = null;
	}

	public static Sprite Sprite(string name)
	{
		if (cache.TryGetValue(name, out var value))
		{
			return value;
		}
		Texture2D texture2D = Resources.Load<Texture2D>("CFZombieHUD/" + name);
		if (!texture2D)
		{
			return null;
		}
		value = UnityEngine.Sprite.Create(texture2D, new Rect(0f, 0f, texture2D.width, texture2D.height), new Vector2(0.5f, 0.5f), 100f, 0u, SpriteMeshType.FullRect);
		value.name = name;
		cache[name] = value;
		return value;
	}

	public static Sprite Claw(string resource, int weaponIndex = -1)
	{
		if (index == null)
		{
			TextAsset textAsset = Resources.Load<TextAsset>("CFZombieHUD/ClawIndex");
			if ((bool)textAsset)
			{
				index = JsonUtility.FromJson<Index>(textAsset.text);
			}
		}
		string text = index?.entries.FirstOrDefault((Entry e) => e.weaponIndex == weaponIndex)?.sprite;
		if (text != null)
		{
			Sprite sprite = Sprite(text);
			if ((bool)sprite)
			{
				return sprite;
			}
		}
		if (!string.IsNullOrEmpty(resource))
		{
			Sprite sprite2 = Sprite("SHOT_WEAPON_" + resource);
			if ((bool)sprite2)
			{
				return sprite2;
			}
		}
		object obj;
		switch (resource)
		{
		default:
			if (resource.StartsWith("EvilTerminator"))
			{
				obj = "EvilTerminator";
				break;
			}
			goto case null;
		case null:
			obj = resource switch
			{
				"SpiderNano" => resource, 
				"NurseNano" => "NANOINKNIFE", 
				"Terminator" => resource, 
				"GrandTerminator" => resource, 
				_ => "NANOHOOK", 
			};
			break;
		case "EvilTerminator_Daji":
			obj = resource;
			break;
		case "ArmoredTerminator":
			obj = "Armored terminator";
			break;
		}
		string text2 = (string)obj;
		return Sprite("SHOT_WEAPON_" + text2) ?? Sprite("SHOT_WEAPON_NANOHOOK");
	}
}
