using System;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using cowsins;

namespace CFBots;

public sealed class CFZombieSelection : MonoBehaviour
{
	public CFNanoMode mode;

	private GameObject panel;

	private GameObject badge;

	private Button exitTest;

	private bool masterGranted;

	private int[] available;

	private int page;

	private Text title;

	private Button evolve;

	private Button variant;

	private Button[] buttons;

	private bool hadControl;

	private CFNanoActor protectedActor;

	private float oldInvulnerability;

	private float suppressUntil;

	private Button thirdPersonButton;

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

	public bool TestMode { get; private set; }

	public bool MasterMode { get; private set; }

	public CFZombieThirdPerson ThirdPerson { get; private set; }

	private void Build()
	{
		Canvas canvas = CFGameUI.Canvas("Zombie class test tool", 240, new Vector2(1280f, 720f));
		canvas.transform.SetParent(base.transform, worldPositionStays: false);
		canvas.GetComponent<CanvasScaler>().screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
		Canvas canvas2 = CFGameUI.Canvas("Zombie practice indicator", 240, new Vector2(1280f, 720f));
		canvas2.transform.SetParent(base.transform, worldPositionStays: false);
		badge = CFGameUI.Button("Zombie practice button", canvas2.transform, "THỬ ZOMBIE · F5", Vector2.zero, new Vector2(390f, 25f), delegate
		{
			Open();
		}).gameObject;
		RectTransform component = badge.GetComponent<RectTransform>();
		Vector2 anchorMin = (component.anchorMax = new Vector2(0.5f, 1f));
		component.anchorMin = anchorMin;
		component.anchoredPosition = new Vector2(0f, -82f);
		badge.GetComponentInChildren<Text>().fontSize = 13;
		panel = CFGameUI.Rect("Class picker", canvas.transform, Vector2.zero, new Vector2(850f, 600f)).gameObject;
		CFGameUI.Image("Panel", panel.transform, Vector2.zero, new Vector2(850f, 600f), new Color(0.035f, 0.06f, 0.08f, 0.97f));
		title = CFGameUI.Text("Title", panel.transform, "", new Vector2(0f, 264f), new Vector2(800f, 30f), 22);
		buttons = new Button[12];
		for (int num = 0; num < 12; num++)
		{
			int index = num;
			buttons[num] = CFGameUI.Button("Class " + num, panel.transform, "", new Vector2(-210 + 420 * (num % 2), 170 - 56 * (num / 2)), new Vector2(400f, 48f), delegate
			{
				Choose(index);
			});
		}
		evolve = CFGameUI.Button("Evolve test class", panel.transform, "TIẾN HÓA CẤP TIẾP", new Vector2(-150f, -173f), new Vector2(280f, 34f), delegate
		{
			mode.PlayerActor.ZombieRuntime.Evolve();
			Refresh();
		});
		variant = CFGameUI.Button("Next native variant", panel.transform, "BIẾN THỂ KẾ TIẾP", new Vector2(150f, -173f), new Vector2(280f, 34f), delegate
		{
			CFNanoActor a = mode.PlayerActor;
			CFZombieStage[] array = (from t in CFZombieCatalog.Load().stages
				where CFZombieCatalog.Load().IsSelectable(t.nanoType) && t.resource == a.ZombieStage.resource && t.nanoType != 90 && t.skillId != 127 && t.skillId != 128
				orderby t.nanoType
				select t).ToArray();
			int num2 = Array.FindIndex(array, (CFZombieStage t) => t.nanoType == a.NanoType);
			a.ZombieRuntime.SelectForTest(array[(num2 + 1) % array.Length].nanoType);
			Refresh();
		});
		CFGameUI.Button("Previous", panel.transform, "←", new Vector2(-300f, -225f), new Vector2(80f, 38f), delegate
		{
			page = Mathf.Max(0, page - 1);
			Refresh();
		});
		CFGameUI.Button("Next", panel.transform, "→", new Vector2(300f, -225f), new Vector2(80f, 38f), delegate
		{
			page++;
			Refresh();
		});
		CFGameUI.Button("Close", panel.transform, "ĐÓNG · F5 / B", new Vector2(0f, -225f), new Vector2(240f, 38f), Close);
		exitTest = CFGameUI.Button("Exit zombie practice", panel.transform, "THOÁT TEST / CHƠI LẠI", new Vector2(0f, -273f), new Vector2(300f, 34f), delegate
		{
			EndPractice(restart: true);
		});
		CFGameUI.Text("Zombie practice instructions", panel.transform, "F5 hoặc Shift+B: thử class · Đóng bảng để cào, dùng skill.\nKhi test: giữ đồng hồ và điều kiện thắng; bot vẫn theo tùy chỉnh F7.", new Vector2(0f, 224f), new Vector2(790f, 36f), 14);
		BuildThirdPerson();
		panel.SetActive(value: false);
	}

	private void Refresh()
	{
		RefreshThirdPerson();
		variant.interactable = mode.PlayerActor.ZombieStage != null;
		exitTest.gameObject.SetActive(TestMode);
		evolve.gameObject.SetActive(TestMode);
		variant.gameObject.SetActive(TestMode);
		evolve.interactable = mode.PlayerActor.ZombieStage?.CanEvolve ?? false;
		CFZombieCatalog cFZombieCatalog = CFZombieCatalog.Load();
		available = (TestMode ? cFZombieCatalog.SelectableChoices : ((MasterMode || mode.PlayerActor.Role == CFNanoRole.MasterTerminator) ? cFZombieCatalog.MasterChoices : ((mode.PlayerActor.Role == CFNanoRole.Terminator) ? cFZombieCatalog.InitialTerminatorChoices : cFZombieCatalog.NormalChoices)));
		page = Mathf.Clamp(page, 0, (available.Length - 1) / 12);
		title.text = (TestMode ? "THỬ CLASS · ĐỔI NGAY" : (MasterMode ? "CHỌN ĐẠI KẺ HỦY DIỆT" : "CHỌN CLASS CHO LẦN HỒI SINH")) + " · " + (page + 1) + " / " + (available.Length + 11) / 12;
		for (int i = 0; i < 12; i++)
		{
			int num = page * 12 + i;
			buttons[i].gameObject.SetActive(num < available.Length);
			if (num < available.Length)
			{
				CFZombieStage cFZombieStage = cFZombieCatalog.Get(available[num]);
				buttons[i].GetComponentInChildren<Text>().text = cFZombieStage.label + " · #" + cFZombieStage.nanoType;
			}
		}
	}

	private void Choose(int index)
	{
		int num = available[page * 12 + index];
		if (TestMode)
		{
			SelectTestClass(num);
			return;
		}
		CFNanoActor playerActor = mode.PlayerActor;
		if (!playerActor.Zombie)
		{
			return;
		}
		CFZombieRuntime zombieRuntime = playerActor.ZombieRuntime;
		if (!zombieRuntime)
		{
			return;
		}
		if (TestMode)
		{
			zombieRuntime.SelectForTest(num);
		}
		else if (MasterMode)
		{
			if (masterGranted)
			{
				playerActor.Transform(CFNanoRole.MasterTerminator, 0, -1, num);
			}
			else
			{
				playerActor.BecomeMaster(num);
			}
		}
		else
		{
			zombieRuntime.Queue(num);
			mode.Notify("ĐÃ CHỌN " + CFZombieCatalog.Load().Get(num).label + " · ÁP DỤNG KHI HỒI SINH", 3f);
		}
		Close();
	}

	public void OpenMasterChoice(bool grantedByBox = false)
	{
		Open(test: false, master: true);
		masterGranted = grantedByBox;
	}

	public bool SelectTestClass(int type)
	{
		if ((bool)mode && !PauseMenu.isPaused)
		{
			CFZombieCatalog cFZombieCatalog = CFZombieCatalog.Load();
			if ((object)cFZombieCatalog != null && cFZombieCatalog.IsSelectable(type))
			{
				EnterPractice();
				CFNanoActor playerActor = mode.PlayerActor;
				if (!playerActor.Alive || !playerActor.Zombie)
				{
					playerActor.Transform(CFNanoRole.NanoGhost, 0, -1, type);
				}
				bool result = playerActor.ZombieRuntime.SelectForTest(type);
				Close();
				playerActor.Player.GetComponent<PlayerControl>().GrantControl();
				playerActor.Player.GetComponent<PlayerControl>().LoseShootingControl();
				return result;
			}
		}
		return false;
	}

	private void EnterPractice()
	{
		mode.GetComponent<CFNanoHeroTester>()?.ResetForRound();
		TestModeActive = true;
		if (mode.Phase == CFNanoPhase.Resolution || mode.Phase == CFNanoPhase.Finished)
		{
			bool freezeMovement = mode.Match.FreezeMovement;
			bool disableShooting = mode.Match.DisableShooting;
			mode.RestartMatch();
			mode.Match.SetFreezeMovement(freezeMovement);
			mode.Match.SetDisableShooting(disableShooting);
			TestModeActive = true;
		}
		if (mode.Phase == CFNanoPhase.Countdown)
		{
			mode.Outbreak();
		}
	}

	public void EndPractice(bool restart = false)
	{
		Close();
		TestModeActive = false;
		if ((bool)ThirdPerson)
		{
			ThirdPerson.SetActive(value: false);
		}
		if (restart && (bool)mode)
		{
			mode.RestartMatch();
		}
	}

	public void ResetForRound()
	{
		EndPractice();
		suppressUntil = 0f;
	}

	public void Open(bool test = true, bool master = false)
	{
		if (!mode || !mode.PlayerActor || PauseMenu.isPaused)
		{
			return;
		}
		if (test)
		{
			EnterPractice();
		}
		else if (!mode.PlayerActor.Zombie || !mode.PlayerActor.Alive)
		{
			return;
		}
		mode.CloseWeaponMenus();
		TestMode = test;
		MasterMode = master;
		masterGranted = false;
		page = 0;
		if ((bool)mode && (bool)mode.PlayerActor)
		{
			if (!panel)
			{
				Build();
			}
			hadControl = mode.PlayerActor.Player.GetComponent<PlayerControl>().CameraControllable;
			mode.PlayerActor.Player.GetComponent<PlayerControl>().LoseControl();
			protectedActor = mode.PlayerActor;
			oldInvulnerability = protectedActor.InvulnerableUntil;
			protectedActor.InvulnerableUntil = float.PositiveInfinity;
			Cursor.lockState = CursorLockMode.None;
			Cursor.visible = true;
			panel.SetActive(value: true);
			Refresh();
		}
	}

	public void Close()
	{
		if (!IsOpen)
		{
			return;
		}
		masterGranted = false;
		if ((bool)protectedActor)
		{
			protectedActor.InvulnerableUntil = oldInvulnerability;
		}
		protectedActor = null;
		if ((bool)panel)
		{
			panel.SetActive(value: false);
		}
		suppressUntil = Time.unscaledTime + 0.15f;
		if (hadControl && (bool)mode && (bool)mode.PlayerActor && mode.PlayerActor.Alive)
		{
			PlayerControl component = mode.PlayerActor.Player.GetComponent<PlayerControl>();
			component.CheckIfCanGrantControl();
			if (mode.PlayerActor.WeaponsLocked)
			{
				component.LoseShootingControl();
			}
		}
		Cursor.lockState = CursorLockMode.Locked;
		Cursor.visible = false;
	}

	private void Update()
	{
		if (!mode)
		{
			mode = GetComponent<CFNanoMode>();
		}
		if (!mode)
		{
			return;
		}
		CFNanoActor playerActor = mode.PlayerActor;
		if ((bool)panel && panel.activeSelf && (!playerActor || !playerActor.Alive || (!playerActor.Zombie && !TestMode)))
		{
			Close();
			return;
		}
		if (!panel)
		{
			Build();
		}
		if ((bool)badge)
		{
			badge.SetActive(value: false);
			badge.GetComponentInChildren<Text>().text = (TestModeActive ? "THỬ ZOMBIE · F5 · GIỮ THỜI GIAN HIỆP" : "THỬ ZOMBIE · F5");
		}
		if (IsOpen && PauseMenu.isPaused)
		{
			Close();
		}
		if (Time.unscaledTime < suppressUntil || PauseMenu.isPaused)
		{
			return;
		}
		Keyboard current = Keyboard.current;
		if (current != null && current.f4Key.wasPressedThisFrame && TestModeActive)
		{
			ToggleThirdPerson();
		}
		else if (current != null && current.f5Key.wasPressedThisFrame)
		{
			if (IsOpen)
			{
				Close();
			}
			else
			{
				Open();
			}
		}
		else if (current != null && current.bKey.wasPressedThisFrame && (bool)playerActor && (playerActor.Zombie || current.leftShiftKey.isPressed || current.rightShiftKey.isPressed))
		{
			if (SuppressGameplay)
			{
				Close();
			}
			else
			{
				Open(current.leftShiftKey.isPressed || current.rightShiftKey.isPressed);
			}
		}
	}

	private void OnDisable()
	{
		if ((bool)ThirdPerson)
		{
			ThirdPerson.SetActive(value: false);
		}
		if ((bool)panel && panel.activeSelf)
		{
			Close();
		}
	}

	private void BuildThirdPerson()
	{
		ThirdPerson = GetComponent<CFZombieThirdPerson>() ?? base.gameObject.AddComponent<CFZombieThirdPerson>();
		ThirdPerson.tool = this;
		thirdPersonButton = CFGameUI.Button("Zombie test camera", panel.transform, "VIEW: 1P · F4", new Vector2(290f, -273f), new Vector2(220f, 34f), ToggleThirdPerson);
	}

	public void ToggleThirdPerson()
	{
		if (TestModeActive)
		{
			if (!ThirdPerson)
			{
				BuildThirdPerson();
			}
			ThirdPerson.SetActive(!ThirdPerson.Active);
			RefreshThirdPerson();
		}
	}

	private void RefreshThirdPerson()
	{
		if ((bool)thirdPersonButton)
		{
			thirdPersonButton.gameObject.SetActive(TestModeActive);
			thirdPersonButton.interactable = (bool)mode && (bool)mode.PlayerActor && mode.PlayerActor.Alive && mode.PlayerActor.Zombie;
			thirdPersonButton.GetComponentInChildren<Text>().text = (((bool)ThirdPerson && ThirdPerson.Active) ? "VIEW: 3P · F4" : "VIEW: 1P · F4");
		}
	}
}
