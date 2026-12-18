using System.Linq;
using UnityEngine;
using cowsins;

namespace CFBots;

public sealed class CFMechanicSentryRocket : MonoBehaviour
{
	private CFNanoActor owner;

	private CFNanoActor target;

	private float born;

	public static CFMechanicSentryRocket Launch(CFNanoActor owner, CFNanoActor target, Vector3 position, Vector3 forward)
	{
		GameObject gameObject = new GameObject("CF purple sentry cannon rocket");
		gameObject.transform.SetParent(owner.Mode.transform, worldPositionStays: false);
		gameObject.transform.SetPositionAndRotation(position + forward * 0.15f, Quaternion.LookRotation(forward));
		CFMechanicSentryRocket cFMechanicSentryRocket = gameObject.AddComponent<CFMechanicSentryRocket>();
		cFMechanicSentryRocket.owner = owner;
		cFMechanicSentryRocket.target = target;
		cFMechanicSentryRocket.born = Time.time;
		CFSubtletyDagger.FitModel(owner.Mode.assets.grenadeRound, gameObject.transform, 0.18f);
		Collider[] componentsInChildren = gameObject.GetComponentsInChildren<Collider>();
		for (int i = 0; i < componentsInChildren.Length; i++)
		{
			componentsInChildren[i].enabled = false;
		}
		CFHeroGrenadeTrail.Add(gameObject);
		GameObject gameObject2 = new GameObject("CF sentry cannon muzzle");
		gameObject2.transform.SetParent(owner.Mode.transform, worldPositionStays: false);
		gameObject2.transform.SetPositionAndRotation(position, Quaternion.LookRotation(forward));
		CFSubtletyDagger.SourceFx("3rd_n_mechanic_hero_sentrygun_rpg_muz", gameObject2.transform);
		Object.Destroy(gameObject2, 0.8f);
		return cFMechanicSentryRocket;
	}

	private void Update()
	{
		if (!owner || !owner.Alive || !owner.Mode.Fighting)
		{
			Object.Destroy(base.gameObject);
		}
		else
		{
			if (PauseMenu.isPaused)
			{
				return;
			}
			Vector3 vector = (((bool)target && target.Alive) ? target.AimPoint : (base.transform.position + base.transform.forward * 20f)) - base.transform.position;
			Vector3 vector2 = vector.normalized * Mathf.Min(vector.magnitude, 22f * Time.deltaTime);
			foreach (RaycastHit item in from h in Physics.SphereCastAll(base.transform.position, 0.06f, vector2.normalized, vector2.magnitude, -1, QueryTriggerInteraction.Ignore)
				orderby h.distance
				select h)
			{
				CFNanoActor cFNanoActor = item.collider.GetComponent<CFNanoHitbox>()?.actor;
				if (!(cFNanoActor == owner) && (!cFNanoActor || cFNanoActor.Zombie) && !item.collider.GetComponentInParent<CFMechanicTurret>() && ((bool)cFNanoActor || ((1 << item.collider.gameObject.layer) & CFNanoBrain.WorldMask) != 0))
				{
					base.transform.position = item.point;
					Explode();
					return;
				}
			}
			base.transform.position += vector2;
			if (vector.magnitude < 0.25f || Time.time - born > 4f)
			{
				Explode();
			}
		}
	}

	private void Explode()
	{
		GameObject gameObject = new GameObject("CF purple sentry rocket explosion");
		gameObject.transform.SetParent(owner.Mode.transform, worldPositionStays: false);
		gameObject.transform.position = base.transform.position;
		CFSubtletyDagger.SourceFx("3rd_n_mechanic_hero_turret_explode_01", gameObject.transform);
		Object.Destroy(gameObject, 3f);
		foreach (CFNanoActor item in owner.Mode.Actors.Where((CFNanoActor a) => (bool)a && a.Alive && a.Zombie && Vector3.Distance(a.AimPoint, base.transform.position) < 4f && !Physics.Linecast(base.transform.position, a.AimPoint, CFNanoBrain.WorldMask, QueryTriggerInteraction.Ignore)))
		{
			item.Hurt(1000f, owner, knife: false, head: false, owner.CurrentWeapon);
		}
		GetComponent<CFHeroGrenadeTrail>()?.Finish();
		Object.Destroy(base.gameObject);
	}
}
