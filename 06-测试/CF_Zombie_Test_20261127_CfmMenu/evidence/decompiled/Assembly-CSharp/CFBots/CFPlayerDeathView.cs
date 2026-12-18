using System.Collections.Generic;
using System.Linq;
using CFHUD;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using cowsins;

namespace CFBots;

[DefaultExecutionOrder(1200)]
public class CFPlayerDeathView : MonoBehaviour
{
	private class DamageRow
	{
		public string name;

		public float damage;

		public bool head;
	}

	private Transform killerTarget;

	private Image killerMarker;

	private float killerBoundAt;

	private Sprite respawnFillSprite;

	private RectTransform respawnBarRoot;

	private Image respawnFill;

	private Text respawnLabel;

	private static readonly float[] CameraAngles = new float[6] { 0f, 60f, -60f, 120f, -120f, 180f };

	private readonly Dictionary<string, DamageRow> damageRows = new Dictionary<string, DamageRow>();

	private CFBotMatch match;

	private PlayerStats player;

	private WeaponController weapons;

	private CFClassicMatchArt art;

	private Camera deathCamera;

	private CFBotAgent corpse;

	private GameObject uiRoot;

	private RectTransform card;

	private RectTransform main;

	private RawImage weaponIcon;

	private Image skull;

	private Image headshot;

	private Text killerName;

	private Text weaponName;

	private Text under;

	private Text countdown;

	private Text[] hitNames = new Text[8];

	private Text[] hitDamage = new Text[8];

	private Image[] hitIcons = new Image[8];

	private Renderer[] ownRenderers;

	private bool[] ownRendererEnabled;

	private Canvas[] gameplayCanvases;

	private bool[] gameplayCanvasEnabled;

	private Camera[] previousCameras;

	private bool[] previousEnabled;

	private Canvas classicHUD;

	private bool previousHUDEnabled;

	private bool active;

	private bool cardOpen = true;

	private float openedAt;

	private float scaleFrom;

	private float scaleTarget = 1f;

	private Transform followBone;

	private Vector3 deathAnchor;

	private Vector3 targetPoint;

	private Vector3 cameraDirection;

	private GameObject legacyDeathScreen;

	public bool KillerMarkerVisible
	{
		get
		{
			if ((bool)killerMarker)
			{
				return killerMarker.gameObject.activeInHierarchy;
			}
			return false;
		}
	}

	public Transform KillerTarget => killerTarget;

	public float RespawnProgress => 1f - Mathf.Clamp01(match.PlayerRespawnRemaining / Mathf.Max(0.01f, match.respawnSeconds));

	public bool RespawnBarVisible
	{
		get
		{
			if ((bool)respawnBarRoot)
			{
				return respawnBarRoot.gameObject.activeInHierarchy;
			}
			return false;
		}
	}

	public bool Active => active;

	public Camera DeathCamera => deathCamera;

	public CFBotAnimation CorpseAnimation
	{
		get
		{
			if (!corpse)
			{
				return null;
			}
			return corpse.animationPlayer;
		}
	}

	public string DisplayedKiller
	{
		get
		{
			if (!killerName)
			{
				return "";
			}
			return killerName.text;
		}
	}

	public string DisplayedWeapon
	{
		get
		{
			if (!weaponName)
			{
				return "";
			}
			return weaponName.text;
		}
	}

	public float PanelScaleY
	{
		get
		{
			if (!main)
			{
				return 0f;
			}
			return main.localScale.y;
		}
	}

	public int HitSummaryCount => damageRows.Count;

	private void BuildKillerMarker(Transform canvas)
	{
		killerMarker = CFGameUI.Image("HUD_KillerSign", canvas, Vector2.zero, new Vector2(128f, 32f), Color.white, CFKillCountRibbon.NativeSprite("3273_KillerMark_100"));
		killerMarker.gameObject.SetActive(value: false);
	}

	private void BindKiller(CFTeamMember killer)
	{
		killerTarget = (killer ? killer.transform : null);
		killerBoundAt = Time.unscaledTime;
	}

	private void UpdateKillerMarker()
	{
		bool flag = active && (bool)killerTarget && (bool)deathCamera && (Keyboard.current == null || !Keyboard.current.tabKey.isPressed);
		if (flag)
		{
			CFBotAgent component = killerTarget.GetComponent<CFBotAgent>();
			Vector3 position = (component ? (component.EyePoint + Vector3.up * 0.6f) : (killerTarget.position + Vector3.up * 3f));
			Vector3 vector = deathCamera.WorldToScreenPoint(position);
			flag = vector.z > 0f && vector.x >= 0f && vector.x <= (float)Screen.width && vector.y >= 0f && vector.y <= (float)Screen.height;
			if (flag)
			{
				RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)killerMarker.transform.parent, vector, null, out var localPoint);
				killerMarker.rectTransform.anchoredPosition = localPoint;
				killerMarker.color = Color.Lerp(Color.white, new Color(1f, 0.3f, 0.3f, 1f), Mathf.Clamp01((Time.unscaledTime - killerBoundAt) / 3f));
			}
		}
		killerMarker.gameObject.SetActive(flag);
	}

	private void BuildRespawnBar(Transform canvas)
	{
		respawnBarRoot = CFGameUI.Rect("CF Respawn Gauge", canvas, new Vector2(0f, 82f), new Vector2(340f, 34f));
		RectTransform rectTransform = respawnBarRoot;
		Vector2 anchorMin = (respawnBarRoot.anchorMax = new Vector2(0.5f, 0f));
		rectTransform.anchorMin = anchorMin;
		Image image = respawnBarRoot.gameObject.AddComponent<Image>();
		image.color = new Color(0.025f, 0.045f, 0.055f, 0.94f);
		image.raycastTarget = false;
		Outline outline = respawnBarRoot.gameObject.AddComponent<Outline>();
		outline.effectColor = new Color(0.43f, 0.57f, 0.59f, 0.8f);
		outline.effectDistance = new Vector2(1f, -1f);
		Image image2 = CFGameUI.Image("Track", respawnBarRoot, Vector2.zero, new Vector2(330f, 24f), new Color(0.1f, 0.15f, 0.17f, 0.95f));
		respawnFill = CFGameUI.Image("Progress", image2.transform, Vector2.zero, new Vector2(330f, 24f), new Color(0.34f, 0.61f, 0.64f, 0.95f));
		RectTransform rectTransform2 = respawnFill.rectTransform;
		anchorMin = (respawnFill.rectTransform.anchorMax = new Vector2(0f, 0.5f));
		rectTransform2.anchorMin = anchorMin;
		respawnFill.rectTransform.pivot = new Vector2(0f, 0.5f);
		respawnFill.type = Image.Type.Filled;
		respawnFill.fillMethod = Image.FillMethod.Horizontal;
		respawnFillSprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0f, 0f, Texture2D.whiteTexture.width, Texture2D.whiteTexture.height), new Vector2(0.5f, 0.5f));
		respawnFillSprite.name = "CF Respawn Fill";
		respawnFill.sprite = respawnFillSprite;
		respawnLabel = CFGameUI.Text("Respawn countdown", respawnBarRoot, "", Vector2.zero, new Vector2(330f, 32f), 14);
		respawnLabel.fontStyle = FontStyle.Bold;
		Outline outline2 = respawnLabel.gameObject.AddComponent<Outline>();
		outline2.effectColor = new Color(0f, 0f, 0f, 0.8f);
		outline2.effectDistance = new Vector2(1f, -1f);
		respawnLabel.transform.SetAsLastSibling();
	}

	private void RefreshRespawnBar()
	{
		bool flag = match.respawn && (!match.GameFlow || match.GameFlow.Running);
		respawnBarRoot.gameObject.SetActive(flag);
		if (flag)
		{
			respawnFill.fillAmount = RespawnProgress;
			respawnLabel.text = "HỒI SINH  " + Mathf.CeilToInt(match.PlayerRespawnRemaining) + " giây";
		}
	}

	private void Start()
	{
		match = GetComponent<CFBotMatch>();
		player = (match.PlayerMember ? match.PlayerMember.player : Object.FindAnyObjectByType<PlayerStats>());
		if (!player)
		{
			return;
		}
		weapons = player.GetComponent<WeaponController>();
		art = CFClassicMatchArt.Load();
		if (!art)
		{
			base.enabled = false;
			return;
		}
		CFClassicHUD cFClassicHUD = Object.FindAnyObjectByType<CFClassicHUD>();
		if ((bool)cFClassicHUD)
		{
			classicHUD = cFClassicHUD.GetComponent<Canvas>();
		}
		UnityEvent onDeath = player.userEvents.OnDeath;
		for (int i = 0; i < onDeath.GetPersistentEventCount(); i++)
		{
			if (onDeath.GetPersistentTarget(i) is GameObject { name: "DeathSimpleScreen" } gameObject)
			{
				legacyDeathScreen = gameObject;
			}
		}
		player.AddOnDieListener(OnDeath);
		onDeath.AddListener(HideLegacy);
		player.GetComponent<PlayerDependencies>().PlayerMovementEvents.Events.OnRespawn.AddListener(OnRespawn);
		Build();
	}

	private void OnDestroy()
	{
		if ((bool)respawnFillSprite)
		{
			Object.Destroy(respawnFillSprite);
		}
		if ((bool)player)
		{
			player.RemoveOnDieListener(OnDeath);
			player.userEvents.OnDeath.RemoveListener(HideLegacy);
			player.GetComponent<PlayerDependencies>().PlayerMovementEvents.Events.OnRespawn.RemoveListener(OnRespawn);
		}
		Restore();
	}

	private void OnDisable()
	{
		Restore();
	}

	private void HideLegacy()
	{
		if ((bool)legacyDeathScreen)
		{
			legacyDeathScreen.SetActive(value: false);
		}
	}

	private void OnRespawn(Vector3 pos, Quaternion rot, bool stamina, bool dash)
	{
		Restore();
		damageRows.Clear();
	}

	public void ReportDamage(CFBotAgent bot, bool head)
	{
		if ((bool)bot && !active && !(bot.LastDamage <= 0f))
		{
			string key = bot.member.team.ToString() + ":" + bot.slotIndex;
			if (!damageRows.TryGetValue(key, out var value))
			{
				value = new DamageRow
				{
					name = bot.name
				};
				damageRows[key] = value;
			}
			value.damage += bot.LastDamage;
			value.head |= head;
		}
	}

	private void Build()
	{
		Canvas canvas = CFGameUI.Canvas("CF Death Presentation", 130, new Vector2(800f, 600f));
		canvas.transform.SetParent(base.transform, worldPositionStays: false);
		canvas.pixelPerfect = true;
		CanvasScaler component = canvas.GetComponent<CanvasScaler>();
		component.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
		component.scaleFactor = 1f;
		uiRoot = canvas.gameObject;
		card = CFGameUI.Rect("HUD_Spectate", canvas.transform, new Vector2(-91f, 12f), Vector2.zero);
		RectTransform rectTransform = card;
		Vector2 anchorMin = (card.anchorMax = new Vector2(1f, 0f));
		rectTransform.anchorMin = anchorMin;
		main = Raw("Main", card, art.spectateMain, new Vector2(0f, 16f), new Vector2(256f, 512f));
		main.pivot = new Vector2(0.5f, 25f / 128f);
		Image image = CFGameUI.Image("Localized Title", main, new Vector2(5f, -5f), new Vector2(195f, 22f), new Color(0.1f, 0.14f, 0.12f));
		TopLeft(image.rectTransform, new Vector2(5f, -5f));
		CFGameUI.Text("Title", image.transform, "THÔNG TIN TRẬN ĐẤU", Vector2.zero, new Vector2(195f, 22f), 12);
		killerName = Label("KillerName", main, new Vector2(35f, -46f), new Vector2(160f, 20f), 14);
		weaponName = Label("KillerWeaponName", main, new Vector2(25f, -70f), new Vector2(160f, 20f), 12);
		weaponIcon = Raw("KillerWeapon", main, null, new Vector2(11f, -85f), new Vector2(256f, 64f)).GetComponent<RawImage>();
		RectTransform rectTransform2 = weaponIcon.rectTransform;
		RectTransform rectTransform3 = weaponIcon.rectTransform;
		Vector2 vector2 = (weaponIcon.rectTransform.pivot = new Vector2(0.5f, 1f));
		anchorMin = (rectTransform3.anchorMax = vector2);
		rectTransform2.anchorMin = anchorMin;
		weaponIcon.rectTransform.anchoredPosition = new Vector2(-59f, -85f);
		skull = CFGameUI.Image("Skull", main, new Vector2(28f, -101f), new Vector2(35f, 32f), Color.white, art.skull);
		RectTransform rectTransform4 = skull.rectTransform;
		anchorMin = (skull.rectTransform.anchorMax = new Vector2(0f, 1f));
		rectTransform4.anchorMin = anchorMin;
		headshot = CFGameUI.Image("HeadShot", main, new Vector2(191f, -55f), new Vector2(24f, 24f), Color.white, art.headshot);
		RectTransform rectTransform5 = headshot.rectTransform;
		anchorMin = (headshot.rectTransform.anchorMax = new Vector2(0f, 1f));
		rectTransform5.anchorMin = anchorMin;
		for (int i = 0; i < 8; i++)
		{
			hitNames[i] = Label("Damage Target " + i, main, new Vector2(13f, -178 - i * 21), new Vector2(155f, 20f), 12);
			hitDamage[i] = Label("Damage Amount " + i, main, new Vector2(177f, -178 - i * 21), new Vector2(28f, 20f), 12);
			hitDamage[i].alignment = TextAnchor.MiddleRight;
			hitIcons[i] = CFGameUI.Image("Hit Node " + i, main, new Vector2(168f, -185 - i * 21), new Vector2(14f, 14f), Color.white, art.bodyHit);
			RectTransform rectTransform6 = hitIcons[i].rectTransform;
			anchorMin = (hitIcons[i].rectTransform.anchorMax = new Vector2(0f, 1f));
			rectTransform6.anchorMin = anchorMin;
		}
		RectTransform parent = Raw("Under", card, art.spectateUnder, Vector2.zero, new Vector2(256f, 32f));
		under = CFGameUI.Text("Under Text", parent, "Backspace: Ẩn thông tin", new Vector2(0f, -1f), new Vector2(210f, 24f), 11);
		countdown = CFGameUI.Text("Respawn", canvas.transform, "", new Vector2(0f, 86f), new Vector2(400f, 25f), 17);
		RectTransform rectTransform7 = countdown.rectTransform;
		anchorMin = (countdown.rectTransform.anchorMax = new Vector2(0.5f, 0f));
		rectTransform7.anchorMin = anchorMin;
		BuildRespawnBar(canvas.transform);
		BuildKillerMarker(canvas.transform);
		uiRoot.SetActive(value: false);
		GameObject gameObject = new GameObject("CF Player Death Camera", typeof(Camera));
		gameObject.transform.SetParent(base.transform, worldPositionStays: false);
		deathCamera = gameObject.GetComponent<Camera>();
		deathCamera.enabled = false;
	}

	private static void TopLeft(RectTransform r, Vector2 p)
	{
		Vector2 anchorMin = (r.anchorMax = new Vector2(0f, 1f));
		r.anchorMin = anchorMin;
		r.pivot = new Vector2(0f, 1f);
		r.anchoredPosition = p;
	}

	private RectTransform Raw(string name, Transform parent, Texture2D texture, Vector2 p, Vector2 size)
	{
		RectTransform rectTransform = CFGameUI.Rect(name, parent, p, size);
		RawImage rawImage = rectTransform.gameObject.AddComponent<RawImage>();
		rawImage.texture = texture;
		rawImage.raycastTarget = false;
		return rectTransform;
	}

	private Text Label(string name, Transform parent, Vector2 p, Vector2 size, int font)
	{
		Text text = CFGameUI.Text(name, parent, "", p, size, font, TextAnchor.MiddleLeft);
		TopLeft(text.rectTransform, p);
		return text;
	}

	private void OnDeath()
	{
		if (!uiRoot || active)
		{
			return;
		}
		active = true;
		HideLegacy();
		CFTeamMember cFTeamMember = ((match.LastPlayerHitFrame == Time.frameCount) ? match.LastPlayerAttacker : null);
		BindKiller(cFTeamMember);
		Weapon_SO damageWeapon = (cFTeamMember ? match.LastPlayerWeapon : null);
		bool flag = (bool)cFTeamMember && match.LastPlayerHeadshot;
		CFArsenalMenu cFArsenalMenu = Object.FindAnyObjectByType<CFArsenalMenu>();
		if ((bool)cFArsenalMenu && cFArsenalMenu.IsOpen)
		{
			cFArsenalMenu.Toggle(value: false);
		}
		match.SetMenu(open: false);
		player.GetComponent<PlayerControl>().LoseControl();
		InputManager inputManager = player.GetComponent<PlayerDependencies>().InputManager;
		inputManager.Shooting = (inputManager.Aiming = false);
		killerName.text = (cFTeamMember ? cFTeamMember.name : "Môi trường");
		weaponName.text = (damageWeapon ? damageWeapon._name : "");
		CFClassicHUD cFClassicHUD = Object.FindAnyObjectByType<CFClassicHUD>();
		CFClassicHUD.WeaponArt weaponArt = (((bool)cFClassicHUD && (bool)damageWeapon) ? cFClassicHUD.weaponArt.FirstOrDefault((CFClassicHUD.WeaponArt a) => a.weapon == damageWeapon) : null);
		Sprite sprite = ((weaponArt != null && (bool)weaponArt.line) ? weaponArt.line : (damageWeapon ? damageWeapon.icon : null));
		weaponIcon.texture = (sprite ? sprite.texture : null);
		weaponIcon.gameObject.SetActive(sprite);
		skull.gameObject.SetActive(!cFTeamMember);
		headshot.gameObject.SetActive(flag);
		DamageRow[] array = damageRows.Values.OrderByDescending((DamageRow r) => r.damage).Take(8).ToArray();
		for (int num = 0; num < 8; num++)
		{
			bool flag2 = num < array.Length;
			hitNames[num].gameObject.SetActive(flag2);
			hitDamage[num].gameObject.SetActive(flag2);
			hitIcons[num].gameObject.SetActive(flag2);
			if (flag2)
			{
				hitNames[num].text = array[num].name;
				hitDamage[num].text = Mathf.RoundToInt(array[num].damage).ToString();
				hitIcons[num].sprite = (array[num].head ? art.headshot : art.bodyHit);
			}
		}
		CFCharacterRoster.Side side = CFCharacterRoster.SelectedSide(match.playerTeam);
		CFBotAgent original = ((side != null && (bool)side.bot) ? side.bot : ((match.playerTeam == CFTeam.GR) ? match.grPrefab : match.blPrefab));
		Vector3 vector = player.transform.position;
		if (Physics.Raycast(vector + Vector3.up, Vector3.down, out var hitInfo, 8f, CFBloodSurfaces.WorldMask, QueryTriggerInteraction.Ignore))
		{
			vector = hitInfo.point;
		}
		corpse = Object.Instantiate(original, vector, Quaternion.Euler(0f, weapons.MainCamera.transform.eulerAngles.y, 0f));
		corpse.name = "CF Local Player Corpse";
		corpse.enabled = false;
		corpse.GetComponent<NavMeshAgent>().enabled = false;
		corpse.member.enabled = false;
		Collider[] componentsInChildren = corpse.GetComponentsInChildren<Collider>();
		for (int num2 = 0; num2 < componentsInChildren.Length; num2++)
		{
			componentsInChildren[num2].enabled = false;
		}
		CFBotHitboxRig component = corpse.GetComponent<CFBotHitboxRig>();
		if ((bool)component)
		{
			component.enabled = false;
		}
		CFBotDismemberment component2 = corpse.GetComponent<CFBotDismemberment>();
		if ((bool)component2)
		{
			component2.enabled = false;
		}
		CFArsenalItem cFArsenalItem = (((bool)weapons.Weapon && (bool)weapons.Weapon.weaponObject) ? weapons.Weapon.weaponObject.GetComponent<CFArsenalItem>() : null);
		if ((bool)cFArsenalItem && (bool)cFArsenalItem.worldModel && (bool)corpse.weaponVisual.model)
		{
			Transform model = corpse.weaponVisual.model;
			Transform transform = Object.Instantiate(cFArsenalItem.worldModel, model.parent).transform;
			transform.localPosition = model.localPosition;
			transform.localRotation = model.localRotation;
			transform.localScale = model.localScale;
			corpse.weaponVisual.model = transform;
			Object.Destroy(model.gameObject);
			corpse.animationPlayer.pose = cFArsenalItem.characterPose;
		}
		corpse.animationPlayer.Initialize();
		if (flag && (bool)component2)
		{
			component2.OnFatalHit(corpse.GetComponentsInChildren<CFBotHitbox>(includeInactive: true).FirstOrDefault((CFBotHitbox h) => h.head), head: true, damageWeapon, weapons.MainCamera.transform.forward);
		}
		followBone = corpse.animationPlayer.native.bones.FirstOrDefault((Transform b) => b.name == "M-bone Spine");
		corpse.animationPlayer.Die(flag, flag ? (vector + corpse.transform.forward * 2f) : (cFTeamMember ? cFTeamMember.transform.position : (vector + corpse.transform.forward * 2f)));
		corpse.weaponVisual.Silence();
		deathAnchor = vector;
		targetPoint = vector + Vector3.up * 0.95f;
		cameraDirection = (cFTeamMember ? Vector3.ProjectOnPlane(cFTeamMember.transform.position - vector, Vector3.up).normalized : Vector3.ProjectOnPlane(weapons.MainCamera.transform.forward, Vector3.up).normalized);
		if (cameraDirection.sqrMagnitude < 0.1f)
		{
			cameraDirection = Vector3.forward;
		}
		Vector3 vector2 = targetPoint - cameraDirection * 3.4f + Vector3.up * 1.7f;
		if (Physics.SphereCast(targetPoint, 0.18f, (vector2 - targetPoint).normalized, out var hitInfo2, Vector3.Distance(targetPoint, vector2), CFBloodSurfaces.WorldMask, QueryTriggerInteraction.Ignore))
		{
			vector2 = hitInfo2.point + hitInfo2.normal * 0.2f;
		}
		deathCamera.CopyFrom(weapons.MainCamera);
		deathCamera.transform.SetPositionAndRotation(vector2, Quaternion.LookRotation(targetPoint - vector2));
		deathCamera.fieldOfView = 67.51225f;
		deathCamera.depth = weapons.MainCamera.depth + 5f;
		deathCamera.cullingMask = weapons.MainCamera.cullingMask;
		ownRenderers = player.GetComponentsInChildren<Renderer>(includeInactive: true);
		ownRendererEnabled = ownRenderers.Select((Renderer r) => r.enabled).ToArray();
		Renderer[] array2 = ownRenderers;
		for (int num2 = 0; num2 < array2.Length; num2++)
		{
			array2[num2].enabled = false;
		}
		Transform transform2 = player.transform.root.Find("PlayerUI/PlayerUI");
		List<Canvas> list = new List<Canvas>();
		if ((bool)transform2)
		{
			list.AddRange(transform2.GetComponentsInChildren<Canvas>(includeInactive: true));
		}
		if ((bool)cFArsenalMenu)
		{
			Transform transform3 = cFArsenalMenu.transform.Find("CF Arsenal UI");
			if ((bool)transform3)
			{
				list.AddRange(transform3.GetComponentsInChildren<Canvas>(includeInactive: true));
			}
		}
		gameplayCanvases = list.ToArray();
		gameplayCanvasEnabled = gameplayCanvases.Select((Canvas c) => c.enabled).ToArray();
		Canvas[] array3 = gameplayCanvases;
		for (int num2 = 0; num2 < array3.Length; num2++)
		{
			array3[num2].enabled = false;
		}
		previousCameras = (from c in Object.FindObjectsByType<Camera>()
			where c != deathCamera && c.targetTexture == null && c.gameObject.scene == base.gameObject.scene
			select c).ToArray();
		previousEnabled = previousCameras.Select((Camera c) => c.enabled).ToArray();
		Camera[] array4 = previousCameras;
		for (int num2 = 0; num2 < array4.Length; num2++)
		{
			array4[num2].enabled = false;
		}
		deathCamera.tag = "MainCamera";
		deathCamera.enabled = true;
		if ((bool)classicHUD)
		{
			previousHUDEnabled = classicHUD.enabled;
			classicHUD.enabled = false;
		}
		openedAt = Time.unscaledTime;
		scaleFrom = 0f;
		scaleTarget = 1f;
		cardOpen = true;
		main.localScale = new Vector3(1f, 0f, 1f);
		uiRoot.SetActive(value: true);
	}

	private void LateUpdate()
	{
		if (!active)
		{
			return;
		}
		if (!player || !player.IsDead)
		{
			Restore();
			return;
		}
		if ((bool)corpse && (bool)deathCamera)
		{
			targetPoint = deathAnchor + Vector3.up * (followBone ? Mathf.Clamp(followBone.position.y - deathAnchor.y + 0.2f, 0.25f, 1.7f) : 0.8f);
			Vector3 vector = deathAnchor + Vector3.up * 2.4f;
			float num = -1f;
			float[] cameraAngles = CameraAngles;
			foreach (float num2 in cameraAngles)
			{
				Vector3 vector2 = Quaternion.AngleAxis(num2, Vector3.up) * cameraDirection;
				Vector3 vector3 = targetPoint - vector2 * 3.4f + Vector3.up * 1.7f;
				float num3 = Vector3.Distance(targetPoint, vector3);
				if (Physics.SphereCast(targetPoint, 0.18f, (vector3 - targetPoint).normalized, out var hitInfo, num3, CFBloodSurfaces.WorldMask, QueryTriggerInteraction.Ignore))
				{
					vector3 = hitInfo.point + hitInfo.normal * 0.2f;
					num3 = Vector3.Distance(targetPoint, vector3);
				}
				if (NavMesh.SamplePosition(new Vector3(vector3.x, deathAnchor.y, vector3.z), out var hit, 2f, -1) && !(Vector2.Distance(new Vector2(hit.position.x, hit.position.z), new Vector2(vector3.x, vector3.z)) > 0.2f))
				{
					if (num3 > num)
					{
						vector = vector3;
						num = num3;
					}
					if (num2 == 0f && num3 > 2.5f)
					{
						break;
					}
				}
			}
			deathCamera.transform.SetPositionAndRotation(vector, Quaternion.LookRotation(targetPoint - vector));
		}
		HideLegacy();
		if (ownRenderers != null)
		{
			Renderer[] array = ownRenderers;
			foreach (Renderer renderer in array)
			{
				if ((bool)renderer)
				{
					renderer.enabled = false;
				}
			}
		}
		player.GetComponent<PlayerControl>().LoseControl();
		if (Keyboard.current != null && Keyboard.current.backspaceKey.wasPressedThisFrame)
		{
			scaleFrom = main.localScale.y;
			cardOpen = !cardOpen;
			scaleTarget = (cardOpen ? 1 : 0);
			openedAt = Time.unscaledTime;
		}
		float t = Mathf.Clamp01((Time.unscaledTime - openedAt) / 0.15f);
		main.localScale = new Vector3(1f, Mathf.Lerp(scaleFrom, scaleTarget, t), 1f);
		under.text = (cardOpen ? "Backspace: Ẩn thông tin" : "Backspace: Hiện thông tin");
		countdown.gameObject.SetActive(match.respawn);
		countdown.text = "";
		RefreshRespawnBar();
		UpdateKillerMarker();
	}

	private void Restore()
	{
		if (!active)
		{
			return;
		}
		active = false;
		killerTarget = null;
		if ((bool)killerMarker)
		{
			killerMarker.gameObject.SetActive(value: false);
		}
		if ((bool)deathCamera)
		{
			deathCamera.enabled = false;
			deathCamera.tag = "Untagged";
		}
		if (previousCameras != null)
		{
			for (int i = 0; i < previousCameras.Length; i++)
			{
				if ((bool)previousCameras[i])
				{
					previousCameras[i].enabled = previousEnabled[i];
				}
			}
		}
		previousCameras = null;
		if (ownRenderers != null)
		{
			for (int j = 0; j < ownRenderers.Length; j++)
			{
				if ((bool)ownRenderers[j])
				{
					ownRenderers[j].enabled = ownRendererEnabled[j];
				}
			}
		}
		ownRenderers = null;
		if (gameplayCanvases != null)
		{
			for (int k = 0; k < gameplayCanvases.Length; k++)
			{
				if ((bool)gameplayCanvases[k])
				{
					gameplayCanvases[k].enabled = gameplayCanvasEnabled[k];
				}
			}
		}
		gameplayCanvases = null;
		if ((bool)classicHUD)
		{
			classicHUD.enabled = previousHUDEnabled;
		}
		if ((bool)corpse)
		{
			Object.Destroy(corpse.gameObject);
		}
		corpse = null;
		followBone = null;
		if ((bool)uiRoot)
		{
			uiRoot.SetActive(value: false);
		}
		HideLegacy();
	}
}
