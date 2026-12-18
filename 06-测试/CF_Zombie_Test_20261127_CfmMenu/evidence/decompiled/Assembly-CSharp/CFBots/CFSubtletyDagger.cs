using System.Linq;
using UnityEngine;
using cowsins;

namespace CFBots;

public sealed class CFSubtletyDagger : MonoBehaviour
{
	public CFNanoActor owner;

	public CFSubtletyHeroData data;

	public int form;

	public Vector3 velocity;

	public Weapon_SO weapon;

	private float born;

	private float traveled;

	private bool done;

	public static CFSubtletyDagger Launch(CFNanoActor owner, CFSubtletyHeroData data, int form, Vector3 eye, Vector3 direction, Vector3 inherited, Weapon_SO weapon)
	{
		GameObject gameObject = new GameObject("CF Subtlety " + (new string[3] { "Normal", "Fire", "Ice" })[form] + " dagger");
		gameObject.transform.SetParent(owner.Mode.transform, worldPositionStays: false);
		gameObject.transform.SetPositionAndRotation(eye + direction * 0.5f, Quaternion.LookRotation(direction));
		CFSubtletyDagger cFSubtletyDagger = gameObject.AddComponent<CFSubtletyDagger>();
		cFSubtletyDagger.owner = owner;
		cFSubtletyDagger.data = data;
		cFSubtletyDagger.form = form;
		cFSubtletyDagger.weapon = weapon;
		cFSubtletyDagger.velocity = direction * data.throwSpeeds[form] + inherited;
		cFSubtletyDagger.born = Time.time;
		FitModel(data.projectiles[form], gameObject.transform, 0.23f);
		if (form > 0)
		{
			SourceFx((form == 1) ? "pv_n_subtlyhero_dart_fire_idle" : "pv_n_subtlyhero_dart_ice_idle", gameObject.transform, loop: true);
		}
		return cFSubtletyDagger;
	}

	public static Bounds ModelBounds(Transform root)
	{
		bool flag = true;
		Bounds result = default(Bounds);
		Renderer[] componentsInChildren = root.GetComponentsInChildren<Renderer>();
		foreach (Renderer renderer in componentsInChildren)
		{
			Vector3[] array2;
			if (renderer is SkinnedMeshRenderer skinnedMeshRenderer)
			{
				Mesh sharedMesh = skinnedMeshRenderer.sharedMesh;
				Vector3[] vertices = sharedMesh.vertices;
				BoneWeight[] boneWeights = sharedMesh.boneWeights;
				Matrix4x4[] bind = sharedMesh.bindposes;
				Matrix4x4[] array = skinnedMeshRenderer.bones.Select((Transform bone, int num3) => root.worldToLocalMatrix * bone.localToWorldMatrix * bind[num3]).ToArray();
				array2 = new Vector3[vertices.Length];
				for (int num = 0; num < vertices.Length; num++)
				{
					BoneWeight boneWeight = boneWeights[num];
					array2[num] = array[boneWeight.boneIndex0].MultiplyPoint3x4(vertices[num]) * boneWeight.weight0 + array[boneWeight.boneIndex1].MultiplyPoint3x4(vertices[num]) * boneWeight.weight1 + array[boneWeight.boneIndex2].MultiplyPoint3x4(vertices[num]) * boneWeight.weight2 + array[boneWeight.boneIndex3].MultiplyPoint3x4(vertices[num]) * boneWeight.weight3;
				}
			}
			else
			{
				MeshFilter component = renderer.GetComponent<MeshFilter>();
				if (!component || !component.sharedMesh)
				{
					continue;
				}
				Matrix4x4 matrix4x = root.worldToLocalMatrix * renderer.transform.localToWorldMatrix;
				array2 = component.sharedMesh.vertices.Select(((Matrix4x4)matrix4x).MultiplyPoint3x4).ToArray();
			}
			Vector3[] array3 = array2;
			foreach (Vector3 vector in array3)
			{
				if (flag)
				{
					result = new Bounds(vector, Vector3.zero);
					flag = false;
				}
				else
				{
					result.Encapsulate(vector);
				}
			}
		}
		return result;
	}

	public static void FitModel(GameObject source, Transform parent, float size)
	{
		if ((bool)source)
		{
			GameObject gameObject = Object.Instantiate(source, parent, worldPositionStays: false);
			Bounds bounds = ModelBounds(gameObject.transform);
			float num = size / Mathf.Max(0.001f, bounds.size.x, bounds.size.y, bounds.size.z);
			gameObject.transform.localScale = Vector3.one * num;
			gameObject.transform.localPosition = -bounds.center * num;
		}
	}

	public static CFHeroFxPlayback SourceFx(string name, Transform root, bool loop = false)
	{
		CFHeroFxTimeline cFHeroFxTimeline = CFHeroFxLibrary.Load()?.Find(name);
		if (cFHeroFxTimeline == null)
		{
			return null;
		}
		CFHeroFxKey[] keys = cFHeroFxTimeline.keys.Select(delegate(CFHeroFxKey k)
		{
			CFHeroFxKey cFHeroFxKey = k.PresentationCopy();
			cFHeroFxKey.attach = "";
			cFHeroFxKey.positionMode = 2;
			cFHeroFxKey.follow = true;
			cFHeroFxKey.sourceSocketOrientation = true;
			return cFHeroFxKey;
		}).ToArray();
		return CFHeroFxPlayback.Play(new CFHeroFxTimeline
		{
			name = cFHeroFxTimeline.name,
			source = cFHeroFxTimeline.source,
			duration = cFHeroFxTimeline.duration,
			keys = keys
		}, root, loop);
	}

	private void Update()
	{
		if (!owner || !owner.Mode.Fighting)
		{
			Object.Destroy(base.gameObject);
		}
		else
		{
			if (PauseMenu.isPaused)
			{
				return;
			}
			float deltaTime = Time.deltaTime;
			Vector3 vector = velocity * deltaTime + Physics.gravity * (0.5f * deltaTime * deltaTime);
			velocity += Physics.gravity * deltaTime;
			foreach (RaycastHit item in from h in Physics.SphereCastAll(base.transform.position, 0.045f, vector.normalized, vector.magnitude, -1, QueryTriggerInteraction.Ignore)
				orderby h.distance
				select h)
			{
				CFNanoHitbox component = item.collider.GetComponent<CFNanoHitbox>();
				CFNanoActor cFNanoActor = component?.actor;
				if (!(cFNanoActor == owner) && !item.collider.transform.IsChildOf(owner.transform) && (!cFNanoActor || cFNanoActor.Zombie) && ((bool)cFNanoActor || ((1 << item.collider.gameObject.layer) & CFNanoBrain.WorldMask) != 0))
				{
					traveled += item.distance;
					Impact(item.point, cFNanoActor, (!component) ? CFHitZone.Chest : component.zone);
					return;
				}
			}
			traveled += vector.magnitude;
			base.transform.position += vector;
			base.transform.Rotate(Vector3.forward, 1300f * deltaTime, Space.Self);
			if (Time.time - born > data.lifetimes[form])
			{
				Object.Destroy(base.gameObject);
			}
		}
	}

	public void Impact(Vector3 point, CFNanoActor direct = null, CFHitZone zone = CFHitZone.Chest)
	{
		if (done || !owner)
		{
			return;
		}
		done = true;
		base.transform.position = point;
		if (form == 0)
		{
			if ((bool)direct && direct.Alive && direct.Zombie)
			{
				Deal(direct, data.normalDamage * zone switch
				{
					CFHitZone.Chest => 0.9f, 
					CFHitZone.Abdomen => 1f, 
					CFHitZone.Head => 2.01f, 
					_ => 0.7f, 
				} * Mathf.Max(0f, 1f - traveled * 0.00057f), zone == CFHitZone.Head);
			}
		}
		else
		{
			float radius = ((form == 1) ? data.fireRadius : data.iceRadius);
			CFNanoActor[] array = owner.Mode.Actors.Where((CFNanoActor a) => (bool)a && a.Alive && a.Zombie && Vector3.Distance(a.AimPoint, point) < radius && !Physics.Linecast(point, a.AimPoint, CFNanoBrain.WorldMask, QueryTriggerInteraction.Ignore)).ToArray();
			foreach (CFNanoActor cFNanoActor in array)
			{
				Deal(cFNanoActor, (form == 1) ? data.fireDamage : data.iceDamage);
				if (form == 2 && cFNanoActor.Alive)
				{
					CFMysticIcePrison component = cFNanoActor.GetComponent<CFMysticIcePrison>();
					if (Time.time >= cFNanoActor.FrozenUntil || !component || component.Effect?.timeline.name == "3rd_n_subtlyhero_dart_ice_grenade_loop")
					{
						CFMysticIcePrison.Apply(cFNanoActor, data.freezeSeconds, "3rd_n_subtlyhero_dart_ice_grenade_loop", 0.9f);
						(cFNanoActor.GetComponent<CFSubtletyFrozen>() ?? cFNanoActor.gameObject.AddComponent<CFSubtletyFrozen>()).Initialize(cFNanoActor, data.freezeReleaseHits);
					}
				}
			}
		}
		GameObject gameObject = new GameObject("CF Subtlety dagger impact");
		gameObject.transform.SetParent(owner.Mode.transform, worldPositionStays: false);
		gameObject.transform.position = point;
		SourceFx("3rd_n_subtlyhero_dart_hit", gameObject.transform);
		Object.Destroy(gameObject, 3f);
		CFThrownDevice.PlaySoundAt((data.hitSounds.Length > form) ? data.hitSounds[form] : data.hitSound, point);
		Object.Destroy(base.gameObject);
	}

	private void Deal(CFNanoActor a, float amount, bool head = false)
	{
		if (CFNanoBotControls.DamageAllowed(a, owner))
		{
			a.Hurt(amount * owner.Mode.HumanMultiplier, owner, knife: false, head, weapon);
		}
	}
}
