using UnityEngine;
using UnityEngine.UI;

namespace CFBots;

public static class CFNanoUnityPresentation
{
	public static GameObject Play(CFNanoActor actor, string name, float duration, bool firstPerson = false, Transform anchor = null)
	{
		if (!actor || (firstPerson && !actor.IsPlayer))
		{
			return null;
		}
		GameObject gameObject = CFNanoUnityFxAssets.Load()?.Find(name);
		if (!gameObject)
		{
			return null;
		}
		if ((bool)gameObject.GetComponent<RectTransform>())
		{
			if (!actor.IsPlayer)
			{
				return null;
			}
			Canvas canvas = CFGameUI.Canvas("Unity CF overlay " + name, 147, new Vector2(800f, 600f));
			canvas.transform.SetParent(actor.Mode.transform, worldPositionStays: false);
			Object.Instantiate(gameObject, canvas.transform, worldPositionStays: false);
			canvas.gameObject.AddComponent<CFNanoUnityFxLifetime>().Initialize(actor, duration);
			canvas.gameObject.AddComponent<CFNanoUnityOverlay>();
			return canvas.gameObject;
		}
		Transform transform = (anchor ? anchor : ((!firstPerson) ? actor.transform : actor.GetComponent<CFNanoHands>()?.ViewCamera?.transform));
		if (!transform)
		{
			return null;
		}
		GameObject gameObject2 = Object.Instantiate(gameObject, transform, worldPositionStays: false);
		gameObject2.name = "Unity CF source " + name;
		gameObject2.transform.localPosition = Vector3.zero;
		gameObject2.transform.localRotation = Quaternion.identity;
		Transform[] componentsInChildren = gameObject2.GetComponentsInChildren<Transform>(includeInactive: true);
		for (int i = 0; i < componentsInChildren.Length; i++)
		{
			componentsInChildren[i].gameObject.layer = (firstPerson ? 6 : actor.gameObject.layer);
		}
		gameObject2.AddComponent<CFNanoUnityFxLifetime>().Initialize(actor, duration);
		return gameObject2;
	}

	public static void AsceticScreen(CFNanoActor actor, bool blast)
	{
		if ((bool)actor && actor.IsPlayer)
		{
			CFNanoUnityFxAssets cFNanoUnityFxAssets = CFNanoUnityFxAssets.Load();
			if ((bool)cFNanoUnityFxAssets)
			{
				Canvas canvas = CFGameUI.Canvas("Unity CF Ascetic screen", 149, new Vector2(800f, 600f));
				canvas.transform.SetParent(actor.Mode.transform, worldPositionStays: false);
				RawImage rawImage = canvas.gameObject.AddComponent<RawImage>();
				rawImage.texture = (blast ? cFNanoUnityFxAssets.asceticBlast : cFNanoUnityFxAssets.asceticBase);
				rawImage.raycastTarget = false;
				canvas.gameObject.AddComponent<CFNanoUnityScreen>().Initialize(actor, rawImage, blast ? 0.625f : 1.25f);
			}
		}
	}
}
