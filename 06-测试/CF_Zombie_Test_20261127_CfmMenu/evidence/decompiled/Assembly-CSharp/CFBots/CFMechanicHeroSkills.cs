using System.Collections;
using System.Linq;
using UnityEngine;
using cowsins;

namespace CFBots;

public sealed class CFMechanicHeroSkills : MonoBehaviour
{
	private CFNanoActor actor;

	private CFNanoHands hands;

	private float requestAt = -100f;

	private float windupAt;

	private float arcaneReady;

	private bool spinning;

	public float heatSeconds = 6f;

	public float coolSeconds = 3f;

	public bool Busy { get; private set; }

	public float Heat { get; private set; }

	public bool Overheated { get; private set; }

	public float ArcaneCooldown => Mathf.Max(0f, arcaneReady - Time.time);

	public CFMechanicTurret Turret { get; private set; }

	private bool Ready
	{
		get
		{
			if ((bool)actor && actor.Alive)
			{
				CFNanoHeroProfile heroProfile = actor.HeroProfile;
				if (heroProfile == null || heroProfile.kind != CFNanoHeroKind.MechanicHero)
				{
					CFNanoHeroProfile heroProfile2 = actor.HeroProfile;
					if (heroProfile2 == null || heroProfile2.kind != CFNanoHeroKind.MechanicWomanHero)
					{
						goto IL_00d4;
					}
				}
				if (actor.Mode.Fighting && !PauseMenu.isPaused && !Busy && Time.time >= actor.FrozenUntil && CFNanoBotControls.AttacksAllowed(actor))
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
			goto IL_00d4;
			IL_00d4:
			return false;
		}
	}

	public void Initialize(CFNanoActor value)
	{
		actor = value;
		hands = GetComponent<CFNanoHands>();
	}

	public bool PrepareFire()
	{
		if (!Ready || Overheated)
		{
			return false;
		}
		requestAt = Time.time;
		if (!spinning)
		{
			spinning = true;
			float num = ClipDuration("prefire", 1f);
			windupAt = Time.time + num;
			if ((bool)hands)
			{
				hands.ExternalPoseLocked = true;
				hands.PlayNamed("prefire");
			}
		}
		return Time.time >= windupAt;
	}

	private float ClipDuration(string name, float fallback)
	{
		if (!hands || !hands.Native)
		{
			return fallback;
		}
		return ((float?)hands.Native.motion.animations.FirstOrDefault((CFSourceAnimation a) => a.name == name)?.times.LastOrDefault() * 0.001f) ?? fallback;
	}

	public void Shot()
	{
		Heat = Mathf.Clamp01(Heat + actor.HeroProfile.fireInterval / Mathf.Max(0.1f, heatSeconds));
		if ((bool)hands && (bool)hands.Native && hands.Native.currentAnimation != "fire")
		{
			hands.PlayNamed("fire");
			hands.Native.loop = true;
			hands.Native.speed = 2f;
		}
		if ((bool)hands && (bool)hands.Native)
		{
			CFHeroWeaponEffects component = hands.Native.GetComponent<CFHeroWeaponEffects>();
			if (!component || !component.Shot())
			{
				CFMuzzleFlash[] componentsInChildren = hands.Native.GetComponentsInChildren<CFMuzzleFlash>();
				for (int i = 0; i < componentsInChildren.Length; i++)
				{
					componentsInChildren[i].EmitHeroShot();
				}
			}
		}
		if (Heat >= 1f)
		{
			Overheated = true;
			StopFire();
		}
	}

	public void StopFire()
	{
		if (spinning)
		{
			spinning = false;
			if ((bool)hands)
			{
				hands.PlayNamed("postfire");
				hands.ExternalPoseLocked = false;
			}
		}
	}

	private void Update()
	{
		if (!actor)
		{
			return;
		}
		CFNanoHeroProfile heroProfile = actor.HeroProfile;
		if (heroProfile == null || heroProfile.kind != CFNanoHeroKind.MechanicHero)
		{
			CFNanoHeroProfile heroProfile2 = actor.HeroProfile;
			if (heroProfile2 == null || heroProfile2.kind != CFNanoHeroKind.MechanicWomanHero)
			{
				return;
			}
		}
		if (!PauseMenu.isPaused)
		{
			if (spinning && (Time.time - requestAt > (actor.IsPlayer ? 0.18f : 0.6f) || !actor.Alive || actor.HeroRuntime.FormIndex == 0 || Busy))
			{
				StopFire();
			}
			if (!spinning)
			{
				Heat = Mathf.Max(0f, Heat - Time.deltaTime / Mathf.Max(0.1f, coolSeconds));
			}
			if (Overheated && Heat <= 0.01f)
			{
				Overheated = false;
			}
		}
	}

	public bool UseSentry()
	{
		if (!Ready || Time.time < actor.SkillReadyAt)
		{
			return false;
		}
		Vector3 normalized = Vector3.ProjectOnPlane(actor.IsPlayer ? actor.Player.GetComponent<WeaponController>().MainCamera.transform.forward : actor.transform.forward, Vector3.up).normalized;
		Vector3 vector = actor.transform.position + normalized * 1.8f;
		if (!Physics.Raycast(vector + Vector3.up * 3f, Vector3.down, out var hitInfo, 6f, CFNanoBrain.WorldMask, QueryTriggerInteraction.Ignore))
		{
			return false;
		}
		vector = hitInfo.point;
		if (Vector3.Angle(hitInfo.normal, Vector3.up) > 40f || Physics.CheckCapsule(vector + Vector3.up * 0.35f, vector + Vector3.up * 1.1f, 0.3f, CFNanoBrain.WorldMask, QueryTriggerInteraction.Ignore))
		{
			return false;
		}
		StopFire();
		Busy = true;
		actor.SkillReadyAt = Time.time + (float)((actor.HeroProfile.kind == CFNanoHeroKind.MechanicHero) ? 15 : 20);
		float num = 0.4f;
		if ((bool)hands)
		{
			if (actor.HeroProfile.kind == CFNanoHeroKind.MechanicWomanHero)
			{
				num = hands.TransientFire(actor.HeroProfile.skillHands);
			}
			else
			{
				hands.Transient(actor.HeroProfile.skillHands, num, "changemode");
			}
		}
		actor.Visual?.PlayHeroClip("M-changemode-MechanicHero");
		StartCoroutine(Deploy(vector, normalized, num));
		return true;
	}

	private IEnumerator Deploy(Vector3 spot, Vector3 forward, float delay)
	{
		yield return new WaitForSeconds(delay);
		if ((bool)actor && actor.Alive)
		{
			if ((bool)Turret)
			{
				Turret.Retire(explode: false);
			}
			GameObject gameObject = new GameObject("CF Mechanic sentry");
			gameObject.transform.SetParent(actor.Mode.transform, worldPositionStays: false);
			gameObject.transform.SetPositionAndRotation(spot, Quaternion.LookRotation(forward));
			Turret = gameObject.AddComponent<CFMechanicTurret>();
			Turret.Initialize(actor);
			while ((bool)hands && hands.TransientBusy)
			{
				yield return null;
			}
			Busy = false;
		}
	}

	public bool UseArcane(CFNanoActor target = null)
	{
		if (!Ready || Time.time < arcaneReady)
		{
			return false;
		}
		StopFire();
		Busy = true;
		arcaneReady = Time.time + (float)((actor.HeroProfile.kind == CFNanoHeroKind.MechanicHero) ? 8 : 10);
		float delay = (hands ? hands.TransientFire(actor.HeroProfile.utilityHands) : 0.6f);
		actor.Visual?.PlayHeroClip("M-shoot-grenade-upper");
		StartCoroutine(Arcane(target, delay));
		return true;
	}

	private IEnumerator Arcane(CFNanoActor target, float delay)
	{
		yield return new WaitForSeconds(delay);
		if (!actor || !actor.Alive)
		{
			yield break;
		}
		Vector3 eye = actor.Eye;
		Vector3 dir = (target ? (target.AimPoint - eye).normalized : (actor.IsPlayer ? actor.Player.GetComponent<WeaponController>().MainCamera.transform.forward : actor.transform.forward));
		CFMechanicArcane.Throw(actor, eye, dir);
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
		while ((bool)hands && hands.TransientBusy)
		{
			yield return null;
		}
		Busy = false;
	}

	public void ResetState()
	{
		StopAllCoroutines();
		Busy = false;
		spinning = false;
		Heat = 0f;
		Overheated = false;
		arcaneReady = 0f;
		if ((bool)hands)
		{
			hands.ExternalPoseLocked = false;
		}
		if ((bool)Turret)
		{
			Turret.Retire(explode: false);
		}
		Turret = null;
	}

	private void OnDisable()
	{
		ResetState();
	}
}
