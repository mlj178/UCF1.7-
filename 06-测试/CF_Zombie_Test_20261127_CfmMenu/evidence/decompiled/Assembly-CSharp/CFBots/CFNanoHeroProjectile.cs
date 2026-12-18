using System.Linq;
using UnityEngine;
using cowsins;

namespace CFBots;

public class CFNanoHeroProjectile : MonoBehaviour
{
	public string impactFx;

	public CFNanoActor owner;

	public Vector3 velocity;

	public float damage;

	public float radius;

	public bool field;

	public int element;

	private float born;

	private float fieldUntil = -1f;

	private float nextTick;

	private void Start()
	{
		born = Time.time;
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
			if (fieldUntil > 0f)
			{
				if (Time.time >= fieldUntil)
				{
					Object.Destroy(base.gameObject);
				}
				else if (Time.time >= nextTick)
				{
					nextTick = Time.time + 0.5f;
					Damage(500f, slow: true);
				}
				return;
			}
			float maxDistance = velocity.magnitude * Time.deltaTime;
			foreach (RaycastHit item in from h in Physics.RaycastAll(base.transform.position, velocity.normalized, maxDistance, -1, QueryTriggerInteraction.Ignore)
				orderby h.distance
				select h)
			{
				if (!item.collider.transform.IsChildOf(owner.transform))
				{
					CFNanoHitbox component = item.collider.GetComponent<CFNanoHitbox>();
					if ((!component || (component.actor.Zombie && !(component.actor == owner))) && ((bool)component || ((1 << item.collider.gameObject.layer) & CFNanoBrain.WorldMask) != 0))
					{
						base.transform.position = item.point;
						Explode();
						return;
					}
				}
			}
			base.transform.position += velocity * Time.deltaTime;
			if (Time.time - born > 3f)
			{
				Explode();
			}
		}
	}

	private void Explode()
	{
		GetComponent<CFSaviorProjectileTrail>()?.Finish();
		CFNanoHeroProfile heroProfile = owner.HeroProfile;
		if (heroProfile != null && heroProfile.kind == CFNanoHeroKind.Savior)
		{
			CFThrownDevice.PlaySoundAt(owner.HeroProfile.impactSound, base.transform.position);
		}
		else
		{
			owner.PlaySound(owner.HeroProfile?.impactSound, 0.6f);
		}
		Damage(damage, field);
		CFHeroFxTimeline cFHeroFxTimeline = (string.IsNullOrEmpty(impactFx) ? null : CFHeroFxLibrary.Load()?.Find(impactFx));
		if (cFHeroFxTimeline != null)
		{
			GameObject gameObject = new GameObject("CF source Hero impact");
			gameObject.transform.SetParent(owner.Mode.transform, worldPositionStays: false);
			gameObject.transform.position = base.transform.position;
			CFHeroFxPlayback.Play(cFHeroFxTimeline, gameObject.transform);
			Object.Destroy(gameObject, cFHeroFxTimeline.duration + 2f);
		}
		else if ((bool)owner.Mode.Native?.fireballImpact)
		{
			CFNanoFX.NativeBurst(owner.Mode, owner.Mode.Native.fireballImpact, base.transform.position, 1.5f);
		}
		if (field)
		{
			float time = Time.time;
			CFNanoHeroProfile heroProfile2 = owner.HeroProfile;
			fieldUntil = time + (float)((heroProfile2 != null && heroProfile2.kind == CFNanoHeroKind.TopMasterHero) ? 3 : 5);
			velocity = Vector3.zero;
			nextTick = Time.time + 0.5f;
		}
		else
		{
			Object.Destroy(base.gameObject);
		}
	}

	private void Damage(float amount, bool slow)
	{
		if (!CFNanoBotControls.AttacksAllowed(owner))
		{
			return;
		}
		foreach (CFNanoActor item in owner.Mode.Actors.Where((CFNanoActor a) => (bool)a && a.Alive && a.Zombie && Vector3.Distance(a.AimPoint, base.transform.position) < radius && !Physics.Linecast(base.transform.position, a.AimPoint, CFNanoBrain.WorldMask, QueryTriggerInteraction.Ignore)))
		{
			item.Hurt(amount, owner, knife: false, head: false, owner.CurrentWeapon);
			if (slow)
			{
				item.SlowUntil = Time.time + 2f;
			}
			if (element == 1)
			{
				item.FrozenUntil = Time.time + CFNanoOriginalRules.FreezeDuration(owner);
			}
			if (element == 2)
			{
				item.SlowUntil = Time.time + 1f;
				Vector3 vector = Vector3.ProjectOnPlane(base.transform.position - item.transform.position, Vector3.up);
				if ((bool)item.Agent && item.Agent.isOnNavMesh && vector.magnitude > 0.5f && CFNanoBotControls.MovementAllowed(item))
				{
					item.Agent.Move(vector.normalized * Mathf.Min(0.5f, vector.magnitude));
				}
			}
		}
	}
}
