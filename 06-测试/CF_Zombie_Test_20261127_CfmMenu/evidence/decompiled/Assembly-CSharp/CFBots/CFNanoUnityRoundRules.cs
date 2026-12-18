using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using cowsins;

namespace CFBots;

public sealed class CFNanoUnityRoundRules : MonoBehaviour
{
	public sealed class State
	{
		public int nanoLayer;

		public int humanLayer;

		public float tempHP;

		public float skillReady;

		public float sprintUntil;

		public float nextBotSkill;

		public CFNanoUnityGrave grave;

		public readonly HashSet<WeaponIdentification> grenadeLoads = new HashSet<WeaponIdentification>();

		public bool clothGiven;

		public int role = -1;
	}

	public CFNanoMode mode;

	private float lastW = -10f;

	private bool warned;

	private bool battleDone;

	private readonly Dictionary<CFNanoActor, State> states = new Dictionary<CFNanoActor, State>();

	private static readonly int[] heroDead = new int[30]
	{
		-1, -1, -1, -1, -1, -1, -1, 3, 4, 5,
		6, 7, 8, 9, 10, 10, 10, 11, 11, 11,
		12, 13, 13, 14, 14, 15, 16, 16, 17, 18
	};

	public int NanoAttribute { get; private set; } = -1;

	public int HumanAttribute { get; private set; } = -1;

	public bool BattleRound
	{
		get
		{
			if ((bool)mode)
			{
				return mode.Round % 5 == 0;
			}
			return false;
		}
	}

	public float CombatElapsed { get; private set; }

	public int SupplyWave { get; private set; }

	public float NextSupply
	{
		get
		{
			if (SupplyWave < (BattleRound ? 1 : 2))
			{
				return Mathf.Max(0f, (BattleRound ? 120f : ((SupplyWave == 0) ? 62f : ((SupplyWave == 1) ? 91f : float.PositiveInfinity))) - CombatElapsed);
			}
			return 0f;
		}
	}

	public float TemporaryHP(CFNanoActor a)
	{
		return For(a).tempHP;
	}

	public State For(CFNanoActor a)
	{
		if (!states.TryGetValue(a, out var value))
		{
			value = (states[a] = new State());
		}
		return value;
	}

	public static CFNanoUnityRoundRules Of(CFNanoActor a)
	{
		if (!a || !a.Mode || !a.Mode.config.originalRules)
		{
			return null;
		}
		return a.Mode.UnityRules;
	}

	public void RoleChanged(CFNanoActor a)
	{
		State state = For(a);
		state.role = (int)a.Role;
		state.tempHP = (state.skillReady = (state.sprintUntil = 0f));
	}

	public Vector3 RespawnPoint(CFNanoActor a)
	{
		if (!For(a).grave)
		{
			return mode.SpawnPoint(zombie: true);
		}
		return For(a).grave.transform.position;
	}

	public static bool IsGun(Weapon_SO w)
	{
		if ((bool)w && w.shootStyle != ShootStyle.Melee)
		{
			return (w.weaponObject?.GetComponent<CFArsenalItem>()?.special).GetValueOrDefault() == CFSpecialKind.None;
		}
		return false;
	}

	public bool Has(CFNanoActor a, int id)
	{
		if ((bool)a)
		{
			return (a.Zombie ? NanoAttribute : HumanAttribute) == id;
		}
		return false;
	}

	public static int HeroNeed(int count)
	{
		if (count > 30)
		{
			return Mathf.CeilToInt((float)count * 0.6f);
		}
		return heroDead[Mathf.Clamp(count - 1, 0, 29)];
	}

	public static int RedBoxCount(int count)
	{
		if (count >= 8)
		{
			if (count >= 16)
			{
				if (count >= 23)
				{
					if (count >= 28)
					{
						return Mathf.CeilToInt((float)count * 4f / 30f);
					}
					return 3;
				}
				return 2;
			}
			return 1;
		}
		return 0;
	}

	private static int Pick(int[] ids, int[] weights)
	{
		int num = Random.Range(0, weights.Sum());
		for (int i = 0; i < ids.Length; i++)
		{
			num -= weights[i];
			if (num < 0)
			{
				return ids[i];
			}
		}
		return ids.Last();
	}

	public void Begin()
	{
		states.Clear();
		CombatElapsed = 0f;
		SupplyWave = 0;
		warned = (battleDone = false);
		NanoAttribute = (BattleRound ? Pick(new int[7] { 0, 5, 6, 3, 4, 7, 9 }, new int[7] { 2, 3, 3, 3, 3, 2, 4 }) : Random.Range(0, 10));
		HumanAttribute = (BattleRound ? Pick(new int[4] { 11, 13, 16, 19 }, new int[4] { 5, 5, 2, 8 }) : Pick(Enumerable.Range(10, 10).ToArray(), new int[10] { 20, 15, 3, 5, 2, 2, 10, 3, 20, 20 }));
		Debug.Log($"[Unity Nano4T] Round {mode.Round} attributes nano={NanoAttribute} human={HumanAttribute}, battle={BattleRound}");
	}

	public void Outbreak()
	{
		if (mode.config.heroes && HumanAttribute == 10)
		{
			CFNanoActor[] array = mode.Actors.Where((CFNanoActor a) => (bool)a && a.Alive && a.Role == CFNanoRole.Soldier).ToArray();
			if (array.Length != 0)
			{
				array[Random.Range(0, array.Length)].Transform(CFNanoRole.Hero, 0, 1);
			}
		}
	}

	public void Tick(float delta)
	{
		if (!mode.Fighting)
		{
			return;
		}
		if (mode.PracticeActive)
		{
			delta = 0f;
		}
		CombatElapsed += delta;
		float num = (BattleRound ? 120 : ((SupplyWave == 0) ? 62 : 91));
		if (!mode.PracticeActive && mode.config.supplies && (!BattleRound || !battleDone) && SupplyWave < (BattleRound ? 1 : 2))
		{
			if (!warned && CombatElapsed >= num - 8f && mode.Actors.Count >= 8)
			{
				warned = true;
				mode.Notify(BattleRound ? "MASTER EVOLUTION · 8" : "SUPPLY · 8", 8f);
			}
			if (CombatElapsed >= num)
			{
				if (BattleRound)
				{
					BattleTransform();
					battleDone = true;
				}
				else
				{
					SpawnWave();
				}
				SupplyWave++;
				warned = false;
			}
		}
		foreach (CFNanoActor actor in mode.Actors)
		{
			if (!actor || !actor.Alive)
			{
				continue;
			}
			State state = For(actor);
			if (state.role != (int)actor.Role)
			{
				state.role = (int)actor.Role;
				state.skillReady = 0f;
				state.sprintUntil = 0f;
				state.tempHP = 0f;
			}
			if (Has(actor, 12) && (bool)actor.Player && actor.Role == CFNanoRole.Soldier)
			{
				WeaponIdentification[] inventory = actor.Player.GetComponent<WeaponController>().Inventory;
				if (inventory != null)
				{
					WeaponIdentification[] array = inventory;
					foreach (WeaponIdentification weaponIdentification in array)
					{
						if ((bool)weaponIdentification)
						{
							Weapon_SO weapon = weaponIdentification.weapon;
							if ((object)weapon != null && weapon.weaponObject?.GetComponent<CFArsenalItem>()?.special == CFSpecialKind.Grenade && state.grenadeLoads.Add(weaponIdentification))
							{
								weaponIdentification.totalBullets = Mathf.Max(weaponIdentification.totalBullets, 4);
							}
						}
					}
				}
			}
			if (Has(actor, 14))
			{
				actor.InfiniteAmmoUntil = Time.time + 1f;
				if ((bool)actor.HeroRuntime)
				{
					actor.HeroRuntime.RefillForSupply();
				}
			}
			if (actor.IsPlayer && Keyboard.current != null && actor.Player.GetComponent<PlayerControl>().CameraControllable && !mode.Match.MenuOpen)
			{
				CFZombieSelection component = mode.GetComponent<CFZombieSelection>();
				if ((object)component == null || !component.SuppressGameplay)
				{
					CFNanoHeroTester component2 = mode.GetComponent<CFNanoHeroTester>();
					if ((object)component2 == null || !component2.SuppressGameplay)
					{
						if (SharedShield(actor) && Keyboard.current.hKey.wasPressedThisFrame)
						{
							TrySharedSkill(actor);
						}
						if (SharedSprint(actor) && Keyboard.current.wKey.wasPressedThisFrame)
						{
							if (Time.time - lastW < 0.3f)
							{
								TrySharedSkill(actor);
							}
							lastW = Time.time;
						}
						continue;
					}
				}
			}
			if (!actor.IsPlayer && (SharedShield(actor) || SharedSprint(actor)) && Time.time >= state.nextBotSkill)
			{
				state.nextBotSkill = Time.time + 0.35f + (float)(Mathf.Abs(actor.Index) % 5) * 0.03f;
				if ((bool)actor.Brain?.Target && Vector3.Distance(actor.transform.position, actor.Brain.Target.transform.position) < 18f && CFNanoBrain.Visible(actor, actor.Brain.Target))
				{
					TrySharedSkill(actor);
				}
			}
		}
	}

	private void SpawnWave()
	{
		int num = RedBoxCount(mode.Actors.Count) + ((SupplyWave != 0) ? ((mode.Zombies >= 18) ? 2 : 0) : ((mode.Humans < 8) ? 1 : 2));
		if (mode.Actors.Count < 8)
		{
			num = 0;
		}
		if (NanoAttribute == 8)
		{
			num += 2;
		}
		int num2 = RedBoxCount(mode.Actors.Count) + ((HumanAttribute == 18) ? 2 : 0);
		for (int i = 0; i < num; i++)
		{
			mode.DropSupply(red: true);
		}
		for (int j = 0; j < num2; j++)
		{
			mode.DropSupply(red: false);
		}
		Debug.Log($"[Unity Nano4T] Supply wave={SupplyWave} red={num} blue={num2}");
	}

	private void BattleTransform()
	{
		CFNanoActor[] array = mode.Actors.ToArray();
		foreach (CFNanoActor cFNanoActor in array)
		{
			if ((bool)cFNanoActor && cFNanoActor.Alive)
			{
				if (cFNanoActor.Zombie)
				{
					cFNanoActor.Transform(CFNanoRole.MasterTerminator);
				}
				else if (mode.config.heroes)
				{
					cFNanoActor.Transform(CFNanoRole.Hero, 0, (new int[4] { 5, 6, 7, 9 })[Random.Range(0, 4)]);
				}
			}
		}
		Debug.Log("[Unity Nano4T] Battle-round master transformation");
	}

	public float Cooldown(CFNanoActor a, float value)
	{
		if (!Has(a, 0))
		{
			return value;
		}
		return value * 0.5f;
	}

	public float Move(CFNanoActor a)
	{
		return (Has(a, 7) ? (1f + 0.01f * (float)For(a).nanoLayer) : 1f) * ((Time.time < For(a).sprintUntil) ? 1.4f : 1f);
	}

	public float AttackSpeed(CFNanoActor a)
	{
		if (!Has(a, 7))
		{
			return 1f;
		}
		return 1f + 0.08f * (float)For(a).nanoLayer;
	}

	public float Range(CFNanoActor a)
	{
		if (!Has(a, 5))
		{
			return 1f;
		}
		return 1.3f;
	}

	public float Melee(CFNanoActor a, float value)
	{
		if (!Has(a, 5))
		{
			return value;
		}
		return value + 3000f;
	}

	public float Incoming(CFNanoActor a)
	{
		if (!Has(a, 3))
		{
			if (!Has(a, 4))
			{
				return 1f;
			}
			return Mathf.Max(0f, 1f - 0.05f * (float)For(a).nanoLayer);
		}
		return 0.5f;
	}

	public float Outgoing(CFNanoActor a, float value, bool grenade, ref CFNanoDamageStyle style)
	{
		if (!a)
		{
			return value;
		}
		State state = For(a);
		if (Has(a, 6))
		{
			value *= 1f + 0.4f * (float)state.nanoLayer;
		}
		if (Has(a, 11))
		{
			value *= 1f + 0.15f * (float)state.humanLayer;
		}
		if (Has(a, 13))
		{
			value *= 1f + 0.3f * (float)state.humanLayer;
		}
		if (grenade && Has(a, 12))
		{
			value *= 5f;
		}
		if (Has(a, 19) && Random.value < ((a.Role == CFNanoRole.Hero) ? 0.3f : 0.8f))
		{
			value *= 2f;
			style = CFNanoDamageStyle.Critical;
		}
		return value;
	}

	public float Absorb(CFNanoActor a, float damage)
	{
		State state = For(a);
		float num = Mathf.Min(state.tempHP, damage);
		state.tempHP -= num;
		return damage - num;
	}

	public void Infected(CFNanoActor a)
	{
		if (Has(a, 6))
		{
			State state = For(a);
			state.nanoLayer++;
			state.tempHP += 2000f;
		}
	}

	public void Killed(CFNanoActor a, CFNanoActor victim)
	{
		if ((bool)a && !a.Zombie && victim.Zombie && Has(a, 11))
		{
			For(a).humanLayer = Mathf.Min(99, For(a).humanLayer + 1);
		}
		if (victim.Zombie && Has(victim, 9))
		{
			CFNanoUnityGrave.Create(victim);
		}
	}

	public float LevelBonus(CFNanoActor a)
	{
		int num = CFNanoUnityRules.ZombieRole(a);
		return ((num >= 8 && num <= 12) ? 2000 : ((num >= 13 || a.Level == 2) ? 1000 : ((a.Level >= 3) ? 4000 : 0))) + (Has(a, 2) ? 3000 : 0);
	}

	public void Pickup(CFNanoActor a)
	{
		State state = For(a);
		if (a.Zombie)
		{
			state.nanoLayer++;
			GainExp(a, 1);
			switch (Pick(new int[4] { 0, 1, 2, 3 }, new int[4] { 15, 5, 5, 5 }))
			{
			case 0:
				state.tempHP += 500f;
				break;
			case 1:
				a.HP = Mathf.Min(a.MaxHP, a.HP + 10000f);
				break;
			case 2:
				GainExp(a, Mathf.Max(0, 5 - a.InfectScore));
				break;
			default:
				a.InvulnerableUntil = Time.time + 3f;
				a.ShieldUntil = Time.time + 3f;
				break;
			}
			if (NanoAttribute == 8 && a.Role != CFNanoRole.MasterTerminator)
			{
				a.Transform(CFNanoRole.MasterTerminator);
			}
			a.SyncHealth();
		}
		else
		{
			state.humanLayer++;
			int num = Pick(new int[5] { 0, 1, 2, 3, 4 }, new int[5] { 5, 10, 10, 5, 5 });
			if (num == 0 && !state.clothGiven)
			{
				a.NanoArmor = true;
				state.clothGiven = true;
			}
			else
			{
				switch (num)
				{
				case 1:
					a.GiveHeavyWeapon(CFNanoUnityFxAssets.Load()?.supplyFal ?? UnitySupplyWeapon("FalCamo", mode.assets.gatling));
					break;
				case 2:
					a.GiveHeavyWeapon(UnitySupplyWeapon("AT4", mode.assets.launcher));
					break;
				default:
					CFNanoUnitySupplyGrenade.Give(a, num == 3);
					break;
				}
			}
			a.BotReserve = 600;
			if (mode.config.heroes && HumanAttribute == 18)
			{
				a.Transform(CFNanoRole.Hero, 0, (new int[4] { 5, 6, 7, 9 })[Random.Range(0, 4)]);
			}
		}
		Debug.Log($"[Unity Nano4T] Pickup actor={a.Index} red={a.Zombie} layers={state.nanoLayer}/{state.humanLayer}");
	}

	private static Weapon_SO UnitySupplyWeapon(string key, Weapon_SO fallback)
	{
		return CFNanoUnitySupplyAssets.Find(key) ?? fallback;
	}

	public void GainExp(CFNanoActor a, int count)
	{
		a.InfectScore += count;
		int num = ((a.InfectScore >= 5) ? 3 : ((a.InfectScore < 2) ? 1 : 2));
		while (a.Level < num)
		{
			CFZombieRuntime zombieRuntime = a.ZombieRuntime;
			if ((object)zombieRuntime == null || !zombieRuntime.Evolve())
			{
				a.Level++;
				float num2 = LevelBonus(a);
				a.MaxHP += num2;
				a.HP = Mathf.Min(a.MaxHP, a.HP + num2);
				a.RefreshModel();
			}
		}
		a.SyncHealth();
	}

	public bool SharedShield(CFNanoActor a)
	{
		if (!a.Zombie && Has(a, 16))
		{
			return a.Role == CFNanoRole.Soldier;
		}
		return false;
	}

	public bool SharedSprint(CFNanoActor a)
	{
		if (!a.Zombie && Has(a, 17))
		{
			return a.Role == CFNanoRole.Soldier;
		}
		return false;
	}

	public float SharedCooldown(CFNanoActor a)
	{
		return Mathf.Max(0f, For(a).skillReady - Time.time);
	}

	public bool TrySharedSkill(CFNanoActor a)
	{
		if (!a || !a.Alive || Time.time < a.FrozenUntil || SharedCooldown(a) > 0f || !CFNanoBotControls.AttacksAllowed(a))
		{
			return false;
		}
		State state = For(a);
		if (SharedShield(a))
		{
			a.InvulnerableUntil = Time.time + 2f;
			state.skillReady = Time.time + Cooldown(a, 9f);
			CFNanoUnityPresentation.Play(a, "UnityGoldShieldScreen", 2f, firstPerson: true);
			if (!a.IsPlayer)
			{
				CFNanoUnityPresentation.Play(a, "UnityGoldShieldWorld", 2f);
			}
		}
		else
		{
			if (!SharedSprint(a))
			{
				return false;
			}
			state.sprintUntil = Time.time + 2f;
			state.skillReady = Time.time + Cooldown(a, 12f);
			if (a.IsPlayer)
			{
				(a.GetComponent<CFNanoUnityFov>() ?? a.gameObject.AddComponent<CFNanoUnityFov>()).Begin(a, a.Player.GetComponent<WeaponController>().MainCamera.fieldOfView + 7.5f, 2f);
				CFNanoUnityPresentation.Play(a, "UnitySPAgentWind", 2f, firstPerson: true);
			}
		}
		Debug.Log($"[Unity Nano4T] Shared skill actor={a.Index} shield={SharedShield(a)}");
		return true;
	}
}
