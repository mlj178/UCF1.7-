using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using cowsins;

namespace CFBots;

[DefaultExecutionOrder(1180)]
public sealed class CFGhostBladeSkills : MonoBehaviour
{
	private CFNanoActor actor;

	private CFNanoHeroRuntime runtime;

	private float busyUntil;

	private float guardEntered;

	private float hitUntil;

	private float botGuardUntil;

	private bool inputGuard;

	private bool lastGrounded;

	private CFNanoActor executing;

	private int serial;

	private float executionReadyAt;

	private CFNanoHands Hands => GetComponent<CFNanoHands>();

	public bool Guarding { get; private set; }

	public bool Busy => Time.time < busyUntil;

	public int Blocks { get; private set; }

	public int Executions { get; private set; }

	public int Dashes { get; private set; }

	public bool Dashing { get; private set; }

	private bool Ready
	{
		get
		{
			if ((bool)actor && actor.Alive && actor.Role == CFNanoRole.Hero)
			{
				CFNanoHeroProfile heroProfile = actor.HeroProfile;
				if (heroProfile != null && heroProfile.kind == CFNanoHeroKind.GhostBlade && actor.Mode.Fighting)
				{
					return !PauseMenu.isPaused;
				}
			}
			return false;
		}
	}

	public float ExecutionCooldown => Mathf.Max(0f, executionReadyAt - Time.time);

	public void Initialize(CFNanoActor owner, CFNanoHeroRuntime hero)
	{
		ResetState();
		actor = owner;
		runtime = hero;
	}

	public bool ChangeStance()
	{
		if (!Ready || Busy || Guarding || ((bool)Hands && Hands.Drawing))
		{
			return false;
		}
		runtime.SetGhostBladeForm(!runtime.BattleForm);
		string text = (runtime.BattleForm ? "change_01" : "change_02");
		float num = ClipTime(text, 0.333f);
		busyUntil = Time.time + num;
		actor.SkillReadyAt = busyUntil;
		Hands?.PlayNamed(text);
		if (actor.IsPlayer)
		{
			actor.Mode.Notify(runtime.BattleForm ? "QUỶ KIẾM SĨ · TƯ THẾ CHIẾN ĐẤU" : "QUỶ KIẾM SĨ · TƯ THẾ THƯỜNG", 1.5f);
		}
		else if ((bool)actor.Visual)
		{
			CFBladeHeroFx.Play("3rd_n_ghostblade_change", actor.Visual.transform, actor);
		}
		Debug.Log("[CF Ghost Blade] stance=" + runtime.BattleForm + " native " + text);
		return true;
	}

	private float ClipTime(string clip, float fallback)
	{
		return ((float?)actor?.HeroProfile?.hands?.GetComponent<CFNativeWeaponPlayer>()?.motion?.animations.FirstOrDefault((CFSourceAnimation a) => a.name == clip)?.times.Last() * 0.001f) ?? fallback;
	}

	public bool BeginGuard()
	{
		if (!Ready || !runtime.BattleForm || Busy || ((bool)Hands && Hands.Drawing))
		{
			return false;
		}
		if (Guarding)
		{
			return true;
		}
		Guarding = true;
		guardEntered = Time.time;
		hitUntil = 0f;
		inputGuard = actor.IsPlayer && (Mouse.current?.rightButton.isPressed ?? false);
		botGuardUntil = Time.time + 1.8f;
		if ((bool)Hands)
		{
			Hands.ExternalPoseLocked = true;
			Hands.PlayNamed("btldefense_0");
		}
		actor.Visual?.PlayHeroClip("M-Btldefense");
		if (!actor.IsPlayer && (bool)actor.Visual)
		{
			CFBladeHeroFx.Play("3rd_n_ghostblade_defense_01", actor.Visual.transform, actor);
		}
		Debug.Log("[CF Ghost Blade] defense entered");
		return true;
	}

	public void EndGuard()
	{
		if (Guarding)
		{
			Guarding = false;
			if ((bool)Hands)
			{
				Hands.ExternalPoseLocked = false;
				Hands.PlayNamed(((bool)runtime && runtime.BattleForm) ? "idle_0_A" : "idle_0");
			}
			actor.Visual?.ReleaseHeroClip();
		}
	}

	public float Defend(float damage, CFNanoActor attacker)
	{
		if (!Ready || !Guarding || !attacker)
		{
			return damage;
		}
		Vector3 obj = (actor.IsPlayer ? Vector3.ProjectOnPlane(actor.Player.GetComponent<WeaponController>().MainCamera.transform.forward, Vector3.up) : actor.transform.forward);
		Vector3 to = Vector3.ProjectOnPlane(attacker.transform.position - actor.transform.position, Vector3.up);
		if (Vector3.Angle(obj, to) >= 70f)
		{
			return damage;
		}
		Blocks++;
		if (Time.time >= hitUntil)
		{
			hitUntil = Time.time + ClipTime("btldefense_hit", 0.7f);
			Hands?.PlayNamed("btldefense_hit");
			actor.Visual?.PlayHeroClip("M-Btldefense_hit");
			if (!actor.IsPlayer && (bool)actor.Visual)
			{
				CFBladeHeroFx.Play("3rd_n_ghostblade_defense_01", actor.Visual.transform, actor);
			}
		}
		Debug.Log("[CF Ghost Blade] blocked front hit; damage=0");
		return 0f;
	}

	public bool TryExecute(CFNanoActor target = null)
	{
		if (!Ready || Busy || Guarding || Time.time < executionReadyAt)
		{
			return false;
		}
		Vector3 forward = (actor.IsPlayer ? actor.Player.GetComponent<WeaponController>().MainCamera.transform.forward : actor.transform.forward);
		if (!Can(target))
		{
			target = (from a in actor.Mode.Actors.Where(Can)
				orderby Vector3.Distance(actor.Eye, a.AimPoint)
				select a).FirstOrDefault();
		}
		if (!Can(target))
		{
			return false;
		}
		executing = target;
		float num = ClipTime("btlbigshot_0", 1f);
		busyUntil = Time.time + num + ClipTime("btlbigshot_2", 0.733f);
		Hands?.Sequence("btlbigshot_0", "btlbigshot_2");
		actor.Visual?.PlayHeroClip(runtime.BattleForm ? "M-BtlFlash_0" : "M-Flash_0");
		StartCoroutine(FinishExecution(++serial, target, num));
		Debug.Log("[CF Ghost Blade] source secKill started");
		return true;
		bool Can(CFNanoActor a)
		{
			if ((bool)a && a.Alive && a.Zombie != actor.Zombie && a.HP <= 550f && Time.time >= a.InvulnerableUntil && Vector3.Distance(actor.Eye, a.AimPoint) <= 5f && Vector3.Dot(forward, (a.AimPoint - actor.Eye).normalized) >= 0.5f)
			{
				return CFNanoBrain.Visible(actor, a);
			}
			return false;
		}
	}

	private IEnumerator FinishExecution(int token, CFNanoActor target, float duration)
	{
		yield return new WaitForSeconds(duration);
		if (token != serial || !Ready)
		{
			yield break;
		}
		if ((bool)target && target.Alive && target.Zombie != actor.Zombie && Vector3.Distance(actor.Eye, target.AimPoint) <= 5f && CFNanoBrain.Visible(actor, target))
		{
			target.Hurt(60000f, actor, knife: true, head: false, actor.CurrentWeapon);
			if (target.Dead)
			{
				Executions++;
				executionReadyAt = Time.time + 8f;
				actor.PlaySound(actor.HeroProfile.hands.GetComponent<CFWeaponSoundPlayer>()?.soundSet?.Find("GhostCounterSuccess"), 0.7f);
				Vector3 position = target.transform.position;
				if (actor.IsPlayer)
				{
					Rigidbody component = actor.GetComponent<Rigidbody>();
					component.position = position + Vector3.up * 1.05f;
					component.linearVelocity = Vector3.zero;
					Physics.SyncTransforms();
				}
				else if ((bool)actor.Agent && actor.Agent.enabled)
				{
					actor.Agent.Warp(position);
				}
			}
		}
		executing = null;
		actor.Visual?.PlayHeroClip(runtime.BattleForm ? "M-BtlFlash_2" : "M-Flash_2");
	}

	public bool TryDash(Vector3 direction)
	{
		if (!Ready || !runtime.BattleForm || Busy || Guarding)
		{
			return false;
		}
		direction = Vector3.ProjectOnPlane(direction, Vector3.up).normalized;
		if (direction.sqrMagnitude < 0.1f)
		{
			return false;
		}
		Vector3 vector = actor.transform.InverseTransformDirection(direction);
		string text = ((!(Mathf.Abs(vector.x) > Mathf.Abs(vector.z))) ? ((vector.z < 0f) ? "-Bside" : "") : ((vector.x > 0f) ? "-Rside" : "-Lside"));
		Hands?.PlayNamed("btldash" + text, "btldash");
		actor.Visual?.PlayHeroClip("M-Btldash" + text);
		busyUntil = Time.time + ClipTime("btldash" + text, 0.6f);
		GetComponent<CFClassicMovement>()?.SuspendIdleHold(0.4f);
		Dashing = true;
		Dashes++;
		StartCoroutine(Dash(++serial, direction));
		Debug.Log("[CF Ghost Blade] native directional dash 10m/s .3s");
		return true;
	}

	private IEnumerator Dash(int token, Vector3 direction)
	{
		float end = Time.time + 0.3f;
		Rigidbody rb = actor.GetComponent<Rigidbody>();
		while (token == serial && (bool)actor && actor.Alive && Time.time < end)
		{
			if (PauseMenu.isPaused)
			{
				yield return null;
				continue;
			}
			if (CFNanoBotControls.MovementAllowed(actor))
			{
				float num = 10f * Time.fixedDeltaTime;
				if (Physics.Raycast(actor.transform.position + Vector3.up, direction, num + 0.45f, CFNanoBrain.WorldMask, QueryTriggerInteraction.Ignore))
				{
					break;
				}
				if ((bool)rb)
				{
					rb.linearVelocity = new Vector3(0f, 0f, 0f);
					rb.MovePosition(rb.position + direction * num);
				}
				else if ((bool)actor.Agent && actor.Agent.enabled && actor.Agent.isOnNavMesh)
				{
					actor.Agent.Move(direction * num);
				}
			}
			yield return new WaitForFixedUpdate();
		}
		Dashing = false;
	}

	private void Update()
	{
		if (PauseMenu.isPaused)
		{
			return;
		}
		if (!Ready)
		{
			if (Guarding || Busy || Dashing || (bool)executing)
			{
				ResetState();
			}
			return;
		}
		if (actor.IsPlayer)
		{
			PlayerMovement component = actor.Player.GetComponent<PlayerMovement>();
			Keyboard current = Keyboard.current;
			if (current != null && current.spaceKey.wasPressedThisFrame && (component.Grounded || lastGrounded) && !component.IsCrouching)
			{
				Vector3 direction = new Vector3(current.dKey.isPressed ? 1 : (current.aKey.isPressed ? (-1) : 0), 0f, (!current.sKey.isPressed) ? 1 : (-1));
				TryDash(actor.transform.TransformDirection(direction));
			}
			lastGrounded = component.Grounded;
		}
		if (!Guarding)
		{
			return;
		}
		bool num;
		if (!inputGuard)
		{
			num = Time.time >= botGuardUntil;
		}
		else
		{
			Mouse current2 = Mouse.current;
			if (current2 == null)
			{
				goto IL_012f;
			}
			num = !current2.rightButton.isPressed;
		}
		if (num)
		{
			goto IL_012f;
		}
		goto IL_0154;
		IL_012f:
		if (Time.time - guardEntered >= ClipTime("btldefense_0", 0.4f))
		{
			EndGuard();
			return;
		}
		goto IL_0154;
		IL_0154:
		if (Time.time >= hitUntil && Time.time - guardEntered >= ClipTime("btldefense_0", 0.4f) && (bool)Hands && Hands.Native.currentAnimation != "btldefense_1")
		{
			Hands.PlayNamed("btldefense_1");
			Hands.Native.loop = true;
			actor.Visual?.PlayHeroClip("M-Btldefense", loop: true);
		}
	}

	public void ResetState()
	{
		executionReadyAt = 0f;
		serial++;
		StopAllCoroutines();
		if ((bool)executing)
		{
			executing.FrozenUntil = 0f;
		}
		executing = null;
		busyUntil = 0f;
		Dashing = false;
		if (Guarding)
		{
			EndGuard();
		}
		if ((bool)Hands)
		{
			Hands.ExternalPoseLocked = false;
		}
	}

	private void OnDisable()
	{
		ResetState();
	}
}
