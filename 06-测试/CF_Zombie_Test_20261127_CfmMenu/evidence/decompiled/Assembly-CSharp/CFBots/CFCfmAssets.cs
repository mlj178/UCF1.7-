using System.Collections.Generic;
using UnityEngine;

namespace CFBots;

public static class CFCfmAssets
{
	private static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

	public static Sprite Get(string key)
	{
		if (cache.TryGetValue(key, out var value) && (bool)value)
		{
			return value;
		}
		Texture2D texture2D = Resources.Load<Texture2D>("CFMenuCFM/" + key);
		if (!texture2D)
		{
			Debug.LogError("[CFM Menu] Missing artwork: " + key);
			return null;
		}
		value = Sprite.Create(texture2D, new Rect(0f, 0f, texture2D.width, texture2D.height), new Vector2(0.5f, 0.5f), 100f, 0u, SpriteMeshType.FullRect);
		return cache[key] = value;
	}
}
