using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CFBots;

public class CFMainMenu : MonoBehaviour
{
	private InputField firstCount;

	private InputField secondCount;

	private static readonly Color LobbyGold = new Color32(220, 180, 112, byte.MaxValue);

	private Button grTeam;

	private Button blTeam;

	public Sprite background;

	private Text mode;

	private Text character;

	private Text gr;

	private Text bl;

	private Text goal;

	private Text minutes;

	private Text difficulty;

	private Text summary;

	private Text start;

	private Text mapTitle;

	public bool Loading { get; private set; }

	private RawImage LobbyArt(string name, Transform parent, string resource, Vector2 pos, Vector2 size)
	{
		RawImage rawImage = CFGameUI.Rect(name, parent, pos, size).gameObject.AddComponent<RawImage>();
		rawImage.texture = Resources.Load<Texture2D>("CFMenu/" + resource);
		rawImage.raycastTarget = false;
		return rawImage;
	}

	private void ApplyCFLobby()
	{
		Transform transform = base.transform.Find("CF Main Menu");
		transform.Find("Backdrop").gameObject.SetActive(value: false);
		RawImage rawImage = LobbyArt("CF source lobby background", transform, "LobbyBackground", Vector2.zero, new Vector2(1280f, 720f));
		rawImage.transform.SetAsFirstSibling();
		AspectRatioFitter aspectRatioFitter = rawImage.gameObject.AddComponent<AspectRatioFitter>();
		aspectRatioFitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
		aspectRatioFitter.aspectRatio = 1.7777778f;
		transform.Find("Shade").GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.4f);
		RectTransform rectTransform = (RectTransform)transform.Find("Match Setup");
		rectTransform.anchoredPosition = new Vector2(356f, -8f);
		rectTransform.sizeDelta = new Vector2(504f, 634f);
		rectTransform.GetComponent<Image>().color = new Color(0.075f, 0.085f, 0.095f, 0.97f);
		LobbyArt("CF source title strip", rectTransform, "TitleBar", new Vector2(0f, 282f), new Vector2(480f, 42f)).transform.SetAsFirstSibling();
		LobbyArt("CF source top strip", transform, "TopBar", new Vector2(0f, 332f), new Vector2(1280f, 56f));
		transform.Find("Title").gameObject.SetActive(value: false);
		LobbyArt("CF source logo", transform, "CFMark", new Vector2(-452f, 329f), new Vector2(257f, 43f));
		Place(transform, "Subtitle", new Vector2(360f, 327f), new Vector2(490f, 35f));
		Text component = transform.Find("Subtitle").GetComponent<Text>();
		component.text = "PHÒNG CHƠI  /  OFFLINE";
		component.fontSize = 16;
		component.alignment = TextAnchor.MiddleRight;
		component.color = LobbyGold;
		component.transform.SetAsLastSibling();
		Image image = CFGameUI.Image("CF Room Information", transform, new Vector2(-258f, -8f), new Vector2(684f, 634f), new Color(0.055f, 0.065f, 0.075f, 0.93f));
		image.transform.SetSiblingIndex(rectTransform.GetSiblingIndex());
		LobbyArt("CF room title strip", image.transform, "TitleBar", new Vector2(0f, 282f), new Vector2(660f, 42f));
		CFGameUI.Text("Room heading", image.transform, "CHỌN CHẾ ĐỘ & BẢN ĐỒ", new Vector2(0f, 282f), new Vector2(630f, 40f), 18, TextAnchor.MiddleLeft).color = LobbyGold;
		string[] array = new string[3] { "TEAM DEATHMATCH", "ĐẤU TẬP", "ZOMBIE V4" };
		for (int i = 0; i < 3; i++)
		{
			int index = i;
			CFGameUI.Button("CF mode tab " + i, transform, array[i], new Vector2(-478 + i * 220, 211f), new Vector2(210f, 44f), delegate
			{
				CFGameSession.Mode = index;
				Refresh();
			}).GetComponentInChildren<Text>().fontSize = 15;
		}
		LobbyArt("CF lobby scene illustration", transform, "LobbyBackground", new Vector2(-258f, 65f), new Vector2(644f, 220f));
		Place(transform, "Map Selection", new Vector2(-258f, -62f), new Vector2(644f, 46f));
		mapTitle.fontSize = 23;
		Place(transform, "Description", new Vector2(-258f, -142f), new Vector2(644f, 100f));
		summary.fontSize = 17;
		Place(transform, "Graphics Settings", new Vector2(-425f, -224f), new Vector2(310f, 40f));
		Place(transform, "Nano Mode Options", new Vector2(-91f, -224f), new Vector2(310f, 40f));
		Place(transform, "Hints", new Vector2(-258f, -280f), new Vector2(644f, 46f));
		Text component2 = transform.Find("Hints").GetComponent<Text>();
		component2.text = "Tab: Bảng điểm  ·  B: Kho vũ khí\nF7: Tùy chỉnh bot  ·  Esc: Tạm dừng";
		component2.fontSize = 14;
		component2.color = new Color(0.7f, 0.72f, 0.74f);
		Button[] componentsInChildren = transform.GetComponentsInChildren<Button>(includeInactive: true);
		foreach (Button obj in componentsInChildren)
		{
			Image component3 = obj.GetComponent<Image>();
			if ((bool)component3)
			{
				component3.color = new Color(0.18f, 0.19f, 0.205f);
			}
			ColorBlock colors = obj.colors;
			colors.highlightedColor = new Color(1f, 0.9f, 0.73f);
			colors.pressedColor = new Color(0.75f, 0.65f, 0.45f);
			obj.colors = colors;
		}
		componentsInChildren = transform.GetComponentsInChildren<Button>(includeInactive: true);
		foreach (Button obj2 in componentsInChildren)
		{
			CFMenuSourceSkin.Button(obj2, obj2.name);
		}
		rectTransform.Find("Start Match").GetComponent<Image>().color = LobbyGold;
		start.color = new Color(0.1f, 0.085f, 0.065f);
		start.fontStyle = FontStyle.Bold;
		start.fontSize = 24;
		rectTransform.Find("Slots").GetComponent<Text>().text = "Gõ số bot trực tiếp  ·  Tối đa 64 bot + bạn";
	}

	private static void Place(Transform parent, string name, Vector2 position, Vector2 size)
	{
		Transform transform = parent.Find(name);
		if ((bool)transform)
		{
			RectTransform obj = (RectTransform)transform;
			obj.anchoredPosition = position;
			obj.sizeDelta = size;
			Text componentInChildren = transform.GetComponentInChildren<Text>();
			if ((bool)componentInChildren && componentInChildren.transform != transform)
			{
				componentInChildren.rectTransform.sizeDelta = size;
			}
		}
	}

	public void SetBotCount(bool first, string value)
	{
		if (int.TryParse(value, out var result))
		{
			if (CFGameSession.Mode == 2)
			{
				CFNanoConfig cFNanoConfig = CFNanoConfig.Read();
				if (first)
				{
					cFNanoConfig.bots = Mathf.Clamp(result, 2, 64);
				}
				else
				{
					cFNanoConfig.initialZombies = Mathf.Clamp(result, 0, Mathf.Min(8, cFNanoConfig.bots));
				}
				cFNanoConfig.Save();
			}
			else if (first)
			{
				CFGameSession.GR = Mathf.Clamp(result, 0, 64 - CFGameSession.BL);
			}
			else
			{
				CFGameSession.BL = Mathf.Clamp(result, 0, 64 - CFGameSession.GR);
			}
		}
		Refresh();
	}

	private void RefreshCounts()
	{
		CFNanoConfig cFNanoConfig = CFNanoConfig.Read();
		firstCount.SetTextWithoutNotify(((CFGameSession.Mode == 2) ? cFNanoConfig.bots : CFGameSession.GR).ToString());
		secondCount.SetTextWithoutNotify(((CFGameSession.Mode == 2) ? cFNanoConfig.initialZombies : CFGameSession.BL).ToString());
		gr.text = ((CFGameSession.Mode == 2) ? "Số bot" : "Bot phe GR");
		bl.text = ((CFGameSession.Mode == 2) ? "Zombie đầu · 0: Tự tính" : "Bot phe BL");
		Transform transform = base.transform.Find("CF Main Menu");
		for (int i = 0; i < 3; i++)
		{
			Transform transform2 = transform.Find("CF mode tab " + i);
			if ((bool)transform2)
			{
				transform2.GetComponent<Image>().color = ((CFGameSession.Mode == i) ? LobbyGold : new Color(0.18f, 0.19f, 0.205f));
				transform2.GetComponentInChildren<Text>().color = ((CFGameSession.Mode == i) ? new Color(0.1f, 0.085f, 0.065f) : Color.white);
			}
		}
	}

	private void Start()
	{
		Time.timeScale = 1f;
		CFGameSession.Read();
		Cursor.lockState = CursorLockMode.None;
		Cursor.visible = true;
		if (!EventSystem.current)
		{
			new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule)).GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
		}
		Build();
		Refresh();
	}

	private void Build()
	{
		BuildLegacy();
		ApplyCFLobby();
		base.gameObject.AddComponent<CFCfmMenu>().Initialize(this);
	}

	private void BuildLegacy()
	{
		Canvas canvas = CFGameUI.Canvas("CF Main Menu", 200, new Vector2(1280f, 720f));
		canvas.transform.SetParent(base.transform, worldPositionStays: false);
		CFGameUI.Image("Backdrop", canvas.transform, Vector2.zero, new Vector2(1600f, 900f), Color.white, background);
		CFGameUI.Image("Shade", canvas.transform, Vector2.zero, new Vector2(1600f, 900f), new Color(0.01f, 0.025f, 0.04f, 0.76f));
		Transform transform = CFGameUI.Image("Match Setup", canvas.transform, new Vector2(300f, 0f), new Vector2(540f, 660f), CFGameUI.Panel).transform;
		CFGameUI.Text("Title", canvas.transform, "CROSSFIRE", new Vector2(-315f, 235f), new Vector2(540f, 65f), 48, TextAnchor.MiddleLeft);
		CFGameUI.Text("Subtitle", canvas.transform, "ĐẤU TẬP CÙNG BOT", new Vector2(-315f, 180f), new Vector2(540f, 35f), 22, TextAnchor.MiddleLeft).color = CFGameUI.Accent;
		mapTitle = CFGameUI.Button("Map Selection", canvas.transform, "", new Vector2(-335f, 20f), new Vector2(500f, 50f), delegate
		{
			CFGameSession.Map = (CFGameSession.Map + 1) % CFGameSession.MapPaths.Length;
			Refresh();
		}).GetComponentInChildren<Text>();
		mapTitle.fontSize = 26;
		summary = CFGameUI.Text("Description", canvas.transform, "", new Vector2(-315f, -65f), new Vector2(500f, 120f), 18, TextAnchor.UpperLeft);
		CFGameUI.Text("Hints", canvas.transform, "Tab: Bảng điểm  •  B: Kho vũ khí\nF7: Tùy chỉnh bot  •  Esc: Tạm dừng", new Vector2(-315f, -265f), new Vector2(520f, 70f), 17, TextAnchor.MiddleLeft);
		base.gameObject.AddComponent<CFGraphicsMenu>().Build(canvas.transform);
		base.gameObject.AddComponent<CFNanoOptions>().Build(canvas.transform);
		CFGameUI.Text("Setup Title", transform, "THIẾT LẬP TRẬN", new Vector2(0f, 282f), new Vector2(480f, 42f), 27);
		mode = Choice(transform, "Mode", 230f, delegate
		{
			CFGameSession.Mode = (CFGameSession.Mode + 1) % 3;
			Refresh();
		});
		CFGameUI.Text("Team Title", transform, "CHỌN PHE", new Vector2(0f, 191f), new Vector2(460f, 24f), 15);
		grTeam = CFGameUI.Button("Choose GR", transform, "GR · GLOBAL RISK", new Vector2(-116f, 160f), new Vector2(226f, 42f), delegate
		{
			SelectTeam(CFTeam.GR);
		});
		blTeam = CFGameUI.Button("Choose BL", transform, "BL · BLACK LIST", new Vector2(116f, 160f), new Vector2(226f, 42f), delegate
		{
			SelectTeam(CFTeam.BL);
		});
		character = Choice(transform, "Character", 110f, delegate
		{
			CycleCharacter();
		});
		gr = Stepper(transform, "GR", 60f, delegate(int d)
		{
			if (CFGameSession.Mode == 2)
			{
				CFNanoOptions.AdjustBots(d);
			}
			else
			{
				CFGameSession.GR = Mathf.Clamp(CFGameSession.GR + d, 0, 64 - CFGameSession.BL);
			}
			Refresh();
		});
		bl = Stepper(transform, "BL", 10f, delegate(int d)
		{
			if (CFGameSession.Mode == 2)
			{
				CFNanoOptions.AdjustInitial(d);
			}
			else
			{
				CFGameSession.BL = Mathf.Clamp(CFGameSession.BL + d, 0, 64 - CFGameSession.GR);
			}
			Refresh();
		});
		goal = Choice(transform, "Goal", -40f, delegate
		{
			CFGameSession.Goal = ((CFGameSession.Goal < 50) ? 50 : ((CFGameSession.Goal < 100) ? 100 : ((CFGameSession.Goal < 150) ? 150 : 50)));
			Refresh();
		});
		minutes = Choice(transform, "Minutes", -90f, delegate
		{
			CFGameSession.Minutes = ((CFGameSession.Minutes < 10) ? 10 : ((CFGameSession.Minutes < 15) ? 15 : ((CFGameSession.Minutes < 20) ? 20 : 5)));
			Refresh();
		});
		difficulty = Choice(transform, "Difficulty", -140f, delegate
		{
			CFGameSession.Difficulty = ((CFGameSession.Difficulty < 0.3f) ? 0.5f : ((float)((CFGameSession.Difficulty < 0.7f) ? 1 : 0)));
			Refresh();
		});
		Button button = CFGameUI.Button("Start Match", transform, "VÀO TRẬN", new Vector2(0f, -217f), new Vector2(460f, 56f), StartGame);
		button.GetComponent<Image>().color = CFGameUI.Accent;
		start = button.GetComponentInChildren<Text>();
		CFGameUI.Text("Slots", transform, "Tối đa 64 bot + bạn • Chơi offline", new Vector2(0f, -269f), new Vector2(490f, 30f), 15);
	}

	private Text Choice(Transform p, string n, float y, UnityAction f)
	{
		return CFGameUI.Button(n, p, "", new Vector2(0f, y), new Vector2(460f, 44f), f).GetComponentInChildren<Text>();
	}

	private Text Stepper(Transform p, string n, float y, Action<int> f)
	{
		CFGameUI.Button(n + " Minus", p, "−", new Vector2(46f, y), new Vector2(40f, 40f), delegate
		{
			f(-1);
		});
		CFGameUI.Button(n + " Plus", p, "+", new Vector2(203f, y), new Vector2(54f, 40f), delegate
		{
			f(1);
		});
		InputField inputField = CFMenuNumberInput.Create(n + " Count Input", p, new Vector2(122f, y), new Vector2(94f, 40f), delegate(string value)
		{
			SetBotCount(n == "GR", value);
		});
		if (n == "GR")
		{
			firstCount = inputField;
		}
		else
		{
			secondCount = inputField;
		}
		return CFGameUI.Text(n + " Count", p, "", new Vector2(-94f, y), new Vector2(260f, 40f), 16, TextAnchor.MiddleLeft);
	}

	public void CycleCharacter()
	{
		CFCharacterRoster cFCharacterRoster = CFCharacterRoster.Load();
		if ((bool)cFCharacterRoster && cFCharacterRoster.entries.Length != 0)
		{
			string id = ((CFGameSession.Team == CFTeam.GR) ? CFGameSession.CharacterGR : CFGameSession.CharacterBL);
			int num = Array.FindIndex(cFCharacterRoster.entries, (CFCharacterRoster.Entry e) => e.id == id);
			id = cFCharacterRoster.entries[(num + 1) % cFCharacterRoster.entries.Length].id;
			if (CFGameSession.Team == CFTeam.GR)
			{
				CFGameSession.CharacterGR = id;
			}
			else
			{
				CFGameSession.CharacterBL = id;
			}
			Refresh();
		}
	}

	public void SelectTeam(CFTeam value)
	{
		CFGameSession.Team = value;
		Refresh();
	}

	public void Refresh()
	{
		CFGameSession.Clamp();
		CFNanoOptions component = GetComponent<CFNanoOptions>();
		if ((bool)component)
		{
			component.RefreshVisibility();
		}
		CFNanoConfig cFNanoConfig = CFNanoConfig.Read();
		if ((bool)character)
		{
			CFCharacterRoster.Entry entry = CFCharacterRoster.Selected(CFGameSession.Team);
			character.text = "Nhân vật: " + ((entry != null && entry.id != "default") ? entry.label : "Mặc định") + "  ›";
		}
		mapTitle.GetComponentInParent<Button>().interactable = CFGameSession.Mode != 1;
		mapTitle.text = ((CFGameSession.Mode != 1) ? (CFGameSession.MapTitle + "  ›") : "TRAINING RANGE");
		mode.text = "Chế độ: " + ((CFGameSession.Mode == 2) ? "Zombie v4 / Terminator" : ((CFGameSession.Mode == 0) ? "Team Deathmatch" : "Đấu tập / Training Range"));
		grTeam.GetComponent<Image>().color = ((CFGameSession.Team == CFTeam.GR) ? new Color(0.06f, 0.5f, 0.72f) : new Color(0.11f, 0.22f, 0.28f));
		blTeam.GetComponent<Image>().color = ((CFGameSession.Team == CFTeam.BL) ? new Color(0.62f, 0.42f, 0.18f) : new Color(0.11f, 0.22f, 0.28f));
		gr.text = ((CFGameSession.Mode == 2) ? ("Bot: " + cFNanoConfig.bots + " + bạn") : ("GR: " + CFGameSession.GR + " bot" + ((CFGameSession.Team == CFTeam.GR) ? " + bạn" : "")));
		bl.text = ((CFGameSession.Mode == 2) ? ("Biến dị: " + ((cFNanoConfig.initialZombies == 0) ? "Tự động" : cFNanoConfig.initialZombies.ToString())) : ("BL: " + CFGameSession.BL + " bot" + ((CFGameSession.Team == CFTeam.BL) ? " + bạn" : "")));
		goal.text = "Giới hạn: " + CFGameSession.Goal + " mạng";
		minutes.text = "Thời gian: " + CFGameSession.Minutes + " phút";
		difficulty.text = "Độ khó bot: " + ((CFGameSession.Difficulty < 0.3f) ? "Dễ" : ((CFGameSession.Difficulty > 0.7f) ? "Khó" : "Vừa"));
		goal.transform.parent.gameObject.SetActive(CFGameSession.Mode == 0);
		minutes.transform.parent.gameObject.SetActive(CFGameSession.Mode == 0);
		summary.text = ((CFGameSession.Mode == 2) ? ("Zombie v4 · " + cFNanoConfig.rounds + " hiệp · " + cFNanoConfig.seconds + "s/hiệp\nSúng hạ zombie có hồi sinh; dao kết liễu vĩnh viễn.\nE: Hóa Anh Hùng · F: Kỹ năng.\nChỉnh luật chi tiết bằng nút TÙY CHỈNH bên dưới.") : ((CFGameSession.Mode == 0) ? "Team Deathmatch • Hai phe GR / BL\nHạ đối phương để ghi điểm.\nĐạt giới hạn mạng hoặc dẫn điểm khi hết giờ để thắng." : "Training Range • Thử súng và bot\nChỉnh animation, hitbox và giáp bằng F7.\nKhông giới hạn thời gian hoặc điểm."));
		RefreshCounts();
		CFMenuSourceSkin.Refresh(this);
		GetComponent<CFCfmMenu>()?.Refresh();
	}

	public void StartGame()
	{
		if (!Loading)
		{
			Loading = true;
			CFGameSession.Save();
			CFGameSession.Pending = true;
			start.text = "ĐANG TẢI…";
			StartCoroutine(Load());
		}
	}

	private IEnumerator Load()
	{
		yield return null;
		AsyncOperation op = SceneManager.LoadSceneAsync((CFGameSession.Mode == 1) ? "Assets/CFBots/Scenes/CF_Bot_Training.unity" : CFGameSession.SelectedMapPath);
		while (!op.isDone)
		{
			yield return null;
		}
	}
}
