using System;
using System.Collections.Generic;
using UnityEngine;
using cowsins;

namespace CFBots;

[DefaultExecutionOrder(-1600)]
public sealed class CFBladeHeroPVFit : MonoBehaviour
{
	private sealed class Skin
	{
		public Vector3[] vertices;

		public BoneWeight[] weights;

		public Matrix4x4[] bind;

		public Matrix4x4[] matrices;

		public Transform[] bones;
	}

	private readonly Dictionary<SkinnedMeshRenderer, Skin> cache = new Dictionary<SkinnedMeshRenderer, Skin>();

	private Vector3 applied;

	private Camera view;

	public float DepthCorrection { get; private set; }

	private void OnEnable()
	{
		view = GetComponentInParent<Camera>();
	}

	private void Update()
	{
		if (!PauseMenu.isPaused && applied.sqrMagnitude > 0f)
		{
			base.transform.position -= applied;
			applied = Vector3.zero;
		}
	}

	private void LateUpdate()
	{
		if (!view || PauseMenu.isPaused)
		{
			return;
		}
		bool first = true;
		Bounds bounds = default(Bounds);
		CFSourceModelFx[] componentsInChildren = GetComponentsInChildren<CFSourceModelFx>();
		for (int i = 0; i < componentsInChildren.Length; i++)
		{
			Renderer[] componentsInChildren2 = componentsInChildren[i].GetComponentsInChildren<Renderer>();
			foreach (Renderer renderer in componentsInChildren2)
			{
				if (renderer is SkinnedMeshRenderer skinnedMeshRenderer && (bool)skinnedMeshRenderer.sharedMesh)
				{
					if (!cache.TryGetValue(skinnedMeshRenderer, out var skin))
					{
						Mesh sharedMesh = skinnedMeshRenderer.sharedMesh;
						skin = new Skin
						{
							vertices = sharedMesh.vertices,
							weights = sharedMesh.boneWeights,
							bind = sharedMesh.bindposes,
							bones = skinnedMeshRenderer.bones,
							matrices = new Matrix4x4[skinnedMeshRenderer.bones.Length]
						};
						cache[skinnedMeshRenderer] = skin;
					}
					if (skin.vertices.Length == skin.weights.Length && skin.bind.Length == skin.bones.Length)
					{
						for (int k = 0; k < skin.bones.Length; k++)
						{
							skin.matrices[k] = (skin.bones[k] ? (skin.bones[k].localToWorldMatrix * skin.bind[k]) : Matrix4x4.identity);
						}
						for (int l = 0; l < skin.vertices.Length; l++)
						{
							Vector3 p = skin.vertices[l];
							BoneWeight boneWeight = skin.weights[l];
							Vector3 result = Vector3.zero;
							Include(boneWeight.boneIndex0, boneWeight.weight0);
							Include(boneWeight.boneIndex1, boneWeight.weight1);
							Include(boneWeight.boneIndex2, boneWeight.weight2);
							Include(boneWeight.boneIndex3, boneWeight.weight3);
							Add(result);
							void Include(int b, float v)
							{
								if (v > 0f && b >= 0 && b < skin.matrices.Length)
								{
									result += skin.matrices[b].MultiplyPoint3x4(p) * v;
								}
							}
						}
						continue;
					}
				}
				Bounds bounds2 = renderer.bounds;
				for (int m = 0; m < 8; m++)
				{
					Add(bounds2.center + Vector3.Scale(bounds2.extents, new Vector3(((m & 1) != 0) ? 1 : (-1), ((m & 2) != 0) ? 1 : (-1), ((m & 4) != 0) ? 1 : (-1))));
				}
			}
		}
		if (first)
		{
			DepthCorrection = 0f;
			return;
		}
		float num = Mathf.Tan(view.fieldOfView * (MathF.PI / 180f) * 0.5f);
		float num2 = Mathf.Max(0.45f, bounds.extents.y / (num * 0.85f), bounds.extents.x / (num * view.aspect * 0.85f));
		DepthCorrection = Mathf.Max(0f, num2 - bounds.center.z, 0.1f - bounds.min.z);
		applied = view.transform.forward * DepthCorrection;
		base.transform.position += applied;
		void Add(Vector3 point)
		{
			point = view.transform.InverseTransformPoint(point);
			if (first)
			{
				bounds = new Bounds(point, Vector3.zero);
				first = false;
			}
			else
			{
				bounds.Encapsulate(point);
			}
		}
	}
}
