using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace CFBots;

public static class CFGameUI
{
	public static Color Panel = new Color(0.045f, 0.075f, 0.1f, 0.96f);

	public static Color Accent = new Color(0.18f, 0.68f, 0.58f);

	public static RectTransform Rect(string name, Transform parent, Vector2 pos, Vector2 size)
	{
		RectTransform component = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
		component.SetParent(parent, worldPositionStays: false);
		Vector2 vector = (component.pivot = new Vector2(0.5f, 0.5f));
		Vector2 anchorMin = (component.anchorMax = vector);
		component.anchorMin = anchorMin;
		component.anchoredPosition = pos;
		component.sizeDelta = size;
		return component;
	}

	public static Canvas Canvas(string name, int order, Vector2 resolution)
	{
		RectTransform rectTransform = Rect(name, null, Vector2.zero, Vector2.zero);
		Canvas canvas = rectTransform.gameObject.AddComponent<Canvas>();
		canvas.renderMode = RenderMode.ScreenSpaceOverlay;
		canvas.sortingOrder = order;
		CanvasScaler canvasScaler = rectTransform.gameObject.AddComponent<CanvasScaler>();
		canvasScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
		canvasScaler.referenceResolution = resolution;
		canvasScaler.matchWidthOrHeight = 1f;
		rectTransform.gameObject.AddComponent<GraphicRaycaster>();
		return canvas;
	}

	public static Image Image(string name, Transform parent, Vector2 pos, Vector2 size, Color color, Sprite sprite = null)
	{
		Image image = Rect(name, parent, pos, size).gameObject.AddComponent<Image>();
		image.sprite = sprite;
		image.color = color;
		image.raycastTarget = false;
		CFMenuSourceSkin.Image(image, name, parent);
		return image;
	}

	public static Text Text(string name, Transform parent, string value, Vector2 pos, Vector2 size, int fontSize = 18, TextAnchor align = TextAnchor.MiddleCenter)
	{
		Text text = Rect(name, parent, pos, size).gameObject.AddComponent<Text>();
		text.font = (CFMenuSourceSkin.InMenu(parent) ? CFMenuSourceSkin.Font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
		text.fontSize = fontSize;
		text.alignment = align;
		text.color = Color.white;
		text.text = value;
		text.raycastTarget = false;
		CFL10n.Bind(text);
		return text;
	}

	public static Button Button(string name, Transform parent, string label, Vector2 pos, Vector2 size, UnityAction action)
	{
		Image image = Image(name, parent, pos, size, new Color(0.11f, 0.22f, 0.28f));
		image.raycastTarget = true;
		Button button = image.gameObject.AddComponent<Button>();
		button.onClick.AddListener(action);
		Text("Label", image.transform, label, Vector2.zero, size, 17);
		CFMenuSourceSkin.Button(button, name);
		return button;
	}
}
