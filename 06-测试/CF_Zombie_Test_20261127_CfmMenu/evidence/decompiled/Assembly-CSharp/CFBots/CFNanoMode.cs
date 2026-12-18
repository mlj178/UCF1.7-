using System.Collections;
using System.Collections.Generic;
using System.Linq;
using CFHUD;
using UnityEngine;
using UnityEngine.SceneManagement;
using cowsins;

namespace CFBots;

[DefaultExecutionOrder(-300)]
public class CFNanoMode : MonoBehaviour
{
	public CFNanoConfig config;

	public CFNanoAssets assets;

	public readonly List<CFNanoActor> Actors = new List<CFNanoActor>();

	public readonly List<CFNanoSupply> Supplies = new List<CFNanoSupply>();

	private readonly CFNanoHeadshotChain headshots = new CFNanoHeadshotChain();

	private readonly Dictionary<Weapon_SO, bool> originalMagazineLimits = new Dictionary<Weapon_SO, bool>();

	private readonly Dictionary<int, Vector2Int> totals = new Dictionary<int, Vector2Int>();

	private readonly Dictionary<int, Vector2> damageTotals = new Dictionary<int, Vector2>();

	private float nextSupply;

	private float think;

	private float nextAlarm;

	private int lastSecond = -1;

	private CFNanoHUD hud;

	private bool tornDown;

	private bool heroAnnounced;

	public static CFNanoMode Active { get; private set; }

	public CFBotMatch Match { get; private set; }

	public CFNanoUnityRoundRules UnityRules { get; private set; }

	public CFNanoHeadHealthHUD HeadHealth { get; private set; }

	public CFAIZombieBoost AIBoost { get; private set; }

	public CFNanoDamageStyle LastDamageStyle { get; private set; }

	public CFNanoNativeAssets Native => CFNanoNativeAssets.Load();

	public float SupplySeconds
	{
		get
		{
			if (!config.originalRules || !UnityRules)
			{
				return Mathf.Max(0f, nextSupply - Time.time);
			}
			return UnityRules.NextSupply;
		}
	}

	public CFNanoActor PlayerActor { get; private set; }

	public CFNanoPhase Phase { get; private set; }

	public float Remaining { get; private set; }

	public int Round { get; private set; }

	public int HumanWins { get; private set; }

	public int ZombieWins { get; private set; }

	public string Result { get; private set; } = "";

	public bool Resetting { get; private set; }

	public bool Fighting => Phase == CFNanoPhase.Combat;

	public int Humans => Actors.Count((CFNanoActor a) => (bool)a && a.Alive && !a.Zombie);

	public int Zombies => Actors.Count((CFNanoActor a) => (bool)a && a.Zombie && !a.Permanent);

	public int LivingZombies => Actors.Count((CFNanoActor a) => (bool)a && a.Alive && a.Zombie);

	public bool HeroTestActive => GetComponent<CFNanoHeroTester>()?.TestModeActive ?? false;

	public bool HeroAssetsReady { get; private set; }

	public bool ZombieTestActive => GetComponent<CFZombieSelection>()?.TestModeActive ?? false;

	public bool PracticeActive
	{
		get
		{
			if (!HeroTestActive)
			{
				return ZombieTestActive;
			}
			return true;
		}
	}

	public bool HeroReady
	{
		get
		{
			if (!PracticeActive && HeroAssetsReady && Fighting && config.heroes && Humans > 0)
			{
				if (Humans > config.heroThreshold)
				{
					if (config.originalRules && CFNanoUnityRoundRules.HeroNeed(Actors.Count) >= 0)
					{
						return HumanDeathsThisRound >= CFNanoUnityRoundRules.HeroNeed(Actors.Count);
					}
					return false;
				}
				return true;
			}
			return false;
		}
	}

	public int HumanDeathsThisRound { get; private set; }

	public float HumanMultiplier
	{
		get
		{
			if (!config.originalRules)
			{
				return config.humanDamage + Mathf.Clamp01(1f - (float)Humans / (float)Mathf.Max(1, Actors.Count)) * 0.75f;
			}
			return 1f;
		}
	}

	public void PrepareGun(WeaponController controller)
	{
		Weapon_SO weapon = controller.Weapon;
		if (CFNanoUnityRoundRules.IsGun(weapon) && !originalMagazineLimits.ContainsKey(weapon))
		{
			originalMagazineLimits[weapon] = weapon.limitedMagazines;
			weapon.limitedMagazines = true;
			if ((bool)controller.Id)
			{
				controller.Id.totalBullets = weapon.magazineSize * 6;
			}
		}
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
	private static void Boot()
	{
		Active = null;
		SceneManager.sceneLoaded -= Loaded;
		SceneManager.sceneLoaded += Loaded;
	}

	private static void Loaded(Scene scene, LoadSceneMode load)
	{
		if (CFGameSession.Mode != 2 || scene.path == "Assets/CFGame/Scenes/CF_MainMenu.unity")
		{
			return;
		}
		CFBotMatch cFBotMatch = Object.FindAnyObjectByType<CFBotMatch>();
		if (!cFBotMatch)
		{
			return;
		}
		CFMatchFlow component = cFBotMatch.GetComponent<CFMatchFlow>();
		if ((bool)component)
		{
			component.enabled = false;
		}
		MonoBehaviour[] components = cFBotMatch.GetComponents<MonoBehaviour>();
		foreach (MonoBehaviour monoBehaviour in components)
		{
			if (monoBehaviour is CFClassicTopScore || monoBehaviour is CFPlayerDeathView)
			{
				monoBehaviour.enabled = false;
			}
		}
		cFBotMatch.autoStart = false;
		cFBotMatch.gameObject.AddComponent<CFNanoMode>();
	}

	private void Awake()
	{
		Active = this;
		config = CFNanoConfig.Read();
		assets = CFNanoAssets.Load();
		Match = GetComponent<CFBotMatch>();
		UnityRules = base.gameObject.AddComponent<CFNanoUnityRoundRules>();
		UnityRules.mode = this;
		base.gameObject.AddComponent<CFNanoUnityAbsorb>().mode = this;
	}

	private IEnumerator Start()
	{
		yield return null;
		if (!assets)
		{
			Debug.LogError("[Nano4] Missing resource catalog");
			yield break;
		}
		StartCoroutine(PrepareHeroResources());
		hud = base.gameObject.AddComponent<CFNanoHUD>();
		hud.mode = this;
		HeadHealth = base.gameObject.AddComponent<CFNanoHeadHealthHUD>();
		HeadHealth.mode = this;
		AIBoost = base.gameObject.AddComponent<CFAIZombieBoost>();
		AIBoost.mode = this;
		base.gameObject.AddComponent<CFNanoUnityRuleHUD>().mode = this;
		if (!GetComponent<CFNanoBotControls>())
		{
			base.gameObject.AddComponent<CFNanoBotControls>().mode = this;
		}
		if (!GetComponent<CFNanoHeroTester>())
		{
			base.gameObject.AddComponent<CFNanoHeroTester>().mode = this;
		}
		if (!GetComponent<CFNanoHeroSkillHUD>())
		{
			base.gameObject.AddComponent<CFNanoHeroSkillHUD>().mode = this;
		}
		if (!GetComponent<CFZombieSelection>())
		{
			base.gameObject.AddComponent<CFZombieSelection>().mode = this;
		}
		if (!GetComponent<CFZombieSkillNotice>())
		{
			base.gameObject.AddComponent<CFZombieSkillNotice>().mode = this;
		}
		if (!GetComponent<CFZombieSkillHUD>())
		{
			base.gameObject.AddComponent<CFZombieSkillHUD>().mode = this;
		}
		BeginRound();
	}

	private IEnumerator PrepareHeroResources()
	{
		Coroutine effects = StartCoroutine(CFHeroFxLibrary.Preload());
		Coroutine zombieEffects = StartCoroutine(CFZombieWorldFx.Preload());
		yield return CFNanoHeroCatalog.Preload();
		yield return effects;
		yield return zombieEffects;
		HeroAssetsReady = true;
	}

	public void BeginRound()
	{
		headshots.Clear();
		if ((bool)HeadHealth)
		{
			HeadHealth.ResetRound();
		}
		AIBoost?.ResetRound();
		CFNavigationWorkshop component = GetComponent<CFNavigationWorkshop>();
		if ((object)component != null && component.Editing)
		{
			GetComponent<CFNavigationWorkshop>().EndEditing();
		}
		CFSourceParticleEmitter.Clear(this);
		CloseWeaponMenus();
		GetComponent<CFZombieSelection>()?.ResetForRound();
		GetComponent<CFNanoHeroTester>()?.ResetForRound();
		GetComponent<CFNanoHeroSelection>()?.ResetForRound();
		if ((bool)hud)
		{
			hud.ResetForRound();
		}
		Cursor.lockState = CursorLockMode.Locked;
		Cursor.visible = false;
		Resetting = true;
		bool flag = Round > 0 && Actors.Count == config.bots + 1 && Actors.All((CFNanoActor a) => (bool)a && (a.IsPlayer || a.ReusableRoundBot)) && Match.Bots.Count() == config.bots;
		try
		{
			Round++;
			if (config.originalRules)
			{
				UnityRules.Begin();
			}
			HumanDeathsThisRound = 0;
			heroAnnounced = false;
			Result = "";
			Phase = CFNanoPhase.Countdown;
			Remaining = config.countdown;
			ClearSupplies();
			CFNanoActor[] array = Actors.ToArray();
			foreach (CFNanoActor cFNanoActor in array)
			{
				if ((bool)cFNanoActor)
				{
					totals[cFNanoActor.Index] = new Vector2Int(cFNanoActor.Kills, cFNanoActor.Deaths);
					damageTotals[cFNanoActor.Index] = new Vector2(cFNanoActor.DamageTotal, cFNanoActor.DamagePoints);
					if (!flag && cFNanoActor != PlayerActor)
					{
						cFNanoActor.Shutdown();
					}
				}
			}
			Actors.Clear();
			Match.respawn = false;
			Match.grCount = config.bots;
			Match.blCount = 0;
			Match.playerTeam = CFTeam.GR;
			if (!flag)
			{
				Match.RestartMatch();
			}
			Match.SetFreezeMovement(value: false);
			Match.SetDisableShooting(value: false);
			PlayerStats player = Match.PlayerMember.player;
			PlayerActor = player.GetComponent<CFNanoActor>() ?? player.gameObject.AddComponent<CFNanoActor>();
			PlayerActor.Initialize(this, Match.PlayerMember, -1);
			PlayerActor.AppearanceTeam = CFGameSession.Team;
			Actors.Add(PlayerActor);
			foreach (CFBotAgent bot in Match.Bots)
			{
				bot.respawn = false;
				CFNanoActor cFNanoActor2 = (flag ? bot.GetComponent<CFNanoActor>() : bot.gameObject.AddComponent<CFNanoActor>());
				cFNanoActor2.Initialize(this, bot.member, bot.slotIndex);
				Actors.Add(cFNanoActor2);
			}
			foreach (CFNanoActor actor in Actors)
			{
				actor.Soldier();
				if (totals.TryGetValue(actor.Index, out var value))
				{
					actor.Kills = value.x;
					actor.Deaths = value.y;
				}
				if (damageTotals.TryGetValue(actor.Index, out var value2))
				{
					actor.DamageTotal = value2.x;
					actor.DamagePoints = (int)value2.y;
				}
			}
			if (flag)
			{
				Match.ResetNanoBotsInPlace();
			}
			PlayerActor.Teleport(SpawnPoint(zombie: false));
			CFBotJumpEnvelope.SanitizeSceneLinks(Match);
			CFCampDirector.For(Match).Changed();
			CFTeamViewmodel.SetTeam(PlayerActor.AppearanceTeam);
			CFKillMarkHUD.ResetSession();
			lastSecond = -1;
			if ((bool)hud)
			{
				hud.Announce("CHUẨN BỊ BIẾN DỊ", 3f);
			}
			Debug.Log("[Nano4] Round " + Round + " countdown, participants=" + Actors.Count);
		}
		finally
		{
			Resetting = false;
		}
	}

	public void RestartMatch()
	{
		int num = (ZombieWins = 0);
		int round = (HumanWins = num);
		Round = round;
		totals.Clear();
		damageTotals.Clear();
		foreach (CFNanoActor actor in Actors)
		{
			if ((bool)actor)
			{
				actor.Kills = (actor.Deaths = (actor.DamagePoints = 0));
				actor.DamageTotal = (actor.DamageRemainder = 0f);
			}
		}
		BeginRound();
	}

	public Vector3 SpawnPoint(bool zombie)
	{
		Vector3[] array = Match.grSpawns.Concat(Match.blSpawns).ToArray();
		if (array.Length == 0)
		{
			return base.transform.position;
		}
		return (from p in array.OrderBy((Vector3 _) => Random.value).Take(12)
			orderby (from a in Actors
				where (bool)a && a.Alive && a.Zombie != zombie
				select Vector3.Distance(a.transform.position, p)).DefaultIfEmpty(100f).Min() descending
			select p).First();
	}

	public void CloseWeaponMenus()
	{
		GetComponent<CFZombieSelection>()?.Close();
		CFNavigationWorkshop component = GetComponent<CFNavigationWorkshop>();
		if ((object)component != null && component.MenuOpen)
		{
			GetComponent<CFNavigationWorkshop>().SetOpen(open: false);
		}
		GetComponent<CFNanoHeroTester>()?.Close();
		GetComponent<CFNanoHeroSelection>()?.Close();
		CFNanoBotControls component2 = GetComponent<CFNanoBotControls>();
		if ((bool)component2 && component2.MenuOpen)
		{
			component2.SetMenu(open: false);
		}
		CFArsenalMenu cFArsenalMenu = Object.FindAnyObjectByType<CFArsenalMenu>();
		if ((bool)cFArsenalMenu && cFArsenalMenu.IsOpen)
		{
			cFArsenalMenu.Toggle(value: false);
		}
		CFViewmodelTuner cFViewmodelTuner = Object.FindAnyObjectByType<CFViewmodelTuner>();
		if ((bool)cFViewmodelTuner && cFViewmodelTuner.IsOpen)
		{
			cFViewmodelTuner.SetOpen(value: false);
		}
	}

	public void Outbreak()
	{
		if (Phase != CFNanoPhase.Countdown)
		{
			return;
		}
		CloseWeaponMenus();
		Phase = CFNanoPhase.Combat;
		Remaining = config.seconds;
		List<CFNanoActor> list = (from _ in Actors
			where (bool)_ && _.Alive
			orderby Random.value
			select _).ToList();
		if (list.Count < 2)
		{
			Debug.LogWarning("[Nano4] Round has too few living participants; restarting");
			BeginRound();
			return;
		}
		Vector2Int vector2Int = CFNanoOriginalRules.InitialZombies(list.Count);
		int num = ((!config.originalRules || config.initialZombies != 0) ? 1 : vector2Int.y);
		int num2 = ((config.initialZombies > 0) ? config.initialZombies : (config.originalRules ? (vector2Int.x + vector2Int.y) : Mathf.CeilToInt((float)list.Count / 10f)));
		if (config.originalRules && UnityRules.NanoAttribute == 1)
		{
			num = num2;
		}
		num2 = Mathf.Clamp(num2, 1, list.Count - 1);
		if (config.startRole == 1)
		{
			list.Remove(PlayerActor);
		}
		if (config.startRole == 2)
		{
			list.Remove(PlayerActor);
			list.Insert(0, PlayerActor);
		}
		for (int num3 = 0; num3 < num2; num3++)
		{
			list[num3].Transform((num3 >= num) ? CFNanoRole.NanoGhost : CFNanoRole.Terminator, config.species);
		}
		if (config.originalRules)
		{
			UnityRules.Outbreak();
		}
		nextSupply = Time.time + 30f;
		PlayerActor.PlaySound(Native ? Native.countdownFinish : assets.terminatorAppear, 0.85f);
		if ((bool)hud)
		{
			hud.Announce("KẺ HỦY DIỆT ĐÃ XUẤT HIỆN!", 4f);
		}
		CheckConclusion();
	}

	private void Update()
	{
		if (!assets || !PlayerActor || PauseMenu.isPaused || CFNavigationWorkshop.IsEditing(Match) || Phase == CFNanoPhase.Finished)
		{
			return;
		}
		CFNanoHeroTester component = GetComponent<CFNanoHeroTester>();
		if ((object)component != null && component.IsOpen)
		{
			return;
		}
		if (config.originalRules && Phase == CFNanoPhase.Combat)
		{
			UnityRules.Tick(PracticeActive ? 0f : Time.deltaTime);
		}
		if (!PracticeActive)
		{
			Remaining = Mathf.Max(0f, Remaining - Time.deltaTime);
		}
		if (Phase == CFNanoPhase.Countdown)
		{
			int num = Mathf.CeilToInt(Remaining);
			if (num != lastSecond)
			{
				lastSecond = num;
				if (num > 0 && num <= (config.originalRules ? 5 : 10) && (bool)hud)
				{
					hud.TickSound(num);
				}
			}
			if (Remaining <= 0f)
			{
				Outbreak();
			}
			return;
		}
		if (Phase == CFNanoPhase.Resolution)
		{
			if (!(Remaining <= 0f))
			{
				return;
			}
			if (Round >= config.rounds)
			{
				Phase = CFNanoPhase.Finished;
				if ((bool)hud)
				{
					hud.MatchOver();
				}
			}
			else
			{
				BeginRound();
			}
			return;
		}
		if (HeroReady && !heroAnnounced)
		{
			heroAnnounced = true;
			if (config.originalRules && PlayerActor.CanChooseHero)
			{
				CFNanoHeroSelection obj = GetComponent<CFNanoHeroSelection>() ?? base.gameObject.AddComponent<CFNanoHeroSelection>();
				obj.mode = this;
				obj.GrantWindow(PlayerActor);
			}
			PlayerActor.PlaySound(assets.heroReady, 0.8f);
			Notify("CHIẾN BINH CUỐI CÙNG · NHẤN E ĐỂ HÓA ANH HÙNG", 4f);
		}
		if (Time.time >= think)
		{
			think = Time.time + 0.2f;
			CFNanoActor[] array = Actors.ToArray();
			foreach (CFNanoActor cFNanoActor in array)
			{
				if ((bool)cFNanoActor)
				{
					if (cFNanoActor.Dead && cFNanoActor.Zombie && !cFNanoActor.Permanent && Time.time >= cFNanoActor.RespawnAt)
					{
						cFNanoActor.Revive();
					}
					if (cFNanoActor.Alive && !cFNanoActor.Zombie && cFNanoActor.Role == CFNanoRole.Soldier && HeroReady && !cFNanoActor.IsPlayer)
					{
						cFNanoActor.BecomeHero();
					}
				}
			}
			CheckConclusion();
		}
		if (!config.originalRules && config.supplies && Time.time >= nextSupply)
		{
			nextSupply = Time.time + 45f;
			DropSupplies();
		}
		if (!PracticeActive && Remaining <= 0f)
		{
			Finish(humansWin: true);
		}
	}

	public void CheckConclusion()
	{
		if (Fighting && !PracticeActive && !CFNavigationWorkshop.IsEditing(Match))
		{
			if (Humans == 0)
			{
				Finish(humansWin: false);
			}
			else if (Zombies == 0)
			{
				Finish(humansWin: true);
			}
		}
	}

	public void Finish(bool humansWin)
	{
		if (!Fighting)
		{
			return;
		}
		CloseWeaponMenus();
		Phase = CFNanoPhase.Resolution;
		Remaining = 7f;
		if (humansWin)
		{
			HumanWins++;
		}
		else
		{
			ZombieWins++;
		}
		if ((bool)Native)
		{
			PlayerActor.PlaySound(humansWin ? Native.humanWin : Native.zombieWin, 0.8f);
		}
		Result = (humansWin ? "CHIẾN BINH CHIẾN THẮNG" : "ZOMBIE CHIẾN THẮNG");
		ClearSupplies();
		foreach (CFNanoActor actor in Actors)
		{
			if ((bool)actor)
			{
				actor.Stop();
			}
		}
		if ((bool)hud)
		{
			hud.Announce(Result, 7f);
		}
	}

	public void Infection(CFNanoActor attacker, CFNanoActor victim)
	{
		if (!CFNanoBotControls.DamageAllowed(victim, attacker) || !Fighting || !victim.Alive || victim.Zombie || attacker == victim)
		{
			return;
		}
		if (victim.Role == CFNanoRole.Hero)
		{
			victim.Hurt(CFNanoMelee.Damage(attacker, heavy: false), attacker, knife: false, head: false);
		}
		else if (victim.NanoArmor)
		{
			victim.NanoArmor = false;
			victim.InvulnerableUntil = Time.time + 0.7f;
			CFNanoFX.Pulse(victim, Color.cyan);
			if (victim.IsPlayer && (bool)hud)
			{
				hud.Mark("DefenseNano");
			}
		}
		else
		{
			if (Time.time < victim.InvulnerableUntil)
			{
				return;
			}
			HumanDeathsThisRound++;
			victim.Deaths++;
			attacker.Kills++;
			attacker.InfectionCount++;
			victim.Transform(CFNanoRole.NanoGhost, config.species);
			attacker.ZombieRuntime?.OnInfection();
			if (config.originalRules)
			{
				UnityRules.GainExp(attacker, 1);
				UnityRules.Infected(attacker);
			}
			else
			{
				attacker.InfectScore++;
				bool flag = false;
				if (attacker.ZombieStage != null)
				{
					if (attacker.InfectScore == 2 || attacker.InfectScore == 5)
					{
						flag = attacker.ZombieRuntime?.Evolve() ?? false;
					}
				}
				else
				{
					attacker.Level = ((attacker.InfectScore >= 5) ? 3 : ((attacker.InfectScore < 2) ? 1 : 2));
				}
				attacker.MaxHP += 1000f;
				attacker.HP = Mathf.Min(attacker.MaxHP, attacker.HP + 1500f);
				attacker.SyncHealth();
				if ((bool)Native && !flag)
				{
					attacker.PlaySound((attacker.Level >= 3) ? Native.evolve3 : Native.evolve2, 0.65f);
				}
				if (attacker.Level > 1 && !flag)
				{
					attacker.RefreshModel();
				}
			}
			Report(attacker, victim, assets.claws, head: false, infection: true);
			if (attacker.IsPlayer && (bool)hud && !CFKillMarkHUD.ZombieInfection(attacker, attacker.InfectionCount))
			{
				hud.Mark("NANO_multi" + Mathf.Clamp(attacker.InfectionCount, 1, 4));
			}
			CheckConclusion();
		}
	}

	public void Killed(CFNanoActor victim, CFNanoActor attacker, Weapon_SO weapon, bool headshot, bool permanent)
	{
		if (config.originalRules)
		{
			UnityRules.Killed(attacker, victim);
		}
		if (!victim.Zombie)
		{
			HumanDeathsThisRound++;
		}
		if ((bool)attacker)
		{
			attacker.Kills++;
			if (!attacker.Zombie && victim.Zombie)
			{
				attacker.GetComponent<CFDevilHunterSkills>()?.OnZombieKilled(victim);
				attacker.NanoKillStreak++;
				if (attacker.IsPlayer && (bool)hud)
				{
					if (attacker.Role == CFNanoRole.Hero)
					{
						hud.NanoKill(attacker.NanoKillStreak, qualifiedHeroKill: true, victim);
					}
					else
					{
						CFKillMarkHUD.SoldierZombieKill(attacker, CFKillDetails.Create(weapon, headshot, gold: false, CFShotContext.ThroughWall));
					}
				}
			}
		}
		Report(attacker, victim, weapon, headshot);
		CheckConclusion();
	}

	private void Report(CFNanoActor killer, CFNanoActor victim, Weapon_SO weapon, bool head, bool infection = false)
	{
		CFKillFeed component = GetComponent<CFKillFeed>();
		if ((bool)component)
		{
			component.Add(new CFKillNotice
			{
				killer = ((!killer) ? "Môi trường" : (killer.IsPlayer ? "Bạn" : killer.name)),
				victim = (victim.IsPlayer ? "Bạn" : victim.name),
				killerTeam = (((bool)killer && killer.Zombie) ? CFTeam.BL : CFTeam.GR),
				victimTeam = ((!infection) ? (victim.Zombie ? CFTeam.BL : CFTeam.GR) : CFTeam.GR),
				hasKiller = killer,
				headshot = head,
				weapon = weapon,
				iconOverride = (((bool)killer && killer.Zombie) ? CFZombieHudResources.Claw(killer.ZombieStage?.resource, killer.ZombieStage?.weaponIndex ?? (-1)) : null)
			});
		}
	}

	public void Notify(string text, float seconds = 2f)
	{
		if ((bool)hud)
		{
			hud.Announce(text, seconds);
		}
	}

	public void Mark(string name)
	{
		if ((bool)hud)
		{
			hud.Mark(name);
		}
	}

	public void DamageApplied(CFNanoActor victim, CFNanoActor attacker, float amount, bool knife, bool head, CFNanoDamageStyle style = CFNanoDamageStyle.Normal)
	{
		if ((bool)attacker && attacker.IsPlayer && amount > 0f)
		{
			HitFeedback(head, amount, victim.AimPoint);
		}
		if ((bool)attacker && !attacker.Zombie && victim.Zombie && !(amount <= 0f))
		{
			if (headshots.Register(attacker.Index, victim.Index, victim.Deaths, head && !knife, Time.time, Time.frameCount) && (style == CFNanoDamageStyle.Normal || style == CFNanoDamageStyle.Head))
			{
				style = CFNanoDamageStyle.Critical;
			}
			LastDamageStyle = ((style != CFNanoDamageStyle.Normal) ? style : ((!head) ? CFNanoDamageStyle.Normal : CFNanoDamageStyle.Head));
			attacker.DamageTotal += amount;
			attacker.DamageRemainder += amount;
			int num = Mathf.FloorToInt(attacker.DamageRemainder / 1000f);
			attacker.DamageRemainder -= num * 1000;
			attacker.DamagePoints += num;
			if (attacker.IsPlayer && (bool)hud)
			{
				hud.NanoDamage(amount, num, (style != CFNanoDamageStyle.Normal) ? style : ((!head) ? CFNanoDamageStyle.Normal : CFNanoDamageStyle.Head));
			}
		}
	}

	public void HitFeedback(bool head, float damage = 0f, Vector3 point = default(Vector3))
	{
		UIEvents.onEnemyHit?.Invoke(head, arg2: false, point, damage, arg5: false);
		if ((bool)assets.hitSound)
		{
			AudioSource.PlayClipAtPoint(assets.hitSound, PlayerActor.Eye, 0.8f);
		}
	}

	public void DropSupplies()
	{
		if (!Fighting)
		{
			return;
		}
		bool[] array = new bool[2] { false, true };
		foreach (bool red in array)
		{
			if (Supplies.Count((CFNanoSupply x) => (bool)x && x.Red == red) >= 3)
			{
				continue;
			}
			Vector3[] patrolPoints = Match.patrolPoints;
			if (patrolPoints == null || patrolPoints.Length == 0)
			{
				continue;
			}
			Vector3[] array2 = patrolPoints.Where((Vector3 x) => Supplies.All((CFNanoSupply s) => !s || Vector3.Distance(s.transform.position, x) > 7f)).ToArray();
			if (array2.Length != 0)
			{
				Vector3 vector = array2[Random.Range(0, array2.Length)];
				GameObject obj = new GameObject(red ? "Nano red upgrade supply" : "Human yellow supply");
				obj.transform.SetParent(base.transform, worldPositionStays: false);
				obj.transform.position = vector + Vector3.up * 6f;
				CFNanoSupply cFNanoSupply = obj.AddComponent<CFNanoSupply>();
				cFNanoSupply.Initialize(this, red, vector);
				Supplies.Add(cFNanoSupply);
			}
		}
		if ((bool)Native)
		{
			PlayerActor.PlaySound(Native.helicopter, 0.55f);
			PlayerActor.PlaySound(Native.drop, 0.8f);
		}
		Notify("HÒM TIẾP TẾ ĐÃ XUẤT HIỆN", 3f);
	}

	public bool DropSupply(bool red)
	{
		Vector3[] patrolPoints = Match.patrolPoints;
		if (patrolPoints == null || patrolPoints.Length == 0)
		{
			return false;
		}
		Vector3[] array = patrolPoints.Where((Vector3 x) => Supplies.All((CFNanoSupply s) => !s || Vector3.Distance(s.transform.position, x) > 3f)).ToArray();
		if (array.Length == 0)
		{
			return false;
		}
		Vector3 vector = array[Random.Range(0, array.Length)];
		GameObject obj = new GameObject(red ? "Unity red supply" : "Unity blue supply");
		obj.transform.SetParent(base.transform, worldPositionStays: false);
		obj.transform.position = vector + Vector3.up * 6f;
		CFNanoSupply cFNanoSupply = obj.AddComponent<CFNanoSupply>();
		cFNanoSupply.Initialize(this, red, vector);
		Supplies.Add(cFNanoSupply);
		return true;
	}

	private void ClearSupplies()
	{
		CFNanoSupply[] array = Supplies.ToArray();
		foreach (CFNanoSupply cFNanoSupply in array)
		{
			if ((bool)cFNanoSupply)
			{
				Object.Destroy(cFNanoSupply.gameObject);
			}
		}
		Supplies.Clear();
	}

	public void ClearRoundForTest()
	{
		ClearSupplies();
	}

	public void ForTestPhase(CFNanoPhase phase, float seconds)
	{
		Phase = phase;
		Remaining = seconds;
	}

	private void OnDestroy()
	{
		GetComponent<CFNanoCrowdSafety>()?.Dispose();
		tornDown = true;
		foreach (KeyValuePair<Weapon_SO, bool> originalMagazineLimit in originalMagazineLimits)
		{
			if ((bool)originalMagazineLimit.Key)
			{
				originalMagazineLimit.Key.limitedMagazines = originalMagazineLimit.Value;
			}
		}
		if (Active == this)
		{
			Active = null;
		}
		CFNanoActor[] array = Actors.ToArray();
		foreach (CFNanoActor cFNanoActor in array)
		{
			if ((bool)cFNanoActor)
			{
				cFNanoActor.Shutdown();
			}
		}
	}
}
