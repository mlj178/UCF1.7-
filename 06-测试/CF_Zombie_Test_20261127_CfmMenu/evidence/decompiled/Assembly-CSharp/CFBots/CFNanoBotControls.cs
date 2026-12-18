using System;
using System.Collections.Generic;
using System.Linq;
using CFPort;
using CFZombiePort;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using cowsins;

namespace CFBots;

[DefaultExecutionOrder(1450)]
public sealed class CFNanoBotControls : MonoBehaviour
{
	private sealed class PreviewTrack
	{
		private readonly CFNanoActor actor;

		private readonly CFZombiePort.CFCharacterPlayer zombie;

		private readonly CFPort.CFCharacterPlayer human;

		private readonly Dictionary<string, Vector2Int> clips = new Dictionary<string, Vector2Int>(StringComparer.OrdinalIgnoreCase);

		private readonly int oldLibrary;

		private readonly int oldClip;

		private readonly bool oldAuto;

		private readonly bool oldLoop;

		private readonly float oldSpeed;

		private string selected;

		private float time;

		public bool Alive
		{
			get
			{
				if (!zombie)
				{
					return human;
				}
				return true;
			}
		}

		public PreviewTrack(CFNanoActor a)
		{
			actor = a;
			if ((bool)a.Visual)
			{
				zombie = a.Visual.GetComponent<CFZombiePort.CFCharacterPlayer>();
			}
			else if ((bool)a.Bot && (bool)a.Bot.animationPlayer)
			{
				human = a.Bot.animationPlayer.native;
			}
			if ((bool)zombie)
			{
				oldLibrary = zombie.libraryIndex;
				oldClip = zombie.clipIndex;
				oldAuto = zombie.playAutomatically;
				oldLoop = zombie.loop;
				oldSpeed = zombie.speed;
				for (int i = 0; i < zombie.libraries.Length; i++)
				{
					for (int j = 0; j < zombie.libraries[i].clipNames.Length; j++)
					{
						clips.TryAdd(zombie.libraries[i].clipNames[j], new Vector2Int(i, j));
					}
				}
				zombie.playAutomatically = false;
			}
			else
			{
				if (!human)
				{
					return;
				}
				oldLibrary = human.libraryIndex;
				oldClip = human.clipIndex;
				oldAuto = human.playAutomatically;
				oldLoop = human.loop;
				oldSpeed = human.speed;
				for (int k = 0; k < human.libraries.Length; k++)
				{
					for (int l = 0; l < human.libraries[k].clipNames.Length; l++)
					{
						clips.TryAdd(human.libraries[k].clipNames[l], new Vector2Int(k, l));
					}
				}
				human.playAutomatically = false;
			}
		}

		public static IEnumerable<string> Names(CFNanoActor a)
		{
			if ((bool)a.Visual)
			{
				CFZombiePort.CFCharacterPlayer component = a.Visual.GetComponent<CFZombiePort.CFCharacterPlayer>();
				if (!component)
				{
					yield break;
				}
				CFZombiePort.CFMotionLibrary[] libraries = component.libraries;
				foreach (CFZombiePort.CFMotionLibrary cFMotionLibrary in libraries)
				{
					string[] clipNames = cFMotionLibrary.clipNames;
					for (int j = 0; j < clipNames.Length; j++)
					{
						yield return clipNames[j];
					}
				}
			}
			else
			{
				if (!a.Bot || !a.Bot.animationPlayer || !a.Bot.animationPlayer.native)
				{
					yield break;
				}
				CFPort.CFMotionLibrary[] libraries2 = a.Bot.animationPlayer.native.libraries;
				foreach (CFPort.CFMotionLibrary cFMotionLibrary2 in libraries2)
				{
					string[] clipNames = cFMotionLibrary2.clipNames;
					for (int j = 0; j < clipNames.Length; j++)
					{
						yield return clipNames[j];
					}
				}
			}
		}

		public bool Matches(CFNanoActor a)
		{
			if (!a || !Alive)
			{
				return false;
			}
			if (!a.Visual)
			{
				if ((bool)a.Bot && (bool)a.Bot.animationPlayer)
				{
					return human == a.Bot.animationPlayer.native;
				}
				return false;
			}
			return zombie == a.Visual.GetComponent<CFZombiePort.CFCharacterPlayer>();
		}

		private string Resolve(string motion, bool exact)
		{
			if (string.IsNullOrEmpty(motion))
			{
				return null;
			}
			if (exact)
			{
				if (!clips.ContainsKey(motion))
				{
					return null;
				}
				return motion;
			}
			string text = (actor.HeroRuntime ? actor.HeroRuntime.ActivePose : (actor.HeroProfile?.pose ?? ((!actor.Zombie) ? actor.Bot.animationPlayer.pose : ((actor.Role == CFNanoRole.NanoGhost && actor.Species == 0) ? "Bossknife" : "nano"))));
			List<string> list = new List<string>();
			if (motion.StartsWith("M-shoot-", StringComparison.OrdinalIgnoreCase) && actor.Zombie)
			{
				list.Add("M-combo1_" + text);
				list.Add("M-bigshot_" + text);
			}
			else if (motion.IndexOf("M4A1", StringComparison.OrdinalIgnoreCase) >= 0)
			{
				list.Add(motion.Replace("M4A1", text));
			}
			if (actor.Zombie || actor.Role == CFNanoRole.Hero)
			{
				list.Add(motion + "-" + text);
			}
			list.Add(motion);
			return list.FirstOrDefault(clips.ContainsKey);
		}

		public bool Sample(string motion, bool exact, bool paused, float speed)
		{
			if (!Alive)
			{
				return false;
			}
			string text = Resolve(motion, exact);
			if (text == null)
			{
				return false;
			}
			if ((bool)human && !exact && (bool)actor && (bool)actor.Bot && (bool)actor.Bot.animationPlayer)
			{
				CFBotAnimation animationPlayer = actor.Bot.animationPlayer;
				if (selected != text)
				{
					animationPlayer.BeginPreview(text);
					selected = text;
				}
				animationPlayer.PreviewPaused = paused;
				animationPlayer.PreviewSpeed = speed;
				return true;
			}
			bool flag = selected != text;
			bool flag2 = (zombie ? (!string.Equals(zombie.CurrentClip, text, StringComparison.OrdinalIgnoreCase)) : (!string.Equals(human.CurrentClip, text, StringComparison.OrdinalIgnoreCase)));
			if (flag || flag2)
			{
				selected = text;
				if (flag)
				{
					time = 0f;
				}
				Vector2Int vector2Int = clips[text];
				if ((bool)zombie)
				{
					zombie.Play(vector2Int.x, vector2Int.y);
				}
				else
				{
					human.Play(vector2Int.x, vector2Int.y);
				}
			}
			if ((bool)zombie)
			{
				zombie.playAutomatically = false;
			}
			else
			{
				human.playAutomatically = false;
			}
			if (!paused)
			{
				time += Time.deltaTime * speed;
			}
			float num = (zombie ? zombie.Duration : human.Duration);
			float seconds = ((num > 0f) ? Mathf.Repeat(time, num) : 0f);
			if ((bool)zombie)
			{
				zombie.Sample(seconds);
			}
			else
			{
				human.Sample(seconds);
			}
			return true;
		}

		public void Restore()
		{
			if ((bool)actor && !actor.Alive)
			{
				if ((bool)zombie && (bool)actor.Visual && actor.Visual.GetComponent<CFZombiePort.CFCharacterPlayer>() == zombie)
				{
					zombie.playAutomatically = true;
					zombie.loop = false;
					zombie.speed = 1f;
					return;
				}
				if ((bool)human && (bool)actor.Bot && (bool)actor.Bot.animationPlayer && actor.Bot.animationPlayer.Dead)
				{
					human.playAutomatically = oldAuto;
					return;
				}
			}
			if ((bool)zombie)
			{
				zombie.Play(oldLibrary, oldClip);
				zombie.loop = oldLoop;
				zombie.speed = oldSpeed;
				zombie.playAutomatically = oldAuto;
				if ((bool)actor && (bool)actor.Visual)
				{
					actor.Visual.ResumeTrainingAnimation();
				}
			}
			else if ((bool)human)
			{
				human.Play(oldLibrary, oldClip);
				human.loop = oldLoop;
				human.speed = oldSpeed;
				human.playAutomatically = oldAuto;
				if ((bool)actor && (bool)actor.Bot && (bool)actor.Bot.animationPlayer)
				{
					actor.Bot.animationPlayer.EndPreview();
					actor.Bot.animationPlayer.Locomotion(Vector3.zero, run: false);
				}
			}
		}
	}

	public CFNanoMode mode;

	private GameObject panel;

	private CanvasGroup legacyGroup;

	private bool addedLegacyGroup;

	private float legacyAlpha;

	private bool legacyInteractable;

	private bool legacyRaycasts;

	private int pendingBots;

	private int pendingInitial;

	private float nextLabels;

	private readonly List<Action> refresh = new List<Action>();

	private readonly Dictionary<CFNanoActor, PreviewTrack> tracks = new Dictionary<CFNanoActor, PreviewTrack>();

	private readonly List<CFNanoActor> remove = new List<CFNanoActor>();

	private Text motionLabel;

	private Text previewStatus;

	private static readonly string[] Scopes = new string[4] { "Tất cả bot", "Bot lính", "Bot zombie", "Bot hero" };

	private static readonly string[] StandardNames = new string[25]
	{
		"Đứng nghỉ", "Đi tới", "Đi lùi", "Đi trái", "Đi phải", "Chạy tới", "Chạy lùi", "Chạy trái", "Chạy phải", "Ngồi nghỉ",
		"Ngồi đi tới", "Ngồi đi lùi", "Ngồi đi trái", "Ngồi đi phải", "Nhảy", "Bắn / cào", "Nạp đạn", "Dính đạn trước", "Dính đạn sau", "Chết hướng trước",
		"Chết hướng sau", "Chết hướng trái", "Chết hướng phải", "Chết headshot", "Chết khi ngồi"
	};

	public static CFNanoBotControls Active { get; private set; }

	public bool MenuOpen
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

	public int PreviewScope { get; private set; }

	public bool UseNativeMotionList { get; private set; }

	public string NativeMotion { get; private set; }

	public string LastPreviewStatus { get; private set; } = "Chưa bật test animation";

	public int PreviewedBotCount => tracks.Count;

	public string[] NativeMotions { get; private set; } = Array.Empty<string>();

	private CFBotMatch Match
	{
		get
		{
			if (!mode)
			{
				return null;
			}
			return mode.Match;
		}
	}

	private IEnumerable<CFNanoActor> Bots
	{
		get
		{
			if (!mode)
			{
				return Enumerable.Empty<CFNanoActor>();
			}
			return mode.Actors.Where((CFNanoActor a) => (bool)a && (bool)a.Bot);
		}
	}

	public static bool AttacksAllowed(CFNanoActor actor)
	{
		if (!actor || !actor.Bot || !actor.Mode || !actor.Mode.Match)
		{
			return true;
		}
		if (!actor.Mode.Match.DisableShooting)
		{
			return !actor.Mode.Match.AnimationTestActive;
		}
		return false;
	}

	public static bool DamageAllowed(CFNanoActor victim, CFNanoActor attacker)
	{
		return AttacksAllowed(attacker);
	}

	public static bool MovementAllowed(CFNanoActor actor)
	{
		if (!actor || !actor.Bot || !actor.Mode || !actor.Mode.Match)
		{
			return true;
		}
		if (!actor.Mode.Match.FreezeMovement)
		{
			return !actor.Mode.Match.AnimationTestActive;
		}
		return false;
	}

	public static bool IsPreviewing(CFNanoActor actor)
	{
		if ((bool)Active && (bool)actor && (bool)actor.Bot && actor.Alive && actor.Mode == Active.mode && actor.Mode.Match.AnimationTestActive)
		{
			return Active.InScope(actor);
		}
		return false;
	}

	private void Awake()
	{
		Active = this;
	}

	private void Start()
	{
		if (!mode)
		{
			mode = GetComponent<CFNanoMode>();
		}
		if (!mode || !Match)
		{
			base.enabled = false;
			return;
		}
		pendingBots = mode.config.bots;
		pendingInitial = mode.config.initialZombies;
		BuildUI();
	}

	private bool InScope(CFNanoActor a)
	{
		if (PreviewScope != 0 && (PreviewScope != 1 || a.Role != CFNanoRole.Soldier) && (PreviewScope != 2 || !a.Zombie))
		{
			if (PreviewScope == 3)
			{
				return a.Role == CFNanoRole.Hero;
			}
			return false;
		}
		return true;
	}

	public void SetMenu(bool open)
	{
		if (!panel || MenuOpen == open || !Match)
		{
			return;
		}
		if (open)
		{
			mode.CloseWeaponMenus();
			Match.SetMenu(open: true);
			Transform transform = Match.transform.Find("CF Bot HUD/CF Bot Settings");
			if ((bool)transform)
			{
				legacyGroup = transform.GetComponent<CanvasGroup>();
				addedLegacyGroup = !legacyGroup;
				if (!legacyGroup)
				{
					legacyGroup = transform.gameObject.AddComponent<CanvasGroup>();
				}
				legacyAlpha = legacyGroup.alpha;
				legacyInteractable = legacyGroup.interactable;
				legacyRaycasts = legacyGroup.blocksRaycasts;
				legacyGroup.alpha = 0f;
				legacyGroup.interactable = false;
				legacyGroup.blocksRaycasts = false;
			}
			pendingBots = mode.config.bots;
			pendingInitial = mode.config.initialZombies;
			RebuildNativeMotions();
		}
		else
		{
			RestoreLegacyPanel();
			Match.SetMenu(open: false);
			if (PauseMenu.isPaused)
			{
				Cursor.lockState = CursorLockMode.None;
				Cursor.visible = true;
			}
		}
		panel.SetActive(open);
		RefreshLabels();
	}

	private void RestoreLegacyPanel()
	{
		if ((bool)legacyGroup)
		{
			legacyGroup.alpha = legacyAlpha;
			legacyGroup.interactable = legacyInteractable;
			legacyGroup.blocksRaycasts = legacyRaycasts;
			if (addedLegacyGroup)
			{
				UnityEngine.Object.Destroy(legacyGroup);
			}
			legacyGroup = null;
			addedLegacyGroup = false;
		}
	}

	private void Update()
	{
		if (!mode || !Match)
		{
			return;
		}
		if (mode.Phase == CFNanoPhase.Finished)
		{
			if (MenuOpen)
			{
				SetMenu(open: false);
			}
			return;
		}
		if (!PauseMenu.isPaused && Keyboard.current != null && Keyboard.current.f7Key.wasPressedThisFrame)
		{
			SetMenu(!MenuOpen);
		}
		if (MenuOpen && PauseMenu.isPaused)
		{
			SetMenu(open: false);
		}
	}

	public void SetFreezeMovement(bool value)
	{
		if (!Match)
		{
			return;
		}
		Match.SetFreezeMovement(value);
		if (value)
		{
			foreach (CFNanoActor bot in Bots)
			{
				StopMovement(bot);
			}
		}
		RefreshLabels();
	}

	public void SetDisableShooting(bool value)
	{
		if ((bool)Match)
		{
			Match.SetDisableShooting(value);
			RefreshLabels();
		}
	}

	public void SetAnimationTest(bool value)
	{
		if (!Match)
		{
			return;
		}
		Match.SetAnimationTest(value);
		foreach (CFNanoActor bot in Bots)
		{
			if ((bool)bot.Bot.animationPlayer)
			{
				bot.Bot.animationPlayer.EndPreview();
			}
		}
		RestoreTracks();
		if (value)
		{
			RebuildNativeMotions();
			foreach (CFNanoActor bot2 in Bots)
			{
				StopMovement(bot2);
			}
		}
		RefreshLabels();
	}

	public void SetAnimationPaused(bool value)
	{
		if ((bool)Match)
		{
			Match.SetAnimationPaused(value);
		}
		RefreshLabels();
	}

	public void SetAnimationSpeed(float value)
	{
		if ((bool)Match)
		{
			Match.SetAnimationSpeed(value);
		}
		RefreshLabels();
	}

	public void SelectAnimation(int direction)
	{
		if (!Match)
		{
			return;
		}
		if (UseNativeMotionList)
		{
			RebuildNativeMotions();
			if (NativeMotions.Length != 0)
			{
				int num = Array.IndexOf(NativeMotions, NativeMotion);
				NativeMotion = NativeMotions[(num + direction + NativeMotions.Length) % NativeMotions.Length];
			}
		}
		else
		{
			Match.SelectAnimation(Match.AnimationIndex + direction);
		}
		Replay();
	}

	public void SetPreviewMotion(string sourceClip)
	{
		UseNativeMotionList = true;
		NativeMotion = sourceClip;
		if ((bool)Match && !Match.AnimationTestActive)
		{
			SetAnimationTest(value: true);
		}
		Replay();
	}

	public void SetPreviewScope(int scope)
	{
		PreviewScope = Mathf.Clamp(scope, 0, 3);
		RebuildNativeMotions();
		Replay();
	}

	public void SetUseNativeMotionList(bool value)
	{
		UseNativeMotionList = value;
		RebuildNativeMotions();
		Replay();
	}

	public void Replay()
	{
		RestoreTracks();
		if ((bool)Match && Match.AnimationTestActive)
		{
			foreach (CFNanoActor bot in Bots)
			{
				StopMovement(bot);
				if ((bool)bot.Bot.animationPlayer)
				{
					bot.Bot.animationPlayer.EndPreview();
				}
			}
		}
		RefreshLabels();
	}

	public void SetArmorMode(int value)
	{
		if (!Match)
		{
			return;
		}
		Match.SetArmorMode(value);
		foreach (CFNanoActor item in Bots.Where((CFNanoActor a) => a.Alive))
		{
			item.AP = ((item.Role == CFNanoRole.Soldier && Match.ArmorMode > 0) ? 100 : 0);
			item.SyncHealth();
		}
		RefreshLabels();
	}

	public void RestoreVitals()
	{
		if (!Match)
		{
			return;
		}
		foreach (CFNanoActor item in Bots.Where((CFNanoActor a) => a.Alive))
		{
			item.HP = item.MaxHP;
			item.AP = ((item.Role == CFNanoRole.Soldier && Match.ArmorMode > 0) ? 100 : 0);
			item.NanoArmor = item.Role == CFNanoRole.Soldier && mode.config.nanoArmor;
			item.Bot.RestoreVitals();
			Match.ApplyArmorOptions(item.Bot);
			item.SyncHealth();
		}
		RefreshLabels();
	}

	public void SetNanoArmor(bool value)
	{
		if (!mode)
		{
			return;
		}
		mode.config.nanoArmor = value;
		foreach (CFNanoActor item in Bots.Where((CFNanoActor a) => a.Alive && a.Role == CFNanoRole.Soldier))
		{
			item.NanoArmor = value;
		}
		RefreshLabels();
	}

	public void SetDifficulty(float value)
	{
		if (!Match)
		{
			return;
		}
		Match.ability = Mathf.Clamp01(value);
		foreach (CFNanoActor bot in Bots)
		{
			bot.Bot.abilityLevel = Match.ability;
		}
		RefreshLabels();
	}

	public void SetAppearanceTeam(CFTeam team)
	{
		if ((bool)mode && (bool)mode.PlayerActor)
		{
			mode.PlayerActor.AppearanceTeam = team;
			CFGameSession.Team = team;
			if (mode.PlayerActor.Role == CFNanoRole.Soldier)
			{
				CFTeamViewmodel.SetTeam(team);
			}
			RefreshLabels();
		}
	}

	public void ApplyMatchSettings()
	{
		if ((bool)mode)
		{
			SetAnimationTest(value: false);
			mode.config.bots = Mathf.Clamp(pendingBots, 2, 64);
			mode.config.initialZombies = Mathf.Clamp(pendingInitial, 0, Mathf.Min(8, mode.config.bots));
			mode.config.Save();
			mode.RestartMatch();
			SetMenu(open: false);
		}
	}

	public void SetPendingCounts(int bots, int initialZombies)
	{
		pendingBots = Mathf.Clamp(bots, 2, 64);
		pendingInitial = Mathf.Clamp(initialZombies, 0, Mathf.Min(8, pendingBots));
		RefreshLabels();
	}

	public void ClearBots()
	{
		if ((bool)mode && (bool)Match)
		{
			SetAnimationTest(value: false);
			CFNanoActor[] array = Bots.ToArray();
			foreach (CFNanoActor cFNanoActor in array)
			{
				cFNanoActor.Shutdown();
				mode.Actors.Remove(cFNanoActor);
			}
			Match.ClearBots();
			RefreshLabels();
		}
	}

	public void RebuildNativeMotions()
	{
		if (!mode)
		{
			return;
		}
		HashSet<string> hashSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		foreach (CFNanoActor item in Bots.Where((CFNanoActor a) => a.Alive && InScope(a)))
		{
			foreach (string item2 in PreviewTrack.Names(item))
			{
				hashSet.Add(item2);
			}
		}
		NativeMotions = hashSet.OrderBy((string x) => x, StringComparer.OrdinalIgnoreCase).ToArray();
		if (NativeMotions.Length != 0 && (string.IsNullOrEmpty(NativeMotion) || !hashSet.Contains(NativeMotion)))
		{
			NativeMotion = NativeMotions[0];
		}
	}

	private static void StopMovement(CFNanoActor a)
	{
		if ((bool)a.Agent && a.Agent.enabled && a.Agent.isOnNavMesh)
		{
			a.Agent.isStopped = true;
			a.Agent.velocity = Vector3.zero;
		}
		if ((bool)a.Bot.animationPlayer && a.Bot.animationPlayer.enabled && !a.Mode.Match.AnimationTestActive)
		{
			a.Bot.animationPlayer.Locomotion(Vector3.zero, run: false);
		}
	}

	private void LateUpdate()
	{
		if (!mode || !Match)
		{
			return;
		}
		remove.Clear();
		foreach (KeyValuePair<CFNanoActor, PreviewTrack> track in tracks)
		{
			if (!track.Key || !IsPreviewing(track.Key) || !track.Value.Matches(track.Key))
			{
				track.Value.Restore();
				remove.Add(track.Key);
			}
		}
		foreach (CFNanoActor item in remove)
		{
			tracks.Remove(item);
		}
		if (Match.FreezeMovement && !Match.AnimationTestActive)
		{
			foreach (CFNanoActor item2 in Bots.Where(delegate(CFNanoActor a)
			{
				if (a.Alive)
				{
					CFBotLinkTraversal component = a.GetComponent<CFBotLinkTraversal>();
					if ((object)component == null)
					{
						return true;
					}
					return !component.Testing;
				}
				return false;
			}))
			{
				StopMovement(item2);
			}
		}
		if (Match.AnimationTestActive)
		{
			int num = 0;
			foreach (CFNanoActor item3 in Bots.Where((CFNanoActor a) => a.Alive && InScope(a)))
			{
				StopMovement(item3);
				if (!tracks.TryGetValue(item3, out var value))
				{
					value = (tracks[item3] = new PreviewTrack(item3));
				}
				string motion = (UseNativeMotionList ? NativeMotion : Match.SelectedAnimation);
				if (!value.Sample(motion, UseNativeMotionList, Match.AnimationPaused, Match.AnimationSpeed))
				{
					num++;
				}
			}
			LastPreviewStatus = "Đang test " + tracks.Count + " bot" + ((num > 0) ? (" · " + num + " model không có clip này") : " · Clip CF gốc");
		}
		else
		{
			LastPreviewStatus = "AI hoạt động theo tùy chọn Đứng im / Không bắn";
		}
		if (MenuOpen && Time.unscaledTime >= nextLabels)
		{
			nextLabels = Time.unscaledTime + 0.2f;
			RefreshLabels();
		}
	}

	private void RestoreTracks()
	{
		foreach (KeyValuePair<CFNanoActor, PreviewTrack> track in tracks)
		{
			track.Value.Restore();
		}
		tracks.Clear();
	}

	private void OnDisable()
	{
		RestoreTracks();
		if (MenuOpen)
		{
			SetMenu(open: false);
		}
	}

	private void OnDestroy()
	{
		RestoreTracks();
		RestoreLegacyPanel();
		if (Active == this)
		{
			Active = null;
		}
	}

	private Text Button(Transform parent, string name, Vector2 pos, Vector2 size, Func<string> label, UnityAction action)
	{
		Button button = CFGameUI.Button(name, parent, "", pos, size, action);
		Text text = button.GetComponentInChildren<Text>();
		text.fontSize = 17;
		refresh.Add(delegate
		{
			if ((bool)text)
			{
				text.text = label();
			}
		});
		return text;
	}

	private void CountRow(Transform parent, string name, float y, Func<string> label, Action<int> change)
	{
		Text text = CFGameUI.Text(name, parent, "", new Vector2(-265f, y), new Vector2(330f, 36f));
		refresh.Add(delegate
		{
			text.text = label();
		});
		Button(parent, name + " minus", new Vector2(-480f, y), new Vector2(45f, 35f), () => "−", delegate
		{
			change(-1);
			RefreshLabels();
		});
		Button(parent, name + " plus", new Vector2(-50f, y), new Vector2(45f, 35f), () => "+", delegate
		{
			change(1);
			RefreshLabels();
		});
	}

	private void BuildUI()
	{
		Canvas canvas = CFGameUI.Canvas("CF Nano Bot Controls", 230, new Vector2(1280f, 720f));
		canvas.transform.SetParent(base.transform, worldPositionStays: false);
		panel = CFGameUI.Image("Nano Bot Settings Modal", canvas.transform, Vector2.zero, new Vector2(3000f, 1800f), new Color(0f, 0f, 0f, 0.7f)).gameObject;
		panel.GetComponent<Image>().raycastTarget = true;
		Transform parent = CFGameUI.Image("Nano Bot Settings", panel.transform, Vector2.zero, new Vector2(1100f, 660f), CFGameUI.Panel).transform;
		CFGameUI.Text("Nano Bot Settings Title", parent, "ZOMBIE V4 · TÙY CHỈNH / TEST BOT", new Vector2(0f, 295f), new Vector2(1020f, 42f), 25);
		CountRow(parent, "Nano bot count", 235f, () => "Số bot: " + pendingBots, delegate(int d)
		{
			pendingBots = Mathf.Clamp(pendingBots + d, 2, 64);
			pendingInitial = Mathf.Clamp(pendingInitial, 0, Mathf.Min(8, pendingBots));
		});
		CountRow(parent, "Nano initial count", 188f, () => "Zombie ban đầu: " + ((pendingInitial == 0) ? "Tự tính" : pendingInitial.ToString()), delegate(int d)
		{
			pendingInitial = Mathf.Clamp(pendingInitial + d, 0, Mathf.Min(8, pendingBots));
		});
		Button(parent, "Nano player appearance", new Vector2(-265f, 135f), new Vector2(420f, 38f), () => "Ngoại hình người chơi: " + (mode.PlayerActor ? mode.PlayerActor.AppearanceTeam.ToString() : "GR"), delegate
		{
			SetAppearanceTeam((mode.PlayerActor.AppearanceTeam == CFTeam.GR) ? CFTeam.BL : CFTeam.GR);
		});
		Button(parent, "Nano bot difficulty", new Vector2(-265f, 88f), new Vector2(420f, 38f), () => "Độ khó: " + ((Match.ability < 0.3f) ? "Dễ" : ((Match.ability > 0.7f) ? "Khó" : "Vừa")), delegate
		{
			SetDifficulty((Match.ability < 0.3f) ? 0.5f : ((float)((Match.ability < 0.7f) ? 1 : 0)));
		});
		Button(parent, "Restart Nano bots", new Vector2(-375f, 32f), new Vector2(205f, 42f), () => "ÁP DỤNG / CHƠI LẠI", ApplyMatchSettings);
		Button(parent, "Clear Nano bots", new Vector2(-155f, 32f), new Vector2(205f, 42f), () => "XÓA BOT HIỆN TẠI", ClearBots);
		Button(parent, "Nano infection armor", new Vector2(-265f, -23f), new Vector2(420f, 38f), () => "Giáp chặn lây nhiễm: " + (mode.config.nanoArmor ? "CÓ" : "KHÔNG"), delegate
		{
			SetNanoArmor(!mode.config.nanoArmor);
		});
		CFGameUI.Text("Nano bot controls help", parent, "Số bot / số zombie áp dụng khi chơi lại.\nPhe GR/BL đổi tay và hình nhân vật;\nvai trò người / zombie do hiệp quyết định.\nGiáp áo / mũ áp dụng cho bot lính.\nHồi đầy HP/AP không hồi sinh bot đã chết.", new Vector2(-265f, -143f), new Vector2(440f, 160f), 17, TextAnchor.MiddleLeft);
		Text population = CFGameUI.Text("Nano bot population", parent, "", new Vector2(-265f, -250f), new Vector2(440f, 40f), 16);
		refresh.Add(delegate
		{
			population.text = "Còn sống: " + Bots.Count((CFNanoActor a) => a.Alive && !a.Zombie) + " người / " + Bots.Count((CFNanoActor a) => a.Alive && a.Zombie) + " zombie · Tổng " + Bots.Count();
		});
		Button(parent, "Nano freeze bots", new Vector2(265f, 238f), new Vector2(420f, 38f), () => "Đứng im: " + (Match.FreezeMovement ? "BẬT" : "TẮT"), delegate
		{
			SetFreezeMovement(!Match.FreezeMovement);
		});
		Button(parent, "Nano no bot attacks", new Vector2(265f, 194f), new Vector2(420f, 38f), () => "Không bắn / cào / kỹ năng: " + (Match.DisableShooting ? "BẬT" : "TẮT"), delegate
		{
			SetDisableShooting(!Match.DisableShooting);
		});
		Button(parent, "Nano preview toggle", new Vector2(265f, 150f), new Vector2(420f, 38f), () => "Test animation: " + (Match.AnimationTestActive ? "BẬT" : "TẮT"), delegate
		{
			SetAnimationTest(!Match.AnimationTestActive);
		});
		Button(parent, "Nano preview scope", new Vector2(265f, 106f), new Vector2(420f, 38f), () => "Đối tượng test: " + Scopes[PreviewScope], delegate
		{
			SetPreviewScope((PreviewScope + 1) % Scopes.Length);
		});
		Button(parent, "Nano preview native list", new Vector2(265f, 62f), new Vector2(420f, 38f), () => "Danh sách: " + (UseNativeMotionList ? "Clip trên model" : "25 động tác TDM"), delegate
		{
			SetUseNativeMotionList(!UseNativeMotionList);
		});
		motionLabel = CFGameUI.Text("Nano preview motion", parent, "", new Vector2(265f, 5f), new Vector2(330f, 60f), 15);
		Button(parent, "Nano previous motion", new Vector2(63f, 5f), new Vector2(38f, 40f), () => "‹", delegate
		{
			SelectAnimation(-1);
		});
		Button(parent, "Nano next motion", new Vector2(467f, 5f), new Vector2(38f, 40f), () => "›", delegate
		{
			SelectAnimation(1);
		});
		Button(parent, "Nano pause preview", new Vector2(155f, -53f), new Vector2(200f, 36f), () => (!Match.AnimationPaused) ? "TẠM DỪNG" : "TIẾP TỤC", delegate
		{
			SetAnimationPaused(!Match.AnimationPaused);
		});
		Button(parent, "Nano preview speed", new Vector2(375f, -53f), new Vector2(200f, 36f), () => "Tốc độ: " + Match.AnimationSpeed.ToString("0.##") + "x", delegate
		{
			SetAnimationSpeed((Match.AnimationSpeed < 0.5f) ? 0.5f : ((Match.AnimationSpeed < 1f) ? 1f : ((Match.AnimationSpeed < 2f) ? 2f : 0.25f)));
		});
		Button(parent, "Nano replay animation", new Vector2(265f, -97f), new Vector2(420f, 36f), () => "CHẠY LẠI ANIMATION", delegate
		{
			if (!Match.AnimationTestActive)
			{
				SetAnimationTest(value: true);
			}
			else
			{
				Replay();
			}
		});
		Button(parent, "Nano soldier armor", new Vector2(265f, -141f), new Vector2(420f, 36f), () => "Giáp bot lính: " + ((Match.ArmorMode == 0) ? "Không giáp" : ((Match.ArmorMode == 1) ? "Áo 100 AP" : "Áo + mũ 100 AP")), delegate
		{
			SetArmorMode((Match.ArmorMode + 1) % 3);
		});
		Button(parent, "Restore Nano bot HP AP", new Vector2(265f, -185f), new Vector2(420f, 36f), () => "HỒI ĐẦY HP / AP BOT", RestoreVitals);
		previewStatus = CFGameUI.Text("Nano preview status", parent, "", new Vector2(265f, -242f), new Vector2(440f, 55f), 15);
		Button(parent, "Close Nano bot controls", new Vector2(0f, -303f), new Vector2(330f, 38f), () => "ĐÓNG / F7", delegate
		{
			SetMenu(open: false);
		});
		panel.SetActive(value: false);
		RefreshLabels();
	}

	private void RefreshLabels()
	{
		if (!Match)
		{
			return;
		}
		foreach (Action item in refresh)
		{
			item();
		}
		if ((bool)motionLabel)
		{
			if (UseNativeMotionList)
			{
				motionLabel.text = ((NativeMotions.Length == 0) ? "Không có model thuộc nhóm này" : (Mathf.Max(0, Array.IndexOf(NativeMotions, NativeMotion)) + 1 + "/" + NativeMotions.Length + " · " + NativeMotion));
			}
			else
			{
				motionLabel.text = Match.AnimationIndex + 1 + "/" + CFBotMatch.TestMotions.Length + " · " + StandardNames[Match.AnimationIndex] + "\n" + Match.SelectedAnimation;
			}
		}
		if ((bool)previewStatus)
		{
			previewStatus.text = LastPreviewStatus + "\nAI / sát thương bot tạm dừng khi test";
		}
	}
}
