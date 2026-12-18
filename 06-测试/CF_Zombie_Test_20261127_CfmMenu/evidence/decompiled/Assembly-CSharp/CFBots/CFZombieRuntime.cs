using System;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using cowsins;

namespace CFBots;

[DefaultExecutionOrder(1160)]
public sealed class CFZombieRuntime : MonoBehaviour
{
	public int QueuedType = -1;

	private float speedUntil;

	private float jumpUntil;

	private float warpExpiresAt;

	private float voidPreviewUntil;

	private CFZombieSmoke smoke;

	private GameObject warpFx;

	private GameObject warpPreviewFx;

	private GameObject shieldFx;

	private float baseJump;

	private bool savedJump;

	private bool voidPreviewValid;

	private Vector3 voidPreviewPoint;

	private readonly float[] ready = new float[2];

	public CFQQDemonRework Demon { get; private set; }

	public CFViperZombieSkills Viper { get; private set; }

	public CFZombieUtilitySkills Utility { get; private set; }

	public CFZombieSpecialSkills Special { get; private set; }

	public int AbsorbedCorpses { get; private set; }

	public CFNanoActor Actor { get; private set; }

	public CFZombieStage Stage
	{
		get
		{
			if (!Actor)
			{
				return null;
			}
			return Actor.ZombieStage;
		}
	}

	public float ActiveUntil { get; private set; }

	public float ReadyAt { get; private set; }

	public bool HasWarpPoint { get; private set; }

	public Vector3 WarpPoint { get; private set; }

	public bool VoidPreviewing { get; private set; }

	public bool UnityClassicTerminator => false;

	public float MovementMultiplier
	{
		get
		{
			float num = ((Time.time < speedUntil) ? CFNanoUnityRules.Speed(Actor, (Stage?.resource == "HulkNano") ? 1.13f : 1.08f) : 1f) * (Utility ? Utility.MoveMultiplier : 1f) * (Viper ? Viper.MovementMultiplier : 1f) * (Special ? Special.MoveMultiplier : 1f);
			float num2;
			if ((bool)Actor && Actor.Shielded)
			{
				CFZombieStage stage = Stage;
				if (stage != null && stage.BehaviorSkill == 10 && Stage.resource.StartsWith("DemonTerminator", StringComparison.Ordinal) && Time.time >= speedUntil)
				{
					num2 = 1.3f;
					goto IL_010c;
				}
			}
			num2 = 1f;
			goto IL_010c;
			IL_010c:
			return num * num2;
		}
	}

	public float PassiveJumpMultiplier
	{
		get
		{
			CFZombieStage stage = Stage;
			if (stage == null || stage.ability != 1)
			{
				return 1f;
			}
			return 1.2f;
		}
	}

	public bool CanAct
	{
		get
		{
			if ((bool)Actor && Actor.Alive && Actor.Zombie && Actor.Mode.Fighting && Time.time >= Actor.FrozenUntil && !PauseMenu.isPaused)
			{
				return CFNanoBotControls.AttacksAllowed(Actor);
			}
			return false;
		}
	}

	public float ShieldIncomingMultiplier => CFNanoUnityRules.Incoming(Actor, LegacyShieldIncomingMultiplier);

	private float LegacyShieldIncomingMultiplier
	{
		get
		{
			if (!(Stage?.resource == "ArmoredTerminator"))
			{
				if (!(Stage?.resource == "DemonTerminator_Reaper"))
				{
					CFZombieStage stage = Stage;
					if (stage == null || !stage.resource.StartsWith("DemonTerminator", StringComparison.Ordinal))
					{
						return 0.03f;
					}
					return 0.5f;
				}
				return 0.4f;
			}
			return 0.6f;
		}
	}

	public event Action<int> SkillActivated;

	public float Cooldown(int slot)
	{
		CFZombieStage stage = Stage;
		if (stage == null || stage.skillId != 121 || slot != 0 || !Viper)
		{
			if (!CFQQDemonRework.IsReworkStage(Stage) || !Demon)
			{
				return Mathf.Max(0f, ready[Mathf.Clamp(slot, 0, 1)] - Time.time);
			}
			if (slot != 0)
			{
				if (Demon.DashCharges <= 0)
				{
					return Demon.DashCooldown;
				}
				return 0f;
			}
			return Demon.DiveCooldown;
		}
		return Viper.BoxCooldown;
	}

	public void Initialize(CFNanoActor actor)
	{
		ResetState();
		Actor = actor;
		ConfigureDemon();
		(GetComponent<CFNanoUnityZombiePresentation>() ?? base.gameObject.AddComponent<CFNanoUnityZombiePresentation>()).actor = actor;
		Special = GetComponent<CFZombieSpecialSkills>() ?? base.gameObject.AddComponent<CFZombieSpecialSkills>();
		Special.Actor = actor;
		Utility = GetComponent<CFZombieUtilitySkills>() ?? base.gameObject.AddComponent<CFZombieUtilitySkills>();
		Utility.Actor = actor;
		Viper = GetComponent<CFViperZombieSkills>() ?? base.gameObject.AddComponent<CFViperZombieSkills>();
		Viper.Actor = actor;
		if ((bool)actor.Player)
		{
			(GetComponent<CFZombieViewEffects>() ?? base.gameObject.AddComponent<CFZombieViewEffects>()).Actor = actor;
		}
		if ((bool)actor.Player)
		{
			baseJump = actor.Player.GetComponent<PlayerMovement>().playerSettings.jumpForce;
			savedJump = true;
		}
		ApplyPassiveJump();
	}

	private void ConfigureDemon()
	{
		Demon = GetComponent<CFQQDemonRework>();
		bool flag = CFQQDemonRework.IsReworkStage(Stage);
		if (flag && !Demon)
		{
			Demon = base.gameObject.AddComponent<CFQQDemonRework>();
		}
		if ((bool)Demon)
		{
			Demon.Actor = Actor;
			Demon.enabled = flag;
		}
	}

	public void ApplyPassiveJump()
	{
		if (savedJump && (bool)Actor && (bool)Actor.Player)
		{
			Actor.Player.GetComponent<PlayerMovement>().playerSettings.jumpForce = baseJump * PassiveJumpMultiplier * ((Time.time < jumpUntil) ? 1.4f : 1f);
		}
	}

	public bool SelectForTest(int type)
	{
		CFZombieStage cFZombieStage = CFZombieCatalog.Load()?.Get(type);
		if (cFZombieStage == null || !CFZombieCatalog.Load().IsSelectable(type) || !Actor || !Actor.Mode.Fighting)
		{
			return false;
		}
		Actor.GetComponent<CFZombieQueenBuff>()?.Expire();
		Actor.NanoType = type;
		ConfigureDemon();
		Actor.Species = ((cFZombieStage.resource == "HulkNano") ? 1 : (cFZombieStage.female ? 2 : 0));
		ResetState();
		Actor.Level = CFZombieCatalog.Load().EvolutionRank(type);
		Actor.InfectScore = ((Actor.Level >= 3) ? 5 : ((Actor.Level == 2) ? 2 : 0));
		Actor.HP = (Actor.MaxHP = CFNanoUnityRules.ZombieHealth(Actor, Actor.Mode.config.zombieHP + (float)cFZombieStage.addHP));
		Actor.RefreshModel();
		Actor.SyncHealth();
		Actor.ApplyPlayerLocomotion(force: true);
		ApplyPassiveJump();
		return true;
	}

	public bool Evolve()
	{
		CFZombieStage cFZombieStage = ((Stage == null) ? null : CFZombieCatalog.Load()?.Get(Stage.nextType));
		if (cFZombieStage == null || !CFZombieCatalog.Load().IsSelectable(cFZombieStage.nanoType) || !Actor.Alive)
		{
			return false;
		}
		int addHP = Stage.addHP;
		CancelActive();
		Actor.NanoType = cFZombieStage.nanoType;
		ConfigureDemon();
		Actor.Level++;
		Actor.InfectScore = Mathf.Max(Actor.InfectScore, (Actor.Level >= 3) ? 5 : 2);
		float num = CFNanoUnityRoundRules.Of(Actor)?.LevelBonus(Actor) ?? ((float)Mathf.Max(0, cFZombieStage.addHP - addHP));
		Actor.MaxHP += num;
		Actor.HP = Mathf.Min(Actor.MaxHP, Actor.HP + num);
		Actor.RefreshModel();
		Actor.SyncHealth();
		Actor.PlaySound(Actor.Mode.Native ? Actor.Mode.Native.evolve2 : null);
		ApplyPassiveJump();
		return true;
	}

	public bool ApplyQueuedOnRespawn()
	{
		int queuedType = QueuedType;
		CFZombieStage cFZombieStage = CFZombieCatalog.Load()?.Get(queuedType);
		if (cFZombieStage == null || !CFZombieCatalog.Load().IsSelectable(queuedType))
		{
			return false;
		}
		ResetState();
		Actor.NanoType = queuedType;
		ConfigureDemon();
		Actor.Species = ((cFZombieStage.resource == "HulkNano") ? 1 : (cFZombieStage.female ? 2 : 0));
		Actor.Level = CFZombieCatalog.Load().EvolutionRank(queuedType);
		Actor.InfectScore = ((Actor.Level >= 3) ? 5 : ((Actor.Level == 2) ? 2 : 0));
		ApplyPassiveJump();
		Actor.MaxHP = CFNanoUnityRules.ZombieHealth(Actor, ((Actor.Role == CFNanoRole.MasterTerminator) ? (Actor.Mode.config.terminatorHP + 5000f) : ((Actor.Role == CFNanoRole.Terminator) ? Actor.Mode.config.terminatorHP : Actor.Mode.config.zombieHP)) + (float)cFZombieStage.addHP);
		return true;
	}

	public void Queue(int type)
	{
		CFZombieCatalog cFZombieCatalog = CFZombieCatalog.Load();
		if ((object)cFZombieCatalog != null && cFZombieCatalog.IsSelectable(type))
		{
			QueuedType = type;
		}
	}

	public bool TryAbsorb()
	{
		if (CanAct)
		{
			CFZombieStage stage = Stage;
			if (stage != null && stage.resource.StartsWith("QueenTerminator", StringComparison.Ordinal) && AbsorbedCorpses < 10)
			{
				CFZombieCorpse cFZombieCorpse = CFZombieCorpse.Nearest(Actor);
				if (!cFZombieCorpse)
				{
					return false;
				}
				AbsorbedCorpses++;
				Actor.MaxHP += 1000f;
				Actor.HP = Mathf.Min(Actor.MaxHP, Actor.HP + 1000f);
				Actor.SyncHealth();
				CFZombieWorldFx.Play(Actor, "3rd_n_queen_terminator_skill2_recall", cFZombieCorpse.transform.position);
				Actor.Visual?.PlayZombieClip("skill2_1");
				if (Stage.nanoType == 68 && cFZombieCorpse.actor.Dead && cFZombieCorpse.actor.Zombie && cFZombieCorpse.actor.Deaths == cFZombieCorpse.death)
				{
					CFNanoActor actor = cFZombieCorpse.actor;
					Vector3 vector = cFZombieCorpse.transform.position;
					if ((bool)actor.Agent)
					{
						vector = ((!NavMesh.SamplePosition(vector, out var hit, 4f, -1)) ? Actor.Mode.SpawnPoint(zombie: true) : hit.position);
						actor.Agent.enabled = false;
						actor.transform.position = vector;
					}
					actor.Permanent = false;
					actor.Transform(CFNanoRole.NanoGhost, 0, -1, 2);
					actor.Teleport(vector);
				}
				cFZombieCorpse.Consume();
				return true;
			}
		}
		return false;
	}

	public void OnDealtDamage(CFNanoActor target, float damage)
	{
		if ((bool)target && target.Role == CFNanoRole.Hero && !target.Alive)
		{
			Utility?.AddSweepEnergy(0.4f);
		}
	}

	public void GainSupplyEvolution(int count)
	{
		if (!Actor || !Actor.Alive || !Actor.Zombie || count <= 0)
		{
			return;
		}
		count = Mathf.Min(count, Mathf.Max(0, 5 - Actor.InfectScore));
		if (count <= 0)
		{
			return;
		}
		CFNanoUnityRoundRules cFNanoUnityRoundRules = CFNanoUnityRoundRules.Of(Actor);
		if (cFNanoUnityRoundRules != null)
		{
			cFNanoUnityRoundRules.GainExp(Actor, count);
			return;
		}
		Actor.InfectScore += count;
		int num = ((Actor.InfectScore >= 5) ? 3 : ((Actor.InfectScore < 2) ? 1 : 2));
		while (Actor.Level < num)
		{
			CFZombieStage stage = Stage;
			if (stage == null || !stage.CanEvolve || !Evolve())
			{
				break;
			}
		}
		Actor.SyncHealth();
	}

	public void OnInfection()
	{
		Utility?.AddSweepEnergy(0.2f);
	}

	public void BotUse(CFNanoActor target)
	{
		if (!CanAct)
		{
			return;
		}
		if (CFQQDemonRework.IsReworkStage(Stage))
		{
			Demon?.BotUse(target);
		}
		else if (UnityClassicTerminator)
		{
			TryPrimary();
		}
		else if (Stage.resource.StartsWith("VoidTerminator", StringComparison.Ordinal))
		{
			if (!HasWarpPoint)
			{
				if ((bool)target && Vector3.Distance(Actor.transform.position, target.transform.position) > 8f)
				{
					TrySkill(0);
				}
			}
			else if ((bool)target && Vector3.Distance(Actor.transform.position, target.transform.position) > 4f)
			{
				TrySkill(1);
			}
		}
		else if (Stage.resource == "ArmoredTerminator")
		{
			TrySkill(1);
			if ((bool)target && Vector3.Distance(Actor.transform.position, target.transform.position) < 12f)
			{
				TrySkill(0);
			}
		}
		else
		{
			TryPrimary();
		}
	}

	public bool TryPrimary()
	{
		if (UnityClassicTerminator)
		{
			return TrySkill(0);
		}
		if (Stage == null)
		{
			return false;
		}
		int num = Array.FindIndex(Stage.keys, (string k) => k == "F");
		return TrySkill((num >= 0) ? num : 0);
	}

	public bool Supports(int slot)
	{
		if (CFQQDemonRework.IsReworkStage(Stage))
		{
			if (slot >= 0)
			{
				return slot <= 1;
			}
			return false;
		}
		if (UnityClassicTerminator)
		{
			return slot == 0;
		}
		if (Stage == null || Stage.BehaviorSkill < 0 || slot < 0 || slot > 1 || string.IsNullOrEmpty(Stage.keys?.ElementAtOrDefault(slot)))
		{
			return false;
		}
		if ((bool)Viper && Viper.Supports(slot))
		{
			return true;
		}
		if ((bool)Utility && Utility.Supports(slot))
		{
			return true;
		}
		if ((bool)Special && Special.Supports(slot))
		{
			return true;
		}
		if (Stage.resource.StartsWith("VoidTerminator", StringComparison.Ordinal))
		{
			return true;
		}
		if (Stage.BehaviorSkill != 1 && Stage.BehaviorSkill != 2 && Stage.BehaviorSkill != 3 && Stage.BehaviorSkill != 10 && Stage.BehaviorSkill != 56)
		{
			return Stage.BehaviorSkill == 77;
		}
		return true;
	}

	public string SkillLabel(int slot)
	{
		if (CFQQDemonRework.IsReworkStage(Stage))
		{
			if (slot != 0)
			{
				return "Dash / Lướt";
			}
			return "Dive Bomb / Bổ nhào";
		}
		if (UnityClassicTerminator)
		{
			return "Terminator Shield / Speed";
		}
		if (Stage == null)
		{
			return "";
		}
		if (Stage.resource.StartsWith("VoidTerminator", StringComparison.Ordinal))
		{
			if (slot != 0)
			{
				return "Dịch chuyển";
			}
			return "Đặt điểm dịch chuyển";
		}
		switch (Stage.BehaviorSkill)
		{
		case 121:
			if (slot != 0)
			{
				return "Độn thổ / Viper Dagger";
			}
			return "Hộp tiếp tế giả";
		case 9:
			return "Cầm lựu đạn đẩy lùi";
		case 78:
			return "Tăng tốc";
		case 125:
			if (slot != 0)
			{
				return "Giữ chuột phải: tích chém";
			}
			return "Cuồng nộ";
		case 80:
			return "Giữ G: tích cầu lửa";
		case 85:
			if (slot != 0)
			{
				return "Phóng cầu buff đồng đội";
			}
			return "Ẩn thân";
		case 89:
			return "Ngụy trang chiến binh";
		case 93:
			return "Giữ G: tích lực ném";
		case 94:
			return "Lá chắn di động";
		case 95:
			return "Vùng làm chậm";
		case 1:
			return "Tăng tốc";
		case 2:
			return "Ẩn thân";
		case 3:
			return "Khói";
		case 10:
			if (Stage.resource == "DevilTerminator" && slot == 0)
			{
				return "Cầm bom ký sinh";
			}
			if (!(Stage.resource == "ArmoredTerminator") || slot != 0)
			{
				return "Khiên";
			}
			return "Gầm làm chậm";
		case 56:
			return "Siêu nhảy";
		case 77:
			return "Ẩn thân + tăng tốc";
		default:
			return "Đang đối chiếu skill CF #" + Stage.BehaviorSkill;
		}
	}

	public bool TrySkill(int slot)
	{
		bool num = TrySkillCore(slot);
		if (num && (bool)Actor && Actor.IsPlayer)
		{
			Actor.GetComponent<CFZombieViewEffects>()?.Skill(slot);
			Action<int> action = this.SkillActivated;
			if (action == null)
			{
				return num;
			}
			action(slot);
		}
		return num;
	}

	private bool TrySkillCore(int slot)
	{
		if (!CanAct || Stage == null || slot < 0 || slot > 1 || !Supports(slot))
		{
			return false;
		}
		if ((bool)Special && Stage.BehaviorSkill == 89 && slot == 0 && (bool)Special.AppearanceOverride)
		{
			Special.Cancel();
			return true;
		}
		if ((bool)Special && Special.TryDetonateActive(slot))
		{
			return true;
		}
		if (Stage.resource.StartsWith("VoidTerminator", StringComparison.Ordinal) && slot == 0 && VoidPreviewing)
		{
			return ConfirmVoidPreview();
		}
		if (Cooldown(slot) > 0f)
		{
			return false;
		}
		if (UnityClassicTerminator)
		{
			if (Actor.HP <= (float)CFNanoUnityRules.SkillCost(Actor, slot))
			{
				return false;
			}
			Actor.HP -= CFNanoUnityRules.SkillCost(Actor, slot);
			Actor.SyncHealth();
			ActiveUntil = (Actor.ShieldUntil = (speedUntil = Time.time + 2f));
			SetCooldown(0, 20f);
			ReadyAt = (Actor.SkillReadyAt = ready[0]);
			if (!GetComponent<CFNanoNativeShield>())
			{
				base.gameObject.AddComponent<CFNanoNativeShield>();
			}
			if (Actor.IsPlayer)
			{
				(GetComponent<CFNanoUnityFov>() ?? base.gameObject.AddComponent<CFNanoUnityFov>()).Begin(Actor, Actor.Player.GetComponent<WeaponController>().MainCamera.fieldOfView + 10f, 2f);
			}
			CFNanoUnityPresentation.Play(Actor, "SFX_NanoSpeedUp", 2f, firstPerson: true);
			return true;
		}
		if (CFQQDemonRework.IsReworkStage(Stage))
		{
			if ((bool)Demon)
			{
				return Demon.StartSkill(slot);
			}
			return false;
		}
		if ((bool)Viper && Viper.Supports(slot))
		{
			return Viper.StartSkill(slot);
		}
		if ((bool)Utility && Utility.Supports(slot))
		{
			return Utility.StartSkill(slot);
		}
		if ((bool)Special && Special.Supports(slot))
		{
			if (!Special.StartSkill(slot))
			{
				return false;
			}
			if (!Special.Charging)
			{
				float cooldown = ((Stage.BehaviorSkill != 85) ? ((Stage.BehaviorSkill == 89) ? 5 : ((Stage.BehaviorSkill == 94) ? 9 : ((Stage.BehaviorSkill != 95) ? 20 : ((Stage.resource == "DemonTerminator_Reaper") ? 15 : 12)))) : ((slot == 0) ? 12 : 10));
				CommitSkill(slot, cooldown);
			}
			return true;
		}
		if (Stage.resource.StartsWith("VoidTerminator", StringComparison.Ordinal))
		{
			int num = CFNanoUnityRules.SkillCost(Actor, slot);
			if (num > 0 && Actor.HP <= (float)num)
			{
				return false;
			}
			if (slot == 0)
			{
				if (Actor.IsPlayer)
				{
					BeginVoidPreview();
					return true;
				}
				if (!TryWarpTarget(out var landing))
				{
					return false;
				}
				PlaceVoidPortal(landing);
				return true;
			}
			if (VoidPreviewing)
			{
				CancelVoidPreview();
			}
			if (!HasWarpPoint || !TryGround(WarpPoint, out var landing2))
			{
				return false;
			}
			if ((bool)Actor.Player)
			{
				Rigidbody component = Actor.GetComponent<Rigidbody>();
				component.position = landing2 + Vector3.up * 1.05f;
				component.linearVelocity = Vector3.zero;
				Actor.transform.position = component.position;
			}
			else
			{
				if (!Actor.Agent)
				{
					return false;
				}
				if (!NavMesh.SamplePosition(landing2, out var hit, 1f, -1) || !Actor.Agent.Warp(hit.position))
				{
					return false;
				}
				Actor.Agent.ResetPath();
			}
			ClearWarpPortal();
			Actor.GetComponent<CFNanoHands>()?.PlayNamed("skill1_3");
			Actor.Visual?.PlayZombieClip("skill1_3");
			Actor.BlockMelee(1.5f);
			if (Stage.nanoType == 67)
			{
				TriggerFinalVoidFear(landing2);
			}
			CommitSkill(1, 10f);
			return true;
		}
		if (Actor.HP <= (float)CFNanoUnityRules.SkillCost(Actor, slot))
		{
			return false;
		}
		if (Stage.BehaviorSkill == 3 && !SpawnSmoke((Stage.BehaviorSkill == 3) ? 6 : 8))
		{
			return false;
		}
		if (Stage.resource == "ArmoredTerminator" && slot == 0)
		{
			foreach (CFNanoActor item in Actor.Mode.Actors.Where(delegate(CFNanoActor a)
			{
				if (!a || !a.Alive || a.Zombie)
				{
					return false;
				}
				Vector3 vector = a.transform.position - Actor.transform.position;
				return new Vector2(vector.x, vector.z).magnitude <= 20f && Mathf.Abs(vector.y) <= 5f && CFNanoBrain.Visible(Actor, a);
			}))
			{
				(item.GetComponent<CFZombieRoarDebuff>() ?? item.gameObject.AddComponent<CFZombieRoarDebuff>()).Apply(item, 0.5f, 0.75f, 0.5f);
				CFZombieWorldFx.Play(item, "3rd_n_armornano_howl_debuffs", item.transform.position, 0f, repeat: false, item.transform);
			}
			CFZombieWorldFx.Play(Actor, "3rd_n_armornano_howl", Actor.transform.position, 0f, repeat: false, Actor.transform);
			Actor.PlaySound(Actor.Mode.Native ? Actor.Mode.Native.masterSkill : Actor.Mode.assets.roar, 0.85f);
			CFNanoHands component2 = Actor.GetComponent<CFNanoHands>();
			component2?.PlayNamed("crying", "skill", "skill1");
			Actor.Visual?.PlayZombieClip("M-crying_nano");
			CFNativeWeaponPlayer motion = (component2 ? component2.Native : null);
			float duration = (motion ? (from c in motion.motion.animations
				where c.name == motion.currentAnimation
				select (float)c.times.Last() * 0.001f / Mathf.Max(0.01f, motion.speed)).DefaultIfEmpty(0f).First() : (Actor.Visual ? Actor.Visual.ActionDuration : 0f));
			Actor.BlockMelee(duration, interrupt: true);
			ready[0] = Time.time + 10f;
			ReadyAt = ready[0];
			Actor.SkillReadyAt = ReadyAt;
			return true;
		}
		float num2 = ((Stage.resource == "DemonTerminator_Reaper") ? 5 : 8);
		float num3 = ((Stage.resource == "DemonTerminator_Reaper") ? 13 : 10);
		if (CFNanoUnityRules.SkillTiming(Actor, slot, out var duration2, out var cooldown2))
		{
			num2 = duration2;
			num3 = cooldown2;
		}
		Actor.HP -= CFNanoUnityRules.SkillCost(Actor, slot);
		Actor.SyncHealth();
		ready[slot] = Time.time + (CFNanoUnityRoundRules.Of(Actor)?.Cooldown(Actor, num3) ?? num3);
		ReadyAt = ready[slot];
		Actor.SkillReadyAt = ReadyAt;
		ActiveUntil = Time.time + num2;
		float duration3;
		float cooldown3;
		switch (Stage.BehaviorSkill)
		{
		case 1:
		case 110:
		case 111:
		case 112:
		case 113:
			speedUntil = ActiveUntil;
			Actor.SpeedUntil = ActiveUntil;
			break;
		case 2:
			Actor.HiddenUntil = ActiveUntil;
			speedUntil = ActiveUntil;
			break;
		case 10:
		case 118:
			Actor.ShieldUntil = ActiveUntil;
			if (CFNanoUnityRules.SkillTiming(Actor, slot, out duration3, out cooldown3))
			{
				speedUntil = ActiveUntil;
				Actor.SpeedUntil = ActiveUntil;
			}
			SpawnSourceShield(Actor.ShieldUntil - Time.time);
			if (!GetComponent<CFNanoNativeShield>())
			{
				base.gameObject.AddComponent<CFNanoNativeShield>();
			}
			break;
		case 56:
		case 116:
			jumpUntil = ActiveUntil;
			if (savedJump)
			{
				Actor.Player.GetComponent<PlayerMovement>().playerSettings.jumpForce = baseJump * PassiveJumpMultiplier * 1.4f;
			}
			break;
		case 77:
		case 119:
			Actor.HiddenUntil = ActiveUntil;
			speedUntil = ActiveUntil;
			Actor.SpeedUntil = ActiveUntil;
			break;
		}
		if ((Stage.BehaviorSkill == 1 || Stage.BehaviorSkill == 77) && CFNanoUnityRules.SkillTiming(Actor, slot, out cooldown3, out duration3) && Actor.IsPlayer)
		{
			(GetComponent<CFNanoUnityFov>() ?? base.gameObject.AddComponent<CFNanoUnityFov>()).Begin(Actor, Actor.Player.GetComponent<WeaponController>().MainCamera.fieldOfView + 10f, num2);
		}
		if (Actor.IsPlayer)
		{
			Debug.Log("[Unity Nano4T] Zombie skill " + Stage.resource + " duration=" + num2 + " cooldown=" + num3 + " cost=" + CFNanoUnityRules.SkillCost(Actor, slot));
		}
		Actor.Visual?.PlayHeroClip("M-skill-nano");
		Actor.PlaySound((Stage.BehaviorSkill != 3) ? ((Stage.BehaviorSkill != 2 && Stage.BehaviorSkill != 77) ? ((Stage.BehaviorSkill != 10) ? Actor.Mode.Native?.speedSkill : Actor.Mode.Native?.termSkill) : CFNanoCombatAudio.Load()?.cloakSkill) : CFNanoCombatAudio.Load()?.smokeSkill, 0.75f);
		Actor.ApplyPlayerLocomotion(force: true);
		return true;
	}

	public void SetCooldown(int slot, float seconds)
	{
		ready[slot] = Time.time + (CFNanoUnityRoundRules.Of(Actor)?.Cooldown(Actor, seconds) ?? seconds);
		Actor.SkillReadyAt = ready[slot];
	}

	public void CommitSkill(int slot, float cooldown, bool active = true)
	{
		Actor.HP -= CFNanoUnityRules.SkillCost(Actor, slot);
		Actor.SyncHealth();
		ready[slot] = Time.time + (CFNanoUnityRoundRules.Of(Actor)?.Cooldown(Actor, cooldown) ?? cooldown);
		ReadyAt = ready[slot];
		Actor.SkillReadyAt = ReadyAt;
	}

	public void SpawnSourceShield(float duration)
	{
		CFZombieStage stage = Stage;
		if (stage != null && stage.resource.StartsWith("DemonTerminator", StringComparison.Ordinal))
		{
			if ((bool)shieldFx)
			{
				UnityEngine.Object.Destroy(shieldFx);
			}
			shieldFx = ((CFNanoUnityRules.ZombieRole(Actor) == 14) ? CFNanoUnityPresentation.Play(Actor, "Shield_DemonTer", duration) : CFZombieWorldFx.Play(Actor, "3rd_n_demon_terminator_shield", Actor.transform.position, duration, repeat: true, Actor.transform));
		}
	}

	private void BeginVoidPreview()
	{
		VoidPreviewing = true;
		voidPreviewUntil = Time.time + 90f;
		voidPreviewValid = TryWarpTarget(out voidPreviewPoint);
		Actor.GetComponent<CFNanoHands>()?.PlayNamed("skill1_1");
		Actor.Visual?.PlayZombieClip("skill1_1");
		UpdateVoidPreviewFx();
	}

	private bool ConfirmVoidPreview()
	{
		if (!VoidPreviewing)
		{
			return false;
		}
		voidPreviewValid = TryWarpTarget(out voidPreviewPoint);
		if (!voidPreviewValid)
		{
			return false;
		}
		CancelVoidPreview();
		PlaceVoidPortal(voidPreviewPoint);
		return true;
	}

	public void CancelVoidPreview()
	{
		VoidPreviewing = false;
		voidPreviewValid = false;
		if ((bool)warpPreviewFx)
		{
			UnityEngine.Object.Destroy(warpPreviewFx);
		}
		warpPreviewFx = null;
	}

	private void PlaceVoidPortal(Vector3 p)
	{
		if ((bool)warpFx)
		{
			UnityEngine.Object.Destroy(warpFx);
		}
		warpFx = CFZombieWorldFx.Play(Actor, (Stage.resource == "VoidTerminator_Anubis") ? "n_void_terminator_portal_red" : "n_void_terminator_portal", p, 90f, repeat: true);
		WarpPoint = p;
		HasWarpPoint = true;
		warpExpiresAt = Time.time + 90f;
		Actor.GetComponent<CFNanoHands>()?.PlayNamed("skill1_1");
		Actor.Visual?.PlayZombieClip("skill1_1");
		CommitSkill(0, 10f);
	}

	private void ClearWarpPortal()
	{
		if ((bool)warpFx)
		{
			UnityEngine.Object.Destroy(warpFx);
		}
		warpFx = null;
		HasWarpPoint = false;
		warpExpiresAt = 0f;
	}

	private void UpdateVoidPreviewFx()
	{
		if (!VoidPreviewing)
		{
			return;
		}
		voidPreviewValid = TryWarpTarget(out voidPreviewPoint);
		if (!voidPreviewValid)
		{
			if ((bool)warpPreviewFx)
			{
				warpPreviewFx.SetActive(value: false);
			}
			return;
		}
		if (!warpPreviewFx)
		{
			string text = ((Stage.resource == "VoidTerminator_Anubis") ? "n_void_terminator_portal_red_preview" : "n_void_terminator_portal_preview");
			if (CFZombieWorldFx.Find(text) == null)
			{
				text = ((Stage.resource == "VoidTerminator_Anubis") ? "n_void_terminator_portal_red" : "n_void_terminator_portal");
			}
			warpPreviewFx = CFZombieWorldFx.Play(Actor, text, voidPreviewPoint, 95f, repeat: true);
		}
		if ((bool)warpPreviewFx)
		{
			warpPreviewFx.SetActive(value: true);
			warpPreviewFx.transform.position = voidPreviewPoint;
		}
	}

	private void TriggerFinalVoidFear(Vector3 landing)
	{
		string text = ((Stage.resource == "VoidTerminator_Anubis") ? "3rd_n_void_terminator_portal_red_shock_01" : "3rd_n_void_terminator_portal_shock_01");
		CFZombieWorldFx.Play(Actor, text, landing);
		foreach (CFNanoActor item in Actor.Mode.Actors.Where((CFNanoActor a) => (bool)a && a.Alive && !a.Zombie && Vector3.Distance(a.transform.position, landing) <= 4f && CFNanoBrain.Visible(Actor, a)))
		{
			item.UnityFearUntil = Mathf.Max(item.UnityFearUntil, Time.time + 1f);
			CFZombieWorldFx.Play(item, "3rd_n_void_terminator_fear", item.transform.position, 1f, repeat: false, item.transform);
		}
	}

	private bool TryWarpTarget(out Vector3 landing)
	{
		landing = default(Vector3);
		if ((bool)Actor.Player)
		{
			Transform transform = Actor.Player.GetComponent<WeaponController>().MainCamera.transform;
			if (!Physics.Raycast(transform.position, transform.forward, out var hitInfo, 33f, CFNanoBrain.WorldMask, QueryTriggerInteraction.Ignore) || hitInfo.normal.y < -0.2f)
			{
				return false;
			}
			return TryGround(hitInfo.point + hitInfo.normal * 0.55f, out landing);
		}
		CFNanoActor cFNanoActor = Actor.Brain?.Target;
		if ((bool)cFNanoActor && Vector3.Distance(Actor.transform.position, cFNanoActor.transform.position) <= 33f && !Physics.Linecast(Actor.Eye, cFNanoActor.AimPoint, CFNanoBrain.WorldMask, QueryTriggerInteraction.Ignore))
		{
			return TryGround(cFNanoActor.transform.position - Actor.transform.forward * 2f, out landing);
		}
		return TryGround(Actor.transform.position, out landing);
	}

	private bool TryGround(Vector3 point, out Vector3 landing)
	{
		landing = point;
		if (!Physics.Raycast(point + Vector3.up, Vector3.down, out var hitInfo, 3f, CFNanoBrain.WorldMask, QueryTriggerInteraction.Ignore))
		{
			return false;
		}
		landing = hitInfo.point;
		CapsuleCollider component = Actor.GetComponent<CapsuleCollider>();
		float num = (Actor.Agent ? Actor.Agent.radius : (component ? (component.radius * Mathf.Max(Actor.transform.lossyScale.x, Actor.transform.lossyScale.z)) : 0.3f)) * 1.35f;
		float num2 = (Actor.Agent ? Actor.Agent.height : (component ? (component.height * Actor.transform.lossyScale.y) : 2.1f));
		return !Physics.CheckCapsule(landing + Vector3.up * (num + 0.03f), landing + Vector3.up * (Mathf.Max(num, num2 - num) + 0.03f), num, CFNanoBrain.WorldMask, QueryTriggerInteraction.Ignore);
	}

	private bool SpawnSmoke(float duration)
	{
		smoke = CFZombieSmoke.Spawn(Actor, duration);
		return smoke;
	}

	private void Update()
	{
		if (!Actor || !Actor.Zombie)
		{
			return;
		}
		if (!Actor.Alive)
		{
			ResetCombat(keepQueue: true);
			return;
		}
		if (HasWarpPoint && warpExpiresAt > 0f && Time.time >= warpExpiresAt)
		{
			ClearWarpPortal();
		}
		if (VoidPreviewing)
		{
			if (CanAct)
			{
				CFZombieStage stage = Stage;
				if (stage != null && stage.resource.StartsWith("VoidTerminator", StringComparison.Ordinal) && !(Time.time >= voidPreviewUntil))
				{
					UpdateVoidPreviewFx();
					Mouse current = Mouse.current;
					if (Actor.IsPlayer && current != null)
					{
						if (current.leftButton.wasPressedThisFrame)
						{
							ConfirmVoidPreview();
						}
						else if (current.rightButton.wasPressedThisFrame)
						{
							CancelVoidPreview();
						}
					}
					goto IL_00e7;
				}
			}
			CancelVoidPreview();
		}
		goto IL_00e7;
		IL_00e7:
		if (Actor.IsPlayer && CanAct && Actor.Player.GetComponent<PlayerControl>().CameraControllable)
		{
			CFZombieSelection component = Actor.Mode.GetComponent<CFZombieSelection>();
			if ((object)component == null || !component.SuppressGameplay)
			{
				CFNanoHeroTester component2 = Actor.Mode.GetComponent<CFNanoHeroTester>();
				if (((object)component2 == null || !component2.SuppressGameplay) && !Actor.Mode.Match.MenuOpen)
				{
					Keyboard current2 = Keyboard.current;
					if (current2 != null)
					{
						for (int i = 0; i < 2; i++)
						{
							string text = ((!UnityClassicTerminator) ? Stage?.keys?.ElementAtOrDefault(i) : ((i == 0) ? "F" : null));
							if ((text == "F" && current2.fKey.wasPressedThisFrame) || (text == "G" && current2.gKey.wasPressedThisFrame))
							{
								TrySkill(i);
							}
						}
					}
				}
			}
		}
		if (Time.time >= ActiveUntil && ActiveUntil > 0f)
		{
			CancelActive();
			ApplyPassiveJump();
		}
	}

	public void CancelActive()
	{
		if ((bool)Demon)
		{
			Demon.Cancel(resetCooldowns: true);
		}
		CancelVoidPreview();
		if ((bool)shieldFx)
		{
			UnityEngine.Object.Destroy(shieldFx);
		}
		shieldFx = null;
		if ((bool)Viper)
		{
			Viper.Cancel();
		}
		if ((bool)Utility)
		{
			Utility.Cancel();
		}
		if ((bool)Special)
		{
			Special.Cancel();
		}
		if ((bool)smoke)
		{
			UnityEngine.Object.Destroy(smoke.gameObject);
		}
		smoke = null;
		ActiveUntil = 0f;
		speedUntil = (jumpUntil = 0f);
		if (savedJump && (bool)Actor && (bool)Actor.Player)
		{
			Actor.Player.GetComponent<PlayerMovement>().playerSettings.jumpForce = baseJump;
		}
		if ((bool)Actor)
		{
			Actor.SpeedUntil = (Actor.HiddenUntil = (Actor.ShieldUntil = 0f));
			Actor.ApplyPlayerLocomotion(force: true);
		}
	}

	public void ResetCombat(bool keepQueue = false)
	{
		CancelActive();
		if ((bool)Viper)
		{
			Viper.ResetRole(!keepQueue);
		}
		ClearWarpPortal();
		float[] array = ready;
		float[] array2 = ready;
		float num = (ReadyAt = 0f);
		array[0] = (array2[1] = num);
		if (!keepQueue)
		{
			QueuedType = -1;
		}
	}

	public void ResetState()
	{
		ResetCombat();
		AbsorbedCorpses = 0;
	}

	private void OnDisable()
	{
		ResetState();
	}
}
