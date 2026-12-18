using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CFBots;

[DefaultExecutionOrder(1320)]
public sealed class CFNanoOriginalKillPresentation : MonoBehaviour
{
	public struct Motion
	{
		public float portraitScale;

		public float portraitAlpha;

		public float ribbonScale;

		public float ribbonAlpha;

		public int frame;
	}

	private CFNanoMode mode;

	private CFNanoOriginalHudArt art;

	private CanvasGroup group;

	private CanvasGroup cardAlpha;

	private RectTransform card;

	private Image background;

	private Image portrait;

	private Image cover;

	private RawImage ribbon;

	private RawImage fx;

	private Texture2D[] frames;

	private int presentedHero = -1;

	private float began = -100f;

	private bool initialized;

	private bool playing;

	public int ShownCount { get; private set; }

	public int RibbonIndex { get; private set; }

	public int ActiveFrame { get; private set; }

	public string HeroPortraitKey { get; private set; } = "";

	public int VictimNanoType { get; private set; } = -1;

	public bool FeedbackVisible
	{
		get
		{
			if (playing)
			{
				return Time.time - began < 1f;
			}
			return false;
		}
	}

	public bool AssetsReady
	{
		get
		{
			if ((bool)ribbon && (bool)ribbon.texture && frames != null)
			{
				return Array.TrueForAll(frames, (Texture2D x) => x);
			}
			return false;
		}
	}

	public static Motion Sample(float seconds)
	{
		int num = Mathf.Max(0, Mathf.FloorToInt(seconds * 1000f));
		Motion result = new Motion
		{
			portraitScale = 1f,
			portraitAlpha = 1f,
			ribbonScale = 1f,
			ribbonAlpha = 1f,
			frame = num / 66 % 15
		};
		if (num >= 1000)
		{
			result.portraitAlpha = (result.ribbonAlpha = 0f);
			return result;
		}
		if (num >= 50 && num <= 100)
		{
			result.portraitScale = Mathf.LerpUnclamped(0.8f, 0.6f, (float)(num - 50) / 100f);
		}
		else if (num > 100 && num <= 200)
		{
			result.portraitScale = Mathf.LerpUnclamped(0.6f, 0.8f, (float)(num - 100) / 200f);
		}
		else if (num >= 500 && num <= 600)
		{
			float num2 = (float)(num - 100) / 200f;
			result.portraitScale = Mathf.LerpUnclamped(0.6f, 0.8f, num2);
			result.portraitAlpha = Mathf.Clamp01(1f - num2);
		}
		else if (num > 600)
		{
			result.portraitScale = 0f;
			result.portraitAlpha = 0f;
		}
		if (num <= 100)
		{
			result.ribbonScale = Mathf.LerpUnclamped(1.6f, 0.72f, (float)num / 100f);
			result.ribbonAlpha = Mathf.Clamp01((float)num / 100f);
		}
		else if (num <= 200)
		{
			result.ribbonScale = Mathf.LerpUnclamped(0.72f, 1.6f, (float)(num - 100) / 200f);
		}
		if (num >= 500 && num <= 600)
		{
			result.ribbonAlpha = Mathf.Clamp01(1f - (float)(num - 500) / 600f);
		}
		return result;
	}

	private static RectTransform Rect(string name, Transform parent, float x, float y, float w, float h)
	{
		RectTransform rectTransform = CFGameUI.Rect(name, parent, Vector2.zero, new Vector2(w, h));
		Vector2 vector = (rectTransform.pivot = new Vector2(0.5f, 0.5f));
		Vector2 anchorMin = (rectTransform.anchorMax = vector);
		rectTransform.anchorMin = anchorMin;
		rectTransform.anchoredPosition = new Vector2(x + w * 0.5f - 400f, 300f - y - h * 0.5f);
		return rectTransform;
	}

	public void Initialize(CFNanoMode owner)
	{
		if (!initialized)
		{
			initialized = true;
			mode = owner;
			art = CFNanoOriginalHudArt.Load();
			Canvas canvas = CFGameUI.Canvas("CF original ZombieV4 kill presentation", 147, new Vector2(800f, 600f));
			canvas.transform.SetParent(base.transform, worldPositionStays: false);
			CanvasScaler component = canvas.GetComponent<CanvasScaler>();
			component.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
			component.matchWidthOrHeight = 1f;
			canvas.pixelPerfect = true;
			group = canvas.gameObject.AddComponent<CanvasGroup>();
			group.alpha = 0f;
			CanvasGroup canvasGroup = group;
			bool interactable = (group.blocksRaycasts = false);
			canvasGroup.interactable = interactable;
			card = Rect("Original Hero kill card", canvas.transform, 328f, 90f, 143f, 171f);
			cardAlpha = card.gameObject.AddComponent<CanvasGroup>();
			background = Layer("Image_KillMark_CharacterIconBG", art.slotBackground);
			portrait = Layer("Image_KillMark_CharacterIcon", null);
			cover = Layer("Image_KillMark_CharacterIconCover", art.slotCover);
			ribbon = Rect("Image_KillMark_MultiKill", canvas.transform, 380f, 163f, 154f, 90f).gameObject.AddComponent<RawImage>();
			ribbon.raycastTarget = false;
			ribbon.texture = Resources.Load<Texture2D>("CFNanoKill/Kill");
			fx = Rect("Sprite_KillMark_HeroKill", canvas.transform, 218.5f, 30.5f, 362f, 314f).gameObject.AddComponent<RawImage>();
			fx.rectTransform.localScale = Vector3.one * 0.825f;
			fx.raycastTarget = false;
			fx.material = CFNanoCombatArt.Load().additive;
			frames = new Texture2D[15];
			for (int i = 0; i < 15; i++)
			{
				frames[i] = Resources.Load<Texture2D>("CFNanoKill/Mer_" + (i + 1).ToString("00"));
			}
		}
		Image Layer(string name, Sprite sprite)
		{
			Image image = CFGameUI.Rect(name, card, Vector2.zero, new Vector2(143f, 171f)).gameObject.AddComponent<Image>();
			image.raycastTarget = false;
			image.preserveAspect = true;
			image.sprite = sprite;
			return image;
		}
	}

	public bool PlayKill(CFNanoActor killer, int streak, bool qualifiedHeroKill, CFNanoActor victim = null)
	{
		if (!initialized && (bool)killer)
		{
			Initialize(killer.Mode);
		}
		if (!qualifiedHeroKill || !killer || !killer.IsPlayer || killer.Role != CFNanoRole.Hero || !victim || !victim.Zombie)
		{
			return false;
		}
		Sprite sprite = CFNanoVictimPortrait.Get(victim.NanoType);
		if (!sprite || !AssetsReady)
		{
			return false;
		}
		portrait.sprite = sprite;
		HeroPortraitKey = sprite.name;
		VictimNanoType = victim.NanoType;
		RibbonIndex = Mathf.Clamp(streak - 1, 0, 4);
		ribbon.uvRect = new Rect(0f, 1f - (float)(RibbonIndex + 1) * 0.2f, 1f, 0.2f);
		presentedHero = killer.HeroIndex;
		began = Time.time;
		playing = true;
		ShownCount++;
		Tick();
		return true;
	}

	public void ResetPresentation()
	{
		playing = false;
		began = -100f;
		if ((bool)group)
		{
			group.alpha = 0f;
		}
	}

	private void LateUpdate()
	{
		Tick();
	}

	private void Tick()
	{
		if (!initialized || !group)
		{
			return;
		}
		if (playing && (bool)mode && (bool)mode.PlayerActor && (mode.PlayerActor.Role != CFNanoRole.Hero || mode.PlayerActor.HeroIndex != presentedHero))
		{
			ResetPresentation();
		}
		float num = Time.time - began;
		bool flag = playing && num >= 0f && num < 1f && (bool)mode && (bool)mode.PlayerActor && mode.PlayerActor.Alive;
		bool flag2 = Keyboard.current != null && Keyboard.current.tabKey.isPressed;
		group.alpha = ((flag && !flag2) ? 1 : 0);
		if (!flag)
		{
			if (num >= 1f)
			{
				playing = false;
			}
			return;
		}
		Motion motion = Sample(num);
		card.localScale = Vector3.one * (0.72f * motion.portraitScale);
		cardAlpha.alpha = motion.portraitAlpha;
		ribbon.rectTransform.localScale = Vector3.one * (1.05f * motion.ribbonScale);
		ribbon.color = new Color(1f, 1f, 1f, motion.ribbonAlpha);
		ActiveFrame = motion.frame;
		fx.texture = frames[ActiveFrame];
		fx.color = Color.white;
	}
}
