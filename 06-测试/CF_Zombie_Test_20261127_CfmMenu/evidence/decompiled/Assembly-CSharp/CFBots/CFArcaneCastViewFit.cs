using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using cowsins;

namespace CFBots;

[DefaultExecutionOrder(1550)]
public sealed class CFArcaneCastViewFit : MonoBehaviour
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

	private void LateUpdate()
	{
		Camera componentInParent = GetComponentInParent<Camera>();
		if (!componentInParent || PauseMenu.isPaused)
		{
			return;
		}
		bool flag = true;
		Bounds bounds = default(Bounds);
		foreach (SkinnedMeshRenderer item in from r in GetComponentsInChildren<SkinnedMeshRenderer>()
			where r.enabled
			select r)
		{
			if (!cache.TryGetValue(item, out var value))
			{
				Mesh sharedMesh = item.sharedMesh;
				value = new Skin
				{
					vertices = sharedMesh.vertices,
					weights = sharedMesh.boneWeights,
					bind = sharedMesh.bindposes,
					bones = item.bones,
					matrices = new Matrix4x4[item.bones.Length]
				};
				cache[item] = value;
			}
			Vector3[] vertices = value.vertices;
			BoneWeight[] weights = value.weights;
			Matrix4x4[] matrices = value.matrices;
			for (int num = 0; num < matrices.Length; num++)
			{
				matrices[num] = componentInParent.transform.worldToLocalMatrix * value.bones[num].localToWorldMatrix * value.bind[num];
			}
			for (int num2 = 0; num2 < vertices.Length; num2++)
			{
				BoneWeight boneWeight = weights[num2];
				Vector3 point = vertices[num2];
				Vector3 vector = matrices[boneWeight.boneIndex0].MultiplyPoint3x4(point) * boneWeight.weight0 + matrices[boneWeight.boneIndex1].MultiplyPoint3x4(point) * boneWeight.weight1 + matrices[boneWeight.boneIndex2].MultiplyPoint3x4(point) * boneWeight.weight2 + matrices[boneWeight.boneIndex3].MultiplyPoint3x4(point) * boneWeight.weight3;
				if (flag)
				{
					bounds = new Bounds(vector, Vector3.zero);
					flag = false;
				}
				else
				{
					bounds.Encapsulate(vector);
				}
			}
		}
		if (!flag)
		{
			float num3 = Mathf.Tan(componentInParent.fieldOfView * (MathF.PI / 180f) * 0.5f);
			float num4 = Mathf.Max(0.2f - bounds.min.z, bounds.extents.y / (num3 * 0.65f) - bounds.center.z, bounds.extents.x / (num3 * componentInParent.aspect * 0.65f) - bounds.center.z);
			if (num4 > 0f)
			{
				base.transform.position += componentInParent.transform.forward * num4;
			}
			float num5 = Mathf.Min(0f, (0f - (bounds.center.z + Mathf.Max(0f, num4))) * num3 * 1.35f - bounds.min.y);
			base.transform.position += componentInParent.transform.up * num5;
		}
	}
}
