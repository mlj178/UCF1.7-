using System.Linq;
using UnityEngine;
using cowsins;

namespace CFBots;

public sealed class CFSunWuKongSkill : MonoBehaviour
{
	private const float JumpSpeed = 7.3f;

	private const float ActiveSeconds = 3.5f;

	private const float Radius = 5.2f;

	private const float FullDamage = 2800f;

	private const float MinimumDamageRatio = 0.45f;

	private const float PeakRepulseSpeed = 16f;

	private const float RecoverySeconds = 1.17f;

	private CFNanoActor owner;

	private CFNanoHeroProfile profile;

	private CFNanoHands hands;

	private PlayerMovement movement;

	private Rigidbody body;

	private float startedAt;

	private float recoveryUntil;

	private bool active;

	private bool leftGround;

	private bool looping;

	public bool Busy
	{
		get
		{
			if (!active)
			{
				return Time.time < recoveryUntil;
			}
			return true;
		}
	}

	public bool TryUse(CFNanoActor actor)
	{
		if (!actor || !actor.Alive || !actor.IsPlayer || actor.Role != CFNanoRole.Hero || actor.HeroProfile == null || !actor.Mode || !actor.Mode.Fighting || PauseMenu.isPaused || Busy || Time.time < actor.SkillReadyAt || Time.time < actor.FrozenUntil)
		{
			return false;
		}
		PlayerMovement component = actor.Player.GetComponent<PlayerMovement>();
		Rigidbody component2 = actor.GetComponent<Rigidbody>();
		CFNanoHands component3 = actor.GetComponent<CFNanoHands>();
		if (!component || !component.Grounded || !component2 || component2.isKinematic || !component3 || !component3.Native || component3.Drawing || component3.ExternalPoseLocked || !component3.PlayNamed("skill_start"))
		{
			return false;
		}
		owner = actor;
		profile = actor.HeroProfile;
		movement = component;
		hands = component3;
		body = component2;
		active = true;
		startedAt = Time.time;
		actor.GetComponent<CFSunWuKongPresentation>()?.BeginSkill();
		hands.ExternalPoseLocked = true;
		actor.Visual?.PlayHeroClip("M-SunWuKong-skill-start");
		Vector3 linearVelocity = body.linearVelocity;
		linearVelocity.y = 7.3f;
		body.linearVelocity = linearVelocity;
		actor.SkillReadyAt = Time.time + CFNanoOriginalRules.Cooldown(actor, profile.cooldown);
		return true;
	}

	private void Update()
	{
		if (!Busy)
		{
			return;
		}
		if (!owner || !owner.Alive || owner.Role != CFNanoRole.Hero || owner.HeroProfile != profile || !owner.Mode.Fighting || !body || !movement || Time.time < owner.FrozenUntil)
		{
			ResetState();
		}
		else
		{
			if (PauseMenu.isPaused || !active)
			{
				return;
			}
			float num = Time.time - startedAt;
			if (num > 3.5f)
			{
				ResetState();
				return;
			}
			leftGround |= !movement.Grounded;
			if (leftGround && movement.Grounded && body.linearVelocity.y <= 0.5f)
			{
				CompleteSlam();
			}
			else if (!looping && num >= 0.4f)
			{
				looping = true;
				if ((bool)hands && (bool)hands.Native)
				{
					hands.Native.Play("skill_loop", repeat: true);
				}
				owner.Visual?.PlayHeroClip("M-SunWuKong-skill-loop", loop: true);
			}
		}
	}

	private void CompleteSlam()
	{
		active = false;
		leftGround = (looping = false);
		recoveryUntil = Time.time + 1.17f;
		if ((bool)hands)
		{
			hands.ExternalPoseLocked = false;
			hands.PlayNamed("skill_end");
		}
		owner.Visual?.PlayHeroClip("M-SunWuKong-skill-end");
		CFNanoActor cFNanoActor = owner;
		CFNanoMode mode = cFNanoActor.Mode;
		Vector3 vector = cFNanoActor.transform.position;
		if (Physics.Raycast(vector + Vector3.up * 0.25f, Vector3.down, out var hitInfo, 3f, CFNanoBrain.WorldMask, QueryTriggerInteraction.Ignore))
		{
			vector = hitInfo.point;
		}
		cFNanoActor.GetComponent<CFSunWuKongPresentation>()?.Slam(vector);
		CFNanoActor[] array = mode.Actors.Where((CFNanoActor a) => (bool)a && a.Alive && a.Zombie).ToArray();
		foreach (CFNanoActor cFNanoActor2 in array)
		{
			if (!mode.Fighting)
			{
				break;
			}
			if (!cFNanoActor2 || !cFNanoActor2.Alive || !cFNanoActor2.Zombie)
			{
				continue;
			}
			Vector3 vector2 = cFNanoActor2.AimPoint - vector;
			float magnitude = vector2.magnitude;
			if (magnitude > 5.2f || Physics.Linecast(vector + Vector3.up * 0.15f, cFNanoActor2.AimPoint, CFNanoBrain.WorldMask, QueryTriggerInteraction.Ignore))
			{
				continue;
			}
			float num2 = magnitude / 5.2f;
			cFNanoActor2.Hurt(2800f * Mathf.Lerp(1f, 0.45f, num2), cFNanoActor, knife: false, head: false);
			if ((bool)cFNanoActor2 && cFNanoActor2.Alive)
			{
				Vector3 normalized = Vector3.ProjectOnPlane(vector2, Vector3.up).normalized;
				float num3 = 16f * (1f - num2);
				Rigidbody component = cFNanoActor2.GetComponent<Rigidbody>();
				if ((bool)component && !component.isKinematic)
				{
					component.AddForce(normalized * num3, ForceMode.VelocityChange);
				}
				else if ((bool)cFNanoActor2.Agent && cFNanoActor2.Agent.enabled && cFNanoActor2.Agent.isOnNavMesh)
				{
					cFNanoActor2.Agent.Move(normalized * num3 * 0.1f);
				}
			}
		}
	}

	public void ResetState()
	{
		bool num = active;
		owner?.GetComponent<CFSunWuKongPresentation>()?.StopSkill();
		active = (leftGround = (looping = false));
		recoveryUntil = 0f;
		if (num)
		{
			if ((bool)hands)
			{
				hands.ExternalPoseLocked = false;
				if ((bool)hands.Native)
				{
					hands.Native.Play("idle_0", repeat: true);
				}
			}
			if ((bool)owner)
			{
				owner.Visual?.ReleaseHeroClip();
			}
		}
		owner = null;
		profile = null;
		hands = null;
		movement = null;
		body = null;
	}

	private void OnDisable()
	{
		ResetState();
	}
}
