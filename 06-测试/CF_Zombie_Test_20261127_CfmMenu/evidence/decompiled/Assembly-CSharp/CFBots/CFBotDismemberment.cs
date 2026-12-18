using System;
using System.Collections.Generic;
using CFHUD;
using CFPort;
using UnityEngine;
using cowsins;

namespace CFBots;

public class CFBotDismemberment : MonoBehaviour
{
	[Serializable]
	public class Cut
	{
		public SkinnedMeshRenderer renderer;

		public CFSeverPart part;

		public Mesh remaining;

		public Mesh detached;

		public Mesh source;
	}

	public Cut[] cuts;

	public Material woundMaterial;

	public bool headshots = true;

	public bool limbs = true;

	public bool shotgunTorso = true;

	public float debrisLifetime = 12f;

	private readonly List<Mesh> owned = new List<Mesh>();

	private static readonly Queue<GameObject> debris = new Queue<GameObject>();

	public CFSeverPart SeveredPart { get; private set; }

	private static bool Arm(string n, string side)
	{
		if (!n.Contains(side + " UpperArm") && !n.Contains(side + " Forearm") && !n.Contains(side + " Hand"))
		{
			return n.Contains(side + " Finger");
		}
		return true;
	}

	private static bool Leg(string n, string side)
	{
		if (!n.Contains(side + " Thigh") && !n.Contains(side + " Calf") && !n.Contains(side + " Foot"))
		{
			return n.Contains(side + " Toe");
		}
		return true;
	}

	public static bool Selected(string n, CFSeverPart part)
	{
		switch (part)
		{
		case CFSeverPart.Head:
			if (!n.Contains("Neck"))
			{
				return n.Contains("Head");
			}
			return true;
		case CFSeverPart.LeftArm:
			return Arm(n, "L");
		case CFSeverPart.RightArm:
			return Arm(n, "R");
		case CFSeverPart.LeftLeg:
			return Leg(n, "L");
		case CFSeverPart.RightLeg:
			return Leg(n, "R");
		case CFSeverPart.UpperBody:
			if (!n.Contains("Spine") && !n.Contains("Neck") && !n.Contains("Head") && !n.Contains("Clavicle") && !Arm(n, "L"))
			{
				return Arm(n, "R");
			}
			return true;
		default:
			return false;
		}
	}

	public static CFSeverPart HitPart(string name, bool head, bool shotgun)
	{
		if (head)
		{
			return CFSeverPart.Head;
		}
		if (name != null)
		{
			if (name.StartsWith("L "))
			{
				if (!name.Contains("arm") && !name.Contains("hand"))
				{
					return CFSeverPart.LeftLeg;
				}
				return CFSeverPart.LeftArm;
			}
			if (name.StartsWith("R "))
			{
				if (!name.Contains("arm") && !name.Contains("hand"))
				{
					return CFSeverPart.RightLeg;
				}
				return CFSeverPart.RightArm;
			}
			if (shotgun && (name == "Chest" || name == "Pelvis"))
			{
				return CFSeverPart.UpperBody;
			}
		}
		return CFSeverPart.None;
	}

	public void OnFatalHit(CFBotHitbox hitbox, bool head, Weapon_SO weapon, Vector3 direction)
	{
		if (SeveredPart != CFSeverPart.None)
		{
			return;
		}
		bool flag = (bool)weapon && weapon.bulletsPerFire > 1 && weapon.timeBetweenShots <= 0f;
		CFSeverPart part = HitPart(hitbox ? hitbox.name : null, head, flag);
		if (part == CFSeverPart.None || (part == CFSeverPart.Head && !headshots) || (part == CFSeverPart.UpperBody && !shotgunTorso) || (part != CFSeverPart.Head && part != CFSeverPart.UpperBody && !limbs))
		{
			return;
		}
		CFBotAgent component = GetComponent<CFBotAgent>();
		string text = ((part == CFSeverPart.Head) ? "Neck" : ((part == CFSeverPart.LeftArm) ? "L UpperArm" : ((part == CFSeverPart.RightArm) ? "R UpperArm" : ((part == CFSeverPart.LeftLeg) ? "L Thigh" : ((part == CFSeverPart.RightLeg) ? "R Thigh" : "Spine")))));
		Transform transform = null;
		Transform[] bones = component.animationPlayer.native.bones;
		foreach (Transform transform2 in bones)
		{
			if (transform2.name == "M-bone " + text)
			{
				transform = transform2;
			}
		}
		if (!transform)
		{
			return;
		}
		Vector3 position = transform.position;
		Vector3 vector = ((part == CFSeverPart.Head || part == CFSeverPart.UpperBody) ? base.transform.up : ((part == CFSeverPart.LeftArm) ? (-base.transform.right) : ((part == CFSeverPart.RightArm) ? base.transform.right : (-base.transform.up))));
		if (direction.sqrMagnitude < 0.001f)
		{
			direction = base.transform.forward;
		}
		direction.Normalize();
		Transform transform3 = null;
		List<Transform> list = new List<Transform>();
		List<Transform> list2 = new List<Transform>();
		SkinnedMeshRenderer[] componentsInChildren = component.animationPlayer.native.GetComponentsInChildren<SkinnedMeshRenderer>();
		foreach (SkinnedMeshRenderer skinnedMeshRenderer in componentsInChildren)
		{
			if (!skinnedMeshRenderer.enabled || !skinnedMeshRenderer.sharedMesh)
			{
				continue;
			}
			bool flag2 = skinnedMeshRenderer.bones.Length < 4 || skinnedMeshRenderer.GetComponentInParent<CFCharacterPlayer>() != component.animationPlayer.native;
			if (flag2 && part != CFSeverPart.Head && part != CFSeverPart.UpperBody)
			{
				continue;
			}
			CFSeverMesh.Result result = null;
			Mesh mesh;
			if (flag2)
			{
				mesh = CFSeverMesh.BakeWorld(skinnedMeshRenderer, skinnedMeshRenderer.sharedMesh, position);
				skinnedMeshRenderer.enabled = false;
			}
			else
			{
				Cut cut = null;
				if (cuts != null)
				{
					Cut[] array = cuts;
					foreach (Cut cut2 in array)
					{
						if (cut2.renderer == skinnedMeshRenderer && cut2.part == part && cut2.source == skinnedMeshRenderer.sharedMesh)
						{
							cut = cut2;
							break;
						}
					}
				}
				if (cut != null)
				{
					result = new CFSeverMesh.Result
					{
						remaining = cut.remaining,
						detached = cut.detached
					};
				}
				else
				{
					result = CFSeverMesh.Split(skinnedMeshRenderer, (string n) => Selected(n, part));
					owned.Add(result.remaining);
					owned.Add(result.detached);
				}
				if (result.detached.vertexCount == 0)
				{
					continue;
				}
				mesh = CFSeverMesh.BakeWorld(skinnedMeshRenderer, result.detached, position);
				skinnedMeshRenderer.sharedMesh = result.remaining;
				List<Material> list3 = new List<Material>(skinnedMeshRenderer.sharedMaterials);
				list3.Add(woundMaterial);
				skinnedMeshRenderer.sharedMaterials = list3.ToArray();
				if (result.remaining.vertexCount == 0)
				{
					skinnedMeshRenderer.enabled = false;
				}
			}
			List<Material> list4 = new List<Material>(skinnedMeshRenderer.sharedMaterials);
			Transform transform4 = CreatePiece(position, mesh, list4.ToArray(), direction, flag2, flag ? 1.55f : 1f);
			if (flag2)
			{
				list2.Add(transform4);
			}
			else
			{
				list.Add(transform4);
			}
			if (!flag2 && (transform3 == null || mesh.bounds.size.sqrMagnitude > transform3.GetComponent<MeshFilter>().sharedMesh.bounds.size.sqrMagnitude))
			{
				transform3 = transform4;
			}
		}
		if (!transform3)
		{
			return;
		}
		SeveredPart = part;
		if (part == CFSeverPart.UpperBody)
		{
			transform3.GetComponent<Rigidbody>().mass = 12f;
		}
		List<Transform> list5 = new List<Transform>(list);
		list5.AddRange(list2);
		for (int num = 0; num < list5.Count; num++)
		{
			for (int num2 = num + 1; num2 < list5.Count; num2++)
			{
				Collider component2 = list5[num].GetComponent<Collider>();
				Collider component3 = list5[num2].GetComponent<Collider>();
				if ((bool)component2 && (bool)component3)
				{
					Physics.IgnoreCollision(component2, component3);
				}
			}
		}
		if (part == CFSeverPart.UpperBody)
		{
			list.AddRange(list2);
		}
		foreach (Transform item in list)
		{
			if (item != transform3)
			{
				Rigidbody component4 = item.GetComponent<Rigidbody>();
				if ((bool)component4)
				{
					component4.isKinematic = true;
					UnityEngine.Object.Destroy(component4);
				}
				Collider component5 = item.GetComponent<Collider>();
				if ((bool)component5)
				{
					UnityEngine.Object.Destroy(component5);
				}
				item.SetParent(transform3, worldPositionStays: true);
			}
		}
		CFBloodSurfaces.BeginWound(transform, position, vector, 2.3f, direction);
		CFBloodSurfaces.BeginWound(transform3, position, -vector, 1.6f, direction);
		AddCutCover(transform, position, vector, (part == CFSeverPart.UpperBody) ? 0.23f : ((part == CFSeverPart.Head) ? 0.1f : 0.095f));
		AddCutCover(transform3, position, -vector, (part == CFSeverPart.UpperBody) ? 0.23f : ((part == CFSeverPart.Head) ? 0.1f : 0.095f));
		if ((part == CFSeverPart.RightArm || part == CFSeverPart.UpperBody) && (bool)component.weaponVisual.model)
		{
			component.weaponVisual.model.SetParent(transform3, worldPositionStays: true);
		}
	}

	private void AddCutCover(Transform parent, Vector3 point, Vector3 normal, float radius)
	{
		GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Sphere);
		obj.name = "CF wound cap";
		UnityEngine.Object.Destroy(obj.GetComponent<Collider>());
		obj.layer = 2;
		obj.transform.SetPositionAndRotation(point, Quaternion.FromToRotation(Vector3.up, normal));
		obj.transform.localScale = new Vector3(radius * 2f, 0.035f, radius * 2f);
		obj.GetComponent<MeshRenderer>().sharedMaterial = woundMaterial;
		obj.transform.SetParent(parent, worldPositionStays: true);
	}

	private Transform CreatePiece(Vector3 origin, Mesh mesh, Material[] materials, Vector3 direction, bool hat, float impulseScale)
	{
		while (debris.Count >= 28)
		{
			GameObject gameObject = debris.Dequeue();
			if ((bool)gameObject)
			{
				UnityEngine.Object.Destroy(gameObject);
			}
		}
		GameObject gameObject2 = new GameObject(hat ? "CF detached helmet" : "CF detached body part");
		gameObject2.layer = 2;
		gameObject2.transform.SetPositionAndRotation(origin, Quaternion.identity);
		gameObject2.transform.localScale = Vector3.one;
		gameObject2.AddComponent<MeshFilter>().sharedMesh = mesh;
		gameObject2.AddComponent<MeshRenderer>().sharedMaterials = materials;
		BoxCollider boxCollider = gameObject2.AddComponent<BoxCollider>();
		boxCollider.center = mesh.bounds.center;
		boxCollider.size = Vector3.Max(mesh.bounds.size, new Vector3(0.03f, 0.03f, 0.03f));
		Rigidbody rigidbody = gameObject2.AddComponent<Rigidbody>();
		rigidbody.mass = (hat ? 0.25f : 3f);
		rigidbody.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
		rigidbody.interpolation = RigidbodyInterpolation.Interpolate;
		rigidbody.AddForce(direction * (hat ? 2 : 3) * impulseScale + Vector3.up * (hat ? 3f : 1.8f), ForceMode.VelocityChange);
		rigidbody.AddTorque(UnityEngine.Random.insideUnitSphere * (hat ? 5 : 2), ForceMode.VelocityChange);
		Collider[] componentsInChildren = GetComponentsInChildren<Collider>();
		foreach (Collider collider in componentsInChildren)
		{
			Physics.IgnoreCollision(boxCollider, collider);
		}
		PlayerStats playerStats = UnityEngine.Object.FindAnyObjectByType<PlayerStats>();
		if ((bool)playerStats)
		{
			componentsInChildren = playerStats.GetComponentsInChildren<Collider>();
			foreach (Collider collider2 in componentsInChildren)
			{
				Physics.IgnoreCollision(boxCollider, collider2);
			}
		}
		CFDetachedPiece cFDetachedPiece = gameObject2.AddComponent<CFDetachedPiece>();
		cFDetachedPiece.mesh = mesh;
		cFDetachedPiece.character = base.name;
		UnityEngine.Object.Destroy(gameObject2, debrisLifetime);
		debris.Enqueue(gameObject2);
		return gameObject2.transform;
	}

	private void OnDestroy()
	{
		foreach (Mesh item in owned)
		{
			if ((bool)item)
			{
				UnityEngine.Object.Destroy(item);
			}
		}
	}
}
