using UnityEngine;

namespace CFBots;

public sealed class CFMysticThrownGrenade : MonoBehaviour
{
	public float fuse = 3f;

	public float radius = 6f;

	public float damage = 1000f;

	private float detonateAt;

	private GameObject visual;

	private SphereCollider shell;

	private PhysicsMaterial bounce;

	private AudioClip impactSound;

	public CFNanoActor Owner { get; private set; }

	public Rigidbody Body { get; private set; }

	public bool Exploded { get; private set; }

	public int FrozenCount { get; private set; }

	public static CFMysticThrownGrenade Throw(CFNanoActor owner, Vector3 eye, Vector3 direction)
	{
		GameObject gameObject = new GameObject("Mystic thrown freeze grenade");
		gameObject.transform.SetParent(owner.Mode.transform, worldPositionStays: false);
		gameObject.transform.SetPositionAndRotation(eye + direction * 0.55f, Quaternion.LookRotation(direction));
		CFMysticThrownGrenade cFMysticThrownGrenade = gameObject.AddComponent<CFMysticThrownGrenade>();
		cFMysticThrownGrenade.Owner = owner;
		CFHeroGrenadeTrail.Add(gameObject, cold: true);
		cFMysticThrownGrenade.impactSound = owner.HeroProfile.impactSound;
		cFMysticThrownGrenade.detonateAt = Time.time + cFMysticThrownGrenade.fuse;
		cFMysticThrownGrenade.shell = gameObject.AddComponent<SphereCollider>();
		cFMysticThrownGrenade.shell.radius = 0.13f;
		cFMysticThrownGrenade.bounce = new PhysicsMaterial("Mystic grenade bounce")
		{
			bounciness = 0.35f,
			dynamicFriction = 0.45f,
			staticFriction = 0.45f
		};
		cFMysticThrownGrenade.shell.sharedMaterial = cFMysticThrownGrenade.bounce;
		cFMysticThrownGrenade.Body = gameObject.AddComponent<Rigidbody>();
		cFMysticThrownGrenade.Body.mass = 0.4f;
		cFMysticThrownGrenade.Body.useGravity = true;
		cFMysticThrownGrenade.Body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
		cFMysticThrownGrenade.Body.interpolation = RigidbodyInterpolation.Interpolate;
		GameObject gameObject2 = (owner.HeroProfile.projectileModel ? owner.HeroProfile.projectileModel : owner.HeroProfile.skillHeld);
		if ((bool)gameObject2)
		{
			cFMysticThrownGrenade.visual = Object.Instantiate(gameObject2, gameObject.transform, worldPositionStays: false);
			Renderer[] componentsInChildren = cFMysticThrownGrenade.visual.GetComponentsInChildren<Renderer>();
			if (componentsInChildren.Length != 0)
			{
				Bounds bounds = componentsInChildren[0].bounds;
				Renderer[] array = componentsInChildren;
				foreach (Renderer renderer in array)
				{
					bounds.Encapsulate(renderer.bounds);
				}
				float num = 0.36f / Mathf.Max(0.001f, bounds.size.x, bounds.size.y, bounds.size.z);
				Vector3 vector = gameObject.transform.InverseTransformPoint(bounds.center);
				cFMysticThrownGrenade.visual.transform.localScale *= num;
				cFMysticThrownGrenade.visual.transform.localPosition = -vector * num;
			}
		}
		Collider[] componentsInChildren2 = owner.GetComponentsInChildren<Collider>();
		foreach (Collider collider in componentsInChildren2)
		{
			Physics.IgnoreCollision(cFMysticThrownGrenade.shell, collider);
		}
		CFNanoHitbox[] array2 = Object.FindObjectsByType<CFNanoHitbox>();
		foreach (CFNanoHitbox cFNanoHitbox in array2)
		{
			if (cFNanoHitbox.actor == owner)
			{
				Physics.IgnoreCollision(cFMysticThrownGrenade.shell, cFNanoHitbox.GetComponent<Collider>());
			}
		}
		cFMysticThrownGrenade.Body.linearVelocity = direction.normalized * 12f + Vector3.up * 3f;
		cFMysticThrownGrenade.Body.angularVelocity = new Vector3(5f, 8f, 3f);
		return cFMysticThrownGrenade;
	}

	private void Update()
	{
		if (!Owner || !Owner.Mode || !Owner.Mode.Fighting)
		{
			Object.Destroy(base.gameObject);
		}
		else if (Time.time >= detonateAt)
		{
			Detonate();
		}
	}

	private void OnCollisionEnter(Collision collision)
	{
		CFNanoActor cFNanoActor = collision.collider.GetComponent<CFNanoHitbox>()?.actor ?? collision.collider.GetComponentInParent<CFNanoActor>();
		if ((bool)cFNanoActor && cFNanoActor != Owner && cFNanoActor.Alive && cFNanoActor.Zombie)
		{
			Detonate();
		}
	}

	public void Detonate()
	{
		if (Exploded || !Owner || !Owner.Mode)
		{
			return;
		}
		Exploded = true;
		shell.enabled = false;
		Body.isKinematic = true;
		CFMysticColdBurst.Play(Owner, base.transform.position);
		if ((bool)visual)
		{
			visual.SetActive(value: false);
		}
		if ((bool)impactSound)
		{
			AudioSource.PlayClipAtPoint(impactSound, base.transform.position, 0.8f);
		}
		if (CFNanoBotControls.AttacksAllowed(Owner))
		{
			CFNanoActor[] array = Owner.Mode.Actors.ToArray();
			foreach (CFNanoActor cFNanoActor in array)
			{
				if (!cFNanoActor || !cFNanoActor.Alive || !cFNanoActor.Zombie || cFNanoActor == Owner || !CFNanoBotControls.DamageAllowed(cFNanoActor, Owner))
				{
					continue;
				}
				Vector3 aimPoint = cFNanoActor.AimPoint;
				if (!(Vector3.Distance(base.transform.position, aimPoint) > radius) && !Physics.Linecast(base.transform.position, aimPoint, CFNanoBrain.WorldMask, QueryTriggerInteraction.Ignore))
				{
					cFNanoActor.Hurt(damage, Owner, knife: false, head: false, Owner.CurrentWeapon);
					if (cFNanoActor.Alive)
					{
						CFMysticIcePrison.Apply(cFNanoActor, CFNanoOriginalRules.FreezeDuration(Owner));
						FrozenCount++;
					}
				}
			}
		}
		Object.Destroy(base.gameObject, 0.1f);
	}

	private void OnDestroy()
	{
		if ((bool)bounce)
		{
			Object.Destroy(bounce);
		}
	}
}
