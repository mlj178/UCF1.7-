using System;
using System.Collections;
using System.Linq;
using UnityEngine;
using cowsins;

namespace CFBots;

public sealed class CFMasterHeroSkills : MonoBehaviour
{
	private CFNanoActor actor;

	private int serial;

	public bool Busy { get; private set; }

	public int SlashCount { get; private set; }

	public void Initialize(CFNanoActor a)
	{
		actor = a;
	}

	public bool UseSkill()
	{
		if ((bool)actor)
		{
			CFNanoHeroProfile heroProfile = actor.HeroProfile;
			if (heroProfile != null && heroProfile.kind == CFNanoHeroKind.MasterHumanHero && actor.Alive && actor.Mode.Fighting && !PauseMenu.isPaused && !Busy && !(Time.time < actor.SkillReadyAt) && CFNanoBotControls.AttacksAllowed(actor))
			{
				CFNanoHands component = GetComponent<CFNanoHands>();
				CFSourceAnimation clip = actor.HeroProfile.hands.GetComponent<CFNativeWeaponPlayer>().motion.animations.First((CFSourceAnimation a) => a.name == "skill");
				Busy = true;
				actor.SkillReadyAt = Time.time + 8f;
				(GetComponent<CFNanoUnityFov>() ?? base.gameObject.AddComponent<CFNanoUnityFov>()).Begin(actor, 20f, 1.75f);
				actor.SpeedUntil = Mathf.Max(actor.SpeedUntil, Time.time + 1.75f);
				actor.PlaySound(CFNanoCombatAudio.Load()?.masterCast, 0.65f);
				actor.PlaySound(CFNanoCombatAudio.Load()?.masterSkill, 0.8f);
				component?.PlayNamed("skill");
				actor.Visual?.PlayHeroClip("M-skill-MasterHero");
				StartCoroutine(Slashes(++serial, clip));
				Debug.Log("[CF Master Hero] native four-stage skill started, cooldown=8");
				return true;
			}
		}
		return false;
	}

	private IEnumerator Slashes(int token, CFSourceAnimation clip)
	{
		float num = 0f;
		for (int i = 0; i < clip.events.Length; i++)
		{
			string key = clip.events[i];
			if (string.IsNullOrEmpty(key) || !key.StartsWith("slashskill", StringComparison.OrdinalIgnoreCase))
			{
				continue;
			}
			float time = (float)clip.times[i] * 0.001f;
			yield return new WaitForSeconds(Mathf.Max(0f, time - num));
			num = time;
			if (token != serial || !actor || !actor.Alive)
			{
				yield break;
			}
			SlashCount++;
			if (key.Length > 10 && char.IsDigit(key[10]))
			{
				_ = key[10];
			}
			bool flag = false;
			CFNanoActor[] array = actor.Mode.Actors.Where((CFNanoActor a) => (bool)a && a.Alive && a.Zombie && Vector3.Distance(actor.Eye, a.AimPoint) <= 7f && Vector3.Dot((a.AimPoint - actor.Eye).normalized, actor.IsPlayer ? actor.Player.GetComponent<WeaponController>().MainCamera.transform.forward : actor.transform.forward) > ((key.StartsWith("slashskill3") || key.StartsWith("slashskill4")) ? Mathf.Cos(1.7453293f) : Mathf.Cos(0.87266463f)) && CFNanoBrain.Visible(actor, a)).ToArray();
			foreach (CFNanoActor cFNanoActor in array)
			{
				flag = true;
				cFNanoActor.Hurt(5000f, actor, knife: true, head: false, actor.CurrentWeapon);
				if (((key.Length > 10 && char.IsDigit(key[10])) ? (key[10] - 48) : 0) + 3 > 5)
				{
					cFNanoActor.SlowUntil = Time.time + 2f;
					CFNanoUnityPresentation.Play(cFNanoActor, "MasterHeroSkill_Debuff", 2f);
				}
			}
			if (flag)
			{
				actor.PlaySound(CFNanoCombatAudio.Load()?.masterSkillHit, 0.65f);
			}
			Debug.Log("[CF Master Hero] source key " + key);
		}
		yield return new WaitForSeconds(Mathf.Max(0f, (float)clip.times.Last() * 0.001f - num));
		Busy = false;
	}

	public void ResetState()
	{
		GetComponent<CFNanoUnityFov>()?.Restore();
		serial++;
		StopAllCoroutines();
		Busy = false;
	}

	private void OnDisable()
	{
		ResetState();
	}
}
