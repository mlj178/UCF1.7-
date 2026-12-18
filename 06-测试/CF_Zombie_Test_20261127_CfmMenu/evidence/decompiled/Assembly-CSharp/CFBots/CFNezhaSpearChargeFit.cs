using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace CFBots;

[DefaultExecutionOrder(1600)]
public sealed class CFNezhaSpearChargeFit : MonoBehaviour
{
	private CFNativeWeaponPlayer player;

	private Transform spear;

	private Bounds weaponBounds;

	private Vector3 weaponAxis;

	private readonly Dictionary<CFSourceModelFx, Bounds> sourceBounds = new Dictionary<CFSourceModelFx, Bounds>();

	public bool Fitting { get; private set; }

	public Vector3 VisibleStart { get; private set; }

	public Vector3 VisibleEnd { get; private set; }

	private bool Ready()
	{
		if ((bool)spear)
		{
			return true;
		}
		player = GetComponent<CFNativeWeaponPlayer>();
		if (!player)
		{
			return false;
		}
		spear = player.bones.FirstOrDefault((Transform b) => (bool)b && b.name == "Spear_Main");
		if (!spear)
		{
			return false;
		}
		bool flag = true;
		SkinnedMeshRenderer[] componentsInChildren = GetComponentsInChildren<SkinnedMeshRenderer>();
		foreach (SkinnedMeshRenderer skinnedMeshRenderer in componentsInChildren)
		{
			if ((bool)skinnedMeshRenderer.GetComponentInParent<CFHeroFxPlayback>())
			{
				continue;
			}
			int num2 = Array.IndexOf(skinnedMeshRenderer.bones, spear);
			if (num2 < 0)
			{
				continue;
			}
			Mesh sharedMesh = skinnedMeshRenderer.sharedMesh;
			Vector3[] vertices = sharedMesh.vertices;
			BoneWeight[] boneWeights = sharedMesh.boneWeights;
			Matrix4x4 matrix4x = sharedMesh.bindposes[num2];
			for (int num3 = 0; num3 < vertices.Length; num3++)
			{
				BoneWeight boneWeight = boneWeights[num3];
				if (!(((boneWeight.boneIndex0 == num2) ? boneWeight.weight0 : 0f) + ((boneWeight.boneIndex1 == num2) ? boneWeight.weight1 : 0f) + ((boneWeight.boneIndex2 == num2) ? boneWeight.weight2 : 0f) + ((boneWeight.boneIndex3 == num2) ? boneWeight.weight3 : 0f) < 0.99f))
				{
					Vector3 vector = matrix4x.MultiplyPoint3x4(vertices[num3]);
					if (flag)
					{
						weaponBounds = new Bounds(vector, Vector3.zero);
						flag = false;
					}
					else
					{
						weaponBounds.Encapsulate(vector);
					}
				}
			}
		}
		if (flag)
		{
			spear = null;
			return false;
		}
		weaponAxis = Longest(weaponBounds.size);
		return true;
	}

	private static Vector3 Longest(Vector3 size)
	{
		if (!(size.x > size.y) || !(size.x > size.z))
		{
			if (!(size.y > size.z))
			{
				return Vector3.forward;
			}
			return Vector3.up;
		}
		return Vector3.right;
	}

	private static bool Clip(ref Vector3 a, ref Vector3 b, Camera camera)
	{
		Plane[] array = GeometryUtility.CalculateFrustumPlanes(camera);
		for (int i = 0; i < array.Length; i++)
		{
			Plane plane = array[i];
			float distanceToPoint = plane.GetDistanceToPoint(a);
			float distanceToPoint2 = plane.GetDistanceToPoint(b);
			if (distanceToPoint < 0f && distanceToPoint2 < 0f)
			{
				return false;
			}
			if (distanceToPoint < 0f || distanceToPoint2 < 0f)
			{
				Vector3 vector = Vector3.Lerp(a, b, distanceToPoint / (distanceToPoint - distanceToPoint2));
				if (distanceToPoint < 0f)
				{
					a = vector;
				}
				else
				{
					b = vector;
				}
			}
		}
		return Vector3.Distance(a, b) > 0.015f;
	}

	private void LateUpdate()
	{
		Fitting = false;
		if (!Ready() || (!(player.currentAnimation == "Skill_1") && !(player.currentAnimation == "Skill_2") && !(player.currentAnimation == "Skill_3")))
		{
			sourceBounds.Clear();
			return;
		}
		Camera componentInParent = GetComponentInParent<Camera>();
		if (!componentInParent)
		{
			return;
		}
		float num = Vector3.Dot(weaponBounds.size, weaponAxis);
		Vector3 a = spear.TransformPoint(weaponBounds.center - weaponAxis * num * 0.5f);
		Vector3 b = spear.TransformPoint(weaponBounds.center + weaponAxis * num * 0.5f);
		if (!Clip(ref a, ref b, componentInParent))
		{
			if (player.currentAnimation != "Skill_3")
			{
				return;
			}
			a = componentInParent.ViewportToWorldPoint(new Vector3(0.3f, 0.48f, 0.65f));
			b = componentInParent.ViewportToWorldPoint(new Vector3(0.7f, 0.56f, 0.65f));
		}
		VisibleStart = a;
		VisibleEnd = b;
		Fitting = true;
		CFHeroFxPlayback[] componentsInChildren = GetComponentsInChildren<CFHeroFxPlayback>();
		foreach (CFHeroFxPlayback cFHeroFxPlayback in componentsInChildren)
		{
			if (!cFHeroFxPlayback.timeline.name.StartsWith("pv_n_hero_nezha_spear_skill_"))
			{
				continue;
			}
			CFSourceParticleEmitter[] componentsInChildren2 = cFHeroFxPlayback.GetComponentsInChildren<CFSourceParticleEmitter>();
			foreach (CFSourceParticleEmitter cFSourceParticleEmitter in componentsInChildren2)
			{
				cFSourceParticleEmitter.FitVisibleCylinder(a, b);
				if (player.currentAnimation == "Skill_3" && cFSourceParticleEmitter.SourceKey.particleShape != 4 && cFSourceParticleEmitter.SourceKey.particlesMoveWithSystem)
				{
					float z = Mathf.Clamp(componentInParent.transform.InverseTransformPoint((a + b) * 0.5f).z, 0.45f, 1.2f);
					cFSourceParticleEmitter.transform.position = componentInParent.ViewportToWorldPoint(new Vector3(0.5f, 0.52f, z));
				}
			}
			CFSourceModelFx[] componentsInChildren3 = cFHeroFxPlayback.GetComponentsInChildren<CFSourceModelFx>();
			foreach (CFSourceModelFx cFSourceModelFx in componentsInChildren3)
			{
				if (!cFSourceModelFx.SourceKey.model)
				{
					continue;
				}
				bool flag = cFSourceModelFx.SourceKey.model.name.IndexOf("ALL_LONG", StringComparison.OrdinalIgnoreCase) >= 0;
				if (!flag && player.currentAnimation != "Skill_3")
				{
					continue;
				}
				if (!sourceBounds.TryGetValue(cFSourceModelFx, out var value) || !flag)
				{
					bool flag2 = true;
					Mesh mesh = new Mesh();
					SkinnedMeshRenderer[] componentsInChildren4 = cFSourceModelFx.GetComponentsInChildren<SkinnedMeshRenderer>();
					foreach (SkinnedMeshRenderer skinnedMeshRenderer in componentsInChildren4)
					{
						skinnedMeshRenderer.BakeMesh(mesh);
						Matrix4x4 matrix4x = cFSourceModelFx.transform.worldToLocalMatrix * skinnedMeshRenderer.transform.localToWorldMatrix;
						Vector3[] vertices = mesh.vertices;
						foreach (Vector3 point in vertices)
						{
							Vector3 vector = matrix4x.MultiplyPoint3x4(point);
							if (flag2)
							{
								value = new Bounds(vector, Vector3.zero);
								flag2 = false;
							}
							else
							{
								value.Encapsulate(vector);
							}
						}
					}
					UnityEngine.Object.Destroy(mesh);
					if (flag2)
					{
						continue;
					}
					sourceBounds[cFSourceModelFx] = value;
				}
				Vector3 vector2 = Longest(value.size);
				float num2 = Vector3.Dot(value.size, vector2);
				if (num2 < 0.0001f)
				{
					continue;
				}
				float num3 = Vector3.Distance(a, b) / num2;
				Quaternion quaternion = Quaternion.LookRotation((b - a).normalized, componentInParent.transform.up) * Quaternion.FromToRotation(vector2, Vector3.forward);
				if (flag)
				{
					Vector3 vector3 = Vector3.one * 2.5f - vector2 * 1.5f;
					cFSourceModelFx.transform.localScale = vector3 * num3;
					cFSourceModelFx.transform.rotation = quaternion;
					cFSourceModelFx.transform.position = (a + b) * 0.5f - quaternion * Vector3.Scale(value.center, cFSourceModelFx.transform.localScale);
					continue;
				}
				float z2 = Mathf.Clamp(componentInParent.transform.InverseTransformPoint((a + b) * 0.5f).z, 0.45f, 1.2f);
				Vector3 vector4 = componentInParent.ViewportToWorldPoint(new Vector3(0.5f, 0.52f, z2));
				float b2 = Mathf.Max(value.size.x, Mathf.Max(value.size.y, value.size.z));
				float num4 = Mathf.Min(cFSourceModelFx.transform.localScale.x, Vector3.Distance(a, b) * 1.5f / Mathf.Max(0.001f, b2));
				cFSourceModelFx.transform.localScale = Vector3.one * num4;
				cFSourceModelFx.transform.position = vector4 - cFSourceModelFx.transform.TransformVector(value.center);
				bool flag3 = true;
				Bounds bounds = default(Bounds);
				Renderer[] componentsInChildren5 = cFSourceModelFx.GetComponentsInChildren<Renderer>();
				foreach (Renderer renderer in componentsInChildren5)
				{
					if (flag3)
					{
						bounds = renderer.bounds;
						flag3 = false;
					}
					else
					{
						bounds.Encapsulate(renderer.bounds);
					}
				}
				if (!flag3)
				{
					cFSourceModelFx.transform.position += vector4 - bounds.center;
				}
			}
		}
	}
}
