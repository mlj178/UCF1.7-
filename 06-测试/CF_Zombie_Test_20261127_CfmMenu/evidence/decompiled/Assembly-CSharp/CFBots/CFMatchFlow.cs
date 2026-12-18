using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using cowsins;

namespace CFBots;

[DefaultExecutionOrder(200)]
public class CFMatchFlow : MonoBehaviour
{
	[Serializable]
	public class Row
	{
		public string key;

		public string name;

		public CFTeam team;

		public int kills;

		public int deaths;

		public int headshots;

		public bool player;
	}

	private const int RowsPerTeam = 65;

	private const int VisibleRows = 33;

	private int scorePage;

	private int scrollRow;

	private float sampledFPS;

	private Text boardFPS;

	private Image[] ace = new Image[130];

	private Image[] rowFocus = new Image[130];

	private RectTransform[] scoreContents = new RectTransform[2];

	public int scoreLimit = 100;

	public float timeLimit = 600f;

	public Sprite grTop;

	public Sprite blTop;

	public Sprite grBottom;

	public Sprite blBottom;

	public Sprite bgTop;

	public Sprite bgBottom;

	public Sprite focus;

	private readonly List<Row> roster = new List<Row>();

	private CFBotMatch match;

	private GameObject board;

	private GameObject results;

	private Text top;

	private Text resultLabel;

	private Text footer;

	private readonly List<Text[]> lines = new List<Text[]>();

	private Image[] headers = new Image[2];

	private Text[] teamLabels = new Text[2];

	private CFTeamMember lastPlayerAttacker;

	private int lastPlayerAttackFrame = -1;

	private float nextRefresh;

	private int LargestTeam => (from r in roster
		group r by r.team into g
		select g.Count()).DefaultIfEmpty(0).Max();

	public int ScorePage => scorePage;

	public int ScorePageCount => Mathf.Max(1, (int)Math.Ceiling((double)LargestTeam / 33.0));

	public bool Running { get; private set; }

	public float Remaining { get; private set; }

	public string Result { get; private set; } = "";

	public IReadOnlyList<Row> Roster => roster;

	public void SetScorePage(int page)
	{
		scorePage = Mathf.Clamp(page, 0, ScorePageCount - 1);
		scrollRow = Mathf.Clamp(scorePage * 33, 0, Mathf.Max(0, LargestTeam - 33));
		RefreshBoard();
	}

	private void PageInput()
	{
		sampledFPS = Mathf.Lerp(sampledFPS, 1f / Mathf.Max(0.0001f, Time.unscaledDeltaTime), 0.08f);
		if (!board || !board.activeSelf)
		{
			return;
		}
		Keyboard current = Keyboard.current;
		if (current != null)
		{
			if (current.pageDownKey.wasPressedThisFrame)
			{
				SetScorePage(scorePage + 1);
			}
			if (current.pageUpKey.wasPressedThisFrame)
			{
				SetScorePage(scorePage - 1);
			}
		}
		Mouse current2 = Mouse.current;
		if (current2 != null)
		{
			float y = current2.scroll.ReadValue().y;
			if (Mathf.Abs(y) > 0.1f)
			{
				scrollRow = Mathf.Clamp(scrollRow + ((y < 0f) ? 3 : (-3)), 0, Mathf.Max(0, LargestTeam - 33));
				scorePage = scrollRow / 33;
				RefreshBoard();
			}
		}
	}

	private void BuildClassicBoard(Transform canvas)
	{
		board = CFGameUI.Rect("CF 1.7.1 TD Scoreboard", canvas, new Vector2(0f, 253f), Vector2.zero).gameObject;
		CFGameUI.Image("Scoreboard frame", board.transform, new Vector2(0f, -244f), new Vector2(780f, 526f), new Color(0.055f, 0.075f, 0.09f, 0.86f));
		for (int i = 0; i < 2; i++)
		{
			float num = ((i == 0) ? (-193) : 193);
			CFGameUI.Image("Team background " + i, board.transform, new Vector2(num, -241f), new Vector2(376f, 478f), new Color(0.14f, 0.16f, 0.16f, 0.65f), (i == 0) ? bgTop : bgBottom);
			headers[i] = CFGameUI.Image("Header " + i, board.transform, new Vector2(num, 0f), new Vector2(376f, 25f), new Color(0.38f, 0.42f, 0.44f, 0.88f));
			CFGameUI.Image("Team tint", board.transform, new Vector2(num - 160f, 0f), new Vector2(54f, 25f), (i == 0) ? new Color(0.1f, 0.62f, 0.78f, 0.8f) : new Color(0.46f, 0.48f, 0.49f, 0.8f));
			teamLabels[i] = CFGameUI.Text("Team", board.transform, (i == 0) ? "GR" : "BL", new Vector2(num - 160f, 0f), new Vector2(54f, 23f), 13);
			var array = new[]
			{
				new
				{
					n = "Call Sign",
					p = -77f,
					w = 126f
				},
				new
				{
					n = "Clan",
					p = 13f,
					w = 50f
				},
				new
				{
					n = "K / D",
					p = 85f,
					w = 70f
				},
				new
				{
					n = "Ping",
					p = 157f,
					w = 40f
				}
			};
			foreach (var anon in array)
			{
				CFGameUI.Text(anon.n, board.transform, anon.n, new Vector2(num + anon.p, 0f), new Vector2(anon.w, 23f), 11);
			}
			RectTransform rectTransform = CFGameUI.Rect("Team " + i + " Viewport", board.transform, new Vector2(num, -247f), new Vector2(376f, 462f));
			rectTransform.gameObject.AddComponent<RectMask2D>();
			RectTransform rectTransform2 = CFGameUI.Rect("All player rows", rectTransform, Vector2.zero, new Vector2(376f, 0f));
			Vector2 vector = (rectTransform2.pivot = new Vector2(0.5f, 1f));
			Vector2 anchorMin = (rectTransform2.anchorMax = vector);
			rectTransform2.anchorMin = anchorMin;
			rectTransform2.anchoredPosition = Vector2.zero;
			scoreContents[i] = rectTransform2;
			for (int k = 0; k < 65; k++)
			{
				int num2 = i * 65 + k;
				float y = -7 - k * 14;
				rowFocus[num2] = CFGameUI.Image("Local player focus", rectTransform2, new Vector2(0f, y), new Vector2(374f, 14f), new Color(0.6f, 0.7f, 0.74f, 0.14f));
				rowFocus[num2].gameObject.SetActive(value: false);
				ace[num2] = CFGameUI.Image("ACE", rectTransform2, new Vector2(-175f, y), new Vector2(18f, 8f), Color.white, CFKillCountRibbon.NativeSprite("3045_ACE_SCORE_Gold"));
				ace[num2].gameObject.SetActive(value: false);
				Image image = CFGameUI.Image("Rank", rectTransform2, new Vector2(-156f, y), new Vector2(11f, 13f), Color.white, CFKillCountRibbon.NativeSprite("976_sclass_1"));
				Text[] array2 = new Text[4]
				{
					CFGameUI.Text("Player Name", rectTransform2, "", new Vector2(-75f, y), new Vector2(145f, 14f), 11, TextAnchor.MiddleLeft),
					CFGameUI.Text("Clan", rectTransform2, "", new Vector2(13f, y), new Vector2(42f, 14f), 10),
					CFGameUI.Text("Kills Deaths", rectTransform2, "", new Vector2(85f, y), new Vector2(70f, 14f), 11),
					CFGameUI.Text("Ping", rectTransform2, "", new Vector2(157f, y), new Vector2(40f, 14f), 11)
				};
				lines.Add(array2);
				image.transform.SetParent(array2[0].transform, worldPositionStays: true);
			}
		}
		footer = CFGameUI.Text("Board Footer", board.transform, "", new Vector2(85f, -500f), new Vector2(575f, 24f), 11, TextAnchor.MiddleRight);
		boardFPS = CFGameUI.Text("Scoreboard FPS", board.transform, "", new Vector2(-288f, -500f), new Vector2(180f, 24f), 12, TextAnchor.MiddleLeft);
		boardFPS.color = new Color(0.6f, 0.95f, 0.75f);
		board.SetActive(value: false);
	}

	public void RefreshBoard()
	{
		if (headers[0] == null)
		{
			return;
		}
		scrollRow = Mathf.Clamp(scrollRow, 0, Mathf.Max(0, LargestTeam - 33));
		for (int i = 0; i < 2; i++)
		{
			CFTeam team = ((i != 0) ? CFTeam.BL : CFTeam.GR);
			Row[] array = (from row2 in roster
				where row2.team == team
				orderby row2.kills descending, row2.deaths
				select row2).ToArray();
			teamLabels[i].text = team.ToString() + " " + array.Length;
			scoreContents[i].anchoredPosition = new Vector2(0f, Mathf.Min(scrollRow, Mathf.Max(0, array.Length - 33)) * 14);
			Row row = array.FirstOrDefault((Row row2) => row2.kills > 0);
			for (int num = 0; num < 65; num++)
			{
				int num2 = i * 65 + num;
				Text[] array2 = lines[num2];
				bool flag = num < array.Length;
				Text[] array3 = array2;
				foreach (Text obj in array3)
				{
					obj.text = "";
					obj.gameObject.SetActive(flag);
				}
				ace[num2].gameObject.SetActive(value: false);
				rowFocus[num2].gameObject.SetActive(value: false);
				if (flag)
				{
					Row r = array[num];
					CFBotAgent cFBotAgent = match.Bots.FirstOrDefault((CFBotAgent b) => (bool)b && b.member.team == r.team && r.key == b.member.team.ToString() + ":" + b.slotIndex);
					bool num4 = ((!r.player) ? ((bool)cFBotAgent && !cFBotAgent.IsDead) : ((bool)match.PlayerMember && match.PlayerMember.Alive));
					Color color = (r.player ? new Color(1f, 0.9f, 0.45f) : ((team == CFTeam.GR) ? new Color(0.45f, 0.81f, 0.96f) : new Color(0.95f, 0.39f, 0.32f)));
					if (!num4)
					{
						color *= 0.6f;
					}
					color.a = 1f;
					array3 = array2;
					for (int num3 = 0; num3 < array3.Length; num3++)
					{
						array3[num3].color = color;
					}
					array2[0].text = r.name;
					array2[1].text = "";
					array2[2].text = r.kills + " / " + r.deaths;
					array2[3].text = "0";
					ace[num2].gameObject.SetActive(r == row);
					rowFocus[num2].gameObject.SetActive(r.player);
				}
			}
		}
		footer.text = roster.Count + " players  •  " + CFMapInfo.CurrentTitle + ((LargestTeam > 33) ? "  [Cuộn / PgUp / PgDn]" : "");
		if ((bool)boardFPS)
		{
			boardFPS.text = Mathf.RoundToInt(sampledFPS) + " FPS";
		}
	}

	private void Awake()
	{
		match = GetComponent<CFBotMatch>();
		match.autoStart = false;
		if (CFGameSession.Pending)
		{
			scoreLimit = CFGameSession.Goal;
			timeLimit = CFGameSession.Minutes * 60;
		}
	}

	private void Start()
	{
		Build();
		match.RestartMatch();
		match.RespawnPlayer();
	}

	public void ResetRound()
	{
		scoreLimit = Mathf.Max(1, scoreLimit);
		timeLimit = Mathf.Max(1f, timeLimit);
		Remaining = timeLimit;
		Running = true;
		Result = "";
		match.respawn = true;
		match.grCount = Mathf.Clamp(match.grCount, 0, 64);
		match.blCount = Mathf.Clamp(match.blCount, 0, 64 - match.grCount);
		scorePage = (scrollRow = 0);
		roster.Clear();
		roster.Add(new Row
		{
			key = "player",
			name = "Bạn",
			team = match.playerTeam,
			player = true
		});
		foreach (CFTeam value in Enum.GetValues(typeof(CFTeam)))
		{
			for (int i = 0; i < ((value == CFTeam.GR) ? match.grCount : match.blCount); i++)
			{
				roster.Add(new Row
				{
					key = value.ToString() + ":" + i,
					name = value.ToString() + " " + CFCharacterRoster.BotLabel(value, i) + " " + (i + 1),
					team = value
				});
			}
		}
		match.SetFreezeMovement(value: false);
		match.SetDisableShooting(value: false);
		lastPlayerAttacker = null;
		lastPlayerAttackFrame = -1;
		if ((bool)results)
		{
			results.SetActive(value: false);
		}
		if ((bool)board)
		{
			board.SetActive(value: false);
		}
		if ((bool)match.PlayerMember && (bool)match.PlayerMember.player)
		{
			match.PlayerMember.player.GetComponent<PlayerControl>().CheckIfCanGrantControl();
		}
		Cursor.lockState = CursorLockMode.Locked;
		Cursor.visible = false;
		Debug.Log($"[CF TDM] Started {match.grCount}/{match.blCount} bots, goal={scoreLimit}, seconds={timeLimit}");
	}

	private Row Find(CFTeamMember member)
	{
		if (!member)
		{
			return null;
		}
		string key = (member.player ? "player" : (member.bot ? (member.team.ToString() + ":" + member.bot.slotIndex) : ""));
		return roster.FirstOrDefault((Row r) => r.key == key);
	}

	public void RecordDeath(CFTeamMember victim, CFTeamMember attacker, bool headshot)
	{
		if (!Running)
		{
			return;
		}
		Row row = Find(victim);
		if (row != null)
		{
			row.deaths++;
		}
		if (!attacker || !victim || !(attacker != victim) || attacker.team == victim.team)
		{
			return;
		}
		Row row2 = Find(attacker);
		if (row2 != null)
		{
			row2.kills++;
			if (headshot)
			{
				row2.headshots++;
			}
		}
	}

	public void NotifyPlayerDamage(CFTeamMember attacker)
	{
		lastPlayerAttacker = attacker;
		lastPlayerAttackFrame = Time.frameCount;
	}

	public void PlayerDied()
	{
		if (Running)
		{
			CFTeamMember cFTeamMember = ((lastPlayerAttackFrame == Time.frameCount) ? lastPlayerAttacker : null);
			RecordDeath(match.PlayerMember, cFTeamMember, (bool)cFTeamMember && match.LastPlayerHeadshot);
			if ((bool)cFTeamMember && cFTeamMember.team != match.playerTeam)
			{
				match.AwardTeamPoint(cFTeamMember.team);
			}
		}
	}

	public void CheckScore()
	{
		if (Running && (match.GRScore >= scoreLimit || match.BLScore >= scoreLimit))
		{
			Finish();
		}
	}

	public void Finish()
	{
		if (Running)
		{
			Running = false;
			Remaining = Mathf.Max(0f, Remaining);
			Result = ((match.GRScore == match.BLScore) ? "HÒA" : (((match.GRScore > match.BLScore) ? "GR" : "BL") + " CHIẾN THẮNG"));
			match.respawn = false;
			match.SetMenu(open: false);
			match.SetFreezeMovement(value: true);
			match.SetDisableShooting(value: true);
			if ((bool)match.PlayerMember && (bool)match.PlayerMember.player)
			{
				PlayerStats player = match.PlayerMember.player;
				player.GetComponent<PlayerControl>().LoseControl();
				InputManager inputManager = player.GetComponent<PlayerDependencies>().InputManager;
				inputManager.Shooting = (inputManager.Aiming = false);
			}
			CFArsenalMenu cFArsenalMenu = UnityEngine.Object.FindAnyObjectByType<CFArsenalMenu>();
			if ((bool)cFArsenalMenu && cFArsenalMenu.IsOpen)
			{
				cFArsenalMenu.Toggle(value: false);
			}
			if ((bool)results)
			{
				results.SetActive(value: true);
			}
			if ((bool)resultLabel)
			{
				resultLabel.text = Result + "   " + match.GRScore + " : " + match.BLScore;
			}
			Cursor.lockState = CursorLockMode.None;
			Cursor.visible = true;
			RefreshBoard();
			if ((bool)board)
			{
				board.SetActive(value: true);
			}
			Debug.Log("[CF TDM] Finished " + Result + " " + match.GRScore + ":" + match.BLScore);
		}
	}

	private void Update()
	{
		if (!match)
		{
			return;
		}
		PageInput();
		if (!Running && (bool)match.PlayerMember && (bool)match.PlayerMember.player)
		{
			PlayerControl component = match.PlayerMember.player.GetComponent<PlayerControl>();
			if (component.IsControllable)
			{
				component.LoseControl();
			}
		}
		if (Running && !PauseMenu.isPaused)
		{
			Remaining = Mathf.Max(0f, Remaining - Time.deltaTime);
			if (Remaining <= 0f)
			{
				Finish();
			}
		}
		int num = Mathf.CeilToInt(Remaining);
		if ((bool)top)
		{
			top.text = $"GR   {match.GRScore}       [ {scoreLimit} ]       {match.BLScore}   BL\n{num / 60:00}:{num % 60:00}  •  TEAM DEATHMATCH";
		}
		if ((bool)board)
		{
			bool flag = !Running || (Keyboard.current != null && Keyboard.current.tabKey.isPressed && !PauseMenu.isPaused && !match.MenuOpen);
			if (board.activeSelf != flag)
			{
				board.SetActive(flag);
			}
			if (flag && Time.unscaledTime >= nextRefresh)
			{
				nextRefresh = Time.unscaledTime + 0.1f;
				RefreshBoard();
			}
		}
	}

	public void ShowScoreboard(bool visible)
	{
		RefreshBoard();
		board.SetActive(visible);
	}

	private void Build()
	{
		Canvas canvas = CFGameUI.Canvas("CF Team Deathmatch HUD", 120, new Vector2(800f, 600f));
		canvas.transform.SetParent(base.transform, worldPositionStays: false);
		if (!GetComponent<CFClassicTopScore>())
		{
			base.gameObject.AddComponent<CFClassicTopScore>();
		}
		BuildClassicBoard(canvas.transform);
		results = CFGameUI.Rect("TDM Results", canvas.transform, new Vector2(0f, -274f), Vector2.zero).gameObject;
		resultLabel = CFGameUI.Text("Winner", results.transform, "", new Vector2(0f, 38f), new Vector2(600f, 25f), 21);
		CFGameUI.Button("Play Again", results.transform, "CHƠI LẠI", new Vector2(-115f, 0f), new Vector2(210f, 34f), delegate
		{
			match.RestartMatch();
			match.RespawnPlayer();
		});
		CFGameUI.Button("Main Menu", results.transform, "VỀ MENU", new Vector2(115f, 0f), new Vector2(210f, 34f), CFPauseExit.Exit);
		results.SetActive(value: false);
	}
}
