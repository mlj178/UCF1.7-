using System;
using System.Linq;
using UnityEngine;

namespace CFBots;

public sealed class CFTopGravityGrenade : MonoBehaviour
{
	private float explodeAt;

	private Rigidbody body;

	private SphereCollider shell;

	public CFNanoActor Owner { get; private set; }

	public bool Exploded { get; private set; }

	public static CFTopGravityGrenade Throw(CFNanoActor owner, Vector3 eye, Vector3 dir)
	{
		GameObject gameObject = new GameObject("CF Top Master physical gravity grenade");
		gameObject.transform.SetParent(owner.Mode.transform, worldPositionStays: false);
		gameObject.transform.SetPositionAndRotation(eye + dir * 0.55f, Quaternion.LookRotation(dir));
		CFTopGravityGrenade cFTopGravityGrenade = gameObject.AddComponent<CFTopGravityGrenade>();
		cFTopGravityGrenade.Owner = owner;
		cFTopGravityGrenade.explodeAt = Time.time + 1.8f;
		CFSubtletyDagger.FitModel(owner.HeroProfile.projectileModel, gameObject.transform, 0.24f);
		CFHeroGrenadeTrail.Add(gameObject);
		cFTopGravityGrenade.shell = gameObject.AddComponent<SphereCollider>();
		cFTopGravityGrenade.shell.radius = 0.1f;
		cFTopGravityGrenade.body = gameObject.AddComponent<Rigidbody>();
		cFTopGravityGrenade.body.mass = 0.4f;
		cFTopGravityGrenade.body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
		cFTopGravityGrenade.body.interpolation = RigidbodyInterpolation.Interpolate;
		Collider[] componentsInChildren = owner.GetComponentsInChildren<Collider>();
		foreach (Collider collider in componentsInChildren)
		{
			Physics.IgnoreCollision(cFTopGravityGrenade.shell, collider);
		}
		CFNanoHitbox[] array = UnityEngine.Object.FindObjectsByType<CFNanoHitbox>();
		foreach (CFNanoHitbox cFNanoHitbox in array)
		{
			if (cFNanoHitbox.actor == owner)
			{
				Physics.IgnoreCollision(cFTopGravityGrenade.shell, cFNanoHitbox.GetComponent<Collider>());
			}
		}
		cFTopGravityGrenade.body.linearVelocity = dir * 13f + Vector3.up * 3f;
		cFTopGravityGrenade.body.angularVelocity = new Vector3(2f, 7f, 1f);
		return cFTopGravityGrenade;
	}

	private void Update()
	{
		if (!Owner || !Owner.Mode.Fighting)
		{
			UnityEngine.Object.Destroy(base.gameObject);
		}
		else if (Time.time >= explodeAt)
		{
			Detonate();
		}
	}

	private void OnCollisionEnter(Collision c)
	{
		CFNanoActor cFNanoActor = c.collider.GetComponent<CFNanoHitbox>()?.actor;
		if ((bool)cFNanoActor && cFNanoActor.Zombie && cFNanoActor.Alive)
		{
			Detonate();
		}
	}

	public void Detonate()
	{
		if (Exploded || !Owner)
		{
			return;
		}
		Exploded = true;
		GameObject gameObject = new GameObject("CF Top Master dedicated gravity blast");
		gameObject.transform.SetParent(Owner.Mode.transform, worldPositionStays: false);
		gameObject.transform.position = base.transform.position;
		CFHeroFxTimeline cFHeroFxTimeline = CFHeroFxLibrary.Load()?.Find("zforce_grenade_fx_grey_gravity");
		if (cFHeroFxTimeline != null)
		{
			CFHeroFxKey[] keys = cFHeroFxTimeline.keys.Where((CFHeroFxKey k) => k.kind != "CamJitter" && (!k.model || k.model.name.IndexOf("shield", StringComparison.OrdinalIgnoreCase) < 0) && (!k.model || k.model.name != "D_plane")).Select(delegate(CFHeroFxKey k)
			{
				CFHeroFxKey cFHeroFxKey = k.PresentationCopy();
				cFHeroFxKey.attach = "";
				cFHeroFxKey.positionMode = 2;
				cFHeroFxKey.follow = true;
				return cFHeroFxKey;
			}).ToArray();
			CFHeroFxPlayback.Play(new CFHeroFxTimeline
			{
				name = "Top Master gravity detonation",
				source = cFHeroFxTimeline.source,
				duration = cFHeroFxTimeline.duration,
				presentationAdapted = true,
				keys = keys
			}, gameObject.transform);
		}
		gameObject.AddComponent<CFTopGravityField>().Initialize(Owner);
		UnityEngine.Object.Destroy(gameObject, 5f);
		GetComponent<CFHeroGrenadeTrail>()?.Finish();
		UnityEngine.Object.Destroy(base.gameObject);
	}
}
