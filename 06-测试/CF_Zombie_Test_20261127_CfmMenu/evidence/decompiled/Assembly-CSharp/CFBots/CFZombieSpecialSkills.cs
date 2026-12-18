using System;
using System.Linq;
using CFPort;
using UnityEngine;
using UnityEngine.InputSystem;
using cowsins;

namespace CFBots;

public sealed class CFZombieSpecialSkills : MonoBehaviour
{
	public CFNanoActor Actor;

	private CFNanoActor queuedAlly;

	private CFZombieProjectile activeOutlawProjectile;

	private float chargeAt;

	private float until;

	private int stageAtStart;

	private int slotAtStart;

	private GameObject activeFx;

	public bool Charging { get; private set; }

	public bool ChargeVisible
	{
		get
		{
			if (Charging)
			{
				return Time.time >= chargeAt;
			}
			return false;
		}
	}

	public float Charge
	{
		get
		{
			if (!Charging)
			{
				return 0f;
			}
			return Mathf.Clamp01((Time.time - chargeAt) / ChargeSeconds);
		}
	}

	public float ChargeSeconds
	{
		get
		{
			CFZombieStage zombieStage = Actor.ZombieStage;
			return (zombieStage != null && zombieStage.BehaviorSkill == 80) ? 4 : 5;
		}
	}

	public float MinChargeSeconds
	{
		get
		{
			CFZombieStage zombieStage = Actor.ZombieStage;
			if (zombieStage == null || zombieStage.BehaviorSkill != 93)
			{
				return 0f;
			}
			return 1f;
		}
	}

	public float MoveMultiplier
	{
		get
		{
			if (!Charging)
			{
				if (Actor.Hidden)
				{
					CFZombieStage zombieStage = Actor.ZombieStage;
					if (zombieStage != null && zombieStage.BehaviorSkill == 85)
					{
						return 1.1f;
					}
				}
				if (!AppearanceOverride)
				{
					return 1f;
				}
				return 1.05f;
			}
			CFZombieStage zombieStage2 = Actor.ZombieStage;
			if (zombieStage2 == null || zombieStage2.BehaviorSkill != 93)
			{
				return 1f - 0.1f * (float)Mathf.Clamp(Mathf.CeilToInt(Charge * 3f), 1, 3);
			}
			return 0.8f;
		}
	}

	public GameObject AppearanceOverride { get; private set; }

	public bool Supports(int slot)
	{
		CFZombieStage zombieStage = Actor.ZombieStage;
		if (zombieStage == null)
		{
			return false;
		}
		if (zombieStage.BehaviorSkill != 80 && zombieStage.BehaviorSkill != 85 && zombieStage.BehaviorSkill != 89 && zombieStage.BehaviorSkill != 93 && zombieStage.BehaviorSkill != 94)
		{
			return zombieStage.BehaviorSkill == 95;
		}
		return true;
	}

	public bool TryDetonateActive(int slot)
	{
		if (slot == 0)
		{
			CFZombieStage zombieStage = Actor.ZombieStage;
			if (zombieStage != null && zombieStage.BehaviorSkill == 93 && (bool)activeOutlawProjectile)
			{
				activeOutlawProjectile.ForceExplode();
				activeOutlawProjectile = null;
				return true;
			}
		}
		return false;
	}

	public bool StartSkill(int slot)
	{
		CFZombieStage zombieStage = Actor.ZombieStage;
		if (!Actor.ZombieRuntime.CanAct || !Supports(slot) || Actor.HP <= (float)CFNanoUnityRules.SkillCost(Actor, slot))
		{
			return false;
		}
		if (zombieStage.BehaviorSkill == 80 || zombieStage.BehaviorSkill == 93)
		{
			if (Charging)
			{
				return false;
			}
			Charging = true;
			chargeAt = Time.time;
			if (CFNanoUnityRules.Enabled(Actor) && zombieStage.resource == "EvilTerminator")
			{
				CFSourceAnimation cFSourceAnimation = zombieStage.hands?.GetComponent<CFNativeWeaponPlayer>()?.motion?.animations.FirstOrDefault((CFSourceAnimation c) => c.name.Equals("skill1_1", StringComparison.OrdinalIgnoreCase));
				if (cFSourceAnimation != null)
				{
					chargeAt += (float)cFSourceAnimation.times.Last() * 0.001f;
				}
			}
			stageAtStart = zombieStage.nanoType;
			slotAtStart = slot;
			CFNanoHands component = Actor.GetComponent<CFNanoHands>();
			if ((bool)component)
			{
				component.ExternalPoseLocked = true;
				component.PlayNamed("skill1_1", "Skill1_1");
			}
			Actor.Visual?.PlayZombieClip("Skill1_1");
			if (zombieStage.BehaviorSkill == 93)
			{
				Actor.ApplyPlayerLocomotion(force: true);
			}
			return true;
		}
		if (zombieStage.BehaviorSkill == 85)
		{
			if (slot == 0)
			{
				Actor.HiddenUntil = Time.time + 6f;
				until = Time.time + 6f;
			}
			else
			{
				if (!CFZombieProjectile.Launch(Actor, CFZombieProjectile.Kind.Queen, 1f, queuedAlly))
				{
					return false;
				}
				Actor.GetComponent<CFNanoHands>()?.Sequence("skill1_1", "skill1_2", "skill1_3");
				Actor.Visual?.PlayZombieClip("skill1_1");
			}
			return true;
		}
		if (zombieStage.BehaviorSkill == 89 || zombieStage.BehaviorSkill == 117)
		{
			CFCharacterPlayer cFCharacterPlayer = CFCharacterRoster.SelectedSide(CFTeam.GR)?.bot?.animationPlayer?.native;
			if (!cFCharacterPlayer)
			{
				return false;
			}
			AppearanceOverride = cFCharacterPlayer.gameObject;
			until = Time.time + 10f;
			Actor.PlaySound(CFNanoCombatAudio.Load()?.fakeRezen, 0.8f);
			Actor.RefreshModel(updateHands: false);
			Actor.GetComponent<CFZombieViewEffects>()?.Disguise();
			activeFx = CFZombieWorldFx.Play(Actor, "n_change_fake_nano", Actor.transform.position);
			return true;
		}
		if (zombieStage.BehaviorSkill == 94)
		{
			if (!CFZombieBarrier.Spawn(Actor))
			{
				return false;
			}
			Actor.Visual?.PlayZombieClip("Skill1");
			Actor.GetComponent<CFNanoHands>()?.PlayNamed("skill1");
			return true;
		}
		if (zombieStage.BehaviorSkill == 95)
		{
			float num = ((zombieStage.resource == "DemonTerminator_Reaper") ? 5f : 3.5f);
			until = Time.time + num;
			Actor.ShieldUntil = until;
			Actor.ZombieRuntime.SpawnSourceShield(num);
			activeFx = CFZombieWorldFx.Play(Actor, "3rd_n_demon_terminator_debuff_range", Actor.transform.position, num, repeat: true, Actor.transform);
			return true;
		}
		return false;
	}

	public bool Release()
	{
		if (!Charging)
		{
			return false;
		}
		CFZombieStage zombieStage = Actor.ZombieStage;
		float num = Time.time - chargeAt;
		float b = Mathf.Clamp01(num / ChargeSeconds);
		Charging = false;
		CFNanoHands component = Actor.GetComponent<CFNanoHands>();
		if ((bool)component)
		{
			component.ExternalPoseLocked = false;
		}
		if (zombieStage != null && zombieStage.BehaviorSkill == 93)
		{
			Actor.ApplyPlayerLocomotion(force: true);
		}
		if (zombieStage == null || zombieStage.nanoType != stageAtStart || Actor.HP <= (float)CFNanoUnityRules.SkillCost(Actor) || !Actor.ZombieRuntime.CanAct || (zombieStage.BehaviorSkill == 93 && num < MinChargeSeconds))
		{
			Actor.GetComponent<CFZombieViewEffects>()?.ChargeReleased(fired: false);
			return false;
		}
		bool flag = false;
		if (zombieStage.BehaviorSkill == 80)
		{
			flag = CFNanoFireball.TryFire(Actor, null, Mathf.Max(0.15f, b));
		}
		else
		{
			activeOutlawProjectile = CFZombieProjectile.LaunchInstance(Actor, CFZombieProjectile.Kind.Outlaw, Mathf.Max(0.2f, b));
			flag = activeOutlawProjectile != null;
		}
		Actor.GetComponent<CFZombieViewEffects>()?.ChargeReleased(flag);
		if (flag)
		{
			Actor.GetComponent<CFNanoHands>()?.PlayNamed("skill1_3", "Skill1_3");
			Actor.Visual?.PlayZombieClip("Skill1_3");
			Actor.ZombieRuntime.CommitSkill(slotAtStart, (zombieStage.BehaviorSkill == 80) ? 9 : 10, active: false);
		}
		return flag;
	}

	public void BotUse(CFNanoActor target)
	{
		if (!Actor.ZombieRuntime.CanAct)
		{
			return;
		}
		if (Charging)
		{
			if (Time.time - chargeAt >= ChargeSeconds * 0.6f)
			{
				Release();
			}
			return;
		}
		CFZombieStage zombieStage = Actor.ZombieStage;
		if (!(Vector3.Distance(Actor.transform.position, target.transform.position) < 30f) || !CFNanoBrain.Visible(Actor, target))
		{
			return;
		}
		if (zombieStage.BehaviorSkill == 85)
		{
			queuedAlly = (from a in Actor.Mode.Actors
				where (bool)a && a != Actor && a.Alive && a.Zombie && a.HP < a.MaxHP * 0.65f && Vector3.Distance(a.transform.position, Actor.transform.position) < 18f && !Physics.Linecast(Actor.Eye, a.AimPoint, CFNanoBrain.WorldMask, QueryTriggerInteraction.Ignore)
				orderby a.HP / a.MaxHP
				select a).FirstOrDefault();
			if ((bool)queuedAlly)
			{
				Actor.ZombieRuntime.TrySkill(1);
			}
			else
			{
				Actor.ZombieRuntime.TrySkill(0);
			}
			queuedAlly = null;
		}
		else
		{
			Actor.ZombieRuntime.TrySkill(0);
		}
	}

	private void Update()
	{
		if (!Actor || !Actor.Alive || !Actor.Zombie || !Actor.Mode.Fighting)
		{
			Cancel();
		}
		else
		{
			if (PauseMenu.isPaused)
			{
				return;
			}
			if (Charging)
			{
				CFNanoHands component = Actor.GetComponent<CFNanoHands>();
				if ((bool)component?.Native && !component.Native.playing)
				{
					CFSourceAnimation cFSourceAnimation = component.Native.motion.animations.FirstOrDefault((CFSourceAnimation a) => a.name.Equals("skill1_2", StringComparison.OrdinalIgnoreCase));
					if (cFSourceAnimation != null)
					{
						component.Native.Play(cFSourceAnimation.name, repeat: true);
					}
				}
				if ((bool)Actor.Visual && !Actor.Visual.ActionBusy)
				{
					Actor.Visual.PlayZombieClip("Skill1_2", loop: true);
				}
				if (Time.time < Actor.FrozenUntil)
				{
					Charging = false;
					if ((bool)component)
					{
						component.ExternalPoseLocked = false;
					}
					Actor.Visual?.ResumeZombieLocomotion();
					Actor.ApplyPlayerLocomotion(force: true);
					return;
				}
				CFZombieStage zombieStage = Actor.ZombieStage;
				float num = ((zombieStage != null && zombieStage.BehaviorSkill == 93) ? 10f : ChargeSeconds);
				if (Time.time - chargeAt >= num)
				{
					Release();
				}
				else
				{
					if (!Actor.IsPlayer)
					{
						return;
					}
					Keyboard current = Keyboard.current;
					Mouse current2 = Mouse.current;
					string text = Actor.ZombieStage.keys.ElementAtOrDefault(slotAtStart);
					if (current == null || ((!(text == "G") || !current.gKey.wasReleasedThisFrame) && (!(text == "F") || !current.fKey.wasReleasedThisFrame)))
					{
						CFZombieStage zombieStage2 = Actor.ZombieStage;
						if (zombieStage2 == null || zombieStage2.BehaviorSkill != 93 || current2 == null || !current2.leftButton.wasPressedThisFrame || !(Time.time - chargeAt >= MinChargeSeconds))
						{
							return;
						}
					}
					Release();
				}
				return;
			}
			if (Actor.IsPlayer && (bool)activeOutlawProjectile)
			{
				CFZombieStage zombieStage3 = Actor.ZombieStage;
				if (zombieStage3 != null && zombieStage3.BehaviorSkill == 93)
				{
					Mouse current3 = Mouse.current;
					if (current3 != null && current3.leftButton.wasPressedThisFrame)
					{
						activeOutlawProjectile.ForceExplode();
						activeOutlawProjectile = null;
					}
				}
			}
			CFZombieStage zombieStage4 = Actor.ZombieStage;
			if (zombieStage4 != null && zombieStage4.BehaviorSkill == 85 && Time.time < until)
			{
				foreach (CFNanoActor item in Actor.Mode.Actors.Where(delegate(CFNanoActor a)
				{
					if (!a || !a.Alive || !a.Zombie)
					{
						return false;
					}
					Vector3 vector = a.transform.position - Actor.transform.position;
					return new Vector2(vector.x, vector.z).magnitude <= 12f && Mathf.Abs(vector.y) <= 3.5f;
				}))
				{
					item.HiddenUntil = Mathf.Max(item.HiddenUntil, Time.time + 0.25f);
				}
			}
			CFZombieStage zombieStage5 = Actor.ZombieStage;
			if (zombieStage5 != null && zombieStage5.BehaviorSkill == 95 && Time.time < until)
			{
				foreach (CFNanoActor item2 in Actor.Mode.Actors.Where((CFNanoActor a) => (bool)a && a.Alive && !a.Zombie && Vector3.Distance(a.transform.position, Actor.transform.position) < 7f && !Physics.Linecast(Actor.Eye, a.AimPoint, CFNanoBrain.WorldMask, QueryTriggerInteraction.Ignore)))
				{
					item2.DisorientedUntil = Mathf.Max(item2.DisorientedUntil, Time.time + 0.25f);
				}
			}
			if (until > 0f && Time.time >= until)
			{
				Cancel();
			}
		}
	}

	public void BreakDisguise()
	{
		if ((bool)AppearanceOverride)
		{
			Cancel();
		}
	}

	public void Cancel()
	{
		if ((bool)activeOutlawProjectile)
		{
			UnityEngine.Object.Destroy(activeOutlawProjectile.gameObject);
		}
		activeOutlawProjectile = null;
		if (Charging && (bool)Actor)
		{
			CFNanoHands component = Actor.GetComponent<CFNanoHands>();
			if ((bool)component)
			{
				component.ExternalPoseLocked = false;
			}
		}
		if (Charging && (bool)Actor && (bool)Actor.Visual)
		{
			Actor.Visual.ResumeZombieLocomotion();
		}
		bool charging = Charging;
		Charging = false;
		until = 0f;
		if (charging && (bool)Actor)
		{
			Actor.ApplyPlayerLocomotion(force: true);
		}
		if ((bool)activeFx)
		{
			UnityEngine.Object.Destroy(activeFx);
		}
		activeFx = null;
		if ((bool)AppearanceOverride)
		{
			Actor?.GetComponent<CFZombieViewEffects>()?.StopDisguise();
			AppearanceOverride = null;
			if ((bool)Actor && Actor.isActiveAndEnabled && base.gameObject.activeInHierarchy && base.gameObject.scene.isLoaded && Actor.Alive && Actor.Zombie)
			{
				Actor.RefreshModel(updateHands: false);
			}
		}
	}

	private void OnDisable()
	{
		Cancel();
	}
}
