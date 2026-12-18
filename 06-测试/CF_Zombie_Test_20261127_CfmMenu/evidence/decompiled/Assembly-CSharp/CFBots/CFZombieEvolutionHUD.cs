using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CFBots;

public sealed class CFZombieEvolutionHUD : MonoBehaviour
{
	public CFNanoMode mode;

	private CanvasGroup group;

	private Image[] points;

	public int DisplayedRank { get; private set; }

	public int DisplayedProgress { get; private set; }

	public int PointCount
	{
		get
		{
			Image[] array = points;
			if (array == null)
			{
				return 0;
			}
			return array.Length;
		}
	}

	public static int Progress(CFNanoActor actor)
	{
		return Mathf.Clamp(actor.InfectScore, 0, 5);
	}

	private void Start()
	{
		Canvas canvas = CFGameUI.Canvas("CF original zombie evolution", 146, new Vector2(800f, 600f));
		canvas.transform.SetParent(base.transform, worldPositionStays: false);
		CanvasScaler component = canvas.GetComponent<CanvasScaler>();
		component.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
		component.matchWidthOrHeight = 1f;
		canvas.pixelPerfect = true;
		group = canvas.gameObject.AddComponent<CanvasGroup>();
		CanvasGroup canvasGroup = group;
		bool blocksRaycasts = (group.interactable = false);
		canvasGroup.blocksRaycasts = blocksRaycasts;
		Image image = CFGameUI.Image("Native NanoExpGauge background", canvas.transform, new Vector2(-11f, -181f), new Vector2(128f, 256f), Color.white, CFZombieHudResources.Sprite("Classic_NANOPOINTBG"));
		RectTransform rectTransform = image.rectTransform;
		Vector2 anchorMin = (image.rectTransform.anchorMax = new Vector2(1f, 1f));
		rectTransform.anchorMin = anchorMin;
		image.rectTransform.pivot = new Vector2(0.5f, 1f);
		image.raycastTarget = false;
		Vector2[] array = new Vector2[5]
		{
			new Vector2(-95f, -149f),
			new Vector2(-75f, -112f),
			new Vector2(-95f, -75f),
			new Vector2(-74f, -37f),
			new Vector2(-96f, 0f)
		};
		points = new Image[5];
		for (int i = 0; i < 5; i++)
		{
			Image image2 = CFGameUI.Image("Native Exp" + (i + 1), image.transform, array[i], new Vector2(64f, 64f), Color.white, CFZombieHudResources.Sprite("Classic_" + i switch
			{
				4 => "NANOMASTERPOINT", 
				1 => "NANOHOSTPOINT", 
				_ => "NANOPOINT", 
			}));
			RectTransform rectTransform2 = image2.rectTransform;
			anchorMin = (image2.rectTransform.anchorMax = new Vector2(1f, 1f));
			rectTransform2.anchorMin = anchorMin;
			image2.rectTransform.pivot = new Vector2(0.5f, 1f);
			image2.raycastTarget = false;
			points[i] = image2;
		}
	}

	private void LateUpdate()
	{
		if (!group || !mode || !mode.PlayerActor)
		{
			return;
		}
		CFNanoActor playerActor = mode.PlayerActor;
		CanvasGroup canvasGroup = group;
		int num;
		if (playerActor.Alive && playerActor.Zombie)
		{
			Keyboard current = Keyboard.current;
			if (current == null || !current.tabKey.isPressed)
			{
				num = 1;
				goto IL_006b;
			}
		}
		num = 0;
		goto IL_006b;
		IL_006b:
		canvasGroup.alpha = num;
		if (playerActor.Zombie)
		{
			DisplayedRank = ((playerActor.ZombieStage == null) ? playerActor.Level : CFZombieCatalog.Load().EvolutionRank(playerActor.NanoType));
			DisplayedProgress = Progress(playerActor);
			for (int i = 0; i < 5; i++)
			{
				points[i].gameObject.SetActive(i < DisplayedProgress);
			}
		}
	}
}
