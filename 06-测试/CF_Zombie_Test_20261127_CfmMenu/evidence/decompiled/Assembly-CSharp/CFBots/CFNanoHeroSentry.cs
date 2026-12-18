using System.Linq;
using UnityEngine;
using cowsins;

namespace CFBots;

public class CFNanoHeroSentry : MonoBehaviour
{
	public CFNanoActor owner;

	private float end;

	private float next;

	private Transform barrel;

	private GameObject visual;

	private void Start()
	{
		end = Time.time + 18f;
		_ = owner.Mode.assets;
		GameObject gameObject = owner.HeroProfile?.sentry;
		if ((bool)gameObject)
		{
			visual = Object.Instantiate(gameObject, base.transform);
			visual.transform.localPosition = Vector3.zero;
			barrel = visual.transform.Find("Head");
		}
	}

	private void Update()
	{
		if (!owner || !owner.Alive || !owner.Mode.Fighting || Time.time > end)
		{
			Object.Destroy(base.gameObject);
		}
		else
		{
			if (PauseMenu.isPaused || Time.time < next || !CFNanoBotControls.AttacksAllowed(owner))
			{
				return;
			}
			next = Time.time + CFNanoOriginalRules.TurretInterval(owner);
			CFNanoActor cFNanoActor = (from a in owner.Mode.Actors
				where (bool)a && a.Alive && a.Zombie && Vector3.Distance(a.AimPoint, base.transform.position) < CFNanoOriginalRules.TurretRange(owner) && !Physics.Linecast(base.transform.position + Vector3.up, targetPoint(a), CFNanoBrain.WorldMask, QueryTriggerInteraction.Ignore)
				orderby Vector3.Distance(a.transform.position, base.transform.position)
				select a).FirstOrDefault();
			if ((bool)cFNanoActor)
			{
				if ((bool)barrel)
				{
					barrel.rotation = Quaternion.LookRotation(cFNanoActor.AimPoint - barrel.position);
				}
				cFNanoActor.Hurt(CFNanoOriginalRules.TurretDamage(owner), owner, knife: false, head: false, owner.Mode.assets.gatling);
				owner.PlaySound(owner.Mode.assets.gatling.weaponObject.GetComponentInChildren<CFWeaponSoundPlayer>()?.soundSet?.Find("Fire"), 0.3f);
			}
		}
	}

	private Vector3 targetPoint(CFNanoActor a)
	{
		return a.AimPoint;
	}
}
