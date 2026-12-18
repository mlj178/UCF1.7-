using System.Linq;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using cowsins;

namespace CFBots;

[DefaultExecutionOrder(1460)]
public sealed class CFNanoHeroTester : MonoBehaviour
{
	public CFNanoMode mode;

	private GameObject panel;

	private GameObject badge;

	private Text status;

	private Button[] cards;

	private Button finalNezha;

	private PlayerControl control;

	private CFNanoActor protectedActor;

	private bool hadControl;

	private bool oldVisible;

	private CursorLockMode oldLock;

	private float oldInvulnerability;

	private float suppressUntil;

	public bool IsOpen
	{
		get
		{
			if ((bool)panel)
			{
				return panel.activeSelf;
			}
			return false;
		}
	}

	public bool TestModeActive { get; private set; }

	public bool SuppressGameplay
	{
		get
		{
			if (!IsOpen)
			{
				return Time.unscaledTime < suppressUntil;
			}
			return true;
		}
	}

	public int HeroCount => CFNanoHeroCatalog.Load()?.Count ?? 0;

	private void Start()
	{
		if (!mode)
		{
			mode = GetComponent<CFNanoMode>();
		}
	}

	private void Build()
	{
		Canvas canvas = CFGameUI.Canvas("CF Hero practice tool", 240, new Vector2(1280f, 720f));
		canvas.transform.SetParent(base.transform, worldPositionStays: false);
		canvas.GetComponent<CanvasScaler>().screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
		Canvas canvas2 = CFGameUI.Canvas("Hero practice indicator", 240, new Vector2(800f, 600f));
		canvas2.transform.SetParent(base.transform, worldPositionStays: false);
		canvas2.GetComponent<CanvasScaler>().uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
		badge = CFGameUI.Button("Hero practice active", canvas2.transform, "THỬ HERO · F8 · GIỮ THỜI GIAN HIỆP", Vector2.zero, new Vector2(350f, 24f), delegate
		{
			SetOpen(open: true);
		}).gameObject;
		RectTransform component = badge.GetComponent<RectTransform>();
		Vector2 anchorMin = (component.anchorMax = new Vector2(0.5f, 1f));
		component.anchorMin = anchorMin;
		component.anchoredPosition = new Vector2(0f, -54f);
		badge.GetComponentInChildren<Text>().fontSize = 12;
		badge.SetActive(value: false);
		panel = CFGameUI.Image("Hero practice modal", canvas.transform, Vector2.zero, new Vector2(4000f, 2400f), new Color(0f, 0f, 0f, 0.78f)).gameObject;
		panel.GetComponent<Image>().raycastTarget = true;
		Transform transform = CFGameUI.Image("Hero practice panel", panel.transform, Vector2.zero, new Vector2(1100f, 660f), CFGameUI.Panel).transform;
		CFGameUI.Text("Hero practice title", transform, "THỬ HERO TRONG TRẬN · F8", new Vector2(0f, 298f), new Vector2(1020f, 42f), 25);
		CFGameUI.Text("Hero practice instructions", transform, "Chọn để đổi ngay. Không cần điều kiện hóa Hero, không giới hạn thời gian chọn.\nSau khi đổi: giữ đồng hồ hiệp và điều kiện thắng để bạn thử; bot vẫn theo tùy chỉnh F7.", new Vector2(0f, 253f), new Vector2(1030f, 48f), 15);
		CFNanoHeroCatalog cFNanoHeroCatalog = CFNanoHeroCatalog.Load();
		CFNanoOriginalHudArt cFNanoOriginalHudArt = CFNanoOriginalHudArt.Load();
		cards = new Button[cFNanoHeroCatalog.Count];
		for (int num = 0; num < cFNanoHeroCatalog.Count; num++)
		{
			int index = num;
			CFNanoHeroProfile cFNanoHeroProfile = cFNanoHeroCatalog.Get(num);
			Button button = CFGameUI.Button("Practice Hero " + num, transform, "", new Vector2((num % 7 - 3) * 148, 155 - num / 7 * 137), new Vector2(140f, 127f), delegate
			{
				SwapHero(index);
			});
			cards[num] = button;
			CFGameUI.Image("Own Hero portrait", button.transform, new Vector2(-34f, 4f), new Vector2(62f, 92f), Color.white, cFNanoOriginalHudArt?.Hero(cFNanoHeroProfile.kind)?.portrait).preserveAspect = true;
			CFGameUI.Text("Own Hero label", button.transform, CFNanoHeroSelection.DisplayLabel(cFNanoHeroProfile), new Vector2(36f, 0f), new Vector2(65f, 110f), 12);
		}
		status = CFGameUI.Text("Hero practice status", transform, "", new Vector2(-145f, -201f), new Vector2(730f, 28f), 15);
		finalNezha = CFGameUI.Button("Test final Nezha Combustion", transform, "NA TRA · THỬ F CUỐI", new Vector2(400f, -201f), new Vector2(230f, 28f), delegate
		{
			if (SwapHero(17))
			{
				mode.PlayerActor.HeroRuntime.TryFinalNezhaCombustion();
			}
		});
		finalNezha.GetComponentInChildren<Text>().fontSize = 13;
		Button(transform, "Refresh practice Hero", "LÀM MỚI HERO", -360f, delegate
		{
			CFNanoActor playerActor = mode.PlayerActor;
			if (playerActor?.HeroProfile != null)
			{
				SwapHero(playerActor.HeroIndex);
			}
		});
		Button(transform, "Practice human", "VỀ CHIẾN BINH", -120f, delegate
		{
			EnterPractice();
			CFNanoActor playerActor = mode.PlayerActor;
			playerActor.Soldier();
			Close();
			playerActor.Player.GetComponent<PlayerControl>().GrantControl();
		});
		Button(transform, "Exit Hero practice", "THOÁT TEST / CHƠI LẠI", 120f, delegate
		{
			Close();
			TestModeActive = false;
			mode.RestartMatch();
		});
		Button(transform, "Close Hero practice", "ĐÓNG / F8", 360f, Close);
		CFGameUI.Text("Hero practice footer", transform, "Đóng F8 để di chuyển và dùng skill. F6: origin/FOV · F7: bot · Làm mới Hero: hồi HP, đạn và kỹ năng.", new Vector2(0f, -295f), new Vector2(1050f, 40f), 14);
		panel.SetActive(value: false);
	}

	private void Button(Transform body, string name, string label, float x, UnityAction action)
	{
		CFGameUI.Button(name, body, label, new Vector2(x, -246f), new Vector2(230f, 39f), action).GetComponentInChildren<Text>().fontSize = 14;
	}

	public bool SetOpen(bool open)
	{
		if (open == IsOpen)
		{
			return true;
		}
		if (open)
		{
			if (!mode || !mode.PlayerActor || PauseMenu.isPaused)
			{
				return false;
			}
			if (!mode.HeroAssetsReady)
			{
				mode.Notify("Đang nạp tài nguyên Hero, hãy thử F8 sau giây lát.");
				return false;
			}
			mode.CloseWeaponMenus();
			if (!panel)
			{
				Build();
			}
			CFNanoActor playerActor = mode.PlayerActor;
			control = playerActor.Player.GetComponent<PlayerControl>();
			hadControl = control.IsControllable;
			oldLock = Cursor.lockState;
			oldVisible = Cursor.visible;
			control.LoseControl();
			InputManager inputManager = playerActor.Player.GetComponent<PlayerDependencies>().InputManager;
			inputManager.Shooting = (inputManager.Aiming = (inputManager.Reloading = false));
			protectedActor = playerActor;
			oldInvulnerability = playerActor.InvulnerableUntil;
			playerActor.InvulnerableUntil = float.PositiveInfinity;
			Cursor.lockState = CursorLockMode.None;
			Cursor.visible = true;
			panel.SetActive(value: true);
			Refresh();
		}
		else
		{
			panel.SetActive(value: false);
			if ((bool)protectedActor)
			{
				protectedActor.InvulnerableUntil = oldInvulnerability;
			}
			protectedActor = null;
			suppressUntil = Time.unscaledTime + 0.3f;
			if (hadControl && (bool)control && (bool)mode.PlayerActor && mode.PlayerActor.Alive && !PauseMenu.isPaused)
			{
				control.CheckIfCanGrantControl();
				if (mode.PlayerActor.WeaponsLocked)
				{
					control.LoseShootingControl();
				}
			}
			Cursor.lockState = ((!PauseMenu.isPaused) ? oldLock : CursorLockMode.None);
			Cursor.visible = PauseMenu.isPaused || oldVisible;
			hadControl = false;
		}
		return true;
	}

	public void Close()
	{
		SetOpen(open: false);
	}

	private void EnterPractice()
	{
		Close();
		mode.GetComponent<CFZombieSelection>()?.EndPractice();
		bool freezeMovement = mode.Match.FreezeMovement;
		bool disableShooting = mode.Match.DisableShooting;
		if (mode.Phase == CFNanoPhase.Resolution || mode.Phase == CFNanoPhase.Finished)
		{
			mode.RestartMatch();
			mode.Match.SetFreezeMovement(freezeMovement);
			mode.Match.SetDisableShooting(disableShooting);
		}
		TestModeActive = true;
		if (mode.Phase == CFNanoPhase.Countdown)
		{
			mode.Outbreak();
		}
	}

	public bool SwapHero(int index)
	{
		if (!mode || !mode.HeroAssetsReady || index < 0 || index >= HeroCount || PauseMenu.isPaused)
		{
			return false;
		}
		EnterPractice();
		if (!mode.Fighting)
		{
			return false;
		}
		CFNanoActor playerActor = mode.PlayerActor;
		if (!playerActor.Alive || playerActor.Player.IsDead)
		{
			playerActor.Soldier();
			playerActor.Player.Respawn(playerActor.transform.position);
		}
		RecoverTestPosition(playerActor);
		playerActor.Transform(CFNanoRole.Hero, 0, index);
		playerActor.SkillReadyAt = 0f;
		playerActor.Player.GetComponent<PlayerControl>().GrantControl();
		playerActor.Player.GetComponent<PlayerControl>().LoseShootingControl();
		mode.Notify("THỬ HERO · " + CFNanoHeroSelection.DisplayLabel(playerActor.HeroProfile) + " · F8 đổi nhân vật");
		Refresh();
		if (playerActor.Role == CFNanoRole.Hero)
		{
			return playerActor.HeroIndex == index;
		}
		return false;
	}

	private void RecoverTestPosition(CFNanoActor player)
	{
		if (Floor(player.transform.position))
		{
			return;
		}
		foreach (Vector3 item in mode.Match.grSpawns.Concat(mode.Match.blSpawns).Concat(mode.Match.patrolPoints))
		{
			if (Floor(item + Vector3.up))
			{
				player.Teleport(item);
				Rigidbody component = player.GetComponent<Rigidbody>();
				if ((bool)component)
				{
					component.linearVelocity = Vector3.zero;
				}
				break;
			}
		}
		static bool Floor(Vector3 point)
		{
			return Physics.Raycast(point + Vector3.up * 0.25f, Vector3.down, 12f, CFNanoBrain.WorldMask, QueryTriggerInteraction.Ignore);
		}
	}

	private void Refresh()
	{
		if ((bool)status && (bool)mode.PlayerActor)
		{
			CFNanoActor playerActor = mode.PlayerActor;
			if ((bool)finalNezha)
			{
				Button button = finalNezha;
				CFNanoHeroProfile heroProfile = playerActor.HeroProfile;
				button.interactable = heroProfile != null && heroProfile.kind == CFNanoHeroKind.BlazeHeroNezha;
			}
			status.text = ((playerActor.HeroProfile != null) ? ("Đang cầm: " + CFNanoHeroSelection.DisplayLabel(playerActor.HeroProfile)) : ("Hiện tại: " + (playerActor.Zombie ? "Zombie" : "Chiến binh"))) + (TestModeActive ? " · Hiệp đang được giữ để test" : " · Chọn một Hero để bắt đầu test");
			for (int i = 0; i < cards.Length; i++)
			{
				cards[i].GetComponent<Image>().color = ((playerActor.Role == CFNanoRole.Hero && playerActor.HeroIndex == i) ? new Color(0.18f, 0.52f, 0.5f) : new Color(0.11f, 0.22f, 0.28f));
			}
		}
	}

	public void ResetForRound()
	{
		Close();
		TestModeActive = false;
		suppressUntil = 0f;
		if ((bool)badge)
		{
			badge.SetActive(value: false);
		}
	}

	private void Update()
	{
		if ((bool)mode && (bool)mode.PlayerActor)
		{
			if (Keyboard.current != null && Keyboard.current.f8Key.wasPressedThisFrame && !PauseMenu.isPaused)
			{
				SetOpen(!IsOpen);
			}
			if (IsOpen && PauseMenu.isPaused)
			{
				Close();
			}
			if ((bool)badge)
			{
				badge.SetActive(TestModeActive && !IsOpen && !PauseMenu.isPaused && !mode.Match.MenuOpen && !CFViewmodelTuner.IsAnyOpen);
			}
			if (IsOpen)
			{
				Refresh();
			}
		}
	}

	private void OnDisable()
	{
		Close();
	}

	private void OnDestroy()
	{
		Close();
	}
}
