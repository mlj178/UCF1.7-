using System.Collections;
using System.Linq;
using UnityEngine;
using cowsins;

namespace CFBots;

public sealed class CFTopMasterGrenadeSkills : MonoBehaviour
{
	private CFNanoActor actor;

	private CFNanoHands hands;

	private float readyAt;

	private int serial;

	public bool Held { get; private set; }

	public bool Busy { get; private set; }

	public float Cooldown => Mathf.Max(0f, readyAt - Time.time);

	private bool Valid
	{
		get
		{
			if ((bool)actor && actor.Alive)
			{
				CFNanoHeroProfile heroProfile = actor.HeroProfile;
				if (heroProfile != null && heroProfile.kind == CFNanoHeroKind.TopMasterHero)
				{
					return actor.Mode.Fighting;
				}
			}
			return false;
		}
	}

	public void Initialize(CFNanoActor a)
	{
		actor = a;
		hands = GetComponent<CFNanoHands>();
	}

	public bool Equip()
	{
		if (!Valid || Busy || PauseMenu.isPaused || Cooldown > 0f || actor.HeroRuntime.ChangingForm)
		{
			return false;
		}
		if (Held)
		{
			PutAway();
			return true;
		}
		Held = true;
		hands?.SetRole(actor.HeroProfile.utilityHands);
		return true;
	}

	public bool Throw(CFNanoActor target = null)
	{
		if (!Valid || !Held || Busy || PauseMenu.isPaused || Cooldown > 0f || !CFNanoBotControls.AttacksAllowed(actor) || ((bool)hands && (hands.Drawing || hands.TunerPreview)))
		{
			return false;
		}
		Busy = true;
		if ((bool)hands)
		{
			hands.ExternalPoseLocked = true;
			hands.PlayNamed("prefire");
		}
		StartCoroutine(Release(++serial, target));
		return true;
	}

	private IEnumerator Release(int token, CFNanoActor target)
	{
		yield return new WaitForSeconds(Duration("prefire"));
		if (!Valid || token != serial)
		{
			yield break;
		}
		hands?.PlayNamed("fire");
		yield return new WaitForSeconds(0.12f);
		if (!Valid || token != serial)
		{
			yield break;
		}
		readyAt = Time.time + 15f;
		Camera camera = (actor.IsPlayer ? actor.Player.GetComponent<WeaponController>().MainCamera : null);
		Vector3 vector = (camera ? camera.transform.position : actor.Eye);
		Vector3 dir = (target ? (target.AimPoint - vector).normalized : (camera ? camera.transform.forward : actor.transform.forward));
		CFTopGravityGrenade.Throw(actor, vector, dir);
		actor.Visual?.PlayHeroClip("M-shoot-grenade-upper");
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
		yield return new WaitForSeconds(Mathf.Max(0.01f, Duration("fire") - 0.12f));
		if (Valid && token == serial)
		{
			Busy = false;
			PutAway();
		}
		float Duration(string clip)
		{
			return ((float?)actor.HeroProfile.utilityHands.GetComponent<CFNativeWeaponPlayer>().motion.animations.FirstOrDefault((CFSourceAnimation a) => a.name == clip)?.times.LastOrDefault() * 0.001f) ?? 0.3f;
		}
	}

	public void PutAway()
	{
		if (!Busy)
		{
			Held = false;
			if ((bool)hands)
			{
				hands.ExternalPoseLocked = false;
				hands.SkipNextDraw = true;
				hands.SetRole();
			}
		}
	}

	private void Update()
	{
		if ((Held || Busy) && !Valid)
		{
			ResetState();
		}
	}

	public void ResetState()
	{
		serial++;
		StopAllCoroutines();
		bool held = (Busy = false);
		Held = held;
		readyAt = 0f;
		if ((bool)hands)
		{
			hands.ExternalPoseLocked = false;
		}
	}

	private void OnDisable()
	{
		ResetState();
	}
}
