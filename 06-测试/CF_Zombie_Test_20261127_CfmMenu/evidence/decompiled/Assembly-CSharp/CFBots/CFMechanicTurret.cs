using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using cowsins;

namespace CFBots;

[DefaultExecutionOrder(1800)]
public sealed class CFMechanicTurret : MonoBehaviour
{
	public float Lifetime = 18f;

	private CFNanoActor rocketTarget;

	private float lockAt;

	private float nextRocket;

	private float expires;

	private float next;

	private float lastShot = -100f;

	private float spin;

	private Transform head;

	private GameObject model;

	private Transform[] barrelBones = Array.Empty<Transform>();

	private Transform[] muzzles = Array.Empty<Transform>();

	private Quaternion[] barrelRest = Array.Empty<Quaternion>();

	public float VisualHeight = 1.5f;

	private static readonly HashSet<CFMechanicTurret> live = new HashSet<CFMechanicTurret>();

	public CFNanoActor Owner { get; private set; }

	public int HitsLeft { get; private set; } = 3;

	public int Shots { get; private set; }

	public bool Retired { get; private set; }

	public float Health { get; private set; } = 2000f;

	public int RocketShots { get; private set; }

	public Transform[] MuzzleSockets => muzzles;

	public float BarrelSpinAngle => spin;

	public void Initialize(CFNanoActor owner)
	{
		Owner = owner;
		if (owner.HeroProfile.kind == CFNanoHeroKind.MechanicHero)
		{
			Lifetime = 25f;
		}
		expires = Time.time + Lifetime;
		live.Add(this);
		if ((bool)owner.HeroProfile.sentry)
		{
			model = UnityEngine.Object.Instantiate(owner.HeroProfile.sentry, base.transform);
			head = model.GetComponentsInChildren<Transform>().FirstOrDefault((Transform t) => t.name.Equals("Head", StringComparison.OrdinalIgnoreCase));
			if (model.GetComponentsInChildren<Renderer>().Length != 0)
			{
				Bounds bounds = PosedBounds(model);
				float num = VisualHeight / Mathf.Max(0.01f, bounds.size.y);
				model.transform.localScale *= num;
				model.transform.position += Vector3.up * (base.transform.position.y - bounds.min.y) * num;
			}
		}
		if (!head)
		{
			head = base.transform;
		}
		CapsuleCollider capsuleCollider = base.gameObject.AddComponent<CapsuleCollider>();
		capsuleCollider.center = Vector3.up * 0.8f;
		capsuleCollider.height = 1.6f;
		capsuleCollider.radius = 0.4f;
		base.gameObject.layer = 2;
		Transform[] nodes = head.GetComponentsInChildren<Transform>();
		muzzles = (from name in new string[2] { "Socket_gunfire", "Socket_gunfire1" }
			select nodes.FirstOrDefault((Transform t) => t.name == name) into t
			where t
			select t).ToArray();
		barrelBones = muzzles.Select((Transform t) => t.parent).Distinct().ToArray();
		barrelRest = barrelBones.Select((Transform t) => t.localRotation).ToArray();
		CFNativeWeaponPlayer[] componentsInChildren = model.GetComponentsInChildren<CFNativeWeaponPlayer>();
		foreach (CFNativeWeaponPlayer obj in componentsInChildren)
		{
			obj.playing = false;
			obj.enabled = false;
		}
	}

	private static Bounds PosedBounds(GameObject model)
	{
		Bounds result = default(Bounds);
		bool first = true;
		Renderer[] componentsInChildren = model.GetComponentsInChildren<Renderer>();
		foreach (Renderer renderer in componentsInChildren)
		{
			if (renderer is SkinnedMeshRenderer skinnedMeshRenderer && (bool)skinnedMeshRenderer.sharedMesh)
			{
				Mesh sharedMesh = skinnedMeshRenderer.sharedMesh;
				Vector3[] vertices = sharedMesh.vertices;
				BoneWeight[] boneWeights = sharedMesh.boneWeights;
				Matrix4x4[] bind = sharedMesh.bindposes;
				Matrix4x4[] array = skinnedMeshRenderer.bones.Select((Transform b, int num2) => b.localToWorldMatrix * bind[num2]).ToArray();
				for (int num = 0; num < vertices.Length; num++)
				{
					Add(array[boneWeights[num].boneIndex0].MultiplyPoint3x4(vertices[num]) * boneWeights[num].weight0 + array[boneWeights[num].boneIndex1].MultiplyPoint3x4(vertices[num]) * boneWeights[num].weight1 + array[boneWeights[num].boneIndex2].MultiplyPoint3x4(vertices[num]) * boneWeights[num].weight2 + array[boneWeights[num].boneIndex3].MultiplyPoint3x4(vertices[num]) * boneWeights[num].weight3);
				}
			}
			else
			{
				Add(renderer.bounds.min);
				Add(renderer.bounds.max);
			}
		}
		return result;
		void Add(Vector3 point)
		{
			if (first)
			{
				result = new Bounds(point, Vector3.zero);
				first = false;
			}
			else
			{
				result.Encapsulate(point);
			}
		}
	}

	private void Update()
	{
		if (!Owner || !Owner.Alive || !Owner.Mode.Fighting)
		{
			Retire(explode: false);
		}
		else
		{
			if (PauseMenu.isPaused)
			{
				return;
			}
			if (Time.time >= expires)
			{
				Retire(explode: true);
			}
			else
			{
				if (Time.time < next || !CFNanoBotControls.AttacksAllowed(Owner))
				{
					return;
				}
				CFNanoActor cFNanoActor = (from a in Owner.Mode.Actors
					where (bool)a && a.Alive && a.Zombie && Vector3.Distance(a.AimPoint, base.transform.position) < (float)((Owner.HeroProfile.kind == CFNanoHeroKind.MechanicWomanHero) ? 24 : 30) && !Physics.Linecast(base.transform.position + Vector3.up, targetPoint(a), CFNanoBrain.WorldMask, QueryTriggerInteraction.Ignore)
					orderby Vector3.Distance(a.transform.position, base.transform.position)
					select a).FirstOrDefault();
				if (!cFNanoActor)
				{
					rocketTarget = null;
					return;
				}
				if (cFNanoActor != rocketTarget)
				{
					rocketTarget = cFNanoActor;
					lockAt = Time.time;
				}
				next = Time.time + ((Owner.HeroProfile.kind == CFNanoHeroKind.MechanicHero) ? 0.1f : 0.2f);
				head.rotation = Quaternion.LookRotation(cFNanoActor.AimPoint - head.position);
				cFNanoActor.Hurt(200f, Owner, knife: false, head: false, Owner.CurrentWeapon);
				Shots++;
				lastShot = Time.time;
				if (Owner.HeroProfile.kind == CFNanoHeroKind.MechanicWomanHero && cFNanoActor.Alive && Time.time - lockAt >= 5f && Time.time >= nextRocket)
				{
					nextRocket = Time.time + 5f;
					RocketShots++;
					Vector3 position = ((muzzles.Length != 0) ? (muzzles.Aggregate(Vector3.zero, (Vector3 v, Transform t) => v + t.position) / muzzles.Length) : head.position);
					CFMechanicSentryRocket.Launch(Owner, cFNanoActor, position, head.forward);
				}
				Transform[] array = muzzles;
				foreach (Transform transform in array)
				{
					Transform transform2 = new GameObject("CF turret muzzle at " + transform.name).transform;
					transform2.SetParent(Owner.Mode.transform, worldPositionStays: false);
					transform2.SetPositionAndRotation(transform.position, Quaternion.LookRotation(head.forward));
					CFBladeHeroFx.Play("3rd_n_mechanic_hero_turret_muz_01", transform2);
					UnityEngine.Object.Destroy(transform2.gameObject, 0.4f);
				}
				Owner.PlaySound(Owner.HeroProfile.projectileSound, 0.3f);
			}
		}
	}

	private void LateUpdate()
	{
		if (Retired || PauseMenu.isPaused || Time.time - lastShot > 0.35f)
		{
			return;
		}
		spin = (spin + 1440f * Time.deltaTime) % 360f;
		for (int i = 0; i < barrelBones.Length; i++)
		{
			Transform transform = barrelBones[i];
			if ((bool)transform && (bool)transform.parent)
			{
				transform.localRotation = Quaternion.AngleAxis(spin, transform.parent.InverseTransformDirection(head.forward)) * barrelRest[i];
			}
		}
	}

	private Vector3 targetPoint(CFNanoActor a)
	{
		return a.AimPoint;
	}

	public bool Hit(CFNanoActor attacker)
	{
		if (Retired || !attacker || !attacker.Alive || !attacker.Zombie || Time.time < attacker.FrozenUntil || !CFNanoBotControls.AttacksAllowed(attacker))
		{
			return false;
		}
		if (Owner.HeroProfile.kind == CFNanoHeroKind.MechanicHero)
		{
			Health = Mathf.Max(0f, Health - CFNanoMelee.Damage(attacker, heavy: false));
			if (Health <= 0f)
			{
				Retire(explode: true);
			}
		}
		else if (--HitsLeft <= 0)
		{
			Retire(explode: true);
		}
		return true;
	}

	public static CFMechanicTurret Near(CFNanoActor actor)
	{
		return (from t in live
			where (bool)t && !t.Retired && Vector3.Distance(t.transform.position, actor.transform.position) < 3f && !Physics.Linecast(actor.Eye, t.transform.position + Vector3.up, CFNanoBrain.WorldMask, QueryTriggerInteraction.Ignore)
			orderby Vector3.Distance(t.transform.position, actor.transform.position)
			select t).FirstOrDefault();
	}

	public static bool HitNearby(CFNanoActor actor)
	{
		CFMechanicTurret cFMechanicTurret = Near(actor);
		if (!cFMechanicTurret)
		{
			return false;
		}
		if (actor.IsPlayer && Vector3.Angle(actor.Player.GetComponent<WeaponController>().MainCamera.transform.forward, cFMechanicTurret.transform.position + Vector3.up - actor.Eye) > 65f)
		{
			return false;
		}
		return cFMechanicTurret.Hit(actor);
	}

	public void Retire(bool explode)
	{
		if (Retired)
		{
			return;
		}
		Retired = true;
		live.Remove(this);
		if (explode && (bool)Owner && (bool)Owner.Mode)
		{
			GameObject gameObject = new GameObject("CF sentry explosion");
			gameObject.transform.SetParent(Owner.Mode.transform, worldPositionStays: false);
			gameObject.transform.position = base.transform.position;
			CFBladeHeroFx.Play("3rd_n_mechanic_hero_turret_explode_01", gameObject.transform);
			UnityEngine.Object.Destroy(gameObject, 4f);
			foreach (CFNanoActor item in Owner.Mode.Actors.Where((CFNanoActor a) => (bool)a && a.Alive && a.Zombie && Vector3.Distance(a.AimPoint, base.transform.position) < 8f && !Physics.Linecast(base.transform.position + Vector3.up * 0.3f, a.AimPoint, CFNanoBrain.WorldMask, QueryTriggerInteraction.Ignore)))
			{
				item.Hurt(1000f, Owner, knife: false, head: false, Owner.CurrentWeapon);
			}
		}
		base.gameObject.SetActive(value: false);
		UnityEngine.Object.Destroy(base.gameObject);
	}

	private void OnDestroy()
	{
		live.Remove(this);
	}
}
