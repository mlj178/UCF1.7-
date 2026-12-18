using System.Linq;
using UnityEngine;

namespace CFBots;

public sealed class CFBladeAuraEmitterFit : MonoBehaviour
{
	public void Fit(Transform bone)
	{
		CFNativeWeaponPlayer componentInParent = bone.GetComponentInParent<CFNativeWeaponPlayer>();
		if (!componentInParent)
		{
			return;
		}
		SkinnedMeshRenderer skinnedMeshRenderer = componentInParent.GetComponentsInChildren<SkinnedMeshRenderer>().FirstOrDefault(delegate(SkinnedMeshRenderer s)
		{
			CFAllMeshSource component = s.GetComponent<CFAllMeshSource>();
			return (object)component != null && component.handRole == 0 && s.bones.Contains(bone) && s.sharedMesh.boneWeights.Any((BoneWeight w) => w.weight0 > 0.5f && s.bones[w.boneIndex0] == bone);
		});
		if (!skinnedMeshRenderer)
		{
			return;
		}
		Mesh source = skinnedMeshRenderer.sharedMesh;
		Matrix4x4[] matrices = skinnedMeshRenderer.bones.Select((Transform b, int num4) => bone.worldToLocalMatrix * b.localToWorldMatrix * source.bindposes[num4]).ToArray();
		Vector3[] vs = source.vertices;
		BoneWeight[] boneWeights = source.boneWeights;
		Bounds bounds = default(Bounds);
		bool flag = true;
		int i;
		Vector3 p;
		for (i = 0; i < vs.Length; i++)
		{
			BoneWeight boneWeight = boneWeights[i];
			p = Vector3.zero;
			Add(boneWeight.boneIndex0, boneWeight.weight0);
			Add(boneWeight.boneIndex1, boneWeight.weight1);
			Add(boneWeight.boneIndex2, boneWeight.weight2);
			Add(boneWeight.boneIndex3, boneWeight.weight3);
			if (flag)
			{
				bounds = new Bounds(p, Vector3.zero);
				flag = false;
			}
			else
			{
				bounds.Encapsulate(p);
			}
		}
		base.transform.localPosition = Vector3.zero;
		base.transform.localRotation = Quaternion.identity;
		float num = Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z));
		ParticleSystem[] componentsInChildren = GetComponentsInChildren<ParticleSystem>(includeInactive: true);
		foreach (ParticleSystem particleSystem in componentsInChildren)
		{
			particleSystem.Stop(withChildren: false, ParticleSystemStopBehavior.StopEmittingAndClear);
			ParticleSystem.ShapeModule shape = particleSystem.shape;
			shape.position = particleSystem.transform.InverseTransformPoint(bone.TransformPoint(bounds.center));
			shape.rotation = Vector3.zero;
			float num3 = Mathf.Max(0.0001f, shape.radius * 2f);
			shape.scale = new Vector3(Mathf.Max(0.7f, bounds.size.x / num3), Mathf.Max(0.7f, bounds.size.y / num3), Mathf.Max(0.7f, bounds.size.z / num3));
			ParticleSystem.MainModule main = particleSystem.main;
			main.simulationSpace = ParticleSystemSimulationSpace.Local;
			if (main.startSize.mode == ParticleSystemCurveMode.Constant)
			{
				main.startSize = Mathf.Min(main.startSize.constant, num * 0.18f);
			}
			particleSystem.Play(withChildren: false);
		}
		void Add(int b, float weight)
		{
			if (weight > 0f)
			{
				p += matrices[b].MultiplyPoint3x4(vs[i]) * weight;
			}
		}
	}
}
