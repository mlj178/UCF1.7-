using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using cowsins.Settings;

namespace CFBots;

public static class CFDisplaySettings
{
	[Serializable]
	public struct Config
	{
		public int width;

		public int height;

		public int quality;

		public bool fullscreen;
	}

	public static Config NativeDefault()
	{
		return new Config
		{
			width = Mathf.Max(640, Screen.currentResolution.width),
			height = Mathf.Max(480, Screen.currentResolution.height),
			quality = QualitySettings.names.Length - 1,
			fullscreen = true
		};
	}

	public static Vector2Int[] Resolutions()
	{
		List<Vector2Int> list = (from r in Screen.resolutions
			select new Vector2Int(r.width, r.height) into r
			where r.x >= 640 && r.y >= 480
			select r).ToList();
		Config config = NativeDefault();
		list.Add(new Vector2Int(config.width, config.height));
		Vector2Int[] array = new Vector2Int[4]
		{
			new Vector2Int(1280, 720),
			new Vector2Int(1600, 900),
			new Vector2Int(1920, 1080),
			new Vector2Int(2560, 1440)
		};
		for (int num = 0; num < array.Length; num++)
		{
			Vector2Int item = array[num];
			if (item.x <= config.width && item.y <= config.height)
			{
				list.Add(item);
			}
		}
		return (from r in list.Distinct()
			orderby r.x * r.y, r.x
			select r).ToArray();
	}

	public static Config Read()
	{
		Config result = NativeDefault();
		result.width = PlayerPrefs.GetInt("CF.Display.Width", result.width);
		result.height = PlayerPrefs.GetInt("CF.Display.Height", result.height);
		result.quality = Mathf.Clamp(PlayerPrefs.GetInt("CF.Display.Quality", result.quality), 0, QualitySettings.names.Length - 1);
		result.fullscreen = PlayerPrefs.GetInt("CF.Display.Fullscreen", 1) == 1;
		if (!Resolutions().Contains(new Vector2Int(result.width, result.height)))
		{
			Config config = NativeDefault();
			result.width = config.width;
			result.height = config.height;
		}
		return result;
	}

	public static void Save(Config c)
	{
		PlayerPrefs.SetInt("CF.Display.Width", c.width);
		PlayerPrefs.SetInt("CF.Display.Height", c.height);
		PlayerPrefs.SetInt("CF.Display.Quality", c.quality);
		PlayerPrefs.SetInt("CF.Display.Fullscreen", c.fullscreen ? 1 : 0);
		LegacyPrefs(c);
		PlayerPrefs.Save();
	}

	private static void LegacyPrefs(Config c)
	{
		PlayerPrefs.SetInt("graphicsQuality", c.quality);
		PlayerPrefs.SetInt("fullScreen", c.fullscreen ? 1 : 0);
		PlayerPrefs.SetInt("resolution_width", c.width);
		PlayerPrefs.SetInt("resolution_height", c.height);
		int num = Array.FindLastIndex(Screen.resolutions, (Resolution r) => r.width == c.width && r.height == c.height);
		if (num >= 0)
		{
			PlayerPrefs.SetInt("resolution", num);
		}
	}

	public static void Apply(Config c)
	{
		QualitySettings.SetQualityLevel(c.quality, applyExpensiveChanges: true);
		LegacyPrefs(c);
		GameSettingsManager instance = GameSettingsManager.Instance;
		if ((bool)instance && instance.Graphics != null)
		{
			instance.Graphics.Quality.Value = c.quality;
			if (!Application.isEditor)
			{
				instance.Graphics.Fullscreen.Value = c.fullscreen;
				int num = Array.FindLastIndex(instance.Graphics.Resolution.GetAvailableResolutions(), (Resolution r) => r.width == c.width && r.height == c.height);
				if (num >= 0)
				{
					instance.Graphics.Resolution.Value = num;
				}
			}
		}
		if (!Application.isEditor)
		{
			Screen.SetResolution(c.width, c.height, c.fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
		}
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
	private static void Boot()
	{
		Config c = Read();
		LegacyPrefs(c);
		QualitySettings.SetQualityLevel(c.quality, applyExpensiveChanges: true);
		if (!Application.isEditor)
		{
			Screen.SetResolution(c.width, c.height, c.fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
		}
	}
}
