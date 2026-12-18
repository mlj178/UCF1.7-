using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using cowsins;

namespace CFBots;

public sealed class CFDevilHunterSkills : MonoBehaviour
{
	private CFNanoActor actor;

	private GameObject canvas;

	private GameObject root;

	private RawImage[] digits;

	private float feedbackUntil;

	public int LastHealed { get; private set; }

	public bool FeedbackVisible
	{
		get
		{
			if ((bool)root)
			{
				return root.activeSelf;
			}
			return false;
		}
	}

	public int DisplayedHeal { get; private set; }

	public int SkillsUsed { get; private set; }

	public void Initialize(CFNanoActor owner)
	{
		ResetState();
		actor = owner;
	}

	public bool UseSkill()
	{
		return false;
	}

	public int OnZombieKilled(CFNanoActor victim)
	{
		if ((bool)actor && actor.Alive)
		{
			CFNanoHeroProfile heroProfile = actor.HeroProfile;
			if (heroProfile != null && heroProfile.kind == CFNanoHeroKind.DevilHunter && (bool)victim && victim.Zombie)
			{
				float num = Mathf.Max(0f, actor.MaxHP - actor.HP);
				int num2 = Mathf.RoundToInt(Mathf.Min(num, Mathf.Clamp(num * 0.2f, 500f, 1000f)));
				if (num2 <= 0)
				{
					return 0;
				}
				actor.HP = Mathf.Min(actor.MaxHP, actor.HP + (float)num2);
				actor.SyncHealth();
				LastHealed = num2;
				if (actor.IsPlayer)
				{
					ShowHeal(num2);
				}
				Debug.Log("[CF Devil Hunter] kill heal +" + num2);
				return num2;
			}
		}
		return 0;
	}

	private void Build()
	{
		if ((bool)canvas)
		{
			return;
		}
		CFBladeHunterArt cFBladeHunterArt = CFBladeHunterArt.Load();
		RectTransform r;
		if ((bool)cFBladeHunterArt && (bool)cFBladeHunterArt.healIcon && (bool)cFBladeHunterArt.healDigits)
		{
			canvas = CFGameUI.Canvas("CF Devil Hunter native heal feedback", 147, new Vector2(800f, 600f)).gameObject;
			canvas.transform.SetParent(actor.Mode.transform, worldPositionStays: false);
			canvas.GetComponent<CanvasScaler>().uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
			r = CFGameUI.Rect("Native heal amount", canvas.transform, new Vector2(-25f, -74f), new Vector2(180f, 16f));
			r.pivot = new Vector2(0f, 1f);
			root = r.gameObject;
			Image("CF HP+", Vector2.zero, new Vector2(32f, 16f), cFBladeHunterArt.healIcon);
			digits = new RawImage[7];
			for (int i = 0; i < digits.Length; i++)
			{
				digits[i] = Image("HP digit " + i, new Vector2(33 + 14 * i, 0f), new Vector2(14f, 15f), cFBladeHunterArt.healDigits);
			}
			root.SetActive(value: false);
		}
		RawImage Image(string name, Vector2 pos, Vector2 size, Texture2D texture)
		{
			RectTransform rectTransform = CFGameUI.Rect(name, r, pos, size);
			Vector2 anchorMin = (rectTransform.anchorMax = new Vector2(0f, 1f));
			rectTransform.anchorMin = anchorMin;
			rectTransform.pivot = new Vector2(0f, 1f);
			RawImage rawImage = rectTransform.gameObject.AddComponent<RawImage>();
			rawImage.texture = texture;
			rawImage.raycastTarget = false;
			return rawImage;
		}
	}

	public void ShowHeal(int amount)
	{
		Build();
		if (!root)
		{
			return;
		}
		DisplayedHeal = amount;
		feedbackUntil = Time.time + 2f;
		string text = Mathf.Max(0, amount).ToString();
		for (int i = 0; i < digits.Length; i++)
		{
			digits[i].gameObject.SetActive(i < text.Length);
			if (i < text.Length)
			{
				int num = (text[i] - 48 + 9) % 10;
				Texture texture = digits[i].texture;
				digits[i].uvRect = new Rect((float)num * 14f / (float)texture.width, 1f - 15f / (float)texture.height, 14f / (float)texture.width, 15f / (float)texture.height);
			}
		}
		root.SetActive(value: true);
	}

	private void LateUpdate()
	{
		if (!root)
		{
			return;
		}
		int num;
		if ((bool)actor && actor.Alive)
		{
			CFNanoHeroProfile heroProfile = actor.HeroProfile;
			if (heroProfile != null && heroProfile.kind == CFNanoHeroKind.DevilHunter && Time.time < feedbackUntil && !PauseMenu.isPaused)
			{
				num = ((!(Keyboard.current?.tabKey.isPressed ?? false)) ? 1 : 0);
				goto IL_0074;
			}
		}
		num = 0;
		goto IL_0074;
		IL_0074:
		bool active = (byte)num != 0;
		root.SetActive(active);
	}

	public void ResetState()
	{
		feedbackUntil = 0f;
		DisplayedHeal = 0;
		if ((bool)root)
		{
			root.SetActive(value: false);
		}
	}

	private void OnDisable()
	{
		ResetState();
	}

	private void OnDestroy()
	{
		if ((bool)canvas)
		{
			Object.Destroy(canvas);
		}
	}
}
