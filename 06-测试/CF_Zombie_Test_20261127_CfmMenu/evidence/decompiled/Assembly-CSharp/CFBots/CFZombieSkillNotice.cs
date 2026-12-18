using UnityEngine;
using UnityEngine.UI;
using cowsins;

namespace CFBots;

public sealed class CFZombieSkillNotice : MonoBehaviour
{
	public CFNanoMode mode;

	private CFZombieRuntime observed;

	private CFZombieSkillNoticeCatalog catalog;

	private GameObject root;

	private GameObject speedScreen;

	private GameObject smokeScreen;

	private RawImage speedLayer;

	private RawImage speedBaseLayer;

	private Text text;

	private float until;

	private int type;

	public bool Visible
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

	public string DisplayedText
	{
		get
		{
			if (!text)
			{
				return "";
			}
			return text.text;
		}
	}

	public int DisplayedType { get; private set; } = -1;

	public int DisplayedSlot { get; private set; } = -1;

	public int DescriptionMsgId { get; private set; }

	private void BuildSpeed()
	{
		Canvas canvas;
		if ((bool)catalog.speedOverlay && (bool)catalog.speedBase)
		{
			canvas = CFGameUI.Canvas("CF original Nano speed screen", 125, new Vector2(800f, 600f));
			canvas.transform.SetParent(base.transform, worldPositionStays: false);
			speedScreen = canvas.gameObject;
			speedBaseLayer = Add("NANOSPEEDUPPVEFFECTBASE", catalog.speedBase);
			speedLayer = Add("NANOSPEEDUPPVEFFECT", catalog.speedOverlay);
			speedScreen.SetActive(value: false);
		}
		RawImage Add(string name, Texture2D texture)
		{
			RectTransform rectTransform = CFGameUI.Rect(name, canvas.transform, Vector2.zero, Vector2.zero);
			rectTransform.anchorMin = Vector2.zero;
			rectTransform.anchorMax = Vector2.one;
			Vector2 offsetMin = (rectTransform.offsetMax = Vector2.zero);
			rectTransform.offsetMin = offsetMin;
			RawImage rawImage = rectTransform.gameObject.AddComponent<RawImage>();
			rawImage.texture = texture;
			rawImage.raycastTarget = false;
			rawImage.uvRect = new Rect(0f, 1f - 600f / (float)texture.height, 800f / (float)texture.width, 600f / (float)texture.height);
			rawImage.material = CFNanoCombatArt.Load()?.additive;
			return rawImage;
		}
	}

	private void BuildSmoke()
	{
		if ((bool)catalog.smokeOverlay)
		{
			Canvas canvas = CFGameUI.Canvas("CF original Nano smoke screen", 124, new Vector2(800f, 600f));
			canvas.transform.SetParent(base.transform, worldPositionStays: false);
			smokeScreen = canvas.gameObject;
			RectTransform rectTransform = CFGameUI.Rect("NANOSMOKEUPPVEFFECT", canvas.transform, Vector2.zero, Vector2.zero);
			rectTransform.anchorMin = Vector2.zero;
			rectTransform.anchorMax = Vector2.one;
			Vector2 offsetMin = (rectTransform.offsetMax = Vector2.zero);
			rectTransform.offsetMin = offsetMin;
			RawImage rawImage = rectTransform.gameObject.AddComponent<RawImage>();
			rawImage.texture = catalog.smokeOverlay;
			rawImage.material = CFNanoCombatArt.Load()?.additive;
			rawImage.raycastTarget = false;
			rawImage.uvRect = new Rect(0f, 1f - 600f / (float)catalog.smokeOverlay.height, 800f / (float)catalog.smokeOverlay.width, 600f / (float)catalog.smokeOverlay.height);
			smokeScreen.SetActive(value: false);
		}
	}

	private void Build()
	{
		catalog = CFZombieSkillNoticeCatalog.Load();
		if ((bool)catalog && (bool)catalog.background)
		{
			BuildSpeed();
			BuildSmoke();
			Canvas canvas = CFGameUI.Canvas("CF original zombie skill notice", 153, new Vector2(800f, 600f));
			canvas.transform.SetParent(base.transform, worldPositionStays: false);
			canvas.pixelPerfect = true;
			canvas.GetComponent<CanvasScaler>().uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
			RectTransform rectTransform = CFGameUI.Rect("Image_Bottom_BG", canvas.transform, new Vector2(0f, 72f), new Vector2(355f, 30f));
			Vector2 anchorMin = (rectTransform.anchorMax = new Vector2(0.5f, 0f));
			rectTransform.anchorMin = anchorMin;
			rectTransform.pivot = new Vector2(0.5f, 0f);
			root = rectTransform.gameObject;
			RawImage rawImage = root.AddComponent<RawImage>();
			rawImage.texture = catalog.background;
			rawImage.raycastTarget = false;
			text = CFGameUI.Text("Static_Bottom_Msg", rectTransform, "", new Vector2(0f, -4f), new Vector2(355f, 30f), 11);
			text.color = new Color32(byte.MaxValue, 55, 55, byte.MaxValue);
			text.horizontalOverflow = HorizontalWrapMode.Wrap;
			root.SetActive(value: false);
		}
	}

	public void Present(int slot)
	{
		if (!catalog)
		{
			Build();
		}
		if ((bool)root)
		{
			root.SetActive(value: false);
		}
	}

	private void Observe()
	{
		CFZombieRuntime cFZombieRuntime = (((bool)mode && (bool)mode.PlayerActor) ? mode.PlayerActor.ZombieRuntime : null);
		if (!(cFZombieRuntime == observed))
		{
			if ((bool)observed)
			{
				observed.SkillActivated -= Present;
			}
			observed = cFZombieRuntime;
			if ((bool)observed)
			{
				observed.SkillActivated += Present;
			}
		}
	}

	private void LateUpdate()
	{
		if (!mode)
		{
			mode = GetComponent<CFNanoMode>();
		}
		Observe();
		if (!root)
		{
			return;
		}
		CFNanoActor cFNanoActor = (mode ? mode.PlayerActor : null);
		GameObject obj;
		int active;
		if ((bool)smokeScreen)
		{
			obj = smokeScreen;
			if ((bool)cFNanoActor && cFNanoActor.Alive && cFNanoActor.Zombie)
			{
				CFZombieStage zombieStage = cFNanoActor.ZombieStage;
				if (zombieStage != null && zombieStage.BehaviorSkill == 3 && (bool)cFNanoActor.ZombieRuntime && Time.time < cFNanoActor.ZombieRuntime.ActiveUntil && !CFZombieThirdPerson.IsViewing(cFNanoActor) && !PauseMenu.isPaused)
				{
					CFZombieSelection component = mode.GetComponent<CFZombieSelection>();
					if ((object)component == null || !component.IsOpen)
					{
						active = ((!mode.Match.MenuOpen) ? 1 : 0);
						goto IL_00ee;
					}
				}
			}
			active = 0;
			goto IL_00ee;
		}
		goto IL_00f3;
		IL_028f:
		root.SetActive(value: false);
		return;
		IL_00ee:
		obj.SetActive((byte)active != 0);
		goto IL_00f3;
		IL_021f:
		int num;
		if ((bool)cFNanoActor && cFNanoActor.Alive && cFNanoActor.Zombie && cFNanoActor.NanoType == type && Time.time < until && !PauseMenu.isPaused)
		{
			CFZombieSelection component2 = mode.GetComponent<CFZombieSelection>();
			if (((object)component2 == null || !component2.IsOpen) && !mode.Match.MenuOpen)
			{
				num = ((!CFViewmodelTuner.IsAnyOpen) ? 1 : 0);
				goto IL_028f;
			}
		}
		num = 0;
		goto IL_028f;
		IL_00f3:
		int num2;
		if ((bool)speedScreen)
		{
			if ((bool)cFNanoActor && cFNanoActor.Alive && cFNanoActor.Zombie && !CFZombieThirdPerson.IsViewing(cFNanoActor) && Time.time < cFNanoActor.SpeedUntil)
			{
				CFZombieStage zombieStage2 = cFNanoActor.ZombieStage;
				if (zombieStage2 == null || zombieStage2.BehaviorSkill != 1)
				{
					CFZombieStage zombieStage3 = cFNanoActor.ZombieStage;
					if (zombieStage3 == null || zombieStage3.BehaviorSkill != 77)
					{
						CFZombieStage zombieStage4 = cFNanoActor.ZombieStage;
						if (zombieStage4 == null || zombieStage4.BehaviorSkill != 78)
						{
							goto IL_01b8;
						}
					}
				}
				if (!PauseMenu.isPaused)
				{
					CFZombieSelection component3 = mode.GetComponent<CFZombieSelection>();
					if ((object)component3 == null || !component3.IsOpen)
					{
						num2 = ((!mode.Match.MenuOpen) ? 1 : 0);
						goto IL_01b9;
					}
				}
			}
			goto IL_01b8;
		}
		goto IL_021f;
		IL_01b9:
		bool flag = (byte)num2 != 0;
		speedScreen.SetActive(flag);
		if (flag)
		{
			float num3 = Mathf.PingPong(Time.time, 1f);
			speedLayer.color = new Color(1f, 1f, 1f, num3);
			speedBaseLayer.color = new Color(1f, 1f, 1f, 1f - num3);
		}
		goto IL_021f;
		IL_01b8:
		num2 = 0;
		goto IL_01b9;
	}

	private void OnDisable()
	{
		if ((bool)observed)
		{
			observed.SkillActivated -= Present;
		}
		observed = null;
		until = 0f;
		if ((bool)speedScreen)
		{
			speedScreen.SetActive(value: false);
		}
		if ((bool)root)
		{
			root.SetActive(value: false);
		}
	}
}
