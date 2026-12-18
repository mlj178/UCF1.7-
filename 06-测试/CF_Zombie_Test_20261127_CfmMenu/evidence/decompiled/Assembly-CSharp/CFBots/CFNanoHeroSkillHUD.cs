using System;
using System.Linq;
using CFHUD;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using cowsins;

namespace CFBots;

[DefaultExecutionOrder(1500)]
public sealed class CFNanoHeroSkillHUD : MonoBehaviour
{
	private sealed class Slot
	{
		public GameObject root;

		public RawImage icon;

		public RawImage key;

		public RawImage gauge;

		public Image mask;

		public Text count;

		public Text keyText;

		public float peak;
	}

	public CFNanoMode mode;

	private CFNanoHeroSkillArt art;

	private Canvas canvas;

	private Sprite cooldownSprite;

	private GameObject root;

	private GameObject ammoRoot;

	private GameObject ammoNumbersRoot;

	private CFNanoHeroWeaponHudArt weaponArt;

	private RawImage weaponBackground;

	private RawImage weaponLine;

	private RawImage weaponEffect;

	private Text weaponName;

	private CFNativeWeaponPlayer observedWeapon;

	private float weaponFlashUntil;

	private int previousAmmo = -1;

	private CFClassicHUD.DigitStrip ammoCurrent;

	private CFClassicHUD.DigitStrip ammoCapacity;

	private Text ammoFallback;

	private CFNanoHeroSkillArt.Entry entry;

	private CFNanoHeroKind kind;

	private bool hasKind;

	private readonly Slot[] slots = new Slot[3];

	public string DisplayedWeapon { get; private set; } = "";

	public string WeaponSourceStem { get; private set; } = "";

	public bool WeaponVisible
	{
		get
		{
			if ((bool)ammoRoot)
			{
				return ammoRoot.activeSelf;
			}
			return false;
		}
	}

	public string DisplayedAmmo { get; private set; } = "";

	public bool AmmoVisible
	{
		get
		{
			if ((bool)ammoRoot && ammoRoot.activeSelf && (bool)ammoNumbersRoot)
			{
				return ammoNumbersRoot.activeSelf;
			}
			return false;
		}
	}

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

	public int VisibleIconCount
	{
		get
		{
			if (!Visible)
			{
				return 0;
			}
			return slots.Count((Slot s) => s.root.activeSelf);
		}
	}

	public string[] VisibleKeys
	{
		get
		{
			if (!Visible)
			{
				return Array.Empty<string>();
			}
			return (from s in entry.skills.Take(3)
				select s.key).ToArray();
		}
	}

	private void Start()
	{
		art = CFNanoHeroSkillArt.Load();
		canvas = CFGameUI.Canvas("CF original Hero skill icons", 148, new Vector2(800f, 600f));
		canvas.transform.SetParent(base.transform, worldPositionStays: false);
		canvas.GetComponent<CanvasScaler>().uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
		canvas.pixelPerfect = true;
		cooldownSprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0f, 0f, 1f, 1f), new Vector2(0.5f, 0.5f), 100f, 0u, SpriteMeshType.FullRect);
		root = CFGameUI.Rect("Hero skill row", canvas.transform, Vector2.zero, Vector2.zero).gameObject;
		RectTransform component = root.GetComponent<RectTransform>();
		Vector2 vector = (component.pivot = Vector2.zero);
		Vector2 anchorMin = (component.anchorMax = vector);
		component.anchorMin = anchorMin;
		for (int i = 0; i < 3; i++)
		{
			Slot slot = new Slot();
			slots[i] = slot;
			RectTransform rectTransform = CFGameUI.Rect("Hero skill slot " + i, root.transform, new Vector2(106 + 34 * i, 100f), new Vector2(34f, 31f));
			anchorMin = (rectTransform.anchorMax = Vector2.zero);
			rectTransform.anchorMin = anchorMin;
			rectTransform.pivot = new Vector2(0f, 1f);
			slot.root = rectTransform.gameObject;
			slot.icon = rectTransform.gameObject.AddComponent<RawImage>();
			slot.icon.raycastTarget = false;
			slot.mask = CFGameUI.Image("Cooldown radial overlay", rectTransform, Vector2.zero, new Vector2(34f, 31f), new Color(0f, 0f, 0f, 0.58f));
			slot.mask.sprite = cooldownSprite;
			slot.mask.type = Image.Type.Filled;
			slot.mask.fillMethod = Image.FillMethod.Radial360;
			slot.mask.fillOrigin = 2;
			slot.mask.fillClockwise = false;
			slot.count = CFGameUI.Text("Original cooldown seconds", rectTransform, "", Vector2.zero, new Vector2(34f, 31f), 11);
			slot.count.fontStyle = FontStyle.Bold;
			Shadow shadow = slot.count.gameObject.AddComponent<Shadow>();
			shadow.effectColor = Color.black;
			shadow.effectDistance = new Vector2(1f, -1f);
			RectTransform rectTransform2 = CFGameUI.Rect("Actual key binding", rectTransform, new Vector2(21f, -20f), new Vector2(14f, 13f));
			vector = (rectTransform2.pivot = new Vector2(0f, 1f));
			anchorMin = (rectTransform2.anchorMax = vector);
			rectTransform2.anchorMin = anchorMin;
			slot.key = rectTransform2.gameObject.AddComponent<RawImage>();
			slot.key.raycastTarget = false;
			slot.keyText = CFGameUI.Text("Key fallback", rectTransform2, "", Vector2.zero, new Vector2(14f, 13f), 10);
			RectTransform rectTransform3 = CFGameUI.Rect("Native recharge background", rectTransform, new Vector2(2f, -34f), new Vector2(31f, 4f));
			vector = (rectTransform3.pivot = new Vector2(0f, 1f));
			anchorMin = (rectTransform3.anchorMax = vector);
			rectTransform3.anchorMin = anchorMin;
			RawImage rawImage = rectTransform3.gameObject.AddComponent<RawImage>();
			rawImage.texture = (art ? art.gaugeBackground : null);
			rawImage.raycastTarget = false;
			RectTransform rectTransform4 = CFGameUI.Rect("Native recharge", rectTransform, new Vector2(3f, -35f), new Vector2(29f, 2f));
			vector = (rectTransform4.pivot = new Vector2(0f, 1f));
			anchorMin = (rectTransform4.anchorMax = vector);
			rectTransform4.anchorMin = anchorMin;
			slot.gauge = rectTransform4.gameObject.AddComponent<RawImage>();
			slot.gauge.texture = (art ? art.gauge : null);
			slot.gauge.color = new Color(0.55f, 0.85f, 0.82f);
			slot.gauge.raycastTarget = false;
		}
		BuildAmmo();
		root.SetActive(value: false);
	}

	private void BuildAmmo()
	{
		weaponArt = CFNanoHeroWeaponHudArt.Load();
		RectTransform rectTransform = CFGameUI.Rect("Hero weapon and ammo HUD", canvas.transform, new Vector2(-249f, 34f), Vector2.zero);
		Vector2 anchorMin = (rectTransform.anchorMax = new Vector2(1f, 0f));
		rectTransform.anchorMin = anchorMin;
		ammoRoot = rectTransform.gameObject;
		weaponBackground = WeaponLayer("Original weapon background", rectTransform);
		weaponLine = WeaponLayer("Original weapon outline", rectTransform);
		weaponEffect = WeaponLayer("Original weapon shot effect", rectTransform);
		CFNanoCombatArt cFNanoCombatArt = CFNanoCombatArt.Load();
		if ((bool)cFNanoCombatArt)
		{
			weaponEffect.material = cFNanoCombatArt.additive;
		}
		weaponName = CFGameUI.Text("Original Hero weapon name", rectTransform, "", new Vector2(120f, 40f), new Vector2(200f, 20f), 12, TextAnchor.UpperLeft);
		RectTransform rectTransform2 = weaponName.rectTransform;
		RectTransform rectTransform3 = weaponName.rectTransform;
		Vector2 vector2 = (weaponName.rectTransform.pivot = new Vector2(0f, 1f));
		anchorMin = (rectTransform3.anchorMax = vector2);
		rectTransform2.anchorMin = anchorMin;
		weaponName.fontStyle = FontStyle.Bold;
		weaponName.color = new Color(0.6f, 0.75686276f, 0.75686276f);
		RectTransform rectTransform4 = CFGameUI.Rect("Hero firearm ammunition block", rectTransform, Vector2.zero, Vector2.zero);
		vector2 = (rectTransform4.pivot = new Vector2(0f, 1f));
		anchorMin = (rectTransform4.anchorMax = vector2);
		rectTransform4.anchorMin = anchorMin;
		ammoNumbersRoot = rectTransform4.gameObject;
		CFClassicHUD cFClassicHUD = UnityEngine.Object.FindAnyObjectByType<CFClassicHUD>();
		if ((bool)cFClassicHUD && (bool)cFClassicHUD.ammoPlate && (bool)cFClassicHUD.healthDigits)
		{
			Image image = CFGameUI.Image("Original Hero ammo plate", rectTransform4, Vector2.zero, new Vector2(256f, 32f), Color.white, cFClassicHUD.ammoPlate);
			RectTransform rectTransform5 = image.rectTransform;
			RectTransform rectTransform6 = image.rectTransform;
			vector2 = (image.rectTransform.pivot = new Vector2(0f, 1f));
			anchorMin = (rectTransform6.anchorMax = vector2);
			rectTransform5.anchorMin = anchorMin;
			ammoCurrent = AmmoDigits(rectTransform4, cFClassicHUD.healthDigits, new Vector2(78f, -21f));
			ammoCapacity = AmmoDigits(rectTransform4, cFClassicHUD.healthDigits, new Vector2(123f, -21f));
		}
		else
		{
			ammoFallback = CFGameUI.Text("Hero ammo count", rectTransform4, "", new Vector2(125f, -18f), new Vector2(220f, 22f), 16, TextAnchor.MiddleLeft);
			ammoFallback.fontStyle = FontStyle.Bold;
		}
		ammoRoot.SetActive(value: false);
	}

	private RawImage WeaponLayer(string name, RectTransform parent)
	{
		RectTransform rectTransform = CFGameUI.Rect(name, parent, new Vector2(-8f, 33f), new Vector2(256f, 64f));
		Vector2 vector = (rectTransform.pivot = new Vector2(0f, 1f));
		Vector2 anchorMin = (rectTransform.anchorMax = vector);
		rectTransform.anchorMin = anchorMin;
		RawImage rawImage = rectTransform.gameObject.AddComponent<RawImage>();
		rawImage.raycastTarget = false;
		return rawImage;
	}

	private void ObserveWeapon(CFNativeWeaponPlayer value)
	{
		if (!(observedWeapon == value))
		{
			if ((bool)observedWeapon)
			{
				observedWeapon.SourceEvent -= WeaponEvent;
			}
			observedWeapon = value;
			if ((bool)observedWeapon)
			{
				observedWeapon.SourceEvent += WeaponEvent;
			}
		}
	}

	private void WeaponEvent(string payload)
	{
		if (payload.IndexOf("KnifeAttack", StringComparison.OrdinalIgnoreCase) >= 0)
		{
			weaponFlashUntil = Time.time + 0.14f;
		}
	}

	private CFClassicHUD.DigitStrip AmmoDigits(RectTransform parent, Texture2D texture, Vector2 position)
	{
		RectTransform rectTransform = CFGameUI.Rect("Hero ammo digits", parent, position, new Vector2(160f, 16f));
		Vector2 vector = (rectTransform.pivot = Vector2.zero);
		Vector2 anchorMin = (rectTransform.anchorMax = vector);
		rectTransform.anchorMin = anchorMin;
		CFClassicHUD.DigitStrip digitStrip = new CFClassicHUD.DigitStrip
		{
			cells = new RawImage[8],
			cellWidth = 12f,
			height = 16f,
			maxWidth = 72f
		};
		for (int i = 0; i < digitStrip.cells.Length; i++)
		{
			RectTransform rectTransform2 = CFGameUI.Rect("Hero ammo digit " + i, rectTransform, Vector2.zero, new Vector2(12f, 16f));
			vector = (rectTransform2.pivot = Vector2.zero);
			anchorMin = (rectTransform2.anchorMax = vector);
			rectTransform2.anchorMin = anchorMin;
			digitStrip.cells[i] = rectTransform2.gameObject.AddComponent<RawImage>();
			digitStrip.cells[i].texture = texture;
			digitStrip.cells[i].raycastTarget = false;
		}
		return digitStrip;
	}

	private void Ammo(CFNanoActor a, bool visible)
	{
		CFNanoHeroRuntime cFNanoHeroRuntime = (a ? a.HeroRuntime : null);
		bool flag = visible && (bool)cFNanoHeroRuntime;
		ammoRoot.SetActive(flag);
		if (!flag)
		{
			string text = (WeaponSourceStem = "");
			string displayedAmmo = (DisplayedWeapon = text);
			DisplayedAmmo = displayedAmmo;
			ObserveWeapon(null);
			previousAmmo = -1;
			return;
		}
		CFNanoHands component = a.GetComponent<CFNanoHands>();
		ObserveWeapon(component ? component.Native : null);
		int form = cFNanoHeroRuntime.FormIndex;
		if (a.HeroProfile.kind == CFNanoHeroKind.TopMasterHero)
		{
			CFTopMasterGrenadeSkills component2 = a.GetComponent<CFTopMasterGrenadeSkills>();
			if ((object)component2 != null && component2.Held)
			{
				form = 2;
			}
		}
		if (a.HeroProfile.kind == CFNanoHeroKind.MysticHero && (bool)component && (bool)component.Native)
		{
			string sourceResource = component.Native.motion.sourceResource;
			if (sourceResource.IndexOf("NanoMedicalGun", StringComparison.OrdinalIgnoreCase) >= 0)
			{
				form = 1;
			}
			else if (sourceResource.IndexOf("Grenade_MysticHero", StringComparison.OrdinalIgnoreCase) >= 0)
			{
				form = 2;
			}
		}
		if (a.HeroProfile.kind == CFNanoHeroKind.SubtletyHero && (bool)component && (bool)component.Native && component.Native.motion.sourceResource.IndexOf("avenge", StringComparison.OrdinalIgnoreCase) >= 0)
		{
			form = 3;
		}
		CFNanoHeroWeaponHudArt.Entry entry = (weaponArt ? weaponArt.Resolve(a.HeroProfile.kind, form) : null);
		DisplayedWeapon = ((entry != null) ? entry.displayName : (cFNanoHeroRuntime.ActiveWeapon ? cFNanoHeroRuntime.ActiveWeapon._name : a.HeroProfile.label));
		WeaponSourceStem = entry?.sourceStem ?? "";
		weaponName.text = DisplayedWeapon;
		bool flag2 = DisplayedWeapon.Length >= 20;
		weaponName.rectTransform.anchoredPosition = new Vector2(flag2 ? 44 : 120, 40f);
		weaponName.alignment = (flag2 ? TextAnchor.UpperRight : TextAnchor.UpperLeft);
		weaponName.rectTransform.sizeDelta = new Vector2(flag2 ? 200 : 128, 20f);
		weaponBackground.texture = entry?.background;
		weaponLine.texture = entry?.line;
		weaponEffect.texture = entry?.effect;
		weaponBackground.enabled = weaponBackground.texture;
		weaponLine.enabled = weaponLine.texture;
		weaponEffect.enabled = weaponEffect.texture;
		weaponEffect.color = new Color(1f, 0.16f, 0.12f, Mathf.Clamp01((weaponFlashUntil - Time.time) / 0.14f));
		CFSubtletyHeroSkills cFSubtletyHeroSkills = ((a.HeroProfile.kind == CFNanoHeroKind.SubtletyHero) ? a.GetComponent<CFSubtletyHeroSkills>() : null);
		if (!cFNanoHeroRuntime.UsesGun)
		{
			goto IL_0364;
		}
		if (a.HeroProfile.kind == CFNanoHeroKind.TopMasterHero)
		{
			CFTopMasterGrenadeSkills component3 = a.GetComponent<CFTopMasterGrenadeSkills>();
			if ((object)component3 != null && component3.Held)
			{
				goto IL_0364;
			}
		}
		int num = 1;
		goto IL_038f;
		IL_038f:
		bool flag3 = (byte)num != 0;
		ammoNumbersRoot.SetActive(flag3);
		if (!flag3)
		{
			DisplayedAmmo = "";
			previousAmmo = -1;
			return;
		}
		if (previousAmmo >= 0 && cFNanoHeroRuntime.Ammo < previousAmmo)
		{
			weaponFlashUntil = Time.time + 0.14f;
		}
		previousAmmo = cFNanoHeroRuntime.Ammo;
		int number = ((a.HeroProfile.kind != CFNanoHeroKind.MechanicHero && a.HeroProfile.kind != CFNanoHeroKind.SubtletyHero) ? cFNanoHeroRuntime.MaxAmmo : 0);
		DisplayedAmmo = cFNanoHeroRuntime.Ammo + " / " + number;
		ammoCurrent?.Set(cFNanoHeroRuntime.Ammo);
		ammoCapacity?.Set(number);
		if ((bool)ammoFallback)
		{
			ammoFallback.text = DisplayedAmmo;
		}
		return;
		IL_0364:
		num = (((bool)cFSubtletyHeroSkills && !cFSubtletyHeroSkills.RevengeEquipped && !cFSubtletyHeroSkills.Charging && !cFSubtletyHeroSkills.Releasing) ? 1 : 0);
		goto IL_038f;
	}

	private bool Obscured()
	{
		Keyboard current = Keyboard.current;
		if (!PauseMenu.isPaused && (current == null || !current.tabKey.isPressed) && !mode.Match.MenuOpen && !CFViewmodelTuner.IsAnyOpen)
		{
			CFNanoHeroSelection component = mode.GetComponent<CFNanoHeroSelection>();
			if ((object)component == null || !component.IsOpen)
			{
				CFNanoHeroTester component2 = mode.GetComponent<CFNanoHeroTester>();
				if ((object)component2 == null || !component2.IsOpen)
				{
					return mode.GetComponent<CFNanoBotControls>()?.MenuOpen ?? false;
				}
			}
		}
		return true;
	}

	private void LateUpdate()
	{
		if (!root || !mode || !art)
		{
			return;
		}
		CFNanoActor playerActor = mode.PlayerActor;
		bool flag = (bool)playerActor && playerActor.Alive && playerActor.Role == CFNanoRole.Hero && playerActor.HeroProfile != null && !Obscured();
		Ammo(playerActor, flag);
		if (flag && (playerActor.HeroProfile.kind == CFNanoHeroKind.HumanBoss || playerActor.HeroProfile.kind == CFNanoHeroKind.Savior || playerActor.HeroProfile.kind == CFNanoHeroKind.WomanHumanBoss || playerActor.HeroProfile.kind == CFNanoHeroKind.DevilHunter))
		{
			root.SetActive(value: false);
			hasKind = false;
			return;
		}
		if (!flag)
		{
			root.SetActive(value: false);
			return;
		}
		if (!hasKind || kind != playerActor.HeroProfile.kind)
		{
			kind = playerActor.HeroProfile.kind;
			hasKind = true;
			entry = art.Hero(kind);
			for (int i = 0; i < 3; i++)
			{
				slots[i].peak = 0f;
				slots[i].root.SetActive(entry != null && i < entry.skills.Length && (bool)entry.skills[i].iconAtlas);
			}
		}
		root.SetActive(entry != null);
		if (entry == null)
		{
			return;
		}
		CFNanoHeroRuntime heroRuntime = playerActor.HeroRuntime;
		CFSubtletyHeroSkills cFSubtletyHeroSkills = ((kind == CFNanoHeroKind.SubtletyHero) ? playerActor.GetComponent<CFSubtletyHeroSkills>() : null);
		CFNezhaSkills cFNezhaSkills = ((kind == CFNanoHeroKind.BlazeHeroNezha) ? playerActor.GetComponent<CFNezhaSkills>() : null);
		for (int j = 0; j < Mathf.Min(3, entry.skills.Length); j++)
		{
			CFNanoHeroSkillArt.Skill skill = entry.skills[j];
			Slot slot = slots[j];
			if (slot.root.activeSelf)
			{
				float num = ((skill.action != CFHeroSkillAction.Primary) ? ((skill.action != CFHeroSkillAction.Secondary && skill.action != CFHeroSkillAction.Utility) ? 0f : (heroRuntime ? heroRuntime.SecondaryCooldown : 0f)) : (cFNezhaSkills ? cFNezhaSkills.PrimaryCooldown : playerActor.SkillCooldown));
				if ((bool)cFSubtletyHeroSkills && cFSubtletyHeroSkills.Charging)
				{
					num = 0f;
				}
				bool flag2 = skill.action == CFHeroSkillAction.PassiveShield || skill.action == CFHeroSkillAction.PassiveSpeed;
				bool flag3 = ((!flag2) ? (num <= 0.01f) : ((skill.action == CFHeroSkillAction.PassiveShield) ? playerActor.Shielded : (Time.time < playerActor.SpeedUntil)));
				CFAsceticHeroSkills cFAsceticHeroSkills = ((kind == CFNanoHeroKind.AsceticHero) ? playerActor.GetComponent<CFAsceticHeroSkills>() : null);
				Texture2D texture = (((((bool)cFNezhaSkills && cFNezhaSkills.FinalCombustion) || ((bool)cFAsceticHeroSkills && cFAsceticHeroSkills.AdvancedShield)) && (bool)skill.ultimateAtlas) ? skill.ultimateAtlas : skill.iconAtlas);
				slot.icon.texture = texture;
				slot.icon.uvRect = new Rect(flag3 ? 0.5f : 0f, 0f, 0.5f, 1f);
				slot.icon.color = Color.white;
				slot.peak = ((num > 0f) ? Mathf.Max(slot.peak, num) : 0f);
				slot.mask.gameObject.SetActive(num > 0f && !flag2);
				slot.mask.fillAmount = ((slot.peak > 0f) ? Mathf.Clamp01(num / slot.peak) : 0f);
				slot.count.text = ((num > 0f) ? Mathf.CeilToInt(num).ToString() : "");
				slot.key.gameObject.SetActive(!flag2);
				slot.key.texture = ((skill.key == "F") ? art.keyF : ((skill.key == "R") ? art.keyR : null));
				slot.key.enabled = slot.key.texture;
				slot.keyText.resizeTextForBestFit = true;
				slot.keyText.resizeTextMinSize = 5;
				slot.keyText.resizeTextMaxSize = 10;
				slot.keyText.text = (slot.key.texture ? "" : skill.key);
				slot.gauge.rectTransform.sizeDelta = new Vector2(29f * (((bool)cFSubtletyHeroSkills && cFSubtletyHeroSkills.Charging) ? cFSubtletyHeroSkills.Charge01 : ((slot.peak > 0f) ? (1f - num / slot.peak) : 1f)), 2f);
				slot.gauge.color = (flag3 ? new Color(0.55f, 0.85f, 0.82f) : new Color(0.35f, 0.55f, 0.55f));
			}
		}
	}

	private void OnDestroy()
	{
		ObserveWeapon(null);
		if ((bool)cooldownSprite)
		{
			UnityEngine.Object.Destroy(cooldownSprite);
		}
		if ((bool)canvas)
		{
			UnityEngine.Object.Destroy(canvas.gameObject);
		}
	}
}
