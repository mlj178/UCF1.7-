using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using cowsins;

namespace CFBots;

[DefaultExecutionOrder(1170)]
public sealed class CFZombieUtilitySkills : MonoBehaviour
{
	public CFNanoActor Actor;

	private float nextHitGauge;

	private int heldIndex = 423;

	private float dreadAt;

	private float frenzyUntil;

	private Vector3 wallNormal;

	private CFZombieCatalog utilities;

	public CFZombieRepulseGrenade LastGrenade { get; private set; }

	public bool Held { get; private set; }

	public bool DreadCharging { get; private set; }

	public float SweepEnergy { get; private set; } = 1f;

	public float DreadCharge
	{
		get
		{
			if (!DreadCharging)
			{
				return 0f;
			}
			return Mathf.Min(SweepEnergy, Mathf.Clamp01((Time.time - dreadAt) / 2.5f));
		}
	}

	public bool WallClimbing { get; private set; }

	private CFNanoHands Hands => Actor.GetComponent<CFNanoHands>();

	public float MoveMultiplier
	{
		get
		{
			if (!(Time.time < frenzyUntil))
			{
				return 1f;
			}
			CFZombieStage zombieStage = Actor.ZombieStage;
			if (zombieStage == null || zombieStage.BehaviorSkill != 125)
			{
				return 1.1f;
			}
			return 1.3f;
		}
	}

	public float IncomingMultiplier => 1f;

	public void AddSweepEnergy(float amount)
	{
		CFZombieStage zombieStage = Actor.ZombieStage;
		if (zombieStage != null && zombieStage.BehaviorSkill == 125)
		{
			SweepEnergy = Mathf.Clamp01(SweepEnergy + amount);
		}
	}

	public void ReceivedHit(float damage)
	{
		CFZombieStage zombieStage = Actor.ZombieStage;
		if (zombieStage == null || zombieStage.BehaviorSkill != 125)
		{
			return;
		}
		if (Actor.Alive && Time.time < frenzyUntil && damage > 0f)
		{
			float num = Mathf.Floor(damage * 0.7f);
			if (num > 0f)
			{
				Actor.MaxHP = Mathf.Max(Actor.MaxHP, Actor.HP + num);
				Actor.HP += num;
				Actor.SyncHealth();
				CFZombieWorldFx.Play(Actor, "3rd_n_dread_terminator_hit", Actor.AimPoint);
			}
		}
		if (Time.time >= nextHitGauge)
		{
			nextHitGauge = Time.time + 2f;
			AddSweepEnergy(0.05f);
		}
	}

	private CFZombieStage Utility(int index)
	{
		if (!utilities)
		{
			utilities = Resources.Load<CFZombieCatalog>("CFZombieUtilities");
		}
		if (!utilities)
		{
			return null;
		}
		return utilities.Get(index);
	}

	public bool Supports(int slot)
	{
		if (Actor.ZombieStage != null)
		{
			if (Actor.ZombieStage.BehaviorSkill != 9 && Actor.ZombieStage.BehaviorSkill != 78 && Actor.ZombieStage.BehaviorSkill != 125)
			{
				if (Actor.ZombieStage.resource == "DevilTerminator")
				{
					return slot == 0;
				}
				return false;
			}
			return true;
		}
		return false;
	}

	public bool StartSkill(int slot)
	{
		CFZombieStage zombieStage = Actor.ZombieStage;
		if (zombieStage.BehaviorSkill == 9 || (zombieStage.resource == "DevilTerminator" && slot == 0))
		{
			heldIndex = ((zombieStage.resource == "DevilTerminator") ? 1674 : 423);
			CFZombieStage cFZombieStage = Utility(heldIndex);
			if (cFZombieStage?.hands == null || cFZombieStage.body == null || Held)
			{
				return false;
			}
			Held = true;
			if (heldIndex == 1674)
			{
				Actor.PlaySound(CFNanoCombatAudio.Load()?.parasiteSelect, 0.8f);
			}
			if (Actor.IsPlayer)
			{
				Hands.SetRole(cFZombieStage.hands);
			}
			return true;
		}
		if (zombieStage.BehaviorSkill == 78)
		{
			frenzyUntil = Time.time + 4f;
			Actor.ZombieRuntime.CommitSkill(slot, 10f);
			return true;
		}
		if (zombieStage.BehaviorSkill == 125)
		{
			if (slot == 1)
			{
				return BeginSweep();
			}
			frenzyUntil = Time.time + 3f;
			Actor.ZombieRuntime.SetCooldown(slot, 10f);
			CFZombieWorldFx.Play(Actor, "3rd_n_dread_terminator_shield", Actor.transform.position, 3f, repeat: true, Actor.transform);
			return true;
		}
		return false;
	}

	public bool Throw()
	{
		if (!Held || !Actor.ZombieRuntime.CanAct || Actor.HP <= (float)CFNanoUnityRules.SkillCost(Actor) || ((bool)Hands && Hands.Drawing))
		{
			return false;
		}
		Held = false;
		if (heldIndex == 1674)
		{
			Actor.PlaySound(CFNanoCombatAudio.Load()?.parasitePin, 0.8f);
		}
		Actor.ZombieRuntime.CommitSkill(0, (heldIndex == 1674) ? 8 : 10);
		float delay = (Actor.IsPlayer ? Hands.TransientFire(Utility(heldIndex).hands, includeSelect: false) : 0.3f);
		StartCoroutine(ReleaseGrenade(delay, Actor.NanoType, heldIndex));
		return true;
	}

	private IEnumerator ReleaseGrenade(float delay, int type, int weapon)
	{
		yield return new WaitForSeconds(delay);
		if ((bool)Actor && Actor.Alive && Actor.NanoType == type && Actor.Mode.Fighting)
		{
			if (weapon == 1674)
			{
				Actor.PlaySound(CFNanoCombatAudio.Load()?.parasiteFire, 0.85f);
				CFZombieProjectile.Launch(Actor, CFZombieProjectile.Kind.Parasite, 1f);
			}
			else
			{
				LastGrenade = CFZombieRepulseGrenade.Launch(Actor, Utility(423).body);
			}
		}
	}

	public bool BeginSweep()
	{
		if (DreadCharging || SweepEnergy < 0.1f || !Actor.ZombieRuntime.CanAct || Actor.ZombieRuntime.Cooldown(1) > 0f)
		{
			return false;
		}
		DreadCharging = true;
		dreadAt = Time.time;
		Actor.Visual?.PlayZombieClip("bigidle_0_nano", loop: true);
		if ((bool)Hands)
		{
			Hands.ExternalPoseLocked = true;
			Hands.Native.Play("bigidle_0", repeat: true);
		}
		return true;
	}

	public bool ReleaseSweep()
	{
		if (!DreadCharging)
		{
			return false;
		}
		float charge = DreadCharge;
		SweepEnergy = Mathf.Max(0f, SweepEnergy - Mathf.Max(0.25f, charge));
		DreadCharging = false;
		if ((bool)Hands)
		{
			Hands.ExternalPoseLocked = false;
		}
		if (!Actor.ZombieRuntime.CanAct)
		{
			return false;
		}
		Actor.ZombieRuntime.SetCooldown(1, 0f);
		Actor.BlockMelee(1f);
		if ((bool)Hands)
		{
			Hands.PlayNamed("bigshot");
		}
		Actor.Visual?.PlayZombieClip("bigshot_nano");
		Vector3 forward = (Actor.Player ? Actor.Player.GetComponent<WeaponController>().MainCamera.transform.forward : Actor.transform.forward);
		int num = ((charge >= 0.99f) ? 3 : ((!(charge >= 0.5f)) ? 1 : 2));
		Actor.GetComponent<CFZombieViewEffects>()?.Sweep(num);
		CFZombieWorldFx.Play(Actor, "3rd_n_dread_terminator_bigshot_v" + num, Actor.Eye);
		foreach (CFNanoActor item in Actor.Mode.Actors.Where((CFNanoActor a) => (bool)a && a.Alive && !a.Zombie && Vector3.Distance(a.AimPoint, Actor.Eye) < 4f * (1f + 0.6f * charge) && Vector3.Angle(forward, a.AimPoint - Actor.Eye) < 70f && CFNanoBrain.Visible(Actor, a)))
		{
			if (item.Role == CFNanoRole.Hero)
			{
				float hP = item.HP;
				item.Hurt(1200f * (1f + 2.5f * charge), Actor, knife: true, head: false);
				if (num == 3)
				{
					Actor.HP = Mathf.Min(Actor.MaxHP, Actor.HP + Mathf.Max(0f, hP - item.HP) * 0.2f);
					Actor.SyncHealth();
				}
				if (num >= 2)
				{
					item.gameObject.AddComponent<CFZombieSweepDamage>().Initialize(Actor, item, 1000f);
				}
			}
			else if (num >= 2)
			{
				item.NanoArmor = false;
				item.InvulnerableUntil = Mathf.Min(item.InvulnerableUntil, Time.time);
				Actor.Mode.Infection(Actor, item);
			}
			else
			{
				Actor.Mode.Infection(Actor, item);
			}
		}
		StartCoroutine(SwordWave(Actor.NanoType, Actor.Eye, forward, num));
		return true;
	}

	private IEnumerator SwordWave(int type, Vector3 origin, Vector3 forward, int level)
	{
		yield return new WaitForSeconds(0.3f);
		if (!Actor || !Actor.Alive || Actor.NanoType != type || !Actor.Mode.Fighting)
		{
			yield break;
		}
		CFZombieWorldFx.Play(Actor, "3rd_n_dread_terminator_projectile", origin);
		foreach (CFNanoActor actor in Actor.Mode.Actors)
		{
			if (!actor || !actor.Alive || actor.Zombie)
			{
				continue;
			}
			Vector3 vector = actor.AimPoint - origin;
			float num = Vector3.Dot(vector, forward);
			if (!(num < 0f) && !(num > 7f) && !((vector - forward * num).sqrMagnitude > 2.25f) && !Physics.Linecast(origin, actor.AimPoint, CFNanoBrain.WorldMask, QueryTriggerInteraction.Ignore))
			{
				float hP = actor.HP;
				actor.Hurt(1200f, Actor, knife: true, head: false);
				if (level == 3)
				{
					Actor.HP = Mathf.Min(Actor.MaxHP, Actor.HP + Mathf.Max(0f, hP - actor.HP) * 0.2f);
					Actor.SyncHealth();
				}
			}
		}
	}

	public int Attack(bool heavy)
	{
		if (Held)
		{
			if (!heavy)
			{
				return Throw() ? 1 : 0;
			}
			return 0;
		}
		if (DreadCharging)
		{
			return 0;
		}
		CFZombieStage zombieStage = Actor.ZombieStage;
		if (zombieStage != null && zombieStage.BehaviorSkill == 125 && heavy)
		{
			return BeginSweep() ? 1 : 0;
		}
		return -1;
	}

	public void BotUse(CFNanoActor target)
	{
		if (!Actor.ZombieRuntime.CanAct)
		{
			return;
		}
		float num = Vector3.Distance(Actor.transform.position, target.transform.position);
		if (Held)
		{
			if (num < 25f && CFNanoBrain.Visible(Actor, target))
			{
				Throw();
			}
		}
		else if (DreadCharging)
		{
			if (DreadCharge > 0.9f)
			{
				ReleaseSweep();
			}
		}
		else if (num < 18f)
		{
			if (Actor.ZombieStage.resource == "DevilTerminator" && num < 12f)
			{
				Actor.ZombieRuntime.TrySkill(1);
			}
			Actor.ZombieRuntime.TrySkill(0);
			if (Actor.ZombieStage.BehaviorSkill == 125 && num < 8f)
			{
				BeginSweep();
			}
		}
	}

	private void Update()
	{
		if (!Actor || !Actor.Alive || !Actor.Zombie || !Actor.Mode.Fighting)
		{
			Cancel();
			return;
		}
		if (PauseMenu.isPaused)
		{
			return;
		}
		if (!DreadCharging)
		{
			SweepEnergy = Mathf.Clamp01(SweepEnergy + Time.deltaTime / 11f);
		}
		if (DreadCharging)
		{
			if (Time.time < Actor.FrozenUntil)
			{
				Actor.Visual?.ResumeZombieLocomotion();
				DreadCharging = false;
				if ((bool)Hands)
				{
					Hands.ExternalPoseLocked = false;
				}
			}
			else
			{
				if (Actor.IsPlayer)
				{
					Mouse current = Mouse.current;
					if (current != null && current.rightButton.wasReleasedThisFrame)
					{
						goto IL_00fa;
					}
				}
				if (Time.time - dreadAt >= 5f)
				{
					goto IL_00fa;
				}
			}
		}
		goto IL_0101;
		IL_00fa:
		ReleaseSweep();
		goto IL_0101;
		IL_0101:
		bool wallClimbing = WallClimbing;
		if (Actor.ZombieStage?.resource == "SpiderNano" && (bool)Actor.Player)
		{
			ClimbWall();
		}
		else
		{
			WallClimbing = false;
		}
		if (wallClimbing && !WallClimbing)
		{
			if ((bool)Hands)
			{
				Hands.ExternalPoseLocked = false;
			}
			Actor.Visual?.ResumeZombieLocomotion();
		}
	}

	private void ClimbWall()
	{
		Actor.Player.GetComponent<PlayerMovement>();
		Keyboard current = Keyboard.current;
		Rigidbody component = Actor.GetComponent<Rigidbody>();
		WallClimbing = false;
		if (current == null || !component || !Actor.ZombieRuntime.CanAct || !current.wKey.isPressed || !current.spaceKey.isPressed)
		{
			return;
		}
		Vector3 normalized = Vector3.ProjectOnPlane(Actor.Player.GetComponent<WeaponController>().MainCamera.transform.forward, Vector3.up).normalized;
		if (!Physics.Raycast(Actor.transform.position, normalized, out var hitInfo, 0.9f, CFNanoBrain.WorldMask, QueryTriggerInteraction.Ignore) || Mathf.Abs(hitInfo.normal.y) > 0.2f)
		{
			return;
		}
		WallClimbing = true;
		wallNormal = hitInfo.normal;
		component.linearVelocity = Vector3.up * 4f - hitInfo.normal * 0.4f;
		if ((bool)Hands?.Native)
		{
			Hands.ExternalPoseLocked = true;
			if (Hands.Native.currentAnimation != "idle_0-wall")
			{
				Hands.Native.Play("idle_0-wall", repeat: true);
			}
		}
	}

	public void Cancel()
	{
		if ((DreadCharging || WallClimbing) && (bool)Actor && (bool)Actor.Visual)
		{
			Actor.Visual.ResumeZombieLocomotion();
		}
		SweepEnergy = 1f;
		bool flag = (WallClimbing = false);
		bool held = (DreadCharging = flag);
		Held = held;
		frenzyUntil = 0f;
		StopAllCoroutines();
		if ((bool)Hands)
		{
			Hands.ExternalPoseLocked = false;
		}
	}

	private void OnDisable()
	{
		Cancel();
	}
}
