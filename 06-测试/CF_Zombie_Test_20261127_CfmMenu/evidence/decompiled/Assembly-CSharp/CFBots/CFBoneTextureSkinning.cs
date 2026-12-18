using System;
using System.Collections.Generic;
using System.Linq;
using CFZombiePort;
using UnityEngine;

namespace CFBots;

[DefaultExecutionOrder(1500)]
public sealed class CFBoneTextureSkinning : MonoBehaviour
{
	internal sealed class SkinData
	{
		public Mesh source;

		public Mesh mesh;

		public Texture2D binds;

		public BoneWeight[] weights;

		public int[] remap;
	}

	private static CFBoneTextureSkinning active;

	private readonly Dictionary<GameObject, CFBoneTextureBank> banks = new Dictionary<GameObject, CFBoneTextureBank>();

	private readonly Dictionary<(Mesh, GameObject), SkinData> meshes = new Dictionary<(Mesh, GameObject), SkinData>();

	private readonly Dictionary<(Material, SkinData), Material> materials = new Dictionary<(Material, SkinData), Material>();

	public static bool Enabled { get; private set; }

	public static bool SparseBones { get; private set; }

	public static void SetEnabled(bool value, bool sparse = false)
	{
		Enabled = value;
		SparseBones = sparse;
		if (!value)
		{
			return;
		}
		Ensure();
		CFNanoActor[] array = UnityEngine.Object.FindObjectsByType<CFNanoActor>();
		foreach (CFNanoActor cFNanoActor in array)
		{
			if ((bool)cFNanoActor.Bot && cFNanoActor.Zombie && (bool)cFNanoActor.Visual)
			{
				Attach(cFNanoActor.Visual, cFNanoActor.ZombieStage?.body);
			}
		}
	}

	public static void Attach(CFNanoVisual visual, GameObject template)
	{
		if (Enabled && (bool)visual && (bool)template)
		{
			CFNanoActor componentInParent = visual.GetComponentInParent<CFNanoActor>();
			if ((bool)componentInParent && (bool)componentInParent.Bot && componentInParent.Zombie && !(componentInParent.GetComponent<CFZombieSpecialSkills>()?.AppearanceOverride != null) && !visual.GetComponent<CFBakedWorldSkin>())
			{
				Ensure();
				visual.gameObject.AddComponent<CFBakedWorldSkin>().Initialize(componentInParent, template);
			}
		}
	}

	private static void Ensure()
	{
		if (!active)
		{
			active = new GameObject("CF shared bone texture cache").AddComponent<CFBoneTextureSkinning>();
		}
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void Reset()
	{
		Enabled = PlayerPrefs.GetInt("CFNano.BoneMatrixBake.Experimental", 0) != 0;
		SparseBones = Enabled;
		active = null;
	}

	internal static CFBoneTextureBank Bank(GameObject template, CFCharacterPlayer source)
	{
		Ensure();
		if (!active.banks.TryGetValue(template, out var value))
		{
			value = new CFBoneTextureBank(template, source);
			active.banks[template] = value;
		}
		return value;
	}

	internal static SkinData Skin(SkinnedMeshRenderer source, GameObject template, CFCharacterPlayer rig)
	{
		Ensure();
		(Mesh, GameObject) key = (source.sharedMesh, template);
		if (active.meshes.TryGetValue(key, out var value))
		{
			return value;
		}
		if (!source.sharedMesh || !source.sharedMesh.isReadable || source.sharedMesh.blendShapeCount > 0)
		{
			return null;
		}
		Transform[] bones = source.bones;
		Matrix4x4[] bindposes = source.sharedMesh.bindposes;
		if (bones.Length != bindposes.Length)
		{
			return null;
		}
		int[] array = new int[bones.Length];
		for (int i = 0; i < array.Length; i++)
		{
			array[i] = Array.IndexOf(rig.bones, bones[i]);
			if (array[i] < 0)
			{
				return null;
			}
		}
		BoneWeight[] boneWeights = source.sharedMesh.boneWeights;
		if (boneWeights.Length != source.sharedMesh.vertexCount)
		{
			return null;
		}
		Mesh mesh = UnityEngine.Object.Instantiate(source.sharedMesh);
		mesh.name = source.sharedMesh.name + " [bone texture static]";
		mesh.hideFlags = HideFlags.DontSave;
		Vector4[] array2 = new Vector4[boneWeights.Length];
		Vector4[] array3 = new Vector4[boneWeights.Length];
		for (int j = 0; j < boneWeights.Length; j++)
		{
			BoneWeight boneWeight = boneWeights[j];
			array2[j] = new Vector4(boneWeight.boneIndex0, boneWeight.boneIndex1, boneWeight.boneIndex2, boneWeight.boneIndex3);
			array3[j] = new Vector4(boneWeight.weight0, boneWeight.weight1, boneWeight.weight2, boneWeight.weight3);
		}
		mesh.SetUVs(3, array2);
		mesh.SetUVs(4, array3);
		mesh.bounds = new Bounds(new Vector3(0f, 1f, 0f), Vector3.one * 8f);
		Texture2D texture2D = new Texture2D(4, bindposes.Length, TextureFormat.RGBAHalf, mipChain: false, linear: true)
		{
			name = "CF mesh bind matrices " + source.sharedMesh.name,
			filterMode = FilterMode.Point,
			wrapMode = TextureWrapMode.Clamp,
			hideFlags = HideFlags.DontSave
		};
		Color[] array4 = new Color[bindposes.Length * 4];
		for (int k = 0; k < bindposes.Length; k++)
		{
			for (int l = 0; l < 3; l++)
			{
				array4[k * 4 + l] = bindposes[k].GetRow(l);
			}
			array4[k * 4 + 3] = new Color(array[k], 0f, 0f, 0f);
		}
		texture2D.SetPixels(array4);
		texture2D.Apply(updateMipmaps: false, makeNoLongerReadable: false);
		value = new SkinData
		{
			source = source.sharedMesh,
			mesh = mesh,
			binds = texture2D,
			weights = boneWeights,
			remap = array
		};
		active.meshes[key] = value;
		return value;
	}

	internal static Material MaterialFor(Material source, SkinData skin, CFBoneTextureBank bank)
	{
		Ensure();
		if (!source || (source.shader.name != "CF/Zombie Cutout" && source.shader.name != "Universal Render Pipeline/Unlit"))
		{
			return null;
		}
		(Material, SkinData) key = (source, skin);
		if (active.materials.TryGetValue(key, out var value))
		{
			return value;
		}
		Shader shader = Shader.Find("CF/Baked Zombie Cutout");
		if (!shader || !shader.isSupported)
		{
			return null;
		}
		value = new Material(shader)
		{
			name = source.name + " [baked bones]",
			enableInstancing = true,
			hideFlags = HideFlags.DontSave,
			renderQueue = source.renderQueue
		};
		value.CopyPropertiesFromMaterial(source);
		if (source.shader.name == "Universal Render Pipeline/Unlit")
		{
			value.SetTexture("_MainTex", source.GetTexture("_BaseMap"));
			value.SetTextureScale("_MainTex", source.GetTextureScale("_BaseMap"));
			value.SetTextureOffset("_MainTex", source.GetTextureOffset("_BaseMap"));
			value.SetColor("_Color", source.GetColor("_BaseColor"));
			value.SetFloat("_Cutoff", source.IsKeywordEnabled("_ALPHATEST_ON") ? source.GetFloat("_Cutoff") : 0f);
			value.SetFloat("_CFUnlit", 1f);
		}
		value.enableInstancing = true;
		value.SetTexture("_CFAnimTex", bank.atlas);
		value.SetTexture("_CFBindTex", skin.binds);
		active.materials[key] = value;
		return value;
	}

	public static object Stats()
	{
		CFBakedWorldSkin[] array = UnityEngine.Object.FindObjectsByType<CFBakedWorldSkin>();
		return new
		{
			enabled = Enabled,
			sparse = SparseBones,
			rigs = (active ? active.banks.Count : 0),
			clips = (active ? active.banks.Values.Sum((CFBoneTextureBank b) => b.ClipCount) : 0),
			pending = (active ? active.banks.Values.Sum((CFBoneTextureBank b) => b.PendingCount) : 0),
			matrixTextureBytes = (active ? (active.banks.Values.Sum((CFBoneTextureBank b) => b.TextureBytes) + active.meshes.Values.Sum((SkinData s) => (long)s.binds.width * (long)s.binds.height * 8)) : 0),
			adapters = array.Length,
			activeParts = array.Sum((CFBakedWorldSkin a) => a.ActiveParts),
			convertedParts = array.Sum((CFBakedWorldSkin a) => a.PartCount)
		};
	}

	private void Update()
	{
		if (!Enabled)
		{
			return;
		}
		float num = Time.realtimeSinceStartup + 0.001f;
		foreach (CFBoneTextureBank value in banks.Values)
		{
			while (Time.realtimeSinceStartup < num && value.Step())
			{
			}
			if (Time.realtimeSinceStartup >= num)
			{
				break;
			}
		}
	}

	private void OnDestroy()
	{
		foreach (Material value in materials.Values)
		{
			if ((bool)value)
			{
				UnityEngine.Object.Destroy(value);
			}
		}
		foreach (SkinData value2 in meshes.Values)
		{
			if ((bool)value2.mesh)
			{
				UnityEngine.Object.Destroy(value2.mesh);
			}
			if ((bool)value2.binds)
			{
				UnityEngine.Object.Destroy(value2.binds);
			}
		}
		foreach (CFBoneTextureBank value3 in banks.Values)
		{
			value3.Dispose();
		}
		if (active == this)
		{
			active = null;
		}
	}
}
