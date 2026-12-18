using System;
using System.Collections.Generic;
using System.Linq;
using CFZombiePort;
using UnityEngine;

namespace CFBots;

[DefaultExecutionOrder(1600)]
public sealed class CFBakedWorldSkin : MonoBehaviour
{
	private sealed class Part
	{
		public SkinnedMeshRenderer original;

		public Mesh mesh;

		public MeshRenderer baked;

		public bool enabled;

		public CFBoneTextureSkinning.SkinData data;
	}

	private readonly List<Part> parts = new List<Part>();

	private readonly HashSet<Renderer> controlled = new HashSet<Renderer>();

	private MaterialPropertyBlock block;

	private CFNanoActor actor;

	private CFNanoVisual visual;

	private CFCharacterPlayer native;

	private CFBoneTextureBank bank;

	private bool[] sparseMask;

	private bool fullySupported;

	public int ActiveParts { get; private set; }

	public int PartCount => parts.Count;

	public bool Controls(Renderer r)
	{
		if (ActiveParts > 0)
		{
			return controlled.Contains(r);
		}
		return false;
	}

	public void Initialize(CFNanoActor owner, GameObject template)
	{
		block = new MaterialPropertyBlock();
		actor = owner;
		visual = GetComponent<CFNanoVisual>();
		visual.BakedSkin = this;
		native = GetComponent<CFCharacterPlayer>();
		if (!native)
		{
			base.enabled = false;
			return;
		}
		bank = CFBoneTextureSkinning.Bank(template, native);
		int num = 0;
		SkinnedMeshRenderer[] componentsInChildren = GetComponentsInChildren<SkinnedMeshRenderer>();
		foreach (SkinnedMeshRenderer skinnedMeshRenderer in componentsInChildren)
		{
			CFLuBuRigPlayback component = GetComponent<CFLuBuRigPlayback>();
			if (((bool)component && !component.IsPrimarySurface(skinnedMeshRenderer)) || !skinnedMeshRenderer.enabled)
			{
				continue;
			}
			num++;
			CFBoneTextureSkinning.SkinData data = CFBoneTextureSkinning.Skin(skinnedMeshRenderer, template, native);
			if (data != null)
			{
				Material[] array = skinnedMeshRenderer.sharedMaterials.Select((Material m) => CFBoneTextureSkinning.MaterialFor(m, data, bank)).ToArray();
				if (!array.Any((Material m) => !m))
				{
					GameObject obj = new GameObject(skinnedMeshRenderer.name + " [GPU baked]");
					obj.layer = skinnedMeshRenderer.gameObject.layer;
					obj.transform.SetParent(base.transform, worldPositionStays: false);
					obj.AddComponent<MeshFilter>().sharedMesh = data.mesh;
					MeshRenderer meshRenderer = obj.AddComponent<MeshRenderer>();
					meshRenderer.sharedMaterials = array;
					meshRenderer.enabled = false;
					meshRenderer.shadowCastingMode = skinnedMeshRenderer.shadowCastingMode;
					meshRenderer.receiveShadows = skinnedMeshRenderer.receiveShadows;
					meshRenderer.lightProbeUsage = skinnedMeshRenderer.lightProbeUsage;
					meshRenderer.reflectionProbeUsage = skinnedMeshRenderer.reflectionProbeUsage;
					meshRenderer.probeAnchor = skinnedMeshRenderer.probeAnchor;
					controlled.Add(skinnedMeshRenderer);
					parts.Add(new Part
					{
						original = skinnedMeshRenderer,
						mesh = data.source,
						baked = meshRenderer,
						enabled = skinnedMeshRenderer.enabled,
						data = data
					});
				}
			}
		}
		fullySupported = num == parts.Count;
		sparseMask = visual.RequiredGameplayBones();
	}

	private void LateUpdate()
	{
		if (!native || !actor)
		{
			return;
		}
		string currentClip = native.CurrentClip;
		bool flag = currentClip != null && (currentClip.StartsWith("M-run", StringComparison.OrdinalIgnoreCase) || currentClip.StartsWith("M-walk", StringComparison.OrdinalIgnoreCase) || currentClip.StartsWith("M-idle", StringComparison.OrdinalIgnoreCase) || currentClip.StartsWith("M-c-", StringComparison.OrdinalIgnoreCase));
		bool flag2 = CFBoneTextureSkinning.Enabled && !actor.Hidden && base.gameObject.activeInHierarchy && !visual.HitReactionActive && flag;
		CFBoneTextureBank.Clip clip = (flag2 ? bank.Request(native.libraryIndex, native.clipIndex) : null);
		flag2 = flag2 && clip != null;
		if (!flag2)
		{
			visual.RestoreFullGpuFallbackPose();
		}
		ActiveParts = 0;
		bool flag3 = CFNanoUnityRules.ViewAlpha(actor, firstPerson: false) > 0f;
		foreach (Part part in parts)
		{
			if (!part.original || !part.baked)
			{
				continue;
			}
			if (flag2)
			{
				if (part.original.enabled)
				{
					part.original.enabled = false;
				}
				if ((bool)part.original.sharedMesh)
				{
					part.original.sharedMesh = null;
				}
				part.baked.enabled = flag3 && part.enabled;
				if (part.baked.enabled)
				{
					block.SetVector("_CFFrames", clip.At(native.TimeSeconds));
					part.baked.SetPropertyBlock(block);
					ActiveParts++;
				}
			}
			else
			{
				part.baked.enabled = false;
				if (!part.original.sharedMesh)
				{
					part.original.sharedMesh = part.mesh;
				}
				part.original.enabled = flag3 && part.enabled;
			}
		}
		native.CpuBoneMask = ((flag2 && fullySupported && flag && CFBoneTextureSkinning.SparseBones) ? sparseMask : null);
	}

	public object ValidateVertices()
	{
		if (bank == null || !native)
		{
			return new
			{
				ready = false
			};
		}
		CFBoneTextureBank.Clip clip = bank.Request(native.libraryIndex, native.clipIndex);
		if (clip == null)
		{
			return new
			{
				ready = false
			};
		}
		double num = 0.0;
		float num2 = 0f;
		int num3 = 0;
		Vector4 frame = clip.At(native.TimeSeconds);
		foreach (Part part in parts)
		{
			Part p = part;
			Vector3[] vertices = p.mesh.vertices;
			Matrix4x4[] binds = p.mesh.bindposes;
			Matrix4x4[] boneWorld = native.bones.Select((Transform b) => b.localToWorldMatrix).ToArray();
			int v;
			for (v = 0; v < vertices.Length; v += Mathf.Max(1, vertices.Length / 500))
			{
				BoneWeight boneWeight = p.data.weights[v];
				Vector3 expected = Vector3.zero;
				Vector3 actual = Vector3.zero;
				Add(boneWeight.boneIndex0, boneWeight.weight0);
				Add(boneWeight.boneIndex1, boneWeight.weight1);
				Add(boneWeight.boneIndex2, boneWeight.weight2);
				Add(boneWeight.boneIndex3, boneWeight.weight3);
				float num4 = Vector3.Distance(expected, actual);
				num += (double)num4;
				num2 = Mathf.Max(num2, num4);
				num3++;
				void Add(int bone, float weight)
				{
					if (!(weight <= 0f))
					{
						int num5 = p.data.remap[bone];
						expected += boneWorld[num5].MultiplyPoint3x4(binds[bone].MultiplyPoint3x4(vertices[v])) * weight;
						actual += base.transform.TransformPoint(bank.MatrixAt(num5, frame).MultiplyPoint3x4(binds[bone].MultiplyPoint3x4(vertices[v]))) * weight;
					}
				}
			}
		}
		return new
		{
			ready = true,
			samples = num3,
			maxMetres = num2,
			meanMetres = ((num3 > 0) ? (num / (double)num3) : 0.0)
		};
	}

	private void OnDisable()
	{
		if ((bool)visual)
		{
			visual.RestoreFullGpuFallbackPose();
		}
		if ((bool)native)
		{
			native.CpuBoneMask = null;
		}
		foreach (Part part in parts)
		{
			if ((bool)part.baked)
			{
				part.baked.enabled = false;
			}
			if ((bool)part.original)
			{
				part.original.sharedMesh = part.mesh;
				part.original.enabled = part.enabled;
			}
		}
		ActiveParts = 0;
	}
}
