using UnityEngine;
using UnityEngine.UI;

namespace CFBots;

public static class CFNanoHeroScope
{
	public static GameObject Create()
	{
		GameObject gameObject = new GameObject("CF Hero Native Scope", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
		Canvas component = gameObject.GetComponent<Canvas>();
		component.renderMode = RenderMode.ScreenSpaceOverlay;
		component.sortingOrder = -9;
		component.pixelPerfect = true;
		gameObject.GetComponent<CanvasScaler>().uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
		Image component2 = new GameObject("0_UI_TARGET", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
		component2.transform.SetParent(gameObject.transform, worldPositionStays: false);
		component2.sprite = Resources.Load<Sprite>("CFNativeScope/3352_0_UI_TARGET");
		component2.raycastTarget = false;
		float num = (float)Screen.height * 0.95f;
		float num2 = num * 2.3378994f;
		RectTransform rectTransform = component2.rectTransform;
		RectTransform rectTransform2 = component2.rectTransform;
		Vector2 vector = (component2.rectTransform.pivot = Vector2.one * 0.5f);
		Vector2 anchorMin = (rectTransform2.anchorMax = vector);
		rectTransform.anchorMin = anchorMin;
		component2.rectTransform.sizeDelta = Vector2.one * num2;
		for (int i = 0; i < 2; i++)
		{
			Image component3 = new GameObject("Scope side", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
			component3.transform.SetParent(gameObject.transform, worldPositionStays: false);
			component3.color = Color.black;
			component3.raycastTarget = false;
			RectTransform rectTransform3 = component3.rectTransform;
			rectTransform3.anchorMin = new Vector2(i, 0f);
			rectTransform3.anchorMax = new Vector2(i, 1f);
			rectTransform3.pivot = new Vector2(i, 0.5f);
			rectTransform3.sizeDelta = new Vector2(Mathf.Max(0f, ((float)Screen.width - num2) * 0.5f + 2f), 0f);
		}
		GameObject gameObject2 = Resources.Load<GameObject>("CFNativeScope/CF_NativeSniperCross");
		if ((bool)gameObject2)
		{
			RectTransform obj = (RectTransform)Object.Instantiate(gameObject2, gameObject.transform, worldPositionStays: false).transform;
			obj.name = "SniperCross";
			obj.sizeDelta = Vector2.one * num;
		}
		gameObject.SetActive(value: false);
		return gameObject;
	}
}
