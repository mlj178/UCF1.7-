using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace CFBots;

public sealed class CFCfmMenu : MonoBehaviour
{
	private InputField firstBots;

	private InputField secondBots;

	private Text roomSummary;

	private int fixedBindings;

	private bool selectingLanguage;

	private readonly List<Action> bindings = new List<Action>();

	private GameObject modal;

	private Transform legacy;

	private Button startButton;

	private Button teamGR;

	private Button teamBL;

	private Image radioGR;

	private Image radioBL;

	private Text modeTitle;

	private Text mapTitle;

	private Text dockMode;

	private Text characterTitle;

	private Text details;

	private Text startText;

	private string previewKey;

	private int panelMode;

	public CFMainMenu Menu { get; private set; }

	public Canvas Canvas { get; private set; }

	public CFCfmCharacterPreview Preview { get; private set; }

	public void ClosePanel()
	{
		if ((bool)modal)
		{
			UnityEngine.Object.Destroy(modal);
		}
		modal = null;
		panelMode = 0;
		if (fixedBindings > 0 && bindings.Count > fixedBindings)
		{
			bindings.RemoveRange(fixedBindings, bindings.Count - fixedBindings);
		}
	}

	private Transform Panel(string title, Vector2 size)
	{
		if (fixedBindings == 0)
		{
			fixedBindings = bindings.Count;
		}
		ClosePanel();
		Image image = Box("CFM Modal " + title, Canvas.transform, "", Vector2.zero, new Vector2(3200f, 2000f), new Color(0f, 0f, 0f, 0.68f));
		image.raycastTarget = true;
		modal = image.gameObject;
		Image image2 = Art(title, image.transform, "Dialog", Vector2.zero, size);
		image2.raycastTarget = true;
		Label(image2.transform, title, new Vector2(0f, size.y / 2f - 42f), new Vector2(size.x - 150f, 50f), 27, TextAnchor.MiddleLeft);
		Btn("Close Panel", image2.transform, "×", new Vector2(size.x / 2f - 38f, size.y / 2f - 40f), new Vector2(44f, 44f), ClosePanel, "");
		return image2.transform;
	}

	public void OpenCharacters()
	{
		Transform p = Panel("NHÂN VẬT", new Vector2(960f, 660f));
		Label(p, "Chọn nhân vật cho phe đang chơi.", new Vector2(0f, 244f), new Vector2(850f, 30f), 16, TextAnchor.MiddleLeft);
		CFCharacterRoster cFCharacterRoster = CFCharacterRoster.Load();
		int num = 0;
		while ((bool)cFCharacterRoster && num < cFCharacterRoster.entries.Length)
		{
			CFCharacterRoster.Entry entry = cFCharacterRoster.entries[num];
			string text = ((entry.id == "default") ? ((CFGameSession.Team == CFTeam.GR) ? "SWAT" : "OMOH") : entry.label);
			Button button = Btn("Character " + entry.id, p, text, new Vector2(-295 + num % 3 * 295, 150 - num / 3 * 130), new Vector2(276f, 108f), delegate
			{
				if (CFGameSession.Team == CFTeam.GR)
				{
					CFGameSession.CharacterGR = entry.id;
				}
				else
				{
					CFGameSession.CharacterBL = entry.id;
				}
				Menu.Refresh();
				ClosePanel();
			}, (((CFGameSession.Team == CFTeam.GR) ? CFGameSession.CharacterGR : CFGameSession.CharacterBL) == entry.id) ? "Selected" : "Glass");
			Art("Character Portrait", button.transform, "Portraits/" + CFGameSession.Team.ToString() + "/" + entry.id, new Vector2(-78f, 0f), new Vector2(95f, 106f)).preserveAspect = true;
			Text componentInChildren = button.GetComponentInChildren<Text>();
			componentInChildren.fontSize = 21;
			componentInChildren.rectTransform.anchoredPosition = new Vector2(45f, 0f);
			componentInChildren.rectTransform.sizeDelta = new Vector2(170f, 90f);
			num++;
		}
	}

	public void OpenModes()
	{
		Transform p = Panel("CHỌN CHẾ ĐỘ", new Vector2(1320f, 770f));
		Image backdrop = Art("Mode Background", p, (CFGameSession.Mode == 0) ? "TDM" : ((CFGameSession.Mode == 1) ? "Training" : "Zombie"), new Vector2(0f, -15f), new Vector2(1260f, 650f));
		backdrop.transform.SetSiblingIndex(0);
		backdrop.color = new Color(1f, 1f, 1f, 0.6f);
		int choice = CFGameSession.Mode;
		Text selected = Label(p, ModeName(choice), new Vector2(350f, 130f), new Vector2(350f, 65f), 29);
		Text info = Label(p, Description(choice), new Vector2(350f, 5f), new Vector2(350f, 150f), 17, TextAnchor.UpperLeft);
		Image image = Art("Bootcamp Glass", p, "Room", new Vector2(350f, 25f), new Vector2(400f, 340f));
		image.color = new Color(1f, 1f, 1f, 0.64f);
		image.transform.SetSiblingIndex(1);
		Image image2 = Art("Mode emblem", p, "TrainingIcon", new Vector2(350f, 244f), new Vector2(86f, 86f));
		image2.preserveAspect = true;
		Art("C4 Emblem", image2.transform, "C4", Vector2.zero, new Vector2(48f, 48f)).preserveAspect = true;
		for (int i = 0; i < 3; i++)
		{
			int n = i;
			Button button = Btn("Mode " + n, p, ModeName(n), new Vector2(-380f, 210 - i * 174), new Vector2(410f, 146f), delegate
			{
				choice = n;
				selected.text = ModeName(n);
				info.text = Description(n);
				backdrop.sprite = CFCfmAssets.Get((n == 0) ? "TDM" : ((n == 1) ? "Training" : "Zombie"));
			}, "Glass");
			Art("Mode card art", button.transform, (n == 0) ? "TDM" : ((n == 1) ? "Training" : "Zombie"), new Vector2(-120f, 0f), new Vector2(160f, 142f)).transform.SetAsFirstSibling();
			button.GetComponentInChildren<Text>().rectTransform.anchoredPosition = new Vector2(80f, 0f);
			button.GetComponentInChildren<Text>().rectTransform.sizeDelta = new Vector2(240f, 90f);
		}
		Btn("Mode Room Setup", p, "Thiết lập phòng", new Vector2(350f, -113f), new Vector2(350f, 48f), delegate
		{
			CFGameSession.Mode = choice;
			Menu.Refresh();
			OpenRoom();
		});
		Btn("Confirm Mode", p, "XONG", new Vector2(350f, -265f), new Vector2(400f, 78f), delegate
		{
			CFGameSession.Mode = choice;
			Menu.Refresh();
			ClosePanel();
		}, "Gold").GetComponentInChildren<Text>().color = Color.black;
	}

	public void OpenMaps()
	{
		if (CFGameSession.Mode == 1)
		{
			OpenModes();
			return;
		}
		Transform p = Panel("Chọn bản đồ", new Vector2(1000f, 700f));
		for (int i = 0; i < CFGameSession.MapPaths.Length; i++)
		{
			int map = i;
			Button button = Btn("Map " + i, p, CFGameSession.MapTitles[i], new Vector2(-300 + i % 3 * 300, 200 - i / 3 * 155), new Vector2(275f, 130f), delegate
			{
				CFGameSession.Map = map;
				Menu.Refresh();
				ClosePanel();
			}, (CFGameSession.Map == i) ? "Selected" : "Glass");
			Art("CFM Map Icon", button.transform, "MapIcon", new Vector2(-105f, 0f), new Vector2(42f, 42f)).preserveAspect = true;
			Text componentInChildren = button.GetComponentInChildren<Text>();
			componentInChildren.rectTransform.anchoredPosition = new Vector2(22f, 0f);
			componentInChildren.rectTransform.sizeDelta = new Vector2(205f, 110f);
		}
	}

	public void OpenRoom()
	{
		Transform p = Panel("THIẾT LẬP PHÒNG", new Vector2(850f, 690f));
		panelMode = 1;
		Label(p, "CHƠI CÙNG BOT · OFFLINE", new Vector2(0f, 245f), new Vector2(720f, 30f), 15);
		Label(p, (CFGameSession.Mode == 2) ? "Số bot" : "Bot phe GR", new Vector2(-200f, 172f), new Vector2(310f, 42f), 19, TextAnchor.MiddleLeft);
		firstBots = Count(p, "CFM First Bot Count", new Vector2(195f, 172f), first: true);
		Label(p, (CFGameSession.Mode == 2) ? "Nano lây nhiễm" : "Bot phe BL", new Vector2(-200f, 108f), new Vector2(310f, 42f), 19, TextAnchor.MiddleLeft);
		secondBots = Count(p, "CFM Second Bot Count", new Vector2(195f, 108f), first: false);
		Btn("Difficulty", p, "Độ khó bot", new Vector2(-190f, 30f), new Vector2(320f, 52f), delegate
		{
			CFGameSession.Difficulty = ((CFGameSession.Difficulty < 0.3f) ? 0.5f : ((float)((CFGameSession.Difficulty < 0.7f) ? 1 : 0)));
			Menu.Refresh();
		});
		Btn("Goal", p, "Giới hạn mạng", new Vector2(190f, 30f), new Vector2(320f, 52f), delegate
		{
			CFGameSession.Goal = ((CFGameSession.Goal >= 150) ? 50 : (CFGameSession.Goal + 50));
			Menu.Refresh();
		}).interactable = CFGameSession.Mode == 0;
		Btn("Minutes", p, "Thời gian", new Vector2(-190f, -45f), new Vector2(320f, 52f), delegate
		{
			CFGameSession.Minutes = ((CFGameSession.Minutes >= 20) ? 5 : (CFGameSession.Minutes + 5));
			Menu.Refresh();
		}).interactable = CFGameSession.Mode == 0;
		Btn("Zombie Options", p, "Thiết lập Zombie", new Vector2(190f, -45f), new Vector2(320f, 52f), OpenZombieOptions).interactable = CFGameSession.Mode == 2;
		roomSummary = Label(p, "", new Vector2(0f, -130f), new Vector2(700f, 85f), 17);
		Label(p, "Tối đa 64 bot + bạn", new Vector2(0f, -202f), new Vector2(700f, 28f), 14);
		Btn("Done Room", p, "XONG", new Vector2(0f, -260f), new Vector2(350f, 64f), delegate
		{
			CFGameSession.Save();
			ClosePanel();
		}, "Gold").GetComponentInChildren<Text>().color = Color.black;
		RefreshRoom();
		Refresh();
	}

	private InputField Count(Transform p, string name, Vector2 pos, bool first)
	{
		Image image = Art(name, p, "Button", pos, new Vector2(200f, 48f));
		image.raycastTarget = true;
		InputField inputField = image.gameObject.AddComponent<InputField>();
		inputField.targetGraphic = image;
		Text text = Label(image.transform, "", Vector2.zero, new Vector2(185f, 44f), 23);
		text.color = new Color(1f, 0.87f, 0.59f);
		inputField.textComponent = text;
		inputField.contentType = InputField.ContentType.IntegerNumber;
		inputField.characterLimit = 3;
		inputField.onEndEdit.AddListener(delegate(string v)
		{
			Menu.SetBotCount(first, v);
		});
		return inputField;
	}

	private void RefreshRoom()
	{
		if ((bool)firstBots && (bool)secondBots)
		{
			CFNanoConfig cFNanoConfig = CFNanoConfig.Read();
			firstBots.SetTextWithoutNotify(((CFGameSession.Mode == 2) ? cFNanoConfig.bots : CFGameSession.GR).ToString());
			secondBots.SetTextWithoutNotify(((CFGameSession.Mode == 2) ? cFNanoConfig.initialZombies : CFGameSession.BL).ToString());
			roomSummary.text = Tr("Độ khó bot") + ": " + Tr((CFGameSession.Difficulty < 0.3f) ? "Dễ" : ((CFGameSession.Difficulty > 0.7f) ? "Khó" : "Vừa")) + "\n" + Tr("Giới hạn mạng") + ": " + CFGameSession.Goal + "     " + Tr("Thời gian") + ": " + CFGameSession.Minutes + " min";
		}
	}

	public void OpenZombieOptions()
	{
		ClosePanel();
		Transform transform = Canvas.transform.Find("Nano Options Modal");
		if (!transform)
		{
			transform = legacy.Find("Nano Options Modal");
		}
		transform.SetParent(Canvas.transform, worldPositionStays: false);
		GetComponent<CFNanoOptions>().Open();
		StyleExisting(transform);
	}

	public void OpenSettings()
	{
		ClosePanel();
		Transform transform = Canvas.transform.Find("Graphics Modal");
		if (!transform)
		{
			transform = legacy.Find("Graphics Modal");
		}
		transform.SetParent(Canvas.transform, worldPositionStays: false);
		GetComponent<CFGraphicsMenu>().Open();
		StyleExisting(transform);
		Transform transform2 = transform.Find("Graphics Panel");
		LayoutSettings(transform2);
		if (!transform2.Find("CFM Languages"))
		{
			GameObject gameObject = new GameObject("CFM Languages", typeof(RectTransform));
			gameObject.transform.SetParent(transform2, worldPositionStays: false);
			Place((RectTransform)gameObject.transform, new Vector2(-200f, -85f), new Vector2(560f, 46f));
			string[] array = new string[3] { "vi", "en", "zh-Hans" };
			string[] array2 = new string[3] { "Tiếng Việt", "English", "简体中文" };
			for (int i = 0; i < 3; i++)
			{
				string code = array[i];
				Btn("Language " + code, gameObject.transform, array2[i], new Vector2((i - 1) * 181, 0f), new Vector2(172f, 42f), delegate
				{
					ChooseLanguage(code);
				});
			}
			Transform obj = transform2.Find("Graphics Note");
			Place((RectTransform)obj, new Vector2(0f, -180f), new Vector2(930f, 44f));
			obj.GetComponent<Text>().fontSize = 14;
			Label(transform2, "Ngôn ngữ giao diện", new Vector2(-250f, -34f), new Vector2(430f, 36f), 17, TextAnchor.MiddleLeft);
		}
		Refresh();
	}

	private void LayoutSettings(Transform panel)
	{
		Place((RectTransform)panel, Vector2.zero, new Vector2(1060f, 640f));
		At("Graphics Title", -25f, 250f, 930f, 54f);
		panel.Find("Graphics Title").GetComponent<Text>().alignment = TextAnchor.MiddleLeft;
		At("Resolution Value", -250f, 130f, 380f, 48f);
		At("Resolution Previous", -465f, 130f, 42f, 44f);
		At("Resolution Next", -35f, 130f, 42f, 44f);
		At("Quality Value", 265f, 130f, 340f, 48f);
		At("Quality Previous", 60f, 130f, 42f, 44f);
		At("Quality Next", 470f, 130f, 42f, 44f);
		At("Display Mode Value", -250f, 35f, 380f, 48f);
		At("Display Mode Previous", -465f, 35f, 42f, 44f);
		At("Display Mode Next", -35f, 35f, 42f, 44f);
		At("Apply Graphics", 440f, -260f, 140f, 56f);
		At("Close Graphics", 265f, -260f, 170f, 56f);
		At("Default Graphics", -260f, -260f, 420f, 42f);
		At("Graphics Note", 0f, -180f, 930f, 44f);
		Image component = panel.Find("Apply Graphics").GetComponent<Image>();
		component.sprite = CFCfmAssets.Get("Gold");
		component.GetComponentInChildren<Text>().color = Color.black;
		panel.GetComponent<Image>().color = new Color(0.65f, 0.7f, 0.75f, 1f);
		void At(string name, float x, float y, float w, float h)
		{
			Transform transform = panel.Find(name);
			if ((bool)transform)
			{
				Place((RectTransform)transform, new Vector2(x, y), new Vector2(w, h));
			}
		}
	}

	private async void ChooseLanguage(string code)
	{
		if (selectingLanguage)
		{
			return;
		}
		selectingLanguage = true;
		try
		{
			await CFL10n.Select(code);
			Refresh();
			Debug.Log("[CFM Menu] Global language selected: " + CFL10n.Code);
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
		}
		finally
		{
			selectingLanguage = false;
		}
	}

	private void StyleExisting(Transform root)
	{
		Image[] componentsInChildren = root.GetComponentsInChildren<Image>(includeInactive: true);
		foreach (Image image in componentsInChildren)
		{
			image.color = ((image.transform == root) ? new Color(0f, 0f, 0f, 0.72f) : Color.white);
			if (image.transform == root)
			{
				image.sprite = null;
				continue;
			}
			image.sprite = CFCfmAssets.Get(((bool)image.GetComponent<Button>() || (bool)image.GetComponent<InputField>()) ? "Button" : "Dialog");
			image.type = Image.Type.Simple;
			image.preserveAspect = false;
		}
		Button[] componentsInChildren2 = root.GetComponentsInChildren<Button>(includeInactive: true);
		foreach (Button obj in componentsInChildren2)
		{
			obj.transition = Selectable.Transition.ColorTint;
			Text componentInChildren = obj.GetComponentInChildren<Text>();
			if ((bool)componentInChildren)
			{
				componentInChildren.enabled = true;
			}
		}
	}

	public static string Tr(string s)
	{
		return CFCfmStrings.Get(s);
	}

	public void Initialize(CFMainMenu menu)
	{
		Menu = menu;
		legacy = base.transform.Find("CF Main Menu");
		if ((bool)legacy)
		{
			legacy.GetComponent<Canvas>().enabled = false;
			legacy.GetComponent<GraphicRaycaster>().enabled = false;
		}
		GameObject gameObject = new GameObject("CFM Native Menu", typeof(RectTransform), typeof(CFCfmMenuMarker));
		gameObject.transform.SetParent(base.transform, worldPositionStays: false);
		Canvas = gameObject.AddComponent<Canvas>();
		Canvas.renderMode = RenderMode.ScreenSpaceOverlay;
		Canvas.sortingOrder = 250;
		CanvasScaler canvasScaler = gameObject.AddComponent<CanvasScaler>();
		canvasScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
		canvasScaler.referenceResolution = new Vector2(1440f, 900f);
		canvasScaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
		gameObject.AddComponent<GraphicRaycaster>();
		Image image = Art("Event Lobby", gameObject.transform, "Lobby", Vector2.zero, new Vector2(1440f, 900f));
		Stretch(image.rectTransform);
		image.preserveAspect = false;
		Image image2 = Box("Header", gameObject.transform, "", new Vector2(0f, 405f), new Vector2(1440f, 90f), new Color(0.04f, 0.1f, 0.2f, 0.15f));
		Label(image2.transform, "GR", new Vector2(-650f, 0f), new Vector2(70f, 48f), 28);
		Label(image2.transform, "NGƯỜI CHƠI", new Vector2(-500f, 8f), new Vector2(220f, 34f), 20, TextAnchor.MiddleLeft);
		Label(image2.transform, "PHÒNG CHƠI OFFLINE", new Vector2(-500f, -16f), new Vector2(220f, 24f), 10, TextAnchor.MiddleLeft);
		Button button = Btn("Settings", gameObject.transform, "Cài đặt", new Vector2(632f, 410f), new Vector2(145f, 52f), OpenSettings, "");
		Art("Gear", button.transform, "SettingsIcon", new Vector2(-49f, 0f), new Vector2(32f, 32f)).preserveAspect = true;
		Label(gameObject.transform, "Offline · Bot", new Vector2(470f, 410f), new Vector2(130f, 24f), 12);
		string[] array = new string[4] { "SẢNH CHÍNH", "NHÂN VẬT", "CHẾ ĐỘ CHƠI", "THIẾT LẬP PHÒNG" };
		string[] array2 = new string[4] { "LobbyIcon", "CharacterIcon", "ModeIcon", "SettingsIcon" };
		for (int i = 0; i < 4; i++)
		{
			int index = i;
			Button button2 = Btn("Navigation " + i, gameObject.transform, array[i], new Vector2(-566f, 255 - i * 76), new Vector2(220f, 65f), delegate
			{
				if (index == 0)
				{
					ClosePanel();
				}
				else if (index == 1)
				{
					OpenCharacters();
				}
				else if (index == 2)
				{
					OpenModes();
				}
				else
				{
					OpenRoom();
				}
			}, (i == 0) ? "Selected" : "Glass");
			button2.GetComponent<Image>().color = new Color(1f, 1f, 1f, (i == 0) ? 0.65f : 0.62f);
			Text componentInChildren = button2.GetComponentInChildren<Text>();
			componentInChildren.rectTransform.anchoredPosition = new Vector2(22f, 0f);
			componentInChildren.rectTransform.sizeDelta = new Vector2(160f, 58f);
			componentInChildren.fontSize = 16;
			componentInChildren.alignment = TextAnchor.MiddleLeft;
			Art("Icon", button2.transform, array2[i], new Vector2(-86f, 0f), new Vector2(32f, 32f)).preserveAspect = true;
		}
		GameObject gameObject2 = new GameObject("Live Character", typeof(RectTransform), typeof(RawImage));
		gameObject2.transform.SetParent(gameObject.transform, worldPositionStays: false);
		Place((RectTransform)gameObject2.transform, new Vector2(-70f, 25f), new Vector2(510f, 600f));
		gameObject2.GetComponent<RawImage>().raycastTarget = false;
		Preview = gameObject2.AddComponent<CFCfmCharacterPreview>();
		Preview.Initialize(gameObject2.GetComponent<RawImage>());
		Label(gameObject.transform, "CHỌN PHE", new Vector2(-553f, -225f), new Vector2(280f, 22f), 10, TextAnchor.MiddleLeft);
		teamGR = Faction(gameObject.transform, CFTeam.GR, new Vector2(-616f, -294f), out radioGR);
		teamBL = Faction(gameObject.transform, CFTeam.BL, new Vector2(-470f, -294f), out radioBL);
		Label(gameObject.transform, "NHÂN VẬT ĐANG CHỌN", new Vector2(-65f, -284f), new Vector2(370f, 22f), 10);
		characterTitle = Label(gameObject.transform, "", new Vector2(-95f, -318f), new Vector2(260f, 45f), 29);
		Btn("Change Character", gameObject.transform, "Đổi nhân vật", new Vector2(77f, -320f), new Vector2(155f, 40f), OpenCharacters, "");
		Image image3 = Box("Mode Brief", gameObject.transform, "Room", new Vector2(542f, 168f), new Vector2(270f, 264f), new Color(1f, 1f, 1f, 0.68f));
		Label(image3.transform, "CHẾ ĐỘ ĐANG CHỌN", new Vector2(0f, 100f), new Vector2(235f, 24f), 12, TextAnchor.MiddleLeft);
		modeTitle = Label(image3.transform, "", new Vector2(0f, 65f), new Vector2(235f, 45f), 22, TextAnchor.MiddleLeft);
		details = Label(image3.transform, "", new Vector2(0f, -12f), new Vector2(235f, 105f), 13, TextAnchor.UpperLeft);
		Btn("Brief Setup", image3.transform, "Thiết lập phòng", new Vector2(0f, -88f), new Vector2(234f, 44f), OpenRoom);
		Button button3 = Btn("Select Mode", gameObject.transform, "", new Vector2(515f, -196f), new Vector2(320f, 100f), OpenModes, "Glass");
		dockMode = Label(button3.transform, "", new Vector2(-10f, 31f), new Vector2(275f, 22f), 10, TextAnchor.MiddleLeft);
		mapTitle = Label(button3.transform, "", new Vector2(-32f, -8f), new Vector2(222f, 48f), 23, TextAnchor.MiddleLeft);
		mapTitle.resizeTextForBestFit = true;
		mapTitle.resizeTextMinSize = 14;
		mapTitle.resizeTextMaxSize = 23;
		Art("Change Mode", button3.transform, "SwapIcon", new Vector2(118f, 0f), new Vector2(34f, 34f)).preserveAspect = true;
		startButton = Btn("CFM Start Match", gameObject.transform, "VÀO TRẬN", new Vector2(515f, -296f), new Vector2(320f, 88f), delegate
		{
			Menu.StartGame();
			Refresh();
		}, "Gold");
		startText = startButton.GetComponentInChildren<Text>();
		startText.fontSize = 31;
		startText.color = new Color(0.1f, 0.12f, 0.08f);
		Btn("Change Map", gameObject.transform, "Đổi bản đồ", new Vector2(590f, -361f), new Vector2(165f, 35f), OpenMaps, "");
		Text hints = Label(gameObject.transform, "", new Vector2(-310f, -424f), new Vector2(750f, 28f), 12, TextAnchor.MiddleLeft);
		hints.name = "Keyboard Hints";
		bindings.Add(delegate
		{
			hints.text = "B · " + Tr("Kho vũ khí trong trận") + "     F7 · " + Tr("Tùy chỉnh bot") + "     Esc · " + Tr("Tạm dừng");
		});
		Label(gameObject.transform, "PC · Chuột và bàn phím", new Vector2(595f, -424f), new Vector2(240f, 28f), 11, TextAnchor.MiddleRight);
		AnchorLobby();
		CFL10n.Changed += Refresh;
		Debug.Log("[CFM Menu] Native v7 lobby initialized; session and roster bindings ready.");
		Refresh();
	}

	private void AnchorLobby()
	{
		foreach (RectTransform item in Canvas.transform)
		{
			if (!(item.name == "Event Lobby") && !(item.name == "Live Character") && !(item.name == "Header") && !item.name.StartsWith("NHÂN VẬT") && !(item.name == "Dynamic Label") && !(item.name == "Change Character"))
			{
				float x = item.anchoredPosition.x;
				if (!(Mathf.Abs(x) < 300f))
				{
					Vector2 anchorMin = item.anchorMin;
					anchorMin.x = ((!(x < 0f)) ? 1 : 0);
					Vector2 anchorMin2 = (item.anchorMax = anchorMin);
					item.anchorMin = anchorMin2;
					item.anchoredPosition += new Vector2((x < 0f) ? 720 : (-720), 0f);
				}
			}
		}
		RectTransform obj = (RectTransform)Canvas.transform.Find("Header");
		obj.anchorMin = new Vector2(0f, 1f);
		obj.anchorMax = new Vector2(1f, 1f);
		obj.anchoredPosition = new Vector2(0f, -45f);
		obj.sizeDelta = new Vector2(0f, 90f);
		foreach (RectTransform item2 in obj)
		{
			float x2 = item2.anchoredPosition.x;
			Vector2 anchorMin2 = (item2.anchorMax = new Vector2(0f, 0.5f));
			item2.anchorMin = anchorMin2;
			item2.anchoredPosition = new Vector2(x2 + 720f, item2.anchoredPosition.y);
		}
	}

	private Button Faction(Transform parent, CFTeam side, Vector2 pos, out Image radio)
	{
		Button button = Btn("Faction " + side, parent, "", pos, new Vector2(136f, 104f), delegate
		{
			Menu.SelectTeam(side);
		}, "Glass");
		Label(button.transform, (side == CFTeam.GR) ? "GLOBAL RISK" : "BLACK LIST", new Vector2(-3f, 28f), new Vector2(110f, 20f), 9, TextAnchor.MiddleLeft);
		Label(button.transform, side.ToString(), new Vector2(-3f, -8f), new Vector2(110f, 40f), 29, TextAnchor.MiddleLeft);
		Label(button.transform, "CHỌN PHE", new Vector2(0f, -38f), new Vector2(108f, 17f), 9, TextAnchor.MiddleLeft);
		radio = Art("Selection Radio", button.transform, "Radio", new Vector2(47f, 29f), new Vector2(18f, 18f));
		return button;
	}

	public void Refresh()
	{
		if (!Canvas)
		{
			return;
		}
		foreach (Action binding in bindings)
		{
			binding();
		}
		CFTeam team = CFGameSession.Team;
		teamGR.GetComponent<Image>().sprite = CFCfmAssets.Get((team == CFTeam.GR) ? "Selected" : "Glass");
		teamBL.GetComponent<Image>().sprite = CFCfmAssets.Get((team == CFTeam.BL) ? "Selected" : "Glass");
		teamGR.GetComponent<Image>().color = ((team == CFTeam.GR) ? new Color(0.65f, 0.85f, 1f) : new Color(0.5f, 0.64f, 0.78f));
		teamBL.GetComponent<Image>().color = ((team == CFTeam.BL) ? new Color(1f, 0.84f, 0.55f) : new Color(0.65f, 0.62f, 0.59f));
		string text = (CFL10n.Code.StartsWith("zh") ? "已选择" : ((CFL10n.Code == "en") ? "SELECTED" : "ĐANG CHỌN"));
		teamGR.transform.Find("CHỌN PHE").GetComponent<Text>().text = ((team == CFTeam.GR) ? text : Tr("CHỌN PHE"));
		teamBL.transform.Find("CHỌN PHE").GetComponent<Text>().text = ((team == CFTeam.BL) ? text : Tr("CHỌN PHE"));
		radioGR.sprite = CFCfmAssets.Get((team == CFTeam.GR) ? "RadioSelected" : "Radio");
		radioBL.sprite = CFCfmAssets.Get((team == CFTeam.BL) ? "RadioSelected" : "Radio");
		modeTitle.text = ModeName(CFGameSession.Mode);
		details.text = Description(CFGameSession.Mode);
		dockMode.text = ModeName(CFGameSession.Mode).ToUpperInvariant();
		mapTitle.text = ((CFGameSession.Mode == 1) ? "TRAINING RANGE" : CFL10n.Resolve(CFGameSession.MapTitle).ToUpperInvariant());
		startButton.interactable = !Menu.Loading;
		if (Menu.Loading)
		{
			startText.text = (CFL10n.Code.StartsWith("zh") ? "加载中…" : ((CFL10n.Code == "en") ? "LOADING…" : "ĐANG TẢI…"));
		}
		CFCharacterRoster.Entry entry = CFCharacterRoster.Selected(team);
		characterTitle.text = ((entry == null) ? "" : ((!(entry.id == "default")) ? entry.label : ((team == CFTeam.GR) ? "SWAT" : "OMOH")));
		string text2 = team.ToString() + ":" + entry?.id;
		if (text2 != previewKey)
		{
			previewKey = text2;
			Preview.Show(CFCharacterRoster.SelectedSide(team)?.legs);
		}
		if ((bool)modal && panelMode == 1)
		{
			RefreshRoom();
		}
	}

	public static string ModeName(int n)
	{
		return n switch
		{
			1 => "Training", 
			0 => "Team Deathmatch", 
			_ => "Zombie v4 · Terminator", 
		};
	}

	private static string Description(int n)
	{
		return Tr(n switch
		{
			1 => "Thử súng và bot. Mở F7 để chỉnh animation, hitbox và giáp. Không giới hạn thời gian hoặc điểm.", 
			0 => "Hai phe GR / BL tranh điểm. Đạt giới hạn mạng hoặc dẫn điểm khi hết giờ để giành chiến thắng.", 
			_ => "Sinh tồn qua từng hiệp. Súng hạ zombie có hồi sinh, dao kết liễu vĩnh viễn. Nhấn E để hóa Anh Hùng khi đủ điều kiện.", 
		});
	}

	public static void Place(RectTransform rt, Vector2 position, Vector2 size)
	{
		Vector2 vector = (rt.pivot = new Vector2(0.5f, 0.5f));
		Vector2 anchorMin = (rt.anchorMax = vector);
		rt.anchorMin = anchorMin;
		rt.anchoredPosition = position;
		rt.sizeDelta = size;
	}

	private static void Stretch(RectTransform r)
	{
		r.anchorMin = Vector2.zero;
		r.anchorMax = Vector2.one;
		Vector2 offsetMin = (r.offsetMax = Vector2.zero);
		r.offsetMin = offsetMin;
	}

	private Image Art(string name, Transform p, string art, Vector2 pos, Vector2 size)
	{
		return Box(name, p, art, pos, size, Color.white);
	}

	private Image Box(string name, Transform p, string art, Vector2 pos, Vector2 size, Color color)
	{
		GameObject obj = new GameObject(name, typeof(RectTransform), typeof(Image));
		obj.transform.SetParent(p, worldPositionStays: false);
		Image component = obj.GetComponent<Image>();
		Place(component.rectTransform, pos, size);
		if (!string.IsNullOrEmpty(art))
		{
			component.sprite = CFCfmAssets.Get(art);
		}
		component.color = color;
		component.raycastTarget = false;
		return component;
	}

	private Text Label(Transform p, string source, Vector2 pos, Vector2 size, int font = 18, TextAnchor align = TextAnchor.MiddleCenter)
	{
		GameObject gameObject = new GameObject((source.Length > 0) ? source : "Dynamic Label", typeof(RectTransform), typeof(Text));
		gameObject.transform.SetParent(p, worldPositionStays: false);
		Text component = gameObject.GetComponent<Text>();
		gameObject.AddComponent<CFCfmTextMarker>();
		Place(component.rectTransform, pos, size);
		component.font = (CFL10n.UIFont ? CFL10n.UIFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
		component.fontSize = font;
		component.color = Color.white;
		component.alignment = align;
		component.raycastTarget = false;
		component.horizontalOverflow = HorizontalWrapMode.Wrap;
		component.verticalOverflow = VerticalWrapMode.Truncate;
		component.supportRichText = false;
		component.text = Tr(source);
		if (source.Length > 0)
		{
			gameObject.AddComponent<CFCfmLabel>().Setup(source);
		}
		return component;
	}

	private Button Btn(string name, Transform p, string text, Vector2 pos, Vector2 size, UnityAction action, string art = "Button")
	{
		Image image = Box(name, p, art, pos, size, Color.white);
		if (art == "")
		{
			image.color = Color.clear;
		}
		image.raycastTarget = true;
		Button button = image.gameObject.AddComponent<Button>();
		button.targetGraphic = image;
		button.onClick.AddListener(action);
		ColorBlock colors = button.colors;
		colors.highlightedColor = new Color(1f, 1f, 0.9f);
		colors.pressedColor = new Color(0.7f, 0.75f, 0.8f);
		button.colors = colors;
		Label(button.transform, text, Vector2.zero, size - new Vector2(12f, 4f), 17);
		return button;
	}

	private void OnDestroy()
	{
		CFL10n.Changed -= Refresh;
		bindings.Clear();
	}
}
