using System;
using System.Collections.Generic;
using CFBots;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using cowsins;

namespace CFHUD;

[DefaultExecutionOrder(1000)]
public class CFClassicHUD : MonoBehaviour
{
	[Serializable]
	public class WeaponArt
	{
		public Weapon_SO weapon;

		public string displayName;

		public Sprite line;

		public Sprite label;
	}

	[Serializable]
	public class DigitStrip
	{
		public RawImage[] cells;

		public float cellWidth = 12f;

		public float height = 16f;

		public float maxWidth = 48f;

		public bool leftAligned;

		[NonSerialized]
		private int value = int.MinValue;

		public void Set(int number)
		{
			number = Mathf.Max(0, number);
			if (value == number)
			{
				return;
			}
			value = number;
			string text = number.ToString();
			float num = Mathf.Min(cellWidth, maxWidth / (float)text.Length);
			for (int i = 0; i < cells.Length; i++)
			{
				bool flag = i < text.Length;
				cells[i].gameObject.SetActive(flag);
				if (flag)
				{
					int num2 = (text[text.Length - 1 - i] - 48 + 9) % 10;
					Texture texture = cells[i].texture;
					cells[i].uvRect = new Rect(((float)(num2 * 12) + 1f) / (float)texture.width, 0f, 10f / (float)texture.width, 1f);
					cells[i].rectTransform.anchoredPosition = new Vector2(leftAligned ? ((float)(text.Length - 1 - i) * num) : ((float)(-(i + 1)) * num), 0f);
					cells[i].rectTransform.sizeDelta = new Vector2(num * 10f / 12f, height);
				}
			}
		}

		public void Invalidate()
		{
			value = int.MinValue;
		}
	}

	public PlayerStats player;

	public WeaponController weapons;

	public GameObject[] legacyVisualRoots;

	public Sprite healthPlate;

	public Sprite armorPlateSprite;

	public Sprite ammoPlate;

	public Sprite emptyAmmoPlate;

	public Sprite swatBackground;

	public Sprite swatFill;

	public Sprite swatLine;

	public Sprite omohBackground;

	public Sprite omohFill;

	public Sprite omohLine;

	public Sprite hitTexture;

	public Texture2D healthDigits;

	public Texture2D ammoDigits;

	public WeaponArt[] weaponArt;

	public TMP_FontAsset labelFont;

	[Header("Unity adaptation; original client timing was not recovered")]
	public float hitDuration = 0.18f;

	[Header("Unity adaptation; original client timing was not recovered")]
	public float hitStartSize = 48f;

	[Header("Unity adaptation; original client timing was not recovered")]
	public float hitEndSize = 84f;

	[Header("Shot feedback")]
	public Color shotFlashColor = new Color(1f, 0.12f, 0.12f, 1f);

	[Min(0.01f)]
	public float shotFlashDuration = 0.14f;

	[Min(0f)]
	public float shotFlashHold = 0.03f;

	[SerializeField]
	private Image portraitBackground;

	[SerializeField]
	private Image portraitFill;

	[SerializeField]
	private Image portraitLine;

	[SerializeField]
	private Image ammoBackground;

	[SerializeField]
	private Image weaponIcon;

	[SerializeField]
	private Image weaponLabel;

	[SerializeField]
	private Image hitRing;

	[SerializeField]
	private TextMeshProUGUI weaponText;

	[SerializeField]
	private TextMeshProUGUI armorLabel;

	[SerializeField]
	private TextMeshProUGUI infinityText;

	[SerializeField]
	private RectTransform healthGroup;

	[SerializeField]
	private RectTransform weaponGroup;

	[SerializeField]
	private DigitStrip hp;

	[SerializeField]
	private DigitStrip ap;

	[SerializeField]
	private DigitStrip clip;

	[SerializeField]
	private DigitStrip reserve;

	private readonly Dictionary<Weapon_SO, WeaponArt> art = new Dictionary<Weapon_SO, WeaponArt>();

	private readonly Dictionary<Graphic, bool> hiddenGraphics = new Dictionary<Graphic, bool>();

	private Weapon_SO lastWeapon;

	private int lastHealth = -1;

	private int lastArmor = -1;

	private int lastClip = -1;

	private int lastReserve = -1;

	private bool initialized;

	private bool subscribed;

	private bool legacyDiscovered;

	private float hitStarted = -100f;

	private float shotFlashStarted = -100f;

	public int DisplayedHealth => lastHealth;

	public int DisplayedArmor => lastArmor;

	public int DisplayedClip => lastClip;

	public int DisplayedReserve => lastReserve;

	public string DisplayedWeapon
	{
		get
		{
			if (!weaponText)
			{
				return "";
			}
			return weaponText.text;
		}
	}

	public bool HitVisible
	{
		get
		{
			if ((bool)hitRing)
			{
				return hitRing.gameObject.activeSelf;
			}
			return false;
		}
	}

	public void BuildVisuals()
	{
		Canvas component = GetComponent<Canvas>();
		component.renderMode = RenderMode.ScreenSpaceOverlay;
		component.sortingOrder = 65;
		CanvasScaler component2 = GetComponent<CanvasScaler>();
		component2.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
		component2.referenceResolution = new Vector2(1280f, 720f);
		component2.matchWidthOrHeight = 0.5f;
		healthGroup = Box("HealthAndArmor", base.transform, Vector2.zero, new Vector2(236f, 100f), Vector2.zero);
		portraitBackground = Picture("CharacterBackground", healthGroup, swatBackground, new Vector2(0f, 0f), new Vector2(96f, 96f));
		portraitFill = Picture("CharacterHealthFill", healthGroup, swatFill, new Vector2(0f, 0f), new Vector2(96f, 96f));
		portraitFill.color = new Color(0.1f, 0.75f, 0.4f, 0.65f);
		portraitFill.type = Image.Type.Filled;
		portraitFill.fillMethod = Image.FillMethod.Vertical;
		portraitFill.fillOrigin = 0;
		portraitLine = Picture("CharacterOutline", healthGroup, swatLine, new Vector2(0f, 0f), new Vector2(96f, 96f));
		Picture("HPPlate", healthGroup, healthPlate, new Vector2(86f, 7f), new Vector2(128f, 32f));
		GameObject obj = new GameObject("ArmorPlate", typeof(RectTransform), typeof(RawImage));
		BoxExisting(obj, healthGroup, new Vector2(86f, 30f), new Vector2(128f, 32f), Vector2.zero);
		RawImage component3 = obj.GetComponent<RawImage>();
		component3.texture = healthPlate.texture;
		component3.uvRect = new Rect(0.15f, 0f, 0.85f, 1f);
		component3.raycastTarget = false;
		armorLabel = Label("AC", healthGroup, new Vector2(89f, 36f), new Vector2(30f, 20f), 12f, TextAlignmentOptions.Left);
		hp = Numbers("HPDigits", healthGroup, healthDigits, new Vector2(170f, 17f), 12f, 16f, 50f);
		ap = Numbers("ArmorDigits", healthGroup, healthDigits, new Vector2(170f, 40f), 12f, 16f, 50f);
		weaponGroup = Box("WeaponAndAmmo", base.transform, new Vector2(-8f, 8f), new Vector2(256f, 112f), new Vector2(1f, 0f));
		ammoBackground = Picture("AmmoPlate", weaponGroup, ammoPlate, Vector2.zero, new Vector2(256f, 32f));
		clip = Numbers("Magazine", weaponGroup, ammoDigits, new Vector2(78f, 6f), 14f, 16f, 42f);
		reserve = Numbers("Reserve", weaponGroup, healthDigits, new Vector2(149f, 7f), 12f, 16f, 64f);
		infinityText = Label("∞", weaponGroup, new Vector2(103f, 5f), new Vector2(35f, 23f), 20f, TextAlignmentOptions.Left);
		infinityText.gameObject.SetActive(value: false);
		weaponIcon = Picture("WeaponOutline", weaponGroup, null, new Vector2(0f, 28f), new Vector2(256f, 64f));
		weaponIcon.preserveAspect = true;
		weaponLabel = Picture("OriginalWeaponName", weaponGroup, null, new Vector2(0f, 88f), new Vector2(256f, 24f));
		weaponLabel.preserveAspect = true;
		weaponText = Label("", weaponGroup, new Vector2(0f, 88f), new Vector2(247f, 24f), 14f, TextAlignmentOptions.Right);
		RectTransform rectTransform = Box("CFHitCircle", base.transform, Vector2.zero, new Vector2(hitStartSize, hitStartSize), new Vector2(0.5f, 0.5f));
		hitRing = rectTransform.gameObject.AddComponent<Image>();
		hitRing.sprite = hitTexture;
		hitRing.raycastTarget = false;
		hitRing.gameObject.SetActive(value: false);
		ApplySource171Layout();
	}

	public void ApplySource171Layout()
	{
		GetComponent<Canvas>().pixelPerfect = true;
		CanvasScaler component = GetComponent<CanvasScaler>();
		component.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
		component.scaleFactor = 1f;
		component.referenceResolution = new Vector2(800f, 600f);
		Place(healthGroup, Vector2.zero, new Vector2(0.5f, 0.5f), new Vector2(0f, -41f), Vector2.zero);
		Image[] array = new Image[3] { portraitBackground, portraitFill, portraitLine };
		for (int i = 0; i < array.Length; i++)
		{
			Place(array[i].rectTransform, Vector2.zero, new Vector2(0f, 1f), new Vector2(0f, 128f), new Vector2(128f, 128f));
		}
		portraitFill.color = new Color32(60, 150, 90, byte.MaxValue);
		Image component2 = healthGroup.Find("HPPlate").GetComponent<Image>();
		component2.sprite = healthPlate;
		Place(component2.rectTransform, Vector2.zero, new Vector2(0f, 1f), new Vector2(107f, 75f), new Vector2(128f, 32f));
		RawImage component3 = healthGroup.Find("ArmorPlate").GetComponent<RawImage>();
		if ((bool)armorPlateSprite)
		{
			component3.texture = armorPlateSprite.texture;
		}
		component3.uvRect = new Rect(0f, 0f, 1f, 1f);
		Place(component3.rectTransform, Vector2.zero, new Vector2(0f, 1f), new Vector2(107f, 97f), new Vector2(128f, 32f));
		armorLabel.gameObject.SetActive(value: false);
		Place((RectTransform)hp.cells[0].transform.parent, Vector2.zero, Vector2.zero, new Vector2(163f, 54f), new Vector2(160f, 16f));
		Place((RectTransform)ap.cells[0].transform.parent, Vector2.zero, Vector2.zero, new Vector2(163f, 76f), new Vector2(160f, 16f));
		Place(weaponGroup, new Vector2(1f, 0f), new Vector2(0.5f, 0.5f), new Vector2(-249f, 34f), Vector2.zero);
		Place(weaponIcon.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(-8f, 33f), new Vector2(256f, 64f));
		weaponIcon.preserveAspect = false;
		Place(ammoBackground.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, new Vector2(256f, 32f));
		Place((RectTransform)clip.cells[0].transform.parent, Vector2.zero, Vector2.zero, new Vector2(78f, -21f), new Vector2(160f, 16f));
		Place((RectTransform)reserve.cells[0].transform.parent, Vector2.zero, Vector2.zero, new Vector2(123f, -21f), new Vector2(160f, 16f));
		DigitStrip[] array2 = new DigitStrip[4] { hp, ap, clip, reserve };
		foreach (DigitStrip digitStrip in array2)
		{
			digitStrip.cellWidth = 12f;
			digitStrip.height = 16f;
			digitStrip.maxWidth = 160f;
			RawImage[] cells = digitStrip.cells;
			for (int j = 0; j < cells.Length; j++)
			{
				cells[j].texture = healthDigits;
			}
			digitStrip.Invalidate();
		}
		Place(infinityText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(95f, -4f), new Vector2(50f, 20f));
		infinityText.fontSize = 12f;
		infinityText.fontStyle = FontStyles.Bold;
		infinityText.color = Color.yellow;
		ApplySourceWeaponName();
		static void Place(RectTransform r, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
		{
			Vector2 anchorMin = (r.anchorMax = anchor);
			r.anchorMin = anchorMin;
			r.pivot = pivot;
			r.anchoredPosition = pos;
			r.sizeDelta = size;
			r.localScale = Vector3.one;
		}
	}

	private void ApplySourceWeaponName()
	{
		weaponLabel.gameObject.SetActive(value: false);
		weaponText.gameObject.SetActive(value: true);
		bool flag = weaponText.text.Length >= 20;
		bool flag2 = weaponText.text.Equals("Flash", StringComparison.OrdinalIgnoreCase);
		weaponIcon.rectTransform.anchoredPosition = new Vector2(flag2 ? 80 : (-8), flag2 ? 65 : 33);
		RectTransform rectTransform = weaponText.rectTransform;
		Vector2 anchorMin = (rectTransform.anchorMax = new Vector2(0f, 1f));
		rectTransform.anchorMin = anchorMin;
		rectTransform.pivot = new Vector2(0f, 1f);
		rectTransform.anchoredPosition = new Vector2(flag ? 44 : 120, 40f);
		rectTransform.sizeDelta = new Vector2(200f, 20f);
		weaponText.fontSize = 12f;
		weaponText.fontStyle = FontStyles.Bold;
		weaponText.alignment = (flag ? TextAlignmentOptions.TopRight : TextAlignmentOptions.TopLeft);
		weaponText.color = new Color(0.6f, 0.75686276f, 0.75686276f);
		weaponText.outlineColor = Color.black;
		weaponText.outlineWidth = 0.12f;
	}

	private RectTransform Box(string name, Transform parent, Vector2 pos, Vector2 size, Vector2 anchor)
	{
		return BoxExisting(new GameObject(name, typeof(RectTransform)), parent, pos, size, anchor);
	}

	private static RectTransform BoxExisting(GameObject go, Transform parent, Vector2 pos, Vector2 size, Vector2 anchor)
	{
		RectTransform component = go.GetComponent<RectTransform>();
		component.SetParent(parent, worldPositionStays: false);
		Vector2 vector = (component.pivot = anchor);
		Vector2 anchorMin = (component.anchorMax = vector);
		component.anchorMin = anchorMin;
		component.anchoredPosition = pos;
		component.sizeDelta = size;
		return component;
	}

	private Image Picture(string name, Transform parent, Sprite sprite, Vector2 pos, Vector2 size)
	{
		Image image = Box(name, parent, pos, size, Vector2.zero).gameObject.AddComponent<Image>();
		image.sprite = sprite;
		image.raycastTarget = false;
		return image;
	}

	private TextMeshProUGUI Label(string value, Transform parent, Vector2 pos, Vector2 size, float fontSize, TextAlignmentOptions alignment)
	{
		TextMeshProUGUI textMeshProUGUI = Box((value.Length > 0) ? value : "WeaponName", parent, pos, size, Vector2.zero).gameObject.AddComponent<TextMeshProUGUI>();
		textMeshProUGUI.font = labelFont;
		textMeshProUGUI.text = value;
		textMeshProUGUI.fontSize = fontSize;
		textMeshProUGUI.alignment = alignment;
		textMeshProUGUI.color = Color.white;
		textMeshProUGUI.raycastTarget = false;
		textMeshProUGUI.textWrappingMode = TextWrappingModes.NoWrap;
		CFL10n.Bind(textMeshProUGUI);
		return textMeshProUGUI;
	}

	private DigitStrip Numbers(string name, Transform parent, Texture2D texture, Vector2 pos, float cell, float height, float maxWidth)
	{
		RectTransform parent2 = Box(name, parent, pos, new Vector2(maxWidth, height), Vector2.zero);
		DigitStrip digitStrip = new DigitStrip
		{
			cells = new RawImage[10],
			cellWidth = cell,
			height = height,
			maxWidth = maxWidth
		};
		for (int i = 0; i < digitStrip.cells.Length; i++)
		{
			RectTransform rectTransform = Box("Digit" + i, parent2, Vector2.zero, new Vector2(cell, height), Vector2.zero);
			digitStrip.cells[i] = rectTransform.gameObject.AddComponent<RawImage>();
			digitStrip.cells[i].texture = texture;
			digitStrip.cells[i].raycastTarget = false;
		}
		return digitStrip;
	}

	private void Start()
	{
		if (!player)
		{
			player = UnityEngine.Object.FindAnyObjectByType<PlayerStats>();
		}
		if (!weapons && (bool)player)
		{
			weapons = player.GetComponent<WeaponController>();
		}
		WeaponArt[] array = this.weaponArt;
		foreach (WeaponArt weaponArt in array)
		{
			if ((bool)weaponArt.weapon)
			{
				art[weaponArt.weapon] = weaponArt;
			}
		}
		initialized = true;
		HideLegacy();
		Subscribe();
		Refresh();
	}

	private void OnEnable()
	{
		if (initialized)
		{
			HideLegacy();
			Subscribe();
		}
	}

	private void OnDisable()
	{
		Unsubscribe();
		ResetShotFlash();
		foreach (KeyValuePair<Graphic, bool> hiddenGraphic in hiddenGraphics)
		{
			if ((bool)hiddenGraphic.Key)
			{
				hiddenGraphic.Key.enabled = hiddenGraphic.Value;
			}
		}
		hiddenGraphics.Clear();
	}

	private void Subscribe()
	{
		if (!subscribed)
		{
			subscribed = true;
			UIEvents.onEnemyHit = (Action<bool, bool, Vector3, float, bool>)Delegate.Combine(UIEvents.onEnemyHit, new Action<bool, bool, Vector3, float, bool>(OnHit));
			if ((bool)weapons)
			{
				weapons.Events.OnShootHitscanProjectile.AddListener(OnShot);
				weapons.Events.OnSwitchingWeapon.AddListener(ResetShotFlash);
				weapons.Events.OnInitializeWeaponSystem.AddListener(OnInventoryInitialized);
				weapons.Events.OnWeaponInventoryChanged.AddListener(OnInventoryChanged);
			}
		}
	}

	private void Unsubscribe()
	{
		if (subscribed)
		{
			subscribed = false;
			UIEvents.onEnemyHit = (Action<bool, bool, Vector3, float, bool>)Delegate.Remove(UIEvents.onEnemyHit, new Action<bool, bool, Vector3, float, bool>(OnHit));
			if ((bool)weapons)
			{
				weapons.Events.OnShootHitscanProjectile.RemoveListener(OnShot);
				weapons.Events.OnSwitchingWeapon.RemoveListener(ResetShotFlash);
				weapons.Events.OnInitializeWeaponSystem.RemoveListener(OnInventoryInitialized);
				weapons.Events.OnWeaponInventoryChanged.RemoveListener(OnInventoryChanged);
			}
		}
	}

	private void OnShot()
	{
		if ((bool)player && !player.IsDead && (bool)weapons && (bool)weapons.Weapon && (bool)weapons.Id)
		{
			CFSpecialWeapon component = weapons.Id.GetComponent<CFSpecialWeapon>();
			if (weapons.Weapon.shootStyle != ShootStyle.Melee && (!component || !component.IsMelee))
			{
				shotFlashStarted = Time.unscaledTime;
				ApplyShotFlash();
			}
		}
	}

	private void ResetShotFlash()
	{
		shotFlashStarted = -100f;
		ApplyShotFlash();
	}

	private void ApplyShotFlash()
	{
		float num = Mathf.Max(0.01f, shotFlashDuration);
		float num2 = Mathf.Clamp(shotFlashHold, 0f, num - 0.001f);
		float t = Mathf.Clamp01((Time.unscaledTime - shotFlashStarted - num2) / (num - num2));
		Color color = Color.Lerp(shotFlashColor, Color.white, Mathf.SmoothStep(0f, 1f, t));
		if ((bool)weaponIcon)
		{
			weaponIcon.color = color;
		}
		if (clip == null || clip.cells == null)
		{
			return;
		}
		RawImage[] cells = clip.cells;
		foreach (RawImage rawImage in cells)
		{
			if ((bool)rawImage)
			{
				rawImage.color = color;
			}
		}
	}

	private void OnInventoryInitialized(int count)
	{
		HideLegacy();
	}

	private void OnInventoryChanged(int index, Weapon_SO weapon)
	{
		HideLegacy();
	}

	private void HideLegacy()
	{
		if (!legacyDiscovered)
		{
			legacyDiscovered = true;
			List<GameObject> list = new List<GameObject>(legacyVisualRoots ?? Array.Empty<GameObject>());
			ProgressionHUDModule[] array = UnityEngine.Object.FindObjectsByType<ProgressionHUDModule>(FindObjectsInactive.Include);
			foreach (ProgressionHUDModule progressionHUDModule in array)
			{
				if (!list.Contains(progressionHUDModule.gameObject))
				{
					list.Add(progressionHUDModule.gameObject);
				}
			}
			legacyVisualRoots = list.ToArray();
		}
		if (legacyVisualRoots == null)
		{
			return;
		}
		GameObject[] array2 = legacyVisualRoots;
		foreach (GameObject gameObject in array2)
		{
			if (!gameObject)
			{
				continue;
			}
			if (gameObject.name == "Inventory" || (bool)gameObject.GetComponent<ProgressionHUDModule>())
			{
				gameObject.SetActive(value: false);
			}
			Graphic[] componentsInChildren = gameObject.GetComponentsInChildren<Graphic>(includeInactive: true);
			foreach (Graphic graphic in componentsInChildren)
			{
				if (!hiddenGraphics.ContainsKey(graphic))
				{
					hiddenGraphics.Add(graphic, graphic.enabled);
				}
				graphic.enabled = false;
			}
		}
	}

	private void OnHit(bool headshot, bool popup, Vector3 position, float damage, bool shield)
	{
		if (!(damage <= 0f) && (bool)player && !player.IsDead)
		{
			hitStarted = Time.unscaledTime;
			hitRing.gameObject.SetActive(value: true);
			hitRing.color = Color.white;
		}
	}

	private void LateUpdate()
	{
		HideLegacy();
		Refresh();
		if (HitVisible)
		{
			float num = (Time.unscaledTime - hitStarted) / Mathf.Max(0.001f, hitDuration);
			if (num >= 1f)
			{
				hitRing.gameObject.SetActive(value: false);
				return;
			}
			hitRing.rectTransform.sizeDelta = Vector2.one * Mathf.Lerp(hitStartSize, hitEndSize, num);
			hitRing.color = new Color(1f, 1f, 1f, 1f - num);
		}
	}

	public void Refresh()
	{
		if (!initialized || !player || !weapons)
		{
			return;
		}
		int num = Mathf.Max(0, Mathf.CeilToInt(player.Health));
		int num2 = Mathf.Max(0, Mathf.CeilToInt(player.Shield));
		if (num != lastHealth)
		{
			lastHealth = num;
			portraitFill.fillAmount = ((player.MaxHealth > 0f) ? ((float)num / player.MaxHealth) : 0f);
		}
		if (num2 != lastArmor)
		{
			lastArmor = num2;
		}
		hp.Set(num);
		ap.Set(num2);
		CFTeamMember component = player.GetComponent<CFTeamMember>();
		bool flag = (bool)component && component.team == CFTeam.BL;
		CFCharacterRoster.Side side = CFCharacterRoster.SelectedSide(flag ? CFTeam.BL : CFTeam.GR);
		Sprite sprite = ((side != null && (bool)side.hpLine) ? side.hpLine : (flag ? omohLine : swatLine));
		if (portraitLine.sprite != sprite)
		{
			portraitBackground.sprite = ((side != null && (bool)side.hpBackground) ? side.hpBackground : (flag ? omohBackground : swatBackground));
			portraitFill.sprite = ((side != null && (bool)side.hpFill) ? side.hpFill : (flag ? omohFill : swatFill));
			portraitLine.sprite = sprite;
		}
		Weapon_SO weapon = weapons.Weapon;
		WeaponIdentification id = weapons.Id;
		bool flag2 = (bool)weapon && (bool)id;
		weaponGroup.gameObject.SetActive(flag2);
		if (!flag2)
		{
			lastWeapon = null;
			ResetShotFlash();
			return;
		}
		if (lastWeapon != weapon)
		{
			ResetShotFlash();
			lastWeapon = weapon;
			art.TryGetValue(weapon, out var value);
			weaponIcon.sprite = ((value != null && (bool)value.line) ? value.line : weapon.icon);
			weaponIcon.gameObject.SetActive(weaponIcon.sprite);
			weaponText.text = ((value != null) ? value.displayName : weapon._name);
			ApplySourceWeaponName();
			clip.Invalidate();
			reserve.Invalidate();
		}
		CFSpecialWeapon component2 = id.GetComponent<CFSpecialWeapon>();
		bool flag3 = weapon.shootStyle != ShootStyle.Melee && (!component2 || !component2.IsMelee);
		ammoBackground.gameObject.SetActive(flag3);
		clip.cells[0].transform.parent.gameObject.SetActive(flag3);
		reserve.cells[0].transform.parent.gameObject.SetActive(flag3 && !weapon.infiniteBullets && weapon.limitedMagazines);
		infinityText.gameObject.SetActive(flag3 && (weapon.infiniteBullets || !weapon.limitedMagazines));
		lastClip = Mathf.Max(0, id.bulletsLeftInMagazine);
		lastReserve = Mathf.Max(0, id.totalBullets);
		bool flag4 = lastReserve >= 1000;
		if (reserve.leftAligned != flag4)
		{
			reserve.leftAligned = flag4;
			reserve.Invalidate();
		}
		((RectTransform)reserve.cells[0].transform.parent).anchoredPosition = new Vector2(flag4 ? 87 : 123, -21f);
		clip.Set(lastClip);
		reserve.Set(lastReserve);
		ammoBackground.sprite = ((lastClip == 0) ? emptyAmmoPlate : ammoPlate);
		if (player.IsDead)
		{
			ResetShotFlash();
			if (HitVisible)
			{
				hitRing.gameObject.SetActive(value: false);
			}
		}
		else
		{
			ApplyShotFlash();
		}
	}
}
