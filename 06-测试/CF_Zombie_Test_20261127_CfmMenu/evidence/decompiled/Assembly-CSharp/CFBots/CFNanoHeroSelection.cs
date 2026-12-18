using System;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using cowsins;

namespace CFBots;

public class CFNanoHeroSelection : MonoBehaviour
{
	public CFNanoMode mode;

	private GameObject panel;

	private CFNanoActor owner;

	private Image[] photos;

	private Text[] names;

	private Button[] choices;

	private Text message;

	private Text pageText;

	private Button[] pageButtons;

	private int page;

	private float expiresAt;

	private float closedUntil;

	private bool windowGranted;

	private bool hadControl;

	private bool oldVisible;

	private CursorLockMode oldLock;

	private PlayerControl control;

	private bool restoreShooting;

	public const int SlotsPerPage = 9;

	public float SuppressInputUntil { get; private set; }

	public bool SuppressGameplay
	{
		get
		{
			if (!IsOpen)
			{
				return Time.unscaledTime < SuppressInputUntil;
			}
			return true;
		}
	}

	public bool WindowAvailable
	{
		get
		{
			if (NativeTiming && windowGranted)
			{
				return Time.unscaledTime < expiresAt;
			}
			return true;
		}
	}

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

	public float SecondsLeft
	{
		get
		{
			if (!IsOpen)
			{
				return 0f;
			}
			return Mathf.Max(0f, expiresAt - Time.unscaledTime);
		}
	}

	public int Page => page;

	public int PageCount => Mathf.Max(1, ((Heroes ? Heroes.Count : 0) + 9 - 1) / 9);

	public CFNanoHeroKind[] DisplayedHeroes
	{
		get
		{
			if (!Heroes)
			{
				return Array.Empty<CFNanoHeroKind>();
			}
			return (from x in Heroes.profiles.Skip(page * 9).Take(9)
				select x.kind).ToArray();
		}
	}

	private bool NativeTiming
	{
		get
		{
			if ((bool)mode)
			{
				return mode.config.nativeHeroSelectionTiming;
			}
			return false;
		}
	}

	public float SelectionDuration
	{
		get
		{
			if (!mode)
			{
				return 20f;
			}
			return mode.config.HeroSelectionDuration;
		}
	}

	private CFNanoHeroCatalog Heroes => CFNanoHeroCatalog.Load();

	private bool Eligible
	{
		get
		{
			if ((bool)owner)
			{
				return owner.CanChooseHero;
			}
			return false;
		}
	}

	public static string DisplayLabel(CFNanoHeroProfile hero)
	{
		if (hero != null)
		{
			if (hero.kind != CFNanoHeroKind.BlazeHeroNezha)
			{
				return hero.label;
			}
			return "Na Tra · Nezha";
		}
		return "";
	}

	private void Build()
	{
		Canvas canvas = CFGameUI.Canvas("CF original Hero selection", 180, new Vector2(1024f, 768f));
		canvas.transform.SetParent(base.transform, worldPositionStays: false);
		panel = canvas.gameObject;
		CFNanoOriginalHudArt cFNanoOriginalHudArt = CFNanoOriginalHudArt.Load();
		CFGameUI.Image("Hero_Select_Bg", panel.transform, new Vector2(0f, -26.5f), new Vector2(1024f, 329f), Color.white, cFNanoOriginalHudArt ? cFNanoOriginalHudArt.selectBackground : null).raycastTarget = true;
		message = CFGameUI.Text("Native selection message", panel.transform, "", new Vector2(-3.5f, 120f), new Vector2(500f, 26f), 14);
		photos = new Image[9];
		names = new Text[9];
		choices = new Button[9];
		float[] array = new float[9] { 38f, 144f, 250f, 356f, 463f, 567f, 673f, 779f, 885f };
		for (int i = 0; i < 9; i++)
		{
			int slot = i;
			Button button = CFGameUI.Button("Hero slot " + (i + 1), panel.transform, "", new Vector2(array[i] + 50.5f - 512f, -43f), new Vector2(101f, 204f), delegate
			{
				Confirm(page * 9 + slot);
			});
			choices[i] = button;
			button.GetComponent<Image>().color = new Color(0.04f, 0.05f, 0.06f, 0.5f);
			photos[i] = CFGameUI.Image("Native hero portrait", button.transform, Vector2.zero, new Vector2(101f, 204f), Color.white);
			photos[i].preserveAspect = true;
			CFGameUI.Image("Native name strip", button.transform, new Vector2(0f, -84f), new Vector2(101f, 35f), new Color(0f, 0f, 0f, 0.72f));
			names[i] = CFGameUI.Text("Hero name", button.transform, "", new Vector2(0f, -84f), new Vector2(99f, 35f), 11);
			Sprite sprite = (((bool)cFNanoOriginalHudArt && cFNanoOriginalHudArt.numberBadges.Length > i + 1) ? cFNanoOriginalHudArt.numberBadges[i + 1] : null);
			Image image = CFGameUI.Image("Selection key", button.transform, new Vector2(0f, 102f), new Vector2(24f, 24f), Color.white, sprite);
			if (!sprite)
			{
				CFGameUI.Text("Native key number", image.transform, (i + 1).ToString(), Vector2.zero, new Vector2(24f, 24f), 16);
			}
		}
		CFGameUI.Button("Na Tra shortcut", panel.transform, "NA TRA · NEZHA", new Vector2(365f, 120f), new Vector2(205f, 30f), delegate
		{
			ShowHero(CFNanoHeroKind.BlazeHeroNezha);
		});
		CFGameUI.Button("Previous Hero preset", panel.transform, "‹", new Vector2(-420f, -166f), new Vector2(55f, 28f), delegate
		{
			ChangePage(-1);
		});
		CFGameUI.Button("Next Hero preset", panel.transform, "›", new Vector2(420f, -166f), new Vector2(55f, 28f), delegate
		{
			ChangePage(1);
		});
		pageText = CFGameUI.Text("Hero preset page", panel.transform, "", new Vector2(0f, -166f), new Vector2(710f, 28f), 13);
		CFGameUI.Image("Hero pages backing", panel.transform, new Vector2(0f, -207f), new Vector2(950f, 48f), new Color(0.025f, 0.035f, 0.045f, 0.92f));
		pageButtons = new Button[PageCount];
		for (int num = 0; num < PageCount; num++)
		{
			int targetPage = num;
			pageButtons[num] = CFGameUI.Button("Hero page " + (num + 1), panel.transform, "", new Vector2(((float)num - (float)(PageCount - 1) * 0.5f) * 305f, -207f), new Vector2(292f, 34f), delegate
			{
				SetPage(targetPage);
			});
			pageButtons[num].GetComponentInChildren<Text>().fontSize = 14;
		}
		panel.SetActive(value: false);
	}

	private void Fill()
	{
		CFNanoOriginalHudArt cFNanoOriginalHudArt = CFNanoOriginalHudArt.Load();
		for (int i = 0; i < 9; i++)
		{
			int num = page * 9 + i;
			bool flag = num < Heroes.Count;
			choices[i].gameObject.SetActive(flag);
			if (flag)
			{
				CFNanoHeroProfile cFNanoHeroProfile = Heroes.Get(num);
				CFNanoOriginalHudArt.Entry entry = (cFNanoOriginalHudArt ? cFNanoOriginalHudArt.Hero(cFNanoHeroProfile.kind) : null);
				photos[i].sprite = entry?.selectionCard ?? entry?.portrait;
				photos[i].color = (photos[i].sprite ? Color.white : Color.clear);
				names[i].text = DisplayLabel(cFNanoHeroProfile);
			}
		}
		for (int j = 0; j < pageButtons.Length; j++)
		{
			int num2 = j * 9;
			int num3 = Mathf.Min(num2 + 9, Heroes.Count);
			bool flag2 = Heroes.profiles.Skip(num2).Take(9).Any((CFNanoHeroProfile h) => h.kind == CFNanoHeroKind.BlazeHeroNezha);
			pageButtons[j].GetComponentInChildren<Text>().text = "TRANG " + (j + 1) + " · " + (num2 + 1) + "–" + num3 + (flag2 ? " · NA TRA" : "");
			pageButtons[j].GetComponent<Image>().color = ((j == page) ? new Color(0.16f, 0.47f, 0.52f) : new Color(0.11f, 0.22f, 0.28f));
		}
		pageText.text = page + 1 + " / " + (Heroes.Count + 8) / 9 + " · 1–9: Chọn · ←/→: Trang · E: Làm mới · Esc: Đóng";
	}

	public bool Open(CFNanoActor actor)
	{
		if (!actor || !actor.IsPlayer || !actor.CanChooseHero || Time.unscaledTime < closedUntil || PauseMenu.isPaused)
		{
			return false;
		}
		owner = actor;
		if (IsOpen)
		{
			RefreshWindow();
			Fill();
			return true;
		}
		if (NativeTiming && windowGranted && Time.unscaledTime >= expiresAt)
		{
			return false;
		}
		mode.CloseWeaponMenus();
		if (!panel)
		{
			Build();
		}
		page = Mathf.Clamp((mode.config.heroChoice >= 0) ? (mode.config.heroChoice / 9) : 0, 0, (Heroes.Count - 1) / 9);
		Fill();
		control = owner.Player.GetComponent<PlayerControl>();
		hadControl = (bool)control && control.IsControllable;
		oldLock = Cursor.lockState;
		oldVisible = Cursor.visible;
		control?.LoseControl();
		InputManager inputManager = owner.Player.GetComponent<PlayerDependencies>().InputManager;
		inputManager.Shooting = false;
		inputManager.Aiming = false;
		Cursor.lockState = CursorLockMode.None;
		Cursor.visible = true;
		if (!NativeTiming || !windowGranted)
		{
			expiresAt = Time.unscaledTime + SelectionDuration;
			windowGranted = true;
		}
		panel.SetActive(value: true);
		return true;
	}

	public void GrantWindow(CFNanoActor actor)
	{
		if ((bool)actor && actor.IsPlayer && actor.Alive && actor.Role == CFNanoRole.Soldier)
		{
			owner = actor;
			windowGranted = true;
			expiresAt = Time.unscaledTime + SelectionDuration;
			Open(actor);
		}
	}

	public void ResetForRound()
	{
		Close();
		windowGranted = false;
		float num = (SuppressInputUntil = 0f);
		expiresAt = (closedUntil = num);
		restoreShooting = false;
		owner = null;
	}

	public void RefreshWindow()
	{
		if (!NativeTiming)
		{
			expiresAt = Time.unscaledTime + SelectionDuration;
		}
	}

	public void SetPage(int value)
	{
		if (IsOpen)
		{
			page = Mathf.Clamp(value, 0, PageCount - 1);
			RefreshWindow();
			Fill();
		}
	}

	public void ShowHero(CFNanoHeroKind kind)
	{
		if ((bool)Heroes)
		{
			int num = Array.FindIndex(Heroes.profiles, (CFNanoHeroProfile h) => h.kind == kind);
			if (num >= 0)
			{
				SetPage(num / 9);
			}
		}
	}

	public void ChangePage(int delta)
	{
		SetPage((page + delta + PageCount) % PageCount);
	}

	public bool Confirm(int index)
	{
		if (!IsOpen || !Eligible || index < 0 || index >= Heroes.Count)
		{
			return false;
		}
		CFNanoActor cFNanoActor = owner;
		Close();
		return cFNanoActor.ChooseHero(index);
	}

	public void Close()
	{
		if (IsOpen)
		{
			panel.SetActive(value: false);
			closedUntil = Time.unscaledTime + 0.5f;
			SuppressInputUntil = closedUntil;
			restoreShooting = true;
			Cursor.lockState = ((!PauseMenu.isPaused) ? oldLock : CursorLockMode.None);
			Cursor.visible = PauseMenu.isPaused || oldVisible;
			if (hadControl && (bool)control && (bool)owner && owner.Alive && !PauseMenu.isPaused)
			{
				control.CheckIfCanGrantControl();
				control.LoseShootingControl();
			}
			hadControl = false;
		}
	}

	private void Update()
	{
		if (!IsOpen)
		{
			if (restoreShooting && Time.unscaledTime >= SuppressInputUntil)
			{
				restoreShooting = false;
				if ((bool)owner && owner.Alive && (bool)control && control.IsControllable && !owner.WeaponsLocked && !PauseMenu.isPaused && !mode.Match.MenuOpen)
				{
					control.CheckIfCanGrantControl();
				}
			}
			return;
		}
		if (!Eligible || PauseMenu.isPaused || Time.unscaledTime >= expiresAt)
		{
			Close();
			return;
		}
		message.text = "CHỌN ANH HÙNG · " + Mathf.CeilToInt(SecondsLeft) + " GIÂY";
		Keyboard current = Keyboard.current;
		if (current == null)
		{
			return;
		}
		if (current.escapeKey.wasPressedThisFrame)
		{
			Close();
			return;
		}
		if (current.eKey.wasPressedThisFrame)
		{
			RefreshWindow();
			Fill();
		}
		float num = Mouse.current?.scroll.ReadValue().y ?? 0f;
		if (num != 0f)
		{
			ChangePage((num < 0f) ? 1 : (-1));
		}
		if (current.leftArrowKey.wasPressedThisFrame)
		{
			ChangePage(-1);
		}
		if (current.rightArrowKey.wasPressedThisFrame)
		{
			ChangePage(1);
		}
		for (int i = 0; i < 9; i++)
		{
			if (current[(Key)(41 + i)].wasPressedThisFrame)
			{
				Confirm(page * 9 + i);
				break;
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
