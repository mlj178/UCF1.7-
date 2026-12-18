using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using cowsins;

namespace CFBots;

[DefaultExecutionOrder(1700)]
public sealed class CFMasterSwordAuraFit : MonoBehaviour
{
	private sealed class Part
	{
		public Transform root;

		public Renderer effect;

		public SkinnedMeshRenderer target;

		public Vector3 pos;

		public Vector3 scale;

		public bool fitted;
	}

	private sealed class Skin
	{
		public Vector3[] vertices;

		public BoneWeight[] weights;

		public Matrix4x4[] bind;

		public Matrix4x4[] matrices;

		public Transform[] bones;
	}

	private readonly List<Part> parts = new List<Part>();

	private readonly Dictionary<SkinnedMeshRenderer, Skin> cache = new Dictionary<SkinnedMeshRenderer, Skin>();

	private void Update()
	{
		if (PauseMenu.isPaused)
		{
			return;
		}
		foreach (Part part in parts)
		{
			if ((bool)part.root && part.fitted)
			{
				part.root.localPosition = part.pos;
				part.root.localScale = part.scale;
				part.fitted = false;
			}
		}
	}

	private Bounds Posed(SkinnedMeshRenderer r)
	{
		if (!cache.TryGetValue(r, out var value))
		{
			Mesh sharedMesh = r.sharedMesh;
			value = new Skin
			{
				vertices = sharedMesh.vertices,
				weights = sharedMesh.boneWeights,
				bind = sharedMesh.bindposes,
				bones = r.bones,
				matrices = new Matrix4x4[r.bones.Length]
			};
			cache[r] = value;
		}
		for (int i = 0; i < value.bones.Length; i++)
		{
			value.matrices[i] = value.bones[i].localToWorldMatrix * value.bind[i];
		}
		bool flag = true;
		Bounds result = default(Bounds);
		for (int j = 0; j < value.vertices.Length; j++)
		{
			Vector3 point = value.vertices[j];
			BoneWeight boneWeight = value.weights[j];
			Matrix4x4[] matrices = value.matrices;
			Vector3 vector = matrices[boneWeight.boneIndex0].MultiplyPoint3x4(point) * boneWeight.weight0 + matrices[boneWeight.boneIndex1].MultiplyPoint3x4(point) * boneWeight.weight1 + matrices[boneWeight.boneIndex2].MultiplyPoint3x4(point) * boneWeight.weight2 + matrices[boneWeight.boneIndex3].MultiplyPoint3x4(point) * boneWeight.weight3;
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
		return result;
	}

	private void LateUpdate()
	{
		if (PauseMenu.isPaused)
		{
			return;
		}
		if (parts.RemoveAll((Part p) => !p.root) > 0)
		{
			SkinnedMeshRenderer[] array = cache.Keys.Where((SkinnedMeshRenderer k) => !k).ToArray();
			foreach (SkinnedMeshRenderer key in array)
			{
				cache.Remove(key);
			}
		}
		CFNativeWeaponPlayer componentInParent = GetComponentInParent<CFNativeWeaponPlayer>();
		if (!componentInParent)
		{
			return;
		}
		CFSourceModelFx[] componentsInChildren = GetComponentsInChildren<CFSourceModelFx>();
		foreach (CFSourceModelFx f in componentsInChildren)
		{
			if (!parts.Any((Part p) => p.root == f.transform))
			{
				string attach = f.SourceKey.attach;
				string mesh = ((attach != null && attach.Contains("_l_")) ? "Object018" : "Object017");
				SkinnedMeshRenderer skinnedMeshRenderer = componentInParent.GetComponentsInChildren<SkinnedMeshRenderer>().FirstOrDefault((SkinnedMeshRenderer skinnedMeshRenderer2) => skinnedMeshRenderer2.name == mesh);
				Renderer componentInChildren = f.GetComponentInChildren<Renderer>();
				if ((bool)skinnedMeshRenderer && (bool)componentInChildren)
				{
					parts.Add(new Part
					{
						root = f.transform,
						target = skinnedMeshRenderer,
						effect = componentInChildren
					});
				}
			}
		}
		foreach (Part part in parts)
		{
			if ((bool)part.target && (bool)part.effect)
			{
				part.pos = part.root.localPosition;
				part.scale = part.root.localScale;
				Bounds bounds = ((part.effect is SkinnedMeshRenderer r) ? Posed(r) : part.effect.bounds);
				Bounds bounds2 = Posed(part.target);
				float magnitude = bounds.size.magnitude;
				float magnitude2 = bounds2.size.magnitude;
				if (!(magnitude < 0.0001f) && !(magnitude2 < 0.0001f))
				{
					float num2 = Mathf.Clamp(magnitude2 / magnitude, 0.1f, 4f);
					Vector3 vector = part.root.position + (bounds.center - part.root.position) * num2;
					part.root.localScale *= num2;
					part.root.position += bounds2.center - vector;
					part.fitted = true;
				}
			}
		}
	}

	private void OnDestroy()
	{
		cache.Clear();
	}
}
