using System;
using System.Collections.Generic;
using System.Linq;
using CFHUD;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using cowsins;

namespace CFBots;

[DefaultExecutionOrder(1200)]
public class CFNanoHUD : MonoBehaviour
{
	public CFNanoMode mode;

	private Text title;

	private Text role;

	private Text tip;

	private Text announcement;

	private Text results;

	private Text boardText;

	private Text boardFPS;

	private Image shield;

	private Image mark;

	private Image[] shieldLayers;

	private float shieldBegan;

	private bool wasShielded;

	private GameObject board;

	private GameObject endPanel;

	private float announceUntil;

	private float markUntil;

	private float next;

	private float smoothedFPS = 60f;

	private AudioSource audio;

	private readonly Dictionary<CFNanoSupply, Image> supplies = new Dictionary<CFNanoSupply, Image>();

	private CanvasGroup mainGroup;

	private Transform ui;

	private Transform radarUI;

	private CFClassicHUD classic;

	private RectTransform oldHealth;

	private RectTransform oldWeapon;

	private bool infectionMark;

	private float markBegan;

	private void Start()
	{
		Canvas canvas = CFGameUI.Canvas("CF Nano4 HUD", 140, new Vector2(1280f, 720f));
		canvas.transform.SetParent(base.transform, worldPositionStays: false);
		ui = canvas.transform;
		mainGroup = canvas.gameObject.AddComponent<CanvasGroup>();
		Canvas canvas2 = CFGameUI.Canvas("Nano supply radar canvas", 127, new Vector2(800f, 600f));
		canvas2.transform.SetParent(base.transform, worldPositionStays: false);
		canvas2.GetComponent<CanvasScaler>().uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
		radarUI = canvas2.transform;
		title = CFGameUI.Text("Nano phase", ui, "", new Vector2(0f, 320f), new Vector2(900f, 70f), 22);
		role = CFGameUI.Text("Nano vitals", ui, "", new Vector2(-410f, -285f), new Vector2(420f, 110f), 20, TextAnchor.MiddleLeft);
		tip = CFGameUI.Text("Nano input hint", ui, "", new Vector2(0f, 160f), new Vector2(700f, 42f), 16);
		RectTransform rectTransform = tip.rectTransform;
		Vector2 anchorMin = (tip.rectTransform.anchorMax = new Vector2(0.5f, 0f));
		rectTransform.anchorMin = anchorMin;
		tip.horizontalOverflow = HorizontalWrapMode.Wrap;
		announcement = CFGameUI.Text("Nano announcement", ui, "", new Vector2(0f, 160f), new Vector2(1100f, 80f), 28);
		announcement.color = new Color(1f, 0.82f, 0.35f);
		shield = CFGameUI.Image("Native Nano shield screen", ui, Vector2.zero, new Vector2(1280f, 720f), Color.clear, mode.assets.ScreenOverlay("PVScreenNanoShield_0"));
		shield.transform.SetAsFirstSibling();
		shieldLayers = new Image[3];
		shieldLayers[0] = shield;
		for (int i = 1; i < 3; i++)
		{
			shieldLayers[i] = CFGameUI.Image("Native Nano shield layer " + i, ui, Vector2.zero, new Vector2(1280f, 720f), Color.clear, mode.assets.ScreenOverlay("PVScreenNanoShield_" + i));
			shieldLayers[i].transform.SetSiblingIndex(i);
		}
		Image[] array = shieldLayers;
		foreach (Image image in array)
		{
			image.rectTransform.anchorMin = Vector2.zero;
			image.rectTransform.anchorMax = Vector2.one;
			RectTransform rectTransform2 = image.rectTransform;
			anchorMin = (image.rectTransform.offsetMax = Vector2.zero);
			rectTransform2.offsetMin = anchorMin;
		}
		mark = CFGameUI.Image("Native Nano mark", ui, new Vector2(0f, -130f), new Vector2(130f, 105f), Color.white);
		mark.preserveAspect = true;
		mark.gameObject.SetActive(value: false);
		endPanel = CFGameUI.Image("Nano final result", ui, Vector2.zero, new Vector2(640f, 260f), CFGameUI.Panel).gameObject;
		results = CFGameUI.Text("Nano winner", endPanel.transform, "", new Vector2(0f, 60f), new Vector2(600f, 80f), 28);
		CFGameUI.Button("Nano replay", endPanel.transform, "CHƠI LẠI", new Vector2(-150f, -55f), new Vector2(270f, 45f), delegate
		{
			endPanel.SetActive(value: false);
			mode.RestartMatch();
		});
		CFGameUI.Button("Nano main menu", endPanel.transform, "VỀ MENU", new Vector2(150f, -55f), new Vector2(270f, 45f), CFPauseExit.Exit);
		endPanel.SetActive(value: false);
		audio = base.gameObject.AddComponent<AudioSource>();
		audio.playOnAwake = false;
		audio.spatialBlend = 0f;
		base.gameObject.AddComponent<CFNanoNativePresentation>().mode = mode;
		base.gameObject.AddComponent<CFNanoCombatHUD>().mode = mode;
		base.gameObject.AddComponent<CFNanoTopScore>().mode = mode;
		base.gameObject.AddComponent<CFZombieEvolutionHUD>().mode = mode;
		classic = UnityEngine.Object.FindAnyObjectByType<CFClassicHUD>();
		if ((bool)classic)
		{
			oldHealth = classic.transform.Find("HealthAndArmor") as RectTransform;
			oldWeapon = classic.transform.Find("WeaponAndAmmo") as RectTransform;
		}
	}

	public void NanoDamage(float amount, int points, CFNanoDamageStyle style = CFNanoDamageStyle.Normal)
	{
		GetComponent<CFNanoCombatHUD>()?.Damage(amount, points, style);
	}

	public void NanoKill(int streak, bool qualifiedHeroKill = false, CFNanoActor victim = null)
	{
		GetComponent<CFNanoCombatHUD>()?.Kill(streak, qualifiedHeroKill, victim);
	}

	public void ResetForRound()
	{
		GetComponent<CFNanoCombatHUD>()?.ResetDamage();
		if ((bool)endPanel)
		{
			endPanel.SetActive(value: false);
		}
		if ((bool)board)
		{
			board.SetActive(value: false);
		}
		if ((bool)mark)
		{
			mark.gameObject.SetActive(value: false);
		}
		wasShielded = false;
	}

	public void TickSound(int seconds)
	{
		CFNanoNativeAssets native = mode.Native;
		if ((bool)audio && (bool)native && seconds >= 1 && seconds <= native.countdown.Length && (bool)native.countdown[seconds - 1])
		{
			audio.PlayOneShot(native.countdown[seconds - 1], 0.75f);
		}
	}

	public void Announce(string value, float seconds)
	{
		if ((bool)announcement)
		{
			announcement.text = value;
		}
		announceUntil = Time.time + seconds;
	}

	public void Mark(string id)
	{
		if (!mark)
		{
			return;
		}
		infectionMark = id.StartsWith("NANO_multi", StringComparison.Ordinal);
		Sprite sprite = (infectionMark ? CFZombieHudResources.Sprite(id) : mode.assets.Icon(id));
		if ((bool)sprite)
		{
			mark.sprite = sprite;
			if (infectionMark)
			{
				mark.SetNativeSize();
			}
			mark.rectTransform.localScale = Vector3.one;
			mark.color = Color.white;
			markBegan = Time.time;
			mark.gameObject.SetActive(value: true);
			markUntil = Time.time + 1.4f;
		}
	}

	private void AnimateInfection()
	{
		if (infectionMark && (bool)mark && mark.gameObject.activeSelf)
		{
			if (!mode.PlayerActor.Zombie || !mode.PlayerActor.Alive)
			{
				mark.gameObject.SetActive(value: false);
				return;
			}
			float num = Time.time - markBegan;
			float num2 = ((num < 0.05f) ? Mathf.Lerp(0.1f, 1.3f, num / 0.05f) : ((num < 0.12f) ? Mathf.Lerp(1.3f, 1f, (num - 0.05f) / 0.07f) : 1f));
			mark.rectTransform.localScale = Vector3.one * num2;
			mark.color = new Color(1f, 1f, 1f, 1f - Mathf.Clamp01((num - 0.7f) / 0.7f));
		}
	}

	public void MatchOver()
	{
		if ((bool)endPanel)
		{
			results.text = "KẾT THÚC TRẬN\nNGƯỜI " + mode.HumanWins + " : " + mode.ZombieWins + " ZOMBIE";
			endPanel.SetActive(value: true);
			mode.PlayerActor.Player.GetComponent<PlayerControl>().LoseControl();
			Cursor.lockState = CursorLockMode.None;
			Cursor.visible = true;
		}
	}

	private void LateUpdate()
	{
		AnimateInfection();
		if (!mode || !mode.PlayerActor || !title || !tip || !tip.canvas || shieldLayers == null)
		{
			return;
		}
		title.gameObject.SetActive(value: false);
		CFNanoActor playerActor = mode.PlayerActor;
		CFNanoCombatHUD component = GetComponent<CFNanoCombatHUD>();
		tip.rectTransform.anchoredPosition = new Vector2(0f, 130f / Mathf.Max(0.1f, tip.canvas.scaleFactor) + 21f);
		tip.enabled = (playerActor.Role != CFNanoRole.Hero || playerActor.Dead) && (!component || !component.FeedbackVisible) && !(mode.GetComponent<CFNanoHeroSelection>()?.IsOpen ?? false);
		if ((bool)mainGroup)
		{
			mainGroup.alpha = ((Keyboard.current == null || !Keyboard.current.tabKey.isPressed || PauseMenu.isPaused) ? 1 : 0);
		}
		smoothedFPS = Mathf.Lerp(smoothedFPS, 1f / Mathf.Max(0.0001f, Time.unscaledDeltaTime), 1f - Mathf.Exp((0f - Time.unscaledDeltaTime) * 3f));
		if ((bool)boardFPS)
		{
			boardFPS.text = Mathf.RoundToInt(smoothedFPS) + " FPS";
		}
		if ((bool)oldHealth)
		{
			oldHealth.gameObject.SetActive(value: false);
		}
		if ((bool)oldWeapon)
		{
			oldWeapon.gameObject.SetActive(!playerActor.WeaponsLocked);
		}
		int num = Mathf.CeilToInt(mode.Remaining);
		title.text = "ZOMBIE V4    HIỆP " + mode.Round + " / " + mode.config.rounds + "    NGƯỜI " + mode.HumanWins + " : " + mode.ZombieWins + " ZOMBIE\n" + ((mode.Phase == CFNanoPhase.Countdown) ? ("BIẾN DỊ SAU " + num + " GIÂY") : ((mode.Phase == CFNanoPhase.Combat) ? ("CÒN " + mode.Humans + " NGƯỜI  ·  " + mode.LivingZombies + " ZOMBIE    " + num / 60 + ":" + (num % 60).ToString("00")) : mode.Result));
		role.gameObject.SetActive(value: false);
		role.text = ((!playerActor.Zombie) ? ((playerActor.Role != CFNanoRole.Hero) ? "CHIẾN BINH" : (playerActor.HeroProfile?.label ?? "ANH HÙNG")) : ((playerActor.Role == CFNanoRole.Terminator) ? "KẺ HỦY DIỆT" : ((playerActor.Role == CFNanoRole.MasterTerminator) ? "ĐẠI KẺ HỦY DIỆT" : ("NANO CẤP " + playerActor.Level)))) + "\nHP " + Mathf.CeilToInt(playerActor.HP) + " / " + Mathf.CeilToInt(playerActor.MaxHP) + ((playerActor.Role == CFNanoRole.Soldier) ? ("\nGiáp Nano: " + (playerActor.NanoArmor ? "1 lượt" : "Không")) : ("\nF: " + ((playerActor.SkillCooldown > 0f) ? (Mathf.CeilToInt(playerActor.SkillCooldown) + "s") : "Sẵn sàng")));
		Text text = tip;
		object text2;
		string obj;
		string obj2;
		object obj3;
		if (playerActor.Dead)
		{
			text2 = (playerActor.Permanent ? "ĐÃ BỊ LOẠI · CHỜ HIỆP SAU" : ("HỒI SINH SAU " + Mathf.CeilToInt(Mathf.Max(0f, playerActor.RespawnAt - Time.time)) + " GIÂY"));
		}
		else if (!playerActor.CanChooseHero)
		{
			if (playerActor.Role == CFNanoRole.Hero)
			{
				obj = playerActor.HeroProfile?.skillHint ?? "Chuột: chém · F: kỹ năng";
				obj2 = ((playerActor.HeroProfile != null && playerActor.HeroRuntime.UsesGun) ? (" · Đạn " + playerActor.HeroRuntime.Ammo + " / " + playerActor.HeroRuntime.MaxAmmo) : "");
				if (playerActor.HeroProfile != null)
				{
					GameObject[] alternateHands = playerActor.HeroProfile.alternateHands;
					if (((alternateHands != null && alternateHands.Length != 0) ? 1 : 0) > (false ? 1 : 0) || (bool)playerActor.HeroProfile.utilityHands)
					{
						obj3 = " · 1/2: vũ khí · 4: vũ khí phụ";
						goto IL_05eb;
					}
				}
				obj3 = "";
				goto IL_05eb;
			}
			text2 = (playerActor.Zombie ? (((playerActor.ZombieStage != null) ? "" : "Chuột trái: cào  ·  F: kỹ năng") + ((playerActor.Role == CFNanoRole.Terminator && mode.HeroReady && playerActor.InfectScore > 0) ? "\nE · ĐẠI KẺ HỦY DIỆT" : ((playerActor.Role == CFNanoRole.MasterTerminator && playerActor.ZombieStage == null) ? "\nGiữ / thả chuột phải: cầu lửa · R: gầm khống chế" : ""))) : "");
		}
		else
		{
			text2 = "E · HÓA THÂN ANH HÙNG";
		}
		goto IL_0684;
		IL_05eb:
		text2 = obj + obj2 + (string)obj3 + (((bool)playerActor.HeroRuntime && playerActor.HeroRuntime.Barrier > 0f) ? (" · Khiên " + Mathf.CeilToInt(playerActor.HeroRuntime.Barrier)) : "");
		goto IL_0684;
		IL_0684:
		text.text = (string)text2;
		if (Time.time > announceUntil)
		{
			announcement.text = "";
		}
		if ((bool)mark && Time.time > markUntil)
		{
			mark.gameObject.SetActive(value: false);
		}
		bool flag = playerActor.Shielded && playerActor.Role != CFNanoRole.Hero && playerActor.ZombieStage?.resource != "ArmoredTerminator";
		if (flag && !wasShielded)
		{
			shieldBegan = Time.time;
		}
		wasShielded = flag;
		float t = Mathf.PingPong(Time.time - shieldBegan, 0.6f) / 0.6f;
		for (int i = 0; i < shieldLayers.Length; i++)
		{
			shieldLayers[i].color = new Color(1f, 1f, 1f, flag ? (i switch
			{
				1 => Mathf.Lerp(0.8f, 0.1f, t), 
				0 => Mathf.Lerp(0.1f, 0.8f, t), 
				_ => 0.2f, 
			}) : 0f);
		}
		if (playerActor.Role == CFNanoRole.MasterTerminator && playerActor.FireballCharge > 0f)
		{
			Text text3 = tip;
			text3.text = text3.text + "\nTÍCH LỰC " + Mathf.RoundToInt(playerActor.FireballCharge * 100f) + "%";
		}
		if (playerActor.Role == CFNanoRole.Soldier && (bool)playerActor.Player)
		{
			WeaponIdentification id = playerActor.Player.GetComponent<WeaponController>().Id;
			if ((bool)id)
			{
				CFNanoGrenadeLauncher component2 = id.GetComponent<CFNanoGrenadeLauncher>();
				if ((bool)component2)
				{
					tip.text = "Chuột phải: phóng lựu · Còn " + component2.rounds + " quả\nTab: danh sách";
				}
			}
		}
		CFZombieStage zombieStage = playerActor.ZombieStage;
		if (zombieStage != null && zombieStage.resource.StartsWith("QueenTerminator") && playerActor.ZombieRuntime.AbsorbedCorpses < 5 && (bool)CFZombieCorpse.Nearest(playerActor))
		{
			tip.text = "E · HẤP THỤ XÁC (" + playerActor.ZombieRuntime.AbsorbedCorpses + "/5)";
		}
		CFZombieParasite component3 = playerActor.GetComponent<CFZombieParasite>();
		if ((bool)component3)
		{
			tip.text = "NHIỄM KÝ SINH · " + Mathf.CeilToInt(component3.Remaining) + "s · Đồng đội bắn để giải cứu";
		}
		UpdateSupplyRadar();
	}

	private void UpdateSupplyRadar()
	{
		KeyValuePair<CFNanoSupply, Image>[] array = supplies.ToArray();
		for (int i = 0; i < array.Length; i++)
		{
			KeyValuePair<CFNanoSupply, Image> keyValuePair = array[i];
			if (!keyValuePair.Key)
			{
				if ((bool)keyValuePair.Value)
				{
					UnityEngine.Object.Destroy(keyValuePair.Value.gameObject);
				}
				supplies.Remove(keyValuePair.Key);
			}
		}
		CFRadarHUD component = mode.Match.GetComponent<CFRadarHUD>();
		if (!component)
		{
			return;
		}
		foreach (CFNanoSupply supply in mode.Supplies)
		{
			if (!supply)
			{
				continue;
			}
			if (!supplies.TryGetValue(supply, out var value))
			{
				value = CFGameUI.Image("Nano supply radar", radarUI, Vector2.zero, new Vector2(10f, 10f), supply.Red ? Color.red : Color.yellow);
				if ((bool)mode.Native && mode.Native.radar.Length != 0)
				{
					value.sprite = mode.Native.radar[supply.Red ? 1u : 0u];
					value.color = Color.white;
					value.preserveAspect = true;
					value.rectTransform.sizeDelta = new Vector2(16f, 16f);
				}
				RectTransform rectTransform = value.rectTransform;
				Vector2 anchorMin = (value.rectTransform.anchorMax = new Vector2(0f, 1f));
				rectTransform.anchorMin = anchorMin;
				supplies[supply] = value;
			}
			value.rectTransform.anchoredPosition = new Vector2(84f, -86f) + Vector2.ClampMagnitude(component.Project(supply.transform.position), 62f);
		}
	}

	private void OnDestroy()
	{
		if ((bool)oldHealth)
		{
			oldHealth.gameObject.SetActive(value: true);
		}
		if ((bool)oldWeapon)
		{
			oldWeapon.gameObject.SetActive(value: true);
		}
	}
}
