using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using CFHUD;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using cowsins;

namespace CFBots;

[DefaultExecutionOrder(1300)]
public class CFNanoCombatHUD : MonoBehaviour
{
	private class Row
	{
		public GameObject root;

		public Text name;

		public Text score;

		public Text deaths;

		public Text ping;

		public Text state;

		public RawImage icon;
	}

	public CFNanoMode mode;

	private CFNanoCombatArt art;

	private CFNanoOriginalHudArt original;

	private CFNanoOriginalDamageHUD originalDamage;

	private Transform ui;

	private GameObject vitals;

	private GameObject board;

	private GameObject damageRoot;

	private RawImage portraitBG;

	private RawImage portraitLine;

	private Image portraitFill;

	private CFClassicHUD.DigitStrip hpDigits;

	private CFClassicHUD.DigitStrip apDigits;

	private CFNanoOriginalKillPresentation originalKills;

	private Text hp;

	private Text ap;

	private Text fps;

	private Text pageLabel;

	private Text localScore;

	private Image focus;

	private RawImage scoreMark;

	private float markEnd;

	private float nextGoal;

	private float averageFPS = 60f;

	private int offset;

	private bool wasTab;

	private bool lastAlive;

	private CFNanoActor lastActor;

	private CFNanoRole lastRole;

	private int lastHero = -1;

	private int lastSpecies = -1;

	private int lastNanoType = -1;

	private string roleKey;

	private readonly List<GameObject> transient = new List<GameObject>();

	private readonly List<Row> rows = new List<Row>();

	private RawImage[] stars;

	private float pendingDamage;

	private int pendingUnits;

	private int nextStar = 1;

	private Coroutine starGenerator;

	public int VisibleRows => rows.Count((Row r) => r.root.activeSelf);

	public int Offset => offset;

	public string DisplayedHP
	{
		get
		{
			if (!hp)
			{
				return "";
			}
			return hp.text;
		}
	}

	public string DisplayedAP
	{
		get
		{
			if (!ap)
			{
				return "";
			}
			return ap.text;
		}
	}

	public string RoleKey => roleKey;

	public int ActiveFlights
	{
		get
		{
			if (!originalDamage)
			{
				return transient.Count((GameObject x) => x);
			}
			return originalDamage.ActiveFlights;
		}
	}

	public bool FeedbackVisible
	{
		get
		{
			if (!(Time.time < markEnd) && (!originalKills || !originalKills.FeedbackVisible))
			{
				if ((bool)originalDamage)
				{
					return originalDamage.FeedbackVisible;
				}
				return false;
			}
			return true;
		}
	}

	public RectTransform HealthReadout
	{
		get
		{
			if (!hp)
			{
				return null;
			}
			return hp.rectTransform;
		}
	}

	public RectTransform ArmorReadout
	{
		get
		{
			if (!ap)
			{
				return null;
			}
			return ap.rectTransform;
		}
	}

	private T Node<T>(GameObject g, int id) where T : Component
	{
		return g.GetComponentsInChildren<CFNanoNativeNode>(includeInactive: true).First((CFNanoNativeNode x) => x.sourceID == id).GetComponent<T>();
	}

	private void Start()
	{
		original = CFNanoOriginalHudArt.Load();
		art = CFNanoCombatArt.Load();
		if (!art)
		{
			Debug.LogError("Missing CF Nano combat HUD art");
			base.enabled = false;
			return;
		}
		Canvas canvas = CFGameUI.Canvas("CF Native Zombie V4 combat HUD", 145, new Vector2(800f, 600f));
		canvas.transform.SetParent(base.transform, worldPositionStays: false);
		canvas.GetComponent<CanvasScaler>().uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
		canvas.pixelPerfect = true;
		ui = canvas.transform;
		vitals = UnityEngine.Object.Instantiate(art.vitals, ui, worldPositionStays: false);
		portraitBG = Node<RawImage>(vitals, 7023);
		portraitLine = Node<RawImage>(vitals, 7022);
		portraitFill = Node<Image>(vitals, 7025);
		hp = Node<Text>(vitals, 7018);
		ap = Node<Text>(vitals, 7019);
		Node<Image>(vitals, 11018).gameObject.SetActive(value: false);
		ConfigureNativeVitals();
		board = CFGameUI.Image("Native Nano4 scoreboard", ui, Vector2.zero, new Vector2(512f, 601f), Color.white, art.board).gameObject;
		board.transform.localScale = Vector3.one * 0.84f;
		board.GetComponent<RectTransform>();
		CFGameUI.Image("Nano board dark backing", board.transform, Vector2.zero, new Vector2(508f, 597f), new Color(0.015f, 0.025f, 0.03f, 0.83f)).transform.SetAsFirstSibling();
		focus = CFGameUI.Image("Local player highlight", board.transform, Vector2.zero, new Vector2(490f, 20f), Color.white, art.focus);
		RectTransform rectTransform = focus.rectTransform;
		Vector2 anchorMin = (focus.rectTransform.anchorMax = new Vector2(0f, 1f));
		rectTransform.anchorMin = anchorMin;
		focus.rectTransform.pivot = new Vector2(0f, 1f);
		CFGameUI.Image("Translated native header", board.transform, new Vector2(0f, 289f), new Vector2(480f, 20f), new Color(0.41f, 0.49f, 0.5f));
		Label("Rank heading", "Vai trò", -229f, 70f);
		Label("Name heading", "Tên", -130f, 120f);
		Label("Role heading", "Trạng thái", -12f, 80f);
		Label("Score heading", "Điểm", 99f, 45f);
		Label("Death heading", "Chết", 143f, 40f);
		Label("Ping heading", "Ping", 196f, 40f);
		for (int i = 0; i < 25; i++)
		{
			GameObject gameObject = UnityEngine.Object.Instantiate(art.row, board.transform, worldPositionStays: false);
			gameObject.name = "Nano score row " + i;
			RectTransform component = gameObject.GetComponent<RectTransform>();
			Vector2 vector2 = (component.pivot = new Vector2(0f, 1f));
			anchorMin = (component.anchorMax = vector2);
			component.anchorMin = anchorMin;
			component.anchoredPosition = new Vector2(0f, -28 - i * 21);
			Row row = new Row
			{
				root = gameObject,
				name = Node<Text>(gameObject, 8265),
				score = Node<Text>(gameObject, 8438),
				deaths = Node<Text>(gameObject, 3911),
				ping = Node<Text>(gameObject, 4417),
				icon = Node<RawImage>(gameObject, 11433)
			};
			int[] array = new int[3] { 10499, 7557, 4803 };
			foreach (int id in array)
			{
				Node<RawImage>(gameObject, id).gameObject.SetActive(value: false);
			}
			row.state = CFGameUI.Text("Nano life state", gameObject.transform, "", new Vector2(12f, 0f), new Vector2(90f, 21f), 12, TextAnchor.MiddleLeft);
			RectTransform rectTransform2 = row.state.rectTransform;
			RectTransform rectTransform3 = row.state.rectTransform;
			vector2 = (row.state.rectTransform.pivot = new Vector2(0f, 1f));
			anchorMin = (rectTransform3.anchorMax = vector2);
			rectTransform2.anchorMin = anchorMin;
			row.state.rectTransform.anchoredPosition = new Vector2(250f, 0f);
			rows.Add(row);
		}
		fps = CFGameUI.Text("FPS below Nano scoreboard", board.transform, "", new Vector2(-165f, -313f), new Vector2(180f, 24f), 12, TextAnchor.MiddleLeft);
		pageLabel = CFGameUI.Text("Nano scoreboard page", board.transform, "", new Vector2(110f, -313f), new Vector2(290f, 24f), 12, TextAnchor.MiddleRight);
		localScore = CFGameUI.Text("Local Nano score", board.transform, "", new Vector2(0f, -278f), new Vector2(470f, 25f), 13, TextAnchor.MiddleLeft);
		board.SetActive(value: false);
		damageRoot = UnityEngine.Object.Instantiate(art.damage, ui, worldPositionStays: false);
		Node<RawImage>(damageRoot, 9113).gameObject.SetActive(value: false);
		stars = new int[5] { 6527, 6485, 6516, 6495, 6543 }.Select((int id2) => Node<RawImage>(damageRoot, id2)).ToArray();
		for (int num = 0; num < 5; num++)
		{
			stars[num].color = Color.clear;
		}
		scoreMark = Raw("Native damage score mark", new Vector2(0f, -130f), new Vector2(122f, 100f), art.score);
		RectTransform rectTransform4 = scoreMark.rectTransform;
		anchorMin = (scoreMark.rectTransform.anchorMax = new Vector2(0.5f, 0.2f));
		rectTransform4.anchorMin = anchorMin;
		scoreMark.rectTransform.anchoredPosition = Vector2.zero;
		scoreMark.gameObject.SetActive(value: false);
		originalDamage = base.gameObject.AddComponent<CFNanoOriginalDamageHUD>();
		originalDamage.Initialize(mode, stars, Node<RectTransform>(damageRoot, 9113));
		originalKills = GetComponent<CFNanoOriginalKillPresentation>() ?? base.gameObject.AddComponent<CFNanoOriginalKillPresentation>();
		originalKills.Initialize(mode);
		Text Label(string name, string text, float x, float width)
		{
			return CFGameUI.Text(name, board.transform, text, new Vector2(x, 289f), new Vector2(width, 19f), 12, TextAnchor.MiddleLeft);
		}
	}

	private void ConfigureNativeVitals()
	{
		CFClassicHUD cFClassicHUD = UnityEngine.Object.FindAnyObjectByType<CFClassicHUD>();
		Text[] array = new Text[2] { hp, ap };
		foreach (Text obj in array)
		{
			RectTransform rectTransform = obj.rectTransform;
			Vector2 anchorMin = (rectTransform.anchorMax = new Vector2(0f, 1f));
			rectTransform.anchorMin = anchorMin;
			rectTransform.pivot = new Vector2(0.5f, 0.5f);
			rectTransform.anchoredPosition = new Vector2(0f, -11f);
			rectTransform.sizeDelta = new Vector2(160f, 11f);
			obj.alignment = TextAnchor.UpperRight;
			obj.horizontalOverflow = HorizontalWrapMode.Overflow;
			obj.verticalOverflow = VerticalWrapMode.Overflow;
		}
		if ((bool)cFClassicHUD && (bool)cFClassicHUD.healthDigits)
		{
			Text text = hp;
			bool flag = (ap.enabled = false);
			text.enabled = flag;
			hpDigits = NativeVitalsDigits(hp.transform.parent, cFClassicHUD.healthDigits);
			apDigits = NativeVitalsDigits(ap.transform.parent, cFClassicHUD.healthDigits);
			return;
		}
		array = new Text[2] { hp, ap };
		foreach (Text obj2 in array)
		{
			obj2.fontSize = 16;
			obj2.rectTransform.sizeDelta = new Vector2(60f, 20f);
			obj2.rectTransform.pivot = new Vector2(1f, 0.5f);
			obj2.rectTransform.anchoredPosition = new Vector2(80f, -13f);
		}
	}

	private CFClassicHUD.DigitStrip NativeVitalsDigits(Transform parent, Texture2D atlas)
	{
		RectTransform rectTransform = CFGameUI.Rect("Native right-aligned HP/AP digits", parent, new Vector2(80f, -21f), new Vector2(60f, 16f));
		Vector2 anchorMin = (rectTransform.anchorMax = new Vector2(0f, 1f));
		rectTransform.anchorMin = anchorMin;
		rectTransform.pivot = Vector2.zero;
		CFClassicHUD.DigitStrip digitStrip = new CFClassicHUD.DigitStrip
		{
			cells = new RawImage[8],
			cellWidth = 12f,
			height = 16f,
			maxWidth = 60f
		};
		for (int i = 0; i < 8; i++)
		{
			RectTransform rectTransform2 = CFGameUI.Rect("Native health digit " + i, rectTransform, Vector2.zero, new Vector2(10f, 16f));
			Vector2 vector2 = (rectTransform2.pivot = Vector2.zero);
			anchorMin = (rectTransform2.anchorMax = vector2);
			rectTransform2.anchorMin = anchorMin;
			digitStrip.cells[i] = rectTransform2.gameObject.AddComponent<RawImage>();
			digitStrip.cells[i].texture = atlas;
			digitStrip.cells[i].raycastTarget = false;
		}
		return digitStrip;
	}

	private RawImage Raw(string name, Vector2 pos, Vector2 size, Texture texture)
	{
		RawImage rawImage = CFGameUI.Rect(name, ui, pos, size).gameObject.AddComponent<RawImage>();
		rawImage.texture = texture;
		rawImage.material = art.additive;
		rawImage.raycastTarget = false;
		return rawImage;
	}

	public string ResolveRole(CFNanoActor p)
	{
		if ((bool)p.ZombieStage?.hpBackground)
		{
			return p.ZombieStage.resource;
		}
		if (p.ZombieStage != null)
		{
			string key = p.ZombieStage.resource;
			switch (key)
			{
			case "RedNano":
			case "RedNanoClassic":
				key = "Nano";
				break;
			case "HulkNano":
				key = "Hulk";
				break;
			case "CrazyNano":
				key = "Crazy";
				break;
			case "PsychoNano":
				key = "Psycho";
				break;
			}
			if (art.roles.Any((CFNanoCombatArt.Role x) => x.name == key))
			{
				return key;
			}
		}
		if (p.Role == CFNanoRole.MasterTerminator)
		{
			return "GrandTerminator";
		}
		if (p.Role == CFNanoRole.Terminator)
		{
			return "Terminator";
		}
		if (p.Zombie)
		{
			if (p.Species != 1)
			{
				if (p.Species != 2)
				{
					return "Nano";
				}
				return "Crazy";
			}
			return "Hulk";
		}
		if (p.HeroProfile != null)
		{
			string s = p.HeroProfile.kind.ToString();
			if (s == "Savior")
			{
				s = "Hero";
			}
			else if (s == "WomanHumanBoss")
			{
				s = "HeroWoman";
			}
			else if (s == "MasterHumanHero")
			{
				s = "MasterHero";
			}
			else if (s == "DevilHunter")
			{
				s = "MasterHunter";
			}
			if (!art.roles.Any((CFNanoCombatArt.Role x) => x.name == s))
			{
				if (p.HeroProfile.kind != CFNanoHeroKind.Savior)
				{
					if (!p.HeroProfile.female)
					{
						return "HumanBoss";
					}
					return "HeroWoman";
				}
				return "Hero";
			}
			return s;
		}
		return "NewSwat";
	}

	private string BoardRole(CFNanoActor a)
	{
		if (a.Dead && !a.Permanent && a.Zombie)
		{
			return "Respawn";
		}
		if (a.Role == CFNanoRole.MasterTerminator)
		{
			return "GrandTerminator";
		}
		if (a.Role == CFNanoRole.Terminator)
		{
			return "Terminator";
		}
		if (a.Zombie)
		{
			return "Infected";
		}
		if (a.Role == CFNanoRole.Hero)
		{
			string text = a.HeroProfile?.kind.ToString();
			if (!art.FindIcon(text))
			{
				return "Savior";
			}
			return text;
		}
		return "";
	}

	private void LateUpdate()
	{
		if (!art || !mode || !mode.PlayerActor || !vitals)
		{
			return;
		}
		CFNanoActor playerActor = mode.PlayerActor;
		averageFPS = Mathf.Lerp(averageFPS, 1f / Mathf.Max(0.0001f, Time.unscaledDeltaTime), 1f - Mathf.Exp(-3f * Time.unscaledDeltaTime));
		if (lastActor != playerActor || lastRole != playerActor.Role || lastHero != playerActor.HeroIndex || lastSpecies != playerActor.Species || lastNanoType != playerActor.NanoType)
		{
			lastNanoType = playerActor.NanoType;
			lastActor = playerActor;
			lastRole = playerActor.Role;
			lastHero = playerActor.HeroIndex;
			lastSpecies = playerActor.Species;
			roleKey = ResolveRole(playerActor);
			CFNanoCombatArt.Role role = art.FindRole(roleKey);
			portraitBG.texture = role.background;
			portraitLine.texture = role.line;
			portraitFill.sprite = role.effect;
			if ((bool)playerActor.ZombieStage?.hpBackground)
			{
				portraitBG.texture = playerActor.ZombieStage.hpBackground;
				portraitLine.texture = playerActor.ZombieStage.hpLine;
				portraitFill.sprite = playerActor.ZombieStage.hpEffect;
			}
			if (playerActor.HeroProfile != null)
			{
				CFNanoOriginalHudArt.Entry entry = (original ? original.Hero(playerActor.HeroProfile.kind) : null);
				if (entry != null)
				{
					portraitBG.texture = entry.hpBackground;
					portraitLine.texture = entry.hpLine;
					portraitFill.sprite = entry.hpEffect;
				}
			}
			if (playerActor.Role == CFNanoRole.Soldier)
			{
				CFCharacterRoster.Side side = CFCharacterRoster.SelectedSide(playerActor.AppearanceTeam);
				if (side != null && (bool)side.hpBackground && (bool)side.hpFill && (bool)side.hpLine)
				{
					portraitBG.texture = side.hpBackground.texture;
					portraitLine.texture = side.hpLine.texture;
					portraitFill.sprite = side.hpFill;
				}
			}
			ResetDamage();
		}
		if (lastAlive != playerActor.Alive)
		{
			lastAlive = playerActor.Alive;
			ResetDamage();
		}
		hp.text = Mathf.CeilToInt(playerActor.DisplayHP).ToString();
		ap.text = Mathf.CeilToInt(playerActor.AP).ToString();
		hpDigits?.Set(Mathf.CeilToInt(playerActor.DisplayHP));
		apDigits?.Set(Mathf.CeilToInt(playerActor.AP));
		float num = ((playerActor.MaxHP > 0f) ? (Mathf.Clamp01(playerActor.HP / playerActor.MaxHP) * 100f) : 0f);
		portraitFill.fillAmount = 0.175f + num * 0.00825f;
		portraitFill.color = ((num > 60f) ? ((Color)new Color32(60, 150, 90, byte.MaxValue)) : ((num > 30f) ? ((Color)new Color32(190, 115, 25, byte.MaxValue)) : ((Color)new Color32(185, 35, 15, byte.MaxValue))));
		if (playerActor.HP > 0f && num <= 30f)
		{
			Color color = portraitFill.color;
			color.a = Mathf.Lerp(0.35f, 1f, Mathf.PingPong(Time.unscaledTime * 3f, 1f));
			portraitFill.color = color;
		}
		if (!playerActor.Alive)
		{
			portraitFill.color = Color.clear;
		}
		vitals.SetActive(value: true);
		damageRoot.SetActive(playerActor.Alive && !playerActor.Zombie);
		scoreMark.gameObject.SetActive(Time.time < markEnd && playerActor.Alive && !playerActor.Zombie);
		Keyboard current = Keyboard.current;
		bool flag = current != null && current.tabKey.isPressed && !PauseMenu.isPaused;
		board.SetActive(flag);
		if (flag)
		{
			CFNanoActor[] array = (from a in mode.Actors
				where a
				orderby a.NanoScore descending, a.Deaths, a.Index
				select a).ToArray();
			if (!wasTab)
			{
				offset = Array.IndexOf(array, playerActor) / 25 * 25;
			}
			float num2 = Mouse.current?.scroll.ReadValue().y ?? 0f;
			if (num2 != 0f)
			{
				offset += ((num2 < 0f) ? 5 : (-5));
			}
			if (current.pageDownKey.wasPressedThisFrame)
			{
				offset += 25;
			}
			if (current.pageUpKey.wasPressedThisFrame)
			{
				offset -= 25;
			}
			offset = Mathf.Clamp(offset, 0, Mathf.Max(0, array.Length - 25));
			focus.gameObject.SetActive(value: false);
			for (int num3 = 0; num3 < 25; num3++)
			{
				Row row = rows[num3];
				int num4 = offset + num3;
				row.root.SetActive(num4 < array.Length);
				if (num4 < array.Length)
				{
					CFNanoActor cFNanoActor = array[num4];
					row.name.text = (cFNanoActor.IsPlayer ? "Bạn" : cFNanoActor.name);
					row.name.color = (cFNanoActor.IsPlayer ? new Color(1f, 0.84f, 0.35f) : (cFNanoActor.Permanent ? Color.gray : (cFNanoActor.Zombie ? new Color(1f, 0.35f, 0.3f) : new Color(0.65f, 0.9f, 1f))));
					row.state.text = (cFNanoActor.Permanent ? "Đã loại" : (cFNanoActor.Dead ? ("Hồi sinh " + Mathf.CeilToInt(Mathf.Max(0f, cFNanoActor.RespawnAt - Time.time))) : (cFNanoActor.Zombie ? "Zombie" : ((cFNanoActor.Role == CFNanoRole.Hero) ? "Hero" : "Người"))));
					row.state.color = (cFNanoActor.Permanent ? Color.gray : Color.white);
					row.score.text = cFNanoActor.NanoScore.ToString();
					row.deaths.text = cFNanoActor.Deaths.ToString();
					row.ping.text = (cFNanoActor.Permanent ? "—" : "0");
					Texture2D texture2D = ((cFNanoActor.HeroProfile == null || !original) ? null : original.Hero(cFNanoActor.HeroProfile.kind)?.scoreIcon);
					row.icon.texture = (texture2D ? texture2D : art.FindIcon(BoardRole(cFNanoActor)));
					row.icon.enabled = row.icon.texture;
					row.icon.color = (cFNanoActor.Permanent ? Color.gray : Color.white);
					if (cFNanoActor.IsPlayer)
					{
						focus.gameObject.SetActive(value: true);
						focus.rectTransform.anchoredPosition = new Vector2(15f, -28 - num3 * 21);
					}
				}
			}
			fps.text = Mathf.RoundToInt(averageFPS) + " FPS";
			pageLabel.text = offset + 1 + "–" + Mathf.Min(offset + 25, array.Length) + " / " + array.Length + " · Cuộn / PgUp PgDn";
			localScore.text = "Bạn: " + playerActor.NanoScore + " điểm · " + playerActor.Kills + " hạ · " + playerActor.Deaths + " chết · " + Mathf.FloorToInt(playerActor.DamageTotal) + " sát thương";
		}
		wasTab = flag;
	}

	public void ResetDamage()
	{
		if ((bool)originalDamage)
		{
			originalDamage.ResetPresentation();
		}
		StopAllCoroutines();
		pendingDamage = 0f;
		pendingUnits = 0;
		nextStar = 1;
		starGenerator = null;
		if (stars != null)
		{
			RawImage[] array = stars;
			for (int i = 0; i < array.Length; i++)
			{
				array[i].color = Color.clear;
			}
		}
		foreach (GameObject item in transient)
		{
			if ((bool)item)
			{
				UnityEngine.Object.Destroy(item);
			}
		}
		transient.Clear();
		markEnd = (nextGoal = 0f);
	}

	public void Damage(float amount, int points, CFNanoDamageStyle style = CFNanoDamageStyle.Normal)
	{
		if ((bool)originalDamage)
		{
			originalDamage.Damage(amount, points, style);
		}
		else
		{
			if (!art || stars == null || amount <= 0f)
			{
				return;
			}
			pendingDamage += amount;
			int num = Mathf.FloorToInt(pendingDamage / 100f);
			pendingDamage -= num * 100;
			pendingUnits += num;
			if (points > 0)
			{
				while (pendingUnits > 10)
				{
					pendingUnits -= 10;
				}
				nextStar = 1;
				RawImage[] array = stars;
				for (int i = 0; i < array.Length; i++)
				{
					array[i].color = Color.clear;
				}
				markEnd = Time.time + 1.2f;
				if (Time.time >= nextGoal)
				{
					nextGoal = Time.time + 0.2f;
					StartCoroutine(Goal());
				}
			}
			if (pendingUnits > 0 && starGenerator == null)
			{
				starGenerator = StartCoroutine(StarGenerator());
			}
		}
	}

	private IEnumerator StarGenerator()
	{
		while (pendingUnits > 0)
		{
			bool flag = pendingUnits >= 5;
			pendingUnits -= ((!flag) ? 1 : 5);
			int index = ((!flag) ? nextStar : 0);
			if (!flag)
			{
				nextStar++;
				if (nextStar > 4)
				{
					nextStar = 0;
				}
			}
			StartCoroutine(Fly(index, flag, reset: false));
			yield return new WaitForSeconds(UnityEngine.Random.Range(0.01f, 0.05f));
		}
		starGenerator = null;
	}

	private IEnumerator Fly(int index, bool big, bool reset)
	{
		RawImage raw = Raw("Native damage star flight", Vector2.zero, new Vector2(100f, 100f), art.star);
		transient.Add(raw.gameObject);
		Vector3 start = raw.transform.position;
		Vector3 target = stars[index].transform.position;
		float t = 0f;
		while (t < 0.25f)
		{
			t += Time.deltaTime;
			float num = Mathf.Clamp01(t / 0.25f);
			raw.transform.position = Vector3.Lerp(start, target, num * num);
			raw.rectTransform.localScale = Vector3.one * Mathf.Lerp(1f, 0.56f, num);
			yield return null;
		}
		if (reset)
		{
			RawImage[] array = stars;
			for (int i = 0; i < array.Length; i++)
			{
				array[i].color = Color.clear;
			}
		}
		else
		{
			stars[index].texture = (big ? art.star500 : art.star100);
			stars[index].color = Color.white;
		}
		transient.Remove(raw.gameObject);
		UnityEngine.Object.Destroy(raw.gameObject);
	}

	private IEnumerator Goal()
	{
		yield return new WaitForSeconds(0.2f);
		RawImage raw = Raw("Native score goal flight", Vector2.zero, new Vector2(56f, 50f), art.goal);
		transient.Add(raw.gameObject);
		Vector3 start = Node<RectTransform>(damageRoot, 6533).position;
		Vector3 end = Node<RectTransform>(damageRoot, 9113).position + (Vector3)(UnityEngine.Random.insideUnitCircle * 35f);
		raw.transform.position = start;
		float t = 0f;
		while (t < 0.5f)
		{
			t += Time.deltaTime;
			raw.transform.position = Vector3.Lerp(start, end, Mathf.Clamp01(t / 0.5f));
			raw.color = new Color(1f, 1f, 1f, Mathf.Clamp01(t / 0.2f));
			yield return null;
		}
		transient.Remove(raw.gameObject);
		UnityEngine.Object.Destroy(raw.gameObject);
	}

	public void Kill(int streak, bool qualifiedHeroKill = false, CFNanoActor victim = null)
	{
		if ((bool)originalKills)
		{
			originalKills.PlayKill(mode.PlayerActor, streak, qualifiedHeroKill, victim);
		}
		markEnd = 0f;
	}
}
