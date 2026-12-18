using System;
using System.Collections;
using System.Linq;
using UnityEngine;
using cowsins;

namespace CFBots;

public sealed class CFMysticHeroSkills : MonoBehaviour
{
	private CFNanoActor actor;

	private float grenadeReady;

	private int serial;

	public int HeldMode { get; private set; }

	public bool Busy { get; private set; }

	public int Cures { get; private set; }

	public float GrenadeCooldown => Mathf.Max(0f, grenadeReady - Time.time);

	private bool Ready
	{
		get
		{
			if ((bool)actor && actor.Alive)
			{
				CFNanoHeroProfile heroProfile = actor.HeroProfile;
				if (heroProfile != null && heroProfile.kind == CFNanoHeroKind.MysticHero && actor.Mode.Fighting && !PauseMenu.isPaused && !Busy)
				{
					CFNanoHands component = GetComponent<CFNanoHands>();
					if ((object)component == null || !component.TransientBusy)
					{
						return CFNanoBotControls.AttacksAllowed(actor);
					}
				}
			}
			return false;
		}
	}

	private void Held(int mode)
	{
		HeldMode = mode;
		if ((bool)actor && actor.Alive)
		{
			CFNanoHeroProfile heroProfile = actor.HeroProfile;
			if (heroProfile != null && heroProfile.kind == CFNanoHeroKind.MysticHero)
			{
				actor.RefreshModel(updateHands: false);
			}
		}
	}

	public void Initialize(CFNanoActor a)
	{
		actor = a;
	}

	public bool UseMedical()
	{
		if (!Ready || Time.time < actor.SkillReadyAt)
		{
			return false;
		}
		actor.SkillReadyAt = Time.time + 11f;
		Busy = true;
		Held(1);
		GameObject utilityHands = actor.HeroProfile.utilityHands;
		CFNanoHands component = GetComponent<CFNanoHands>();
		CFNativeWeaponPlayer component2 = utilityHands.GetComponent<CFNativeWeaponPlayer>();
		CFSourceAnimation cFSourceAnimation = component2.motion.animations.FirstOrDefault((CFSourceAnimation a) => a.name == "combo_1") ?? component2.motion.animations.First((CFSourceAnimation a) => a.name == "fire");
		float wait = 0.6f;
		for (int num = 0; num < cFSourceAnimation.events.Length; num++)
		{
			if (cFSourceAnimation.events[num].IndexOf("KnifeAttack", StringComparison.OrdinalIgnoreCase) >= 0 || cFSourceAnimation.events[num].IndexOf("ReleaseBullet", StringComparison.OrdinalIgnoreCase) >= 0)
			{
				wait = (float)cFSourceAnimation.times[num] * 0.001f;
				break;
			}
		}
		component?.Transient(utilityHands, (float)cFSourceAnimation.times.Last() * 0.001f, cFSourceAnimation.name);
		actor.Visual?.PlayHeroClip("M-combo1_MedicalGun_Cure");
		StartCoroutine(Medical(++serial, wait, (float)cFSourceAnimation.times.Last() * 0.001f));
		Debug.Log("[CF Mystic] F medical weapon; contact key at " + wait);
		return true;
	}

	private IEnumerator Medical(int token, float wait, float duration)
	{
		yield return new WaitForSeconds(wait);
		if (token != serial || !actor || !actor.Alive)
		{
			yield break;
		}
		Vector3 forward = (actor.IsPlayer ? actor.Player.GetComponent<WeaponController>().MainCamera.transform.forward : actor.transform.forward);
		CFNanoActor cFNanoActor = (from a in actor.Mode.Actors
			where (bool)a && a != actor && a.Alive && Vector3.Distance(actor.Eye, a.AimPoint) < 6f && Vector3.Dot(forward, (a.AimPoint - actor.Eye).normalized) > 0.7f && CFNanoBrain.Visible(actor, a)
			orderby Vector3.Distance(actor.Eye, a.AimPoint)
			select a).FirstOrDefault();
		if ((bool)cFNanoActor)
		{
			if (cFNanoActor.Role == CFNanoRole.NanoGhost)
			{
				cFNanoActor.Soldier();
				cFNanoActor.InvulnerableUntil = Time.time + 2f;
				Cures++;
			}
			else if (cFNanoActor.Zombie)
			{
				cFNanoActor.Hurt(10000f, actor, knife: false, head: false, actor.CurrentWeapon);
			}
			else if (cFNanoActor.Role == CFNanoRole.Hero)
			{
				cFNanoActor.HP = Mathf.Min(cFNanoActor.MaxHP, cFNanoActor.HP + 5000f);
				cFNanoActor.SyncHealth();
			}
		}
		yield return new WaitForSeconds(Mathf.Max(0f, duration - wait));
		Held(0);
		Busy = false;
	}

	public bool UseGrenade(CFNanoActor target = null)
	{
		if (!Ready || Time.time < grenadeReady)
		{
			return false;
		}
		if (HeldMode == 2)
		{
			EquipPrimary();
			return true;
		}
		Held(2);
		GetComponent<CFNanoHands>()?.SetRole(actor.HeroProfile.skillHands);
		if (!actor.IsPlayer)
		{
			StartCoroutine(BotGrenade(++serial, target));
		}
		return true;
	}

	private IEnumerator BotGrenade(int token, CFNanoActor target)
	{
		yield return new WaitForSeconds(1.1f);
		if (token == serial && (bool)actor && actor.Alive && HeldMode == 2)
		{
			ThrowGrenade(target);
		}
	}

	public bool ThrowGrenade(CFNanoActor target = null)
	{
		if (!Ready || HeldMode != 2 || Time.time < grenadeReady)
		{
			return false;
		}
		CFNanoHands component = GetComponent<CFNanoHands>();
		if ((bool)component && (component.Drawing || component.TunerPreview))
		{
			return false;
		}
		Busy = true;
		if ((bool)component)
		{
			component.ExternalPoseLocked = true;
			component.PlayNamed("prefire");
		}
		StartCoroutine(Grenade(++serial, target));
		return true;
	}

	private IEnumerator Grenade(int token, CFNanoActor target)
	{
		CFNanoHands hands = GetComponent<CFNanoHands>();
		CFWeaponMotion motion = actor.HeroProfile.skillHands.GetComponent<CFNativeWeaponPlayer>().motion;
		yield return new WaitForSeconds(Duration("prefire"));
		if (!GrenadeValid(token))
		{
			yield break;
		}
		hands?.PlayNamed("fire");
		actor.Visual?.PlayHeroClip("M-shoot-grenade-upper");
		float release = Mathf.Min(0.15f, Duration("fire") * 0.5f);
		yield return new WaitForSeconds(release);
		if (!GrenadeValid(token))
		{
			yield break;
		}
		grenadeReady = Time.time + 7f;
		actor.HeroRuntime.LaunchMysticGrenade(target);
		if ((bool)hands && (bool)hands.Native)
		{
			SkinnedMeshRenderer[] componentsInChildren = hands.Native.GetComponentsInChildren<SkinnedMeshRenderer>();
			foreach (SkinnedMeshRenderer skinnedMeshRenderer in componentsInChildren)
			{
				CFAllMeshSource component = skinnedMeshRenderer.GetComponent<CFAllMeshSource>();
				if ((object)component != null && component.handRole == 0)
				{
					skinnedMeshRenderer.enabled = false;
				}
			}
		}
		yield return new WaitForSeconds(Mathf.Max(0.01f, Duration("fire") - release));
		if (GrenadeValid(token))
		{
			hands?.PlayNamed("postfire");
			yield return new WaitForSeconds(Duration("postfire"));
			if (GrenadeValid(token))
			{
				Busy = false;
				EquipPrimary();
			}
		}
		float Duration(string name)
		{
			return ((float?)motion.animations.FirstOrDefault((CFSourceAnimation a) => a.name == name)?.times.LastOrDefault() * 0.001f) ?? 0.5f;
		}
	}

	private bool GrenadeValid(int token)
	{
		if (token == serial && (bool)actor && actor.Alive)
		{
			CFNanoHeroProfile heroProfile = actor.HeroProfile;
			if (heroProfile != null && heroProfile.kind == CFNanoHeroKind.MysticHero && actor.Mode.Fighting)
			{
				return CFNanoBotControls.AttacksAllowed(actor);
			}
		}
		return false;
	}

	public void EquipPrimary()
	{
		if (!Busy)
		{
			Held(0);
			CFNanoHands component = GetComponent<CFNanoHands>();
			if ((bool)component)
			{
				component.ExternalPoseLocked = false;
				component.SkipNextDraw = true;
				component.SetRole();
			}
		}
	}

	private void Update()
	{
		if (!actor)
		{
			return;
		}
		if (Busy || HeldMode != 0)
		{
			if (actor.Alive)
			{
				CFNanoHeroProfile heroProfile = actor.HeroProfile;
				if (heroProfile != null && heroProfile.kind == CFNanoHeroKind.MysticHero && actor.Mode.Fighting)
				{
					goto IL_0063;
				}
			}
			ResetState();
			return;
		}
		goto IL_0063;
		IL_0063:
		if (Busy && (!CFNanoBotControls.AttacksAllowed(actor) || (actor.IsPlayer && !actor.Player.GetComponent<PlayerControl>().CameraControllable)))
		{
			float num = grenadeReady;
			ResetState();
			grenadeReady = num;
			Held(0);
			CFNanoHands component = GetComponent<CFNanoHands>();
			if ((bool)component && !component.TunerPreview)
			{
				component.SkipNextDraw = true;
				component.SetRole();
			}
		}
	}

	public void ResetState()
	{
		serial++;
		StopAllCoroutines();
		HeldMode = 0;
		Busy = false;
		grenadeReady = 0f;
		CFNanoHands component = GetComponent<CFNanoHands>();
		if ((bool)component)
		{
			component.ExternalPoseLocked = false;
		}
	}

	private void OnDisable()
	{
		ResetState();
	}
}
