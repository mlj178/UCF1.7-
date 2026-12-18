using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CFBots;

public static class CFMenuSourceSkin
{
	private static readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();

	private static Font font;

	public static Font Font
	{
		get
		{
			if (!CFL10n.UIFont)
			{
				if (!font)
				{
					return font = Resources.Load<Font>("CFMenu/CFDefault");
				}
				return font;
			}
			return CFL10n.UIFont;
		}
	}

	public static Sprite Sprite(string name, bool slice = false)
	{
		string key = name + (slice ? ".sliced" : "");
		if (sprites.TryGetValue(key, out var value))
		{
			return value;
		}
		Texture2D texture2D = Resources.Load<Texture2D>("CFMenu/" + name);
		if (!texture2D)
		{
			Debug.LogError("Missing source CF menu artwork: " + name);
			return null;
		}
		value = UnityEngine.Sprite.Create(texture2D, new Rect(0f, 0f, texture2D.width, texture2D.height), new Vector2(0.5f, 0.5f), 100f, 0u, SpriteMeshType.FullRect, slice ? new Vector4(3f, 3f, 3f, 3f) : Vector4.zero);
		value.name = "CF source / " + name;
		return sprites[key] = value;
	}

	public static bool InMenu(Transform parent)
	{
		if ((bool)parent && (bool)parent.GetComponentInParent<CFMainMenu>(includeInactive: true))
		{
			return !parent.GetComponentInParent<CFCfmMenuMarker>(includeInactive: true);
		}
		return false;
	}

	public static void Image(Image image, string name, Transform parent)
	{
		if ((bool)parent && (bool)parent.GetComponentInParent<CFCfmMenuMarker>(includeInactive: true))
		{
			image.sprite = CFCfmAssets.Get(name.Contains("Input") ? "Button" : "Dialog");
			image.type = UnityEngine.UI.Image.Type.Simple;
			image.color = Color.white;
		}
		else if (InMenu(parent))
		{
			string name2 = (name.Contains("Input") ? "BarBG" : ((name.Contains("Shade") || name.Contains("Modal")) ? "BlackBG" : "POPUPBG"));
			image.sprite = Sprite(name2, slice: true);
			image.type = UnityEngine.UI.Image.Type.Sliced;
			image.color = Color.white;
		}
	}

	public static void Button(Button button, string name)
	{
		if ((bool)button.GetComponentInParent<CFCfmMenuMarker>(includeInactive: true))
		{
			Image component = button.GetComponent<Image>();
			component.sprite = CFCfmAssets.Get("Button");
			component.type = UnityEngine.UI.Image.Type.Simple;
			component.color = Color.white;
			button.transition = Selectable.Transition.ColorTint;
		}
		else if (InMenu(button.transform))
		{
			string text = name switch
			{
				"Choose BL" => "BL", 
				"Choose GR" => "GR", 
				"Start Match" => "Start", 
				_ => null, 
			};
			if (text == "Start" && CFL10n.Code != "vi")
			{
				text = null;
			}
			Image component2 = button.GetComponent<Image>();
			component2.sprite = Sprite((text != null) ? (text + "Up") : "BTN_normal_up", text == null);
			component2.type = ((text == null) ? UnityEngine.UI.Image.Type.Sliced : UnityEngine.UI.Image.Type.Simple);
			component2.preserveAspect = text != null;
			component2.color = Color.white;
			button.transition = Selectable.Transition.SpriteSwap;
			button.spriteState = new SpriteState
			{
				highlightedSprite = Sprite((text != null) ? (text + "Focus") : "BTN_normal_focus", text == null),
				pressedSprite = Sprite((text != null) ? (text + "Down") : "BTN_normal_down", text == null),
				selectedSprite = Sprite((text != null) ? (text + "Focus") : "BTN_normal_focus", text == null),
				disabledSprite = component2.sprite
			};
			Text componentInChildren = button.GetComponentInChildren<Text>();
			if ((bool)componentInChildren)
			{
				componentInChildren.enabled = text == null;
			}
		}
	}

	public static void Refresh(CFMainMenu menu)
	{
		Button[] componentsInChildren = menu.GetComponentsInChildren<Button>(includeInactive: true);
		foreach (Button button in componentsInChildren)
		{
			if (!button.GetComponentInParent<CFCfmMenuMarker>(includeInactive: true))
			{
				Button(button, button.name);
				button.GetComponent<Image>().color = Color.white;
				if (button.name == "Start Match" && CFL10n.Code != "vi")
				{
					button.GetComponentInChildren<Text>().color = Color.white;
				}
				if (button.name.StartsWith("CF mode tab ") && int.TryParse(button.name.Substring(12), out var result))
				{
					button.GetComponent<Image>().sprite = Sprite((result == CFGameSession.Mode) ? "BTN_normal_focus" : "BTN_normal_up", slice: true);
					button.GetComponentInChildren<Text>().color = Color.white;
				}
			}
		}
		Text[] componentsInChildren2 = menu.GetComponentsInChildren<Text>(includeInactive: true);
		for (int i = 0; i < componentsInChildren2.Length; i++)
		{
			componentsInChildren2[i].font = Font;
		}
	}
}
