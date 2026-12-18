using System;
using System.Collections;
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

public class CFBotMatch : MonoBehaviour
{
	private Text armorModeLabel;

	public static readonly string[] TestMotions = new string[25]
	{
		"M-idle", "M-walk", "M-walk-Bside", "M-walk-Lside", "M-walk-Rside", "M-run", "M-run-Bside", "M-run-Lside", "M-run-Rside", "M-c-idle",
		"M-c-walk", "M-c-walk-Bside", "M-c-walk-Lside", "M-c-walk-Rside", "M-jump", "M-shoot-M4A1-upper", "M-reload-M4A1", "M-hit01", "M-hit02", "M-Fdown",
		"M-Bdown", "M-Ldown", "M-Rdown", "M-HBdown", "M-c-Bdown"
	};

	private static readonly string[] TestNames = new string[25]
	{
		"Đứng nghỉ", "Đi tới", "Đi lùi", "Đi trái", "Đi phải", "Chạy tới", "Chạy lùi", "Chạy trái", "Chạy phải", "Ngồi nghỉ",
		"Ngồi đi tới", "Ngồi đi lùi", "Ngồi đi trái", "Ngồi đi phải", "Nhảy", "Bắn", "Nạp đạn", "Dính đạn phía trước", "Dính đạn phía sau", "Chết hướng trước",
		"Chết hướng sau", "Chết hướng trái", "Chết hướng phải", "Chết headshot", "Chết khi ngồi"
	};

	private Text freezeLabel;

	private Text noFireLabel;

	private Text testLabel;

	private Text motionLabel;

	private Text pauseLabel;

	private Text speedLabel;

	public CFBotAgent grPrefab;

	public CFBotAgent blPrefab;

	public Vector3[] grSpawns;

	public Vector3[] blSpawns;

	public Vector3[] patrolPoints;

	public int grCount = 2;

	public int blCount = 2;

	[Range(0f, 1f)]
	public float ability = 0.5f;

	public CFTeam playerTeam;

	public bool autoStart = true;

	public bool respawn = true;

	public float respawnSeconds = 3f;

	private readonly List<CFBotAgent> bots = new List<CFBotAgent>();

	private PlayerControl control;

	private GameObject panel;

	private Text status;

	private Text grLabel;

	private Text blLabel;

	private Text teamLabel;

	private Text abilityLabel;

	private InputAction toggleAction;

	private CursorLockMode oldLock;

	private bool oldCursor;

	private bool hadControl;

	private Vector3 playerStart;

	private float playerRespawnAt = -1f;

	private GameObject playerDeathScreen;

	private Font font;

	public Vector3[] NavigationRoamPoints { get; private set; }

	public bool FreezeMovement { get; private set; }

	public bool DisableShooting { get; private set; }

	public bool AnimationTestActive { get; private set; }

	public bool AnimationPaused { get; private set; }

	public float AnimationSpeed { get; private set; } = 1f;

	public int AnimationIndex { get; private set; }

	public int ArmorMode { get; private set; } = 2;

	public string SelectedAnimation => TestMotions[AnimationIndex];

	public CFTeamMember PlayerMember { get; private set; }

	public CFTeamMember LastPlayerAttacker { get; private set; }

	public Weapon_SO LastPlayerWeapon { get; private set; }

	public bool LastPlayerHeadshot { get; private set; }

	public int LastPlayerHitFrame { get; private set; } = -1;

	public float PlayerRespawnRemaining => Mathf.Max(0f, playerRespawnAt - Time.time);

	public CFMatchFlow GameFlow
	{
		get
		{
			if (!CFNanoMode.Active)
			{
				return GetComponent<CFMatchFlow>();
			}
			return null;
		}
	}

	public int GRScore { get; private set; }

	public int BLScore { get; private set; }

	public IReadOnlyList<CFBotAgent> Bots => bots;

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

	public static bool IsAnyMenuOpen { get; private set; }

	public event Action<CFKillNotice> KillReported;

	public event Action RoundRestarted;

	private void PrepareIndependentRoaming()
	{
		NavMeshTriangulation navMeshTriangulation = NavMesh.CalculateTriangulation();
		List<Vector3> points = new List<Vector3>();
		HashSet<Vector3Int> seen = new HashSet<Vector3Int>();
		if (patrolPoints != null)
		{
			Vector3[] array = patrolPoints;
			for (int i = 0; i < array.Length; i++)
			{
				Add(array[i]);
			}
		}
		for (int j = 0; j < navMeshTriangulation.indices.Length; j += 3)
		{
			Add((navMeshTriangulation.vertices[navMeshTriangulation.indices[j]] + navMeshTriangulation.vertices[navMeshTriangulation.indices[j + 1]] + navMeshTriangulation.vertices[navMeshTriangulation.indices[j + 2]]) / 3f);
		}
		NavigationRoamPoints = points.ToArray();
		void Add(Vector3 p)
		{
			Vector3Int item = new Vector3Int(Mathf.RoundToInt(p.x / 0.75f), Mathf.RoundToInt(p.y / 0.75f), Mathf.RoundToInt(p.z / 0.75f));
			if (seen.Add(item))
			{
				points.Add(p);
			}
		}
	}

	public void ApplyArmorOptions(CFBotAgent bot)
	{
		if ((bool)bot)
		{
			bot.ConfigureArmor((ArmorMode != 0) ? 100 : 0, ArmorMode > 0, ArmorMode == 2);
		}
	}

	public void SetArmorMode(int mode)
	{
		ArmorMode = Mathf.Clamp(mode, 0, 2);
		foreach (CFBotAgent bot in bots)
		{
			if ((bool)bot && !bot.IsDead)
			{
				ApplyArmorOptions(bot);
			}
		}
		if ((bool)armorModeLabel)
		{
			armorModeLabel.text = "Giáp bot: " + ((ArmorMode == 0) ? "Không giáp" : ((ArmorMode == 1) ? "Áo giáp 100 AP" : "Áo + mũ 100 AP"));
		}
	}

	public void SetFreezeMovement(bool value)
	{
		FreezeMovement = value;
		foreach (CFBotAgent bot in bots)
		{
			if ((bool)bot && !bot.IsDead && (bool)bot.Agent && bot.Agent.isOnNavMesh)
			{
				bot.Agent.isStopped = value || AnimationTestActive;
			}
		}
		RefreshTrainingLabels();
		Debug.Log("[CF Bot Training] Stand still=" + value);
	}

	public void SetDisableShooting(bool value)
	{
		DisableShooting = value;
		foreach (CFBotAgent bot in bots)
		{
			if ((bool)bot && value)
			{
				bot.weaponVisual.Silence();
			}
		}
		RefreshTrainingLabels();
		Debug.Log("[CF Bot Training] No shooting=" + value);
	}

	public void SetAnimationTest(bool value)
	{
		AnimationTestActive = value;
		foreach (CFBotAgent bot in bots)
		{
			ApplyTrainingOptions(bot);
		}
		RefreshTrainingLabels();
		Debug.Log($"[CF Bot Training] Preview={value}, motion={SelectedAnimation}");
	}

	public void SelectAnimation(int index)
	{
		AnimationIndex = (index % TestMotions.Length + TestMotions.Length) % TestMotions.Length;
		if (AnimationTestActive)
		{
			foreach (CFBotAgent bot in bots)
			{
				ApplyTrainingOptions(bot);
			}
		}
		RefreshTrainingLabels();
	}

	public void SetAnimationPaused(bool value)
	{
		AnimationPaused = value;
		foreach (CFBotAgent bot in bots)
		{
			if ((bool)bot)
			{
				bot.animationPlayer.PreviewPaused = value;
			}
		}
		RefreshTrainingLabels();
	}

	public void SetAnimationSpeed(float value)
	{
		AnimationSpeed = Mathf.Clamp(value, 0.25f, 2f);
		foreach (CFBotAgent bot in bots)
		{
			if ((bool)bot)
			{
				bot.animationPlayer.PreviewSpeed = AnimationSpeed;
			}
		}
		RefreshTrainingLabels();
	}

	public void ApplyTrainingOptions(CFBotAgent bot)
	{
		if ((bool)bot && !bot.IsDead)
		{
			if ((bool)bot.Agent && bot.Agent.isOnNavMesh)
			{
				bot.Agent.isStopped = FreezeMovement || AnimationTestActive;
			}
			CFBotAnimation animationPlayer = bot.animationPlayer;
			animationPlayer.PreviewPaused = AnimationPaused;
			animationPlayer.PreviewSpeed = AnimationSpeed;
			if (AnimationTestActive)
			{
				bot.weaponVisual.Silence();
				animationPlayer.BeginPreview(SelectedAnimation.Replace("M4A1", animationPlayer.pose));
			}
			else
			{
				animationPlayer.EndPreview();
			}
		}
	}

	private void RefreshTrainingLabels()
	{
		if ((bool)freezeLabel)
		{
			freezeLabel.text = "Đứng im: " + (FreezeMovement ? "BẬT" : "TẮT");
			noFireLabel.text = "Không bắn: " + (DisableShooting ? "BẬT" : "TẮT");
			testLabel.text = "Test animation: " + (AnimationTestActive ? "BẬT" : "TẮT");
			motionLabel.text = $"{AnimationIndex + 1}/{TestMotions.Length} • {TestNames[AnimationIndex]}\n{SelectedAnimation}";
			pauseLabel.text = (AnimationPaused ? "Tiếp tục" : "Tạm dừng");
			speedLabel.text = $"Tốc độ: {AnimationSpeed:0.##}x";
		}
	}

	private Text TrainingButton(string name, float y, UnityAction action)
	{
		Button(name, new Vector2(230f, y), new Vector2(390f, 36f), action);
		return panel.transform.GetChild(panel.transform.childCount - 1).GetComponentInChildren<Text>();
	}

	private void BuildTrainingUI()
	{
		Text(panel.transform, "TÙY CHỈNH / TEST BOT", new Vector2(230f, 217f), new Vector2(410f, 38f), 23);
		Text(panel.transform, "Áp dụng ngay cho cả GR và BL", new Vector2(230f, 178f), new Vector2(410f, 28f), 16);
		freezeLabel = TrainingButton("Đứng im", 132f, delegate
		{
			SetFreezeMovement(!FreezeMovement);
		});
		noFireLabel = TrainingButton("Không bắn", 87f, delegate
		{
			SetDisableShooting(!DisableShooting);
		});
		testLabel = TrainingButton("Test animation", 42f, delegate
		{
			SetAnimationTest(!AnimationTestActive);
		});
		motionLabel = Text(panel.transform, "Animation", new Vector2(230f, -15f), new Vector2(310f, 52f), 16);
		Button("<", new Vector2(43f, -15f), new Vector2(35f, 40f), delegate
		{
			SelectAnimation(AnimationIndex - 1);
		});
		Button(">", new Vector2(417f, -15f), new Vector2(35f, 40f), delegate
		{
			SelectAnimation(AnimationIndex + 1);
		});
		pauseLabel = TrainingButton("Tạm dừng", -72f, delegate
		{
			SetAnimationPaused(!AnimationPaused);
		});
		speedLabel = TrainingButton("Tốc độ", -117f, delegate
		{
			SetAnimationSpeed((AnimationSpeed < 0.5f) ? 0.5f : ((AnimationSpeed < 1f) ? 1f : ((AnimationSpeed < 2f) ? 2f : 0.25f)));
		});
		TrainingButton("Chạy lại animation", -162f, delegate
		{
			if (!AnimationTestActive)
			{
				SetAnimationTest(value: true);
				return;
			}
			foreach (CFBotAgent bot in bots)
			{
				ApplyTrainingOptions(bot);
			}
		});
		Text(panel.transform, "Test tự lặp • AI tạm dừng • Không gây sát thương\nTắt test để bot trở lại chiến đấu", new Vector2(230f, -222f), new Vector2(410f, 56f), 16);
		Button("", new Vector2(-230f, -195f), new Vector2(360f, 36f), delegate
		{
			SetArmorMode((ArmorMode + 1) % 3);
		});
		armorModeLabel = panel.transform.GetChild(panel.transform.childCount - 1).GetComponentInChildren<Text>();
		Button("Hồi đầy HP / AP bot", new Vector2(-230f, -240f), new Vector2(360f, 36f), delegate
		{
			foreach (CFBotAgent bot2 in bots)
			{
				if ((bool)bot2)
				{
					bot2.RestoreVitals();
				}
			}
		});
		SetArmorMode(ArmorMode);
		RefreshTrainingLabels();
	}

	private void Start()
	{
		if (!GetComponent<CFNavigationWorkshop>())
		{
			base.gameObject.AddComponent<CFNavigationWorkshop>();
		}
		if (!GetComponent<CFKillCountRibbon>())
		{
			base.gameObject.AddComponent<CFKillCountRibbon>();
		}
		CFGameSession.Apply(this);
		CFTeamViewmodel.SetTeam(playerTeam);
		PlayerStats playerStats = UnityEngine.Object.FindAnyObjectByType<PlayerStats>();
		if ((bool)playerStats)
		{
			playerStats.maxShield = 100f;
			playerStats.shield = 100f;
			control = playerStats.GetComponent<PlayerControl>();
			PlayerMember = playerStats.GetComponent<CFTeamMember>();
			if (!PlayerMember)
			{
				PlayerMember = playerStats.gameObject.AddComponent<CFTeamMember>();
			}
			PlayerMember.player = playerStats;
			PlayerMember.team = playerTeam;
			playerStart = playerStats.transform.position;
			playerStats.AddOnDieListener(OnPlayerDied);
		}
		if ((bool)PlayerMember && (bool)PlayerMember.player)
		{
			UnityEvent onDeath = PlayerMember.player.userEvents.OnDeath;
			for (int i = 0; i < onDeath.GetPersistentEventCount(); i++)
			{
				if (onDeath.GetPersistentMethodName(i) == "SetActive" && onDeath.GetPersistentTarget(i) is GameObject { name: "DeathSimpleScreen" } gameObject)
				{
					playerDeathScreen = gameObject;
				}
			}
			PlayerMember.player.GetComponent<PlayerDependencies>().PlayerMovementEvents.Events.OnRespawn.AddListener(OnPlayerRespawned);
		}
		BuildUI();
		toggleAction = new InputAction("CF Bot menu", InputActionType.Button, "<Keyboard>/f7");
		toggleAction.performed += OnToggle;
		toggleAction.Enable();
		if (autoStart)
		{
			RestartMatch();
			StartCoroutine(InitialTeamSpawn());
		}
	}

	private IEnumerator InitialTeamSpawn()
	{
		yield return null;
		RespawnPlayer();
	}

	private void OnToggle(InputAction.CallbackContext ctx)
	{
		if (!CFNanoMode.Active && !PauseMenu.isPaused && (!GameFlow || GameFlow.Running))
		{
			SetMenu(!MenuOpen);
		}
	}

	private void OnEnable()
	{
		toggleAction?.Enable();
	}

	private void OnDisable()
	{
		toggleAction?.Disable();
		if (MenuOpen)
		{
			SetMenu(open: false);
		}
	}

	private void OnDestroy()
	{
		toggleAction?.Dispose();
		if ((bool)PlayerMember && (bool)PlayerMember.player)
		{
			PlayerMember.player.RemoveOnDieListener(OnPlayerDied);
			PlayerMovement component = PlayerMember.player.GetComponent<PlayerMovement>();
			if ((bool)component)
			{
				component.Events.OnRespawn.RemoveListener(OnPlayerRespawned);
			}
		}
	}

	private void OnPlayerRespawned(Vector3 position, Quaternion rotation, bool resetVelocity, bool resetLook)
	{
		LastPlayerAttacker = null;
		LastPlayerWeapon = null;
		LastPlayerHitFrame = -1;
		if ((bool)playerDeathScreen)
		{
			playerDeathScreen.SetActive(value: false);
		}
	}

	private void OnPlayerDied()
	{
		playerRespawnAt = Time.time + respawnSeconds;
		if (!GameFlow || GameFlow.Running)
		{
			CFTeamMember cFTeamMember = ((LastPlayerHitFrame == Time.frameCount) ? LastPlayerAttacker : null);
			this.KillReported?.Invoke(Notice(PlayerMember, cFTeamMember, cFTeamMember ? LastPlayerWeapon : null, (bool)cFTeamMember && LastPlayerHeadshot));
		}
		if ((bool)GameFlow)
		{
			GameFlow.PlayerDied();
		}
		else if (playerTeam == CFTeam.GR)
		{
			BLScore++;
		}
		else
		{
			GRScore++;
		}
	}

	public void RespawnPlayer()
	{
		if (!PlayerMember || !PlayerMember.player)
		{
			return;
		}
		Vector3 vector = playerStart;
		if ((bool)GameFlow)
		{
			Vector3[] array = ((playerTeam == CFTeam.GR) ? grSpawns : blSpawns);
			if (array != null && array.Length != 0)
			{
				Vector3[] array2 = array.Where((Vector3 p) => bots.All((CFBotAgent b) => !b || b.IsDead || Vector3.Distance(b.transform.position, p) > 1.4f)).ToArray();
				if (array2.Length == 0)
				{
					array2 = array;
				}
				vector = array2[UnityEngine.Random.Range(0, array2.Length)] + Vector3.up * 1.05f;
			}
		}
		else if (playerTeam == CFTeam.BL && blSpawns != null && blSpawns.Length != 0)
		{
			vector = blSpawns[0] + Vector3.up * 0.9f;
		}
		PlayerMember.player.Respawn(vector);
		PlayerMember.player.GetComponent<PlayerDependencies>().PlayerMovementEvents.Events.OnRespawn.Invoke(vector, CFMapInfo.Facing(this, playerTeam, vector), arg2: true, arg3: true);
		playerRespawnAt = -1f;
		if (MenuOpen)
		{
			hadControl = true;
		}
		else if ((bool)control)
		{
			control.CheckIfCanGrantControl();
		}
	}

	public void RestartMatch()
	{
		if ((bool)CFNanoMode.Active && !CFNanoMode.Active.Resetting)
		{
			CFNanoMode.Active.RestartMatch();
			return;
		}
		CFTeamViewmodel.SetTeam(playerTeam);
		grCount = Mathf.Clamp(grCount, 0, 64);
		blCount = Mathf.Clamp(blCount, 0, 64 - grCount);
		CFKillMarkHUD.ResetSession();
		if ((bool)GameFlow)
		{
			GameFlow.ResetRound();
		}
		ClearBots();
		PrepareIndependentRoaming();
		int gRScore = (BLScore = 0);
		GRScore = gRScore;
		this.RoundRestarted?.Invoke();
		if ((bool)PlayerMember)
		{
			bool flag = PlayerMember.team != playerTeam;
			PlayerMember.team = playerTeam;
			if (PlayerMember.player.IsDead || flag)
			{
				RespawnPlayer();
			}
			else
			{
				PlayerMember.player.HealFull();
			}
		}
		for (int i = 0; i < grCount; i++)
		{
			Spawn(CFTeam.GR, i);
		}
		for (int j = 0; j < blCount; j++)
		{
			Spawn(CFTeam.BL, j);
		}
		Debug.Log($"[CF Bot Match] Started: GR={grCount}, BL={blCount}, player={playerTeam}, ability={ability:F2}");
	}

	public void ClearBots()
	{
		foreach (CFBotAgent bot in bots)
		{
			if ((bool)bot)
			{
				bot.gameObject.SetActive(value: false);
				UnityEngine.Object.Destroy(bot.gameObject);
			}
		}
		bots.Clear();
	}

	private CFBotAgent Spawn(CFTeam team, int index)
	{
		CFCharacterRoster.Side side = CFCharacterRoster.BotEntry(team, index)?.For(team);
		CFBotAgent cFBotAgent = ((side != null && (bool)side.bot) ? side.bot : ((team == CFTeam.GR) ? grPrefab : blPrefab));
		Vector3[] array = ((team == CFTeam.GR) ? grSpawns : blSpawns);
		if (!cFBotAgent || array == null || array.Length == 0)
		{
			return null;
		}
		if (!NavMesh.SamplePosition(FindSpawnPosition(array[index % array.Length], cFBotAgent.GetComponent<NavMeshAgent>().areaMask), out var hit, 3f, cFBotAgent.GetComponent<NavMeshAgent>().areaMask))
		{
			Debug.LogError("[CF Bot Match] No walkable spawn for " + team);
			return null;
		}
		Quaternion rotation = CFMapInfo.Facing(this, team, array[index % array.Length]);
		CFBotAgent cFBotAgent2 = UnityEngine.Object.Instantiate(cFBotAgent, hit.position, rotation, base.transform);
		cFBotAgent2.slotIndex = index;
		cFBotAgent2.name = $"{team} {CFCharacterRoster.BotLabel(team, index)} {index + 1}";
		cFBotAgent2.member.team = team;
		cFBotAgent2.match = this;
		cFBotAgent2.abilityLevel = ability;
		cFBotAgent2.respawn = respawn;
		cFBotAgent2.respawnDelay = respawnSeconds;
		cFBotAgent2.patrolPoints = patrolPoints;
		bots.Add(cFBotAgent2);
		return cFBotAgent2;
	}

	private Vector3 FindSpawnPosition(Vector3 seed, int mask)
	{
		NavMeshPath navMeshPath = new NavMeshPath();
		if (!NavMesh.SamplePosition(seed, out var hit, 3f, mask))
		{
			return seed;
		}
		for (int i = 0; i < 160; i++)
		{
			float num = ((i == 0) ? 0f : (0.6f * Mathf.Sqrt(i)));
			float f = (float)i * 2.399963f;
			if (NavMesh.SamplePosition(hit.position + new Vector3(Mathf.Cos(f), 0f, Mathf.Sin(f)) * num, out var h, 1.5f, mask) && !(Mathf.Abs(h.position.y - hit.position.y) > 1.5f) && !bots.Any((CFBotAgent b) => (bool)b && Vector3.Distance(b.transform.position, h.position) < 1.05f) && (!PlayerMember || !(Vector3.Distance(PlayerMember.transform.position, h.position) < 1.05f)) && NavMesh.CalculatePath(hit.position, h.position, mask, navMeshPath) && navMeshPath.status == NavMeshPathStatus.PathComplete)
			{
				return h.position;
			}
		}
		return hit.position;
	}

	public void ReplaceBot(CFBotAgent dead)
	{
		if (bots.Contains(dead) && (!GameFlow || GameFlow.Running))
		{
			CFTeam team = dead.member.team;
			int slotIndex = dead.slotIndex;
			bots.Remove(dead);
			dead.gameObject.SetActive(value: false);
			UnityEngine.Object.Destroy(dead.gameObject);
			Spawn(team, slotIndex);
		}
	}

	public void RecordDeath(CFBotAgent victim, CFTeamMember attacker, Weapon_SO damageWeapon = null, bool headshot = false)
	{
		if (!GameFlow || GameFlow.Running)
		{
			this.KillReported?.Invoke(Notice(victim.member, attacker, damageWeapon ? damageWeapon : (((bool)attacker && (bool)attacker.bot) ? attacker.bot.weapon : null), headshot || victim.LastHitZone == CFHitZone.Head));
			if ((bool)GameFlow)
			{
				GameFlow.RecordDeath(victim.member, attacker, victim.LastHitZone == CFHitZone.Head);
			}
			if ((bool)attacker && attacker.team != victim.member.team)
			{
				AwardTeamPoint(attacker.team);
			}
		}
	}

	private CFKillNotice Notice(CFTeamMember victim, CFTeamMember attacker, Weapon_SO weapon, bool head)
	{
		return new CFKillNotice
		{
			killer = (((bool)attacker && (bool)attacker.player) ? "Bạn" : (attacker ? attacker.name : "Môi trường")),
			victim = (((bool)victim && (bool)victim.player) ? "Bạn" : (victim ? victim.name : "?")),
			killerTeam = (attacker ? attacker.team : CFTeam.GR),
			victimTeam = (victim ? victim.team : CFTeam.GR),
			hasKiller = attacker,
			headshot = head,
			weapon = weapon
		};
	}

	public void NotifyPlayerDamage(CFTeamMember attacker, bool headshot, Weapon_SO weapon)
	{
		LastPlayerAttacker = attacker;
		LastPlayerHeadshot = headshot;
		LastPlayerWeapon = weapon;
		LastPlayerHitFrame = Time.frameCount;
		if ((bool)GameFlow)
		{
			GameFlow.NotifyPlayerDamage(attacker);
		}
	}

	public void AwardTeamPoint(CFTeam team)
	{
		if (!GameFlow || GameFlow.Running)
		{
			if (team == CFTeam.GR)
			{
				GRScore++;
			}
			else
			{
				BLScore++;
			}
			if ((bool)GameFlow)
			{
				GameFlow.CheckScore();
			}
		}
	}

	public void ConfirmPlayerHit(CFBotAgent bot, bool headshot)
	{
		CFPlayerDeathView component = GetComponent<CFPlayerDeathView>();
		if ((bool)component)
		{
			component.ReportDamage(bot, headshot);
		}
	}

	public void SetMenu(bool open)
	{
		if (!panel || open == MenuOpen)
		{
			return;
		}
		if (open)
		{
			CFArsenalMenu cFArsenalMenu = UnityEngine.Object.FindAnyObjectByType<CFArsenalMenu>();
			if ((bool)cFArsenalMenu && cFArsenalMenu.IsOpen)
			{
				cFArsenalMenu.Toggle(value: false);
			}
			CFViewmodelTuner cFViewmodelTuner = UnityEngine.Object.FindAnyObjectByType<CFViewmodelTuner>();
			if ((bool)cFViewmodelTuner && cFViewmodelTuner.IsOpen)
			{
				cFViewmodelTuner.SetOpen(value: false);
			}
			hadControl = (bool)control && control.IsControllable;
			oldLock = Cursor.lockState;
			oldCursor = Cursor.visible;
			if ((bool)control)
			{
				control.LoseControl();
				InputManager inputManager = control.GetComponent<PlayerDependencies>().InputManager;
				inputManager.Shooting = false;
				inputManager.Aiming = false;
			}
			Cursor.lockState = CursorLockMode.None;
			Cursor.visible = true;
		}
		else
		{
			if (hadControl && (bool)control)
			{
				control.CheckIfCanGrantControl();
			}
			Cursor.lockState = oldLock;
			Cursor.visible = oldCursor;
		}
		panel.SetActive(open);
		IsAnyMenuOpen = open;
	}

	private void Update()
	{
		if ((bool)PlayerMember && PlayerMember.player.IsDead && respawn && playerRespawnAt >= 0f && Time.time >= playerRespawnAt)
		{
			RespawnPlayer();
		}
		if (!status)
		{
			return;
		}
		int num = 0;
		int num2 = 0;
		foreach (CFBotAgent bot in bots)
		{
			if ((bool)bot && !bot.IsDead)
			{
				if (bot.member.team == CFTeam.GR)
				{
					num++;
				}
				else
				{
					num2++;
				}
			}
		}
		status.text = $"GR  {GRScore}  :  {BLScore}  BL\nSống: GR {num} • BL {num2}  |  Bạn: {playerTeam}\nF7: Thiết lập bot";
		if (MenuOpen)
		{
			grLabel.text = "GR: " + grCount + " bot";
			blLabel.text = "BL: " + blCount + " bot";
			teamLabel.text = "Phe người chơi: " + playerTeam;
			abilityLabel.text = "Độ khó: " + ((ability < 0.3f) ? "Dễ" : ((ability > 0.7f) ? "Khó" : "Vừa"));
			RefreshTrainingLabels();
		}
	}

	private static RectTransform Rect(GameObject g, Transform parent, Vector2 pos, Vector2 size)
	{
		g.transform.SetParent(parent, worldPositionStays: false);
		RectTransform component = g.GetComponent<RectTransform>();
		Vector2 anchorMin = (component.anchorMax = new Vector2(0.5f, 0.5f));
		component.anchorMin = anchorMin;
		component.anchoredPosition = pos;
		component.sizeDelta = size;
		return component;
	}

	private Text Text(Transform parent, string text, Vector2 position, Vector2 size, int fontSize = 18)
	{
		GameObject obj = new GameObject(text, typeof(RectTransform), typeof(Text));
		Rect(obj, parent, position, size);
		Text component = obj.GetComponent<Text>();
		component.font = font;
		component.fontSize = fontSize;
		component.alignment = TextAnchor.MiddleCenter;
		component.color = Color.white;
		component.text = text;
		component.raycastTarget = false;
		CFL10n.Bind(component);
		return component;
	}

	private void Button(string text, Vector2 p, Vector2 size, UnityAction action)
	{
		GameObject gameObject = new GameObject(text, typeof(RectTransform), typeof(Image), typeof(Button));
		Rect(gameObject, panel.transform, p, size);
		gameObject.GetComponent<Image>().color = new Color(0.12f, 0.23f, 0.3f, 0.98f);
		gameObject.GetComponent<Button>().onClick.AddListener(action);
		Text(gameObject.transform, text, Vector2.zero, size);
	}

	private void BuildUI()
	{
		font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
		GameObject gameObject = new GameObject("CF Bot HUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
		gameObject.transform.SetParent(base.transform, worldPositionStays: false);
		gameObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
		gameObject.GetComponent<Canvas>().sortingOrder = 90;
		CanvasScaler component = gameObject.GetComponent<CanvasScaler>();
		component.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
		component.referenceResolution = new Vector2(1280f, 720f);
		component.matchWidthOrHeight = 0.5f;
		GameObject gameObject2 = new GameObject("CF Teams", typeof(RectTransform), typeof(Image));
		Rect(gameObject2, gameObject.transform, new Vector2(-420f, 235f), new Vector2(360f, 76f));
		gameObject2.GetComponent<Image>().color = new Color(0.025f, 0.055f, 0.08f, 0.8f);
		gameObject2.GetComponent<Image>().raycastTarget = false;
		RectTransform obj = (RectTransform)gameObject2.transform;
		Vector2 anchorMin = (obj.anchorMax = new Vector2(0.5f, 1f));
		obj.anchorMin = anchorMin;
		obj.anchoredPosition = new Vector2(0f, -55f);
		if ((bool)GameFlow || (bool)CFNanoMode.Active)
		{
			gameObject2.SetActive(value: false);
		}
		status = Text(gameObject2.transform, "CF Bots", Vector2.zero, new Vector2(350f, 72f), 16);
		status.color = new Color(0.9f, 0.96f, 1f);
		panel = new GameObject("CF Bot Settings", typeof(RectTransform), typeof(Image));
		Rect(panel, gameObject.transform, Vector2.zero, new Vector2(920f, 580f));
		panel.GetComponent<Image>().color = new Color(0.035f, 0.065f, 0.09f, 0.98f);
		Text(panel.transform, "CF • ĐẤU TẬP BOT", new Vector2(0f, 177f), new Vector2(410f, 38f), 25);
		Text(panel.transform, "SWAT GR / OMOH BL • Animation CF gốc", new Vector2(0f, 135f), new Vector2(410f, 28f), 16);
		grLabel = Text(panel.transform, "GR", new Vector2(0f, 85f), new Vector2(200f, 32f));
		Button("−", new Vector2(-150f, 85f), new Vector2(50f, 32f), delegate
		{
			grCount = Mathf.Max(0, grCount - 1);
		});
		Button("+", new Vector2(150f, 85f), new Vector2(50f, 32f), delegate
		{
			grCount = Mathf.Min(64 - blCount, grCount + 1);
		});
		blLabel = Text(panel.transform, "BL", new Vector2(0f, 40f), new Vector2(200f, 32f));
		Button("−", new Vector2(-150f, 40f), new Vector2(50f, 32f), delegate
		{
			blCount = Mathf.Max(0, blCount - 1);
		});
		Button("+", new Vector2(150f, 40f), new Vector2(50f, 32f), delegate
		{
			blCount = Mathf.Min(64 - grCount, blCount + 1);
		});
		Button("", new Vector2(0f, -10f), new Vector2(360f, 36f), delegate
		{
			playerTeam = ((playerTeam == CFTeam.GR) ? CFTeam.BL : CFTeam.GR);
		});
		teamLabel = Text(panel.transform, "Phe", new Vector2(0f, -10f), new Vector2(360f, 36f));
		Button("", new Vector2(0f, -55f), new Vector2(360f, 36f), delegate
		{
			ability = ((ability < 0.3f) ? 0.5f : ((float)((ability < 0.7f) ? 1 : 0)));
		});
		abilityLabel = Text(panel.transform, "Độ khó", new Vector2(0f, -55f), new Vector2(360f, 36f));
		Button("Bắt đầu lại", new Vector2(-95f, -115f), new Vector2(170f, 42f), delegate
		{
			RestartMatch();
			SetMenu(open: false);
		});
		Button("Xóa bot", new Vector2(95f, -115f), new Vector2(170f, 42f), ClearBots);
		Button("Đóng / F7", new Vector2(0f, -172f), new Vector2(360f, 36f), delegate
		{
			SetMenu(open: false);
		});
		foreach (Transform item in panel.transform)
		{
			((RectTransform)item).anchoredPosition += new Vector2(-230f, 40f);
		}
		BuildTrainingUI();
		panel.SetActive(value: false);
	}

	public void ResetNanoBotsInPlace()
	{
		int gRScore = (BLScore = 0);
		GRScore = gRScore;
		this.RoundRestarted?.Invoke();
		foreach (CFBotAgent bot in bots)
		{
			if ((bool)bot)
			{
				bot.GetComponent<CFBotLinkTraversal>()?.CancelTest();
				bot.StopAllCoroutines();
				bot.member.team = CFTeam.GR;
				bot.NanoEquip(bot.weapon);
				NavMeshAgent agent = bot.Agent;
				if (agent.enabled && agent.isOnNavMesh)
				{
					agent.ResetPath();
				}
				Vector3 seed = ((grSpawns.Length != 0) ? grSpawns[bot.slotIndex % grSpawns.Length] : bot.transform.position);
				Vector3 vector = FindSpawnPosition(seed, agent.areaMask);
				agent.enabled = false;
				bot.transform.position = vector;
				agent.enabled = true;
				agent.Warp(vector);
				agent.height = bot.standingHeight;
				if (agent.isOnNavMesh)
				{
					agent.isStopped = false;
				}
				bot.SetCrouched(value: false);
				CFNanoBrain brain = bot.GetComponent<CFNanoActor>().Brain;
				brain.enabled = true;
				brain.RefreshNavigationDestinations();
			}
		}
	}
}
