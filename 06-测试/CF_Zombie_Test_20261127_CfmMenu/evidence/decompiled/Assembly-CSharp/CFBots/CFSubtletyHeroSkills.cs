using System;
using System.Collections;
using System.Linq;
using UnityEngine;
using cowsins;

namespace CFBots;

public sealed class CFSubtletyHeroSkills : MonoBehaviour
{
	private CFNanoActor actor;

	private CFNanoHeroRuntime runtime;

	private CFNanoHands hands;

	private CFSubtletyHeroData data;

	private int[] ammo;

	private float chargeAt;

	private float nextThrow;

	private float readyAt;

	private float returnedAt;

	private bool released;

	private CFNanoActor aim;

	private CFHeroFxPlayback worldCharge;

	private AudioSource chargeSound;

	public bool RevengeEquipped { get; private set; }

	public bool Charging { get; private set; }

	public bool Releasing { get; private set; }

	public bool Throwing { get; private set; }

	public bool Busy
	{
		get
		{
			if (!Charging && !Releasing)
			{
				return Throwing;
			}
			return true;
		}
	}

	public CFSubtletyBoomerang Boomerang { get; private set; }

	public CFSubtletyHeroData Data => data;

	public float ChargeSeconds
	{
		get
		{
			if (!Charging)
			{
				return 0f;
			}
			return Mathf.Clamp(Time.time - chargeAt, 0f, data.chargeMax);
		}
	}

	public float Charge01
	{
		get
		{
			if (!data)
			{
				return 0f;
			}
			return Mathf.Clamp01(ChargeSeconds / data.chargeMax);
		}
	}

	public float Cooldown => Mathf.Max(0f, Mathf.Max(readyAt, returnedAt) - Time.time);

	public float MovementMultiplier
	{
		get
		{
			if (!Charging && !Releasing)
			{
				return 1f;
			}
			return data.chargeMoveScale;
		}
	}

	public int Ammo
	{
		get
		{
			if (ammo != null)
			{
				return ammo[Mathf.Clamp(runtime.FormIndex, 0, 2)];
			}
			return 0;
		}
	}

	public int Capacity
	{
		get
		{
			if (!data)
			{
				return 150;
			}
			return data.capacities[Mathf.Clamp(runtime.FormIndex, 0, 2)];
		}
	}

	public Weapon_SO Weapon
	{
		get
		{
			if (!RevengeEquipped && !Charging && !Releasing)
			{
				if (!data || data.weapons.Length <= runtime.FormIndex)
				{
					return actor.HeroProfile.weapon;
				}
				return data.weapons[runtime.FormIndex];
			}
			return data.weapons[0];
		}
	}

	private bool Ready
	{
		get
		{
			if ((bool)actor && actor.Alive)
			{
				CFNanoHeroProfile heroProfile = actor.HeroProfile;
				if (heroProfile != null && heroProfile.kind == CFNanoHeroKind.SubtletyHero && actor.Mode.Fighting && !PauseMenu.isPaused && Time.time >= actor.FrozenUntil && CFNanoBotControls.AttacksAllowed(actor) && !Busy && !runtime.ChangingForm)
				{
					if ((bool)hands)
					{
						if (!hands.Drawing && !hands.TransientBusy)
						{
							return !hands.TunerPreview;
						}
						return false;
					}
					return true;
				}
			}
			return false;
		}
	}

	private Vector3 Eye
	{
		get
		{
			if (!actor.IsPlayer)
			{
				return actor.Eye;
			}
			return actor.Player.GetComponent<WeaponController>().MainCamera.transform.position;
		}
	}

	private Vector3 Momentum
	{
		get
		{
			if (!actor.IsPlayer)
			{
				if (!actor.Agent || !actor.Agent.enabled)
				{
					return Vector3.zero;
				}
				return actor.Agent.velocity;
			}
			return actor.GetComponent<Rigidbody>().linearVelocity;
		}
	}

	public int AmmoFor(int form)
	{
		if (ammo != null)
		{
			return ammo[Mathf.Clamp(form, 0, 2)];
		}
		return 0;
	}

	public void Initialize(CFNanoActor a, CFNanoHeroRuntime r)
	{
		actor = a;
		runtime = r;
		hands = GetComponent<CFNanoHands>();
		data = CFSubtletyHeroData.Load();
		if (!data)
		{
			throw new InvalidOperationException("Missing original Subtlety Hero configuration");
		}
		ammo = data.capacities.ToArray();
		readyAt = (returnedAt = (nextThrow = 0f));
	}

	public bool CycleForm()
	{
		return SelectForm((runtime.FormIndex + 1) % 3);
	}

	public bool SelectForm(int form)
	{
		if (RevengeEquipped && !Busy)
		{
			RevengeEquipped = false;
			if ((bool)hands)
			{
				hands.ExternalPoseLocked = false;
				hands.SkipNextDraw = true;
				hands.SetRole();
			}
		}
		if (!Ready || form < 0 || form > 2)
		{
			return false;
		}
		if (form == runtime.FormIndex)
		{
			return true;
		}
		runtime.ApplySubtletyForm(form);
		actor.PlaySound(data.selectSounds[form], 0.7f);
		return true;
	}

	private CFSourceAnimation Clip(string name)
	{
		if (!hands || !hands.Native)
		{
			return null;
		}
		return hands.Native.motion.animations.FirstOrDefault((CFSourceAnimation a) => a.name == name);
	}

	private static float EventTime(CFSourceAnimation clip, string key, float fallback)
	{
		if (clip != null)
		{
			for (int i = 0; i < clip.events.Length; i++)
			{
				if (clip.events[i].IndexOf(key, StringComparison.OrdinalIgnoreCase) >= 0)
				{
					return (float)clip.times[i] * 0.001f;
				}
			}
		}
		return fallback;
	}

	public bool Throw(CFNanoActor target)
	{
		if (RevengeEquipped)
		{
			return BeginRevengeCharge(target);
		}
		if (!Ready || Time.time < nextThrow || Ammo <= 0)
		{
			return false;
		}
		Throwing = true;
		aim = target;
		CFSourceAnimation cFSourceAnimation = Clip("prefire");
		float num = ((runtime.FormIndex == 0) ? data.normalAnimRate : 1f);
		float num2 = ((float?)cFSourceAnimation?.times.LastOrDefault() * 0.001f) ?? 0.5f;
		float num3 = num2 / num;
		float release = EventTime(cFSourceAnimation, "ThrowingKnife", num2 * 0.5f) / num;
		nextThrow = Time.time + num3;
		hands?.PlayRated("prefire", num);
		actor.Visual?.PlayHeroClip("M-shoot-SubtletyHero-upper");
		StartCoroutine(ThrowRoutine(runtime.FormIndex, release, num3));
		return true;
	}

	private IEnumerator ThrowRoutine(int form, float release, float duration)
	{
		yield return new WaitForSeconds(release);
		if (Valid() && (!actor.IsPlayer || actor.Player.GetComponent<PlayerControl>().CameraControllable))
		{
			ammo[form]--;
			Vector3 eye = Eye;
			Vector3 direction = Direction(aim);
			CFSubtletyDagger.Launch(actor, data, form, eye, direction, Momentum, Weapon);
			actor.PlaySound((data.throwSounds.Length > form) ? data.throwSounds[form] : data.throwSound, 0.7f);
			WeaponParts(show: false);
			yield return new WaitForSeconds(Mathf.Max(0.01f, duration - release));
			WeaponParts(show: true);
			Throwing = false;
		}
	}

	private Vector3 Direction(CFNanoActor target)
	{
		if (!target)
		{
			if (!actor.IsPlayer)
			{
				return actor.transform.forward;
			}
			return actor.Player.GetComponent<WeaponController>().MainCamera.transform.forward;
		}
		return (target.AimPoint - Eye).normalized;
	}

	private bool Valid()
	{
		if ((bool)actor && actor.Alive)
		{
			CFNanoHeroProfile heroProfile = actor.HeroProfile;
			if (heroProfile != null && heroProfile.kind == CFNanoHeroKind.SubtletyHero)
			{
				return actor.Mode.Fighting;
			}
		}
		return false;
	}

	private void WeaponParts(bool show)
	{
		if (!hands || !hands.Native)
		{
			return;
		}
		SkinnedMeshRenderer[] componentsInChildren = hands.Native.GetComponentsInChildren<SkinnedMeshRenderer>();
		foreach (SkinnedMeshRenderer skinnedMeshRenderer in componentsInChildren)
		{
			CFAllMeshSource component = skinnedMeshRenderer.GetComponent<CFAllMeshSource>();
			if ((object)component != null && component.handRole == 0)
			{
				skinnedMeshRenderer.enabled = show;
			}
		}
	}

	public bool BeginRevenge(CFNanoActor target = null)
	{
		if ((bool)Boomerang)
		{
			return Boomerang.Recall();
		}
		if (RevengeEquipped)
		{
			return false;
		}
		if (!Ready || Cooldown > 0f)
		{
			return false;
		}
		RevengeEquipped = true;
		released = false;
		aim = target;
		if ((bool)hands)
		{
			hands.SetRole(actor.HeroProfile.skillHands);
			hands.ExternalPoseLocked = true;
			hands.PlayNamed("skill_2");
			hands.Native.loop = true;
		}
		return true;
	}

	public bool BeginRevengeCharge(CFNanoActor target = null)
	{
		if (!RevengeEquipped || !Ready)
		{
			return false;
		}
		Charging = true;
		released = false;
		aim = target;
		chargeAt = Time.time;
		if ((bool)hands)
		{
			hands.PlayNamed("skill_1");
		}
		actor.Visual?.PlayHeroClip("M-skill1-SubtletyHero");
		actor.PlaySound(data.revengeCharge, 0.7f);
		if (!actor.IsPlayer && (bool)actor.Visual)
		{
			worldCharge = CFBladeHeroFx.Play("3rd_n_subtlyhero_dart_revenge_idle", actor.Visual.transform, actor);
		}
		return true;
	}

	public void ReleaseRevenge()
	{
		if (Charging)
		{
			released = true;
		}
	}

	private void Update()
	{
		if (!Valid())
		{
			if (Busy)
			{
				ResetState();
			}
		}
		else
		{
			if (PauseMenu.isPaused)
			{
				return;
			}
			if (Busy && actor.IsPlayer && !actor.Player.GetComponent<PlayerControl>().CameraControllable)
			{
				ResetState();
				if ((bool)hands && !hands.TunerPreview)
				{
					hands.SkipNextDraw = true;
					hands.SetRole();
				}
				return;
			}
			if (RevengeEquipped && !Busy && (bool)hands && !hands.TunerPreview && hands.EquippedSource != actor.HeroProfile.skillHands)
			{
				hands.SetRole(actor.HeroProfile.skillHands);
				hands.ExternalPoseLocked = true;
				hands.PlayNamed("skill_2");
				hands.Native.loop = true;
			}
			if (!Charging)
			{
				return;
			}
			if ((bool)hands && hands.TunerPreview)
			{
				ResetState();
				return;
			}
			float chargeSeconds = ChargeSeconds;
			if ((bool)hands && chargeSeconds >= data.chargeMin && hands.Native.currentAnimation != "skill_2")
			{
				hands.PlayNamed("skill_2");
				hands.Native.loop = true;
				actor.Visual?.PlayHeroClip("M-skill2-SubtletyHero", loop: true);
				if ((bool)data.revengeLoop)
				{
					chargeSound = base.gameObject.AddComponent<AudioSource>();
					chargeSound.clip = data.revengeLoop;
					chargeSound.loop = true;
					chargeSound.volume = 0.6f;
					chargeSound.spatialBlend = ((!actor.IsPlayer) ? 1 : 0);
					chargeSound.maxDistance = 30f;
					chargeSound.Play();
				}
			}
			if (((released || (!actor.IsPlayer && chargeSeconds >= 1.5f)) && chargeSeconds >= data.chargeMin) || (!actor.IsPlayer && chargeSeconds >= data.chargeMax))
			{
				StartCoroutine(ReleaseRoutine(chargeSeconds));
			}
		}
	}

	private IEnumerator ReleaseRoutine(float seconds)
	{
		Charging = false;
		Releasing = true;
		RevengeEquipped = false;
		readyAt = Time.time + data.revengeCooldown;
		StopChargeSound();
		if ((bool)worldCharge)
		{
			worldCharge.gameObject.SetActive(value: false);
			UnityEngine.Object.Destroy(worldCharge.gameObject);
			worldCharge = null;
		}
		hands?.PlayNamed("skill_3");
		actor.Visual?.PlayHeroClip("M-skill3-SubtletyHero");
		CFSourceAnimation cFSourceAnimation = Clip("skill_3");
		float duration = ((float?)cFSourceAnimation?.times.LastOrDefault() * 0.001f) ?? 0.5f;
		float release = EventTime(cFSourceAnimation, "throw", duration * 0.5f);
		yield return new WaitForSeconds(release);
		if (Valid() && (!actor.IsPlayer || actor.Player.GetComponent<PlayerControl>().CameraControllable))
		{
			Boomerang = CFSubtletyBoomerang.Launch(actor, data, seconds, Eye, Direction(aim), Momentum, Weapon, delegate
			{
				returnedAt = Time.time + data.returnCooldown;
			});
			actor.PlaySound(data.revengeThrow, 0.8f);
			WeaponParts(show: false);
			yield return new WaitForSeconds(Mathf.Max(0.01f, duration - release));
			if ((bool)hands)
			{
				hands.ExternalPoseLocked = false;
				hands.SkipNextDraw = true;
				hands.SetRole();
			}
			actor.Visual?.ReleaseHeroClip();
			Releasing = false;
		}
	}

	private void StopChargeSound()
	{
		if ((bool)chargeSound)
		{
			chargeSound.Stop();
			UnityEngine.Object.Destroy(chargeSound);
		}
		chargeSound = null;
	}

	public void ResetState()
	{
		if (Busy && (bool)actor && (bool)actor.Visual)
		{
			actor.Visual.ReleaseHeroClip();
		}
		StopChargeSound();
		StopAllCoroutines();
		if ((bool)worldCharge)
		{
			worldCharge.gameObject.SetActive(value: false);
			UnityEngine.Object.Destroy(worldCharge.gameObject);
		}
		worldCharge = null;
		if ((bool)Boomerang)
		{
			Boomerang.gameObject.SetActive(value: false);
			UnityEngine.Object.Destroy(Boomerang.gameObject);
		}
		Boomerang = null;
		bool flag = (Throwing = false);
		bool flag3 = (Releasing = flag);
		bool revengeEquipped = (Charging = flag3);
		RevengeEquipped = revengeEquipped;
		if ((bool)hands)
		{
			hands.ExternalPoseLocked = false;
		}
		WeaponParts(show: true);
	}

	private void OnDisable()
	{
		ResetState();
	}
}
