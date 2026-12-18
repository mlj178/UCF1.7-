using System.Collections;
using UnityEngine;
using cowsins;

namespace CFBots;

public sealed class CFMasterHunterUnitySkill : MonoBehaviour
{
	private CFNanoActor actor;

	private int generation;

	private float until;

	public bool Dashing { get; private set; }

	public void Initialize(CFNanoActor value)
	{
		ResetState();
		actor = value;
	}

	public bool Use()
	{
		if ((bool)actor && actor.Alive && actor.Mode.Fighting && !PauseMenu.isPaused)
		{
			CFNanoHeroProfile heroProfile = actor.HeroProfile;
			if (heroProfile != null && heroProfile.kind == CFNanoHeroKind.MasterHunter && !(Time.time < actor.SkillReadyAt) && !(Time.time < actor.FrozenUntil) && CFNanoBotControls.AttacksAllowed(actor))
			{
				actor.SkillReadyAt = Time.time + 6f;
				until = Time.time + 1f;
				actor.HiddenUntil = until;
				actor.InvulnerableUntil = Mathf.Max(actor.InvulnerableUntil, until);
				GetComponent<CFNanoHands>()?.PlayNamed("skill", "Skill1_1", "bigshot");
				actor.Visual?.PlayHeroClip("M-skill-MasterHunter");
				CFNanoUnityPresentation.Play(actor, "PV_ai_ui_speedmove_wind_01", 1f, firstPerson: true);
				CFNanoUnityPresentation.Play(actor, "vvip_speedmove_start", 1f);
				Vector3 vector = (actor.IsPlayer ? actor.Player.GetComponent<WeaponController>().MainCamera.transform.forward : actor.transform.forward);
				GetComponent<CFClassicMovement>()?.SuspendIdleHold(0.3f);
				Dashing = true;
				StartCoroutine(Dash(++generation, Vector3.ProjectOnPlane(vector, Vector3.up).normalized));
				Debug.Log("[Unity Nano4T] MasterHunter dash=40/0.2, hide/invincible=1");
				return true;
			}
		}
		return false;
	}

	private IEnumerator Dash(int token, Vector3 direction)
	{
		float elapsed = 0f;
		Rigidbody body = actor.GetComponent<Rigidbody>();
		while (token == generation && (bool)actor && actor.Alive && actor.Mode.Fighting && elapsed < 0.2f)
		{
			if (!PauseMenu.isPaused && CFNanoBotControls.MovementAllowed(actor))
			{
				float num = Mathf.Min(Time.fixedDeltaTime, 0.2f - elapsed);
				float num2 = 40f * num;
				elapsed += num;
				if (Physics.Raycast(actor.transform.position + Vector3.up, direction, num2 + 0.4f, CFNanoBrain.WorldMask, QueryTriggerInteraction.Ignore))
				{
					break;
				}
				if ((bool)body)
				{
					if (CFHeroDashMotion.Move(body, direction, num2) < num2 - 0.001f)
					{
						break;
					}
				}
				else if ((bool)actor.Agent && actor.Agent.enabled && actor.Agent.isOnNavMesh)
				{
					actor.Agent.Move(direction * num2);
				}
			}
			yield return new WaitForFixedUpdate();
		}
		Dashing = false;
	}

	public void ResetState()
	{
		generation++;
		StopAllCoroutines();
		Dashing = false;
		if ((bool)actor && until > Time.time)
		{
			if (Mathf.Approximately(actor.HiddenUntil, until))
			{
				actor.HiddenUntil = 0f;
			}
			if (Mathf.Approximately(actor.InvulnerableUntil, until))
			{
				actor.InvulnerableUntil = 0f;
			}
		}
		until = 0f;
	}

	private void Update()
	{
		if (!(until > 0f) || !(Time.time >= until))
		{
			return;
		}
		until = 0f;
		if ((bool)actor && actor.Alive)
		{
			CFNanoHeroProfile heroProfile = actor.HeroProfile;
			if (heroProfile != null && heroProfile.kind == CFNanoHeroKind.MasterHunter)
			{
				CFNanoUnityPresentation.Play(actor, "vvip_speedmove_end", 1f);
			}
		}
	}

	private void OnDisable()
	{
		ResetState();
	}
}
