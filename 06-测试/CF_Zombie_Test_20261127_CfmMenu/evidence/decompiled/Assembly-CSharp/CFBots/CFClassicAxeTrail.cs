using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CFZombiePort;
using UnityEngine;
using UnityEngine.Rendering;
using cowsins;

namespace CFBots;

[DefaultExecutionOrder(1620)]
public sealed class CFClassicAxeTrail : MonoBehaviour
{
	private struct Stamp
	{
		public Vector3 a;

		public Vector3 b;

		public float time;
	}

	private sealed class Blade
	{
		public Transform bone;

		public Vector3 a;

		public Vector3 b;

		public Mesh mesh;

		public MeshRenderer renderer;

		public readonly List<Stamp> stamps = new List<Stamp>(32);

		public readonly List<Vector3> vertices = new List<Vector3>(64);

		public readonly List<Color> colors = new List<Color>(64);

		public readonly List<Vector2> uv = new List<Vector2>(64);

		public readonly List<int> triangles = new List<int>(192);
	}

	private readonly List<Blade> blades = new List<Blade>();

	private readonly List<Vector2> windows = new List<Vector2>();

	private CFNativeWeaponPlayer native;

	private CFCharacterPlayer body;

	private CFNanoActor actor;

	private Transform frame;

	private string clip;

	private bool heavy;

	public int BladeCount => blades.Count;

	public int VisibleStrips => blades.Count((Blade b) => (bool)b.renderer && b.renderer.enabled);

	public int VertexCount => blades.Sum((Blade b) => b.mesh ? b.mesh.vertexCount : 0);

	public int DamageWindows => windows.Count;

	public bool WorldTimingFallback { get; private set; }

	private void OnEnable()
	{
		if (Application.isPlaying)
		{
			native = GetComponent<CFNativeWeaponPlayer>();
			if ((bool)native)
			{
				Camera componentInParent = GetComponentInParent<Camera>();
				frame = (componentInParent ? componentInParent.transform : base.transform);
				Build();
				native.AnimationCycleStarted += Cycle;
				Cycle(native.currentAnimation);
			}
		}
	}

	public void InitializeWorld(CFNanoActor owner)
	{
		actor = owner;
		body = GetComponent<CFCharacterPlayer>();
		if (blades.Count == 0)
		{
			frame = owner.Mode.transform;
			Build();
		}
	}

	private static Vector3 Axis(Vector3 s)
	{
		if (!(s.y >= s.x) || !(s.y >= s.z))
		{
			if (!(s.x >= s.z))
			{
				return Vector3.forward;
			}
			return Vector3.right;
		}
		return Vector3.up;
	}

	private void Build()
	{
		Material material = CFClassicHeroFxAssets.Load()?.axeTrail;
		if (!material || !frame)
		{
			return;
		}
		Renderer[] componentsInChildren = GetComponentsInChildren<Renderer>();
		foreach (Renderer renderer in componentsInChildren)
		{
			Texture texture = (renderer.sharedMaterial ? (renderer.sharedMaterial.GetTexture("_BaseMap") ?? renderer.sharedMaterial.mainTexture) : null);
			if (!texture || texture.name.IndexOf("hero-axe", StringComparison.OrdinalIgnoreCase) < 0)
			{
				continue;
			}
			Mesh mesh = null;
			Transform transform = renderer.transform;
			Matrix4x4 bind = Matrix4x4.identity;
			if (renderer is SkinnedMeshRenderer skinnedMeshRenderer)
			{
				mesh = skinnedMeshRenderer.sharedMesh;
				if (!mesh)
				{
					continue;
				}
				BoneWeight[] boneWeights = mesh.boneWeights;
				if (boneWeights.Length != 0 && skinnedMeshRenderer.bones.Length != 0)
				{
					float[] array = new float[skinnedMeshRenderer.bones.Length];
					BoneWeight[] array2 = boneWeights;
					for (int j = 0; j < array2.Length; j++)
					{
						BoneWeight boneWeight = array2[j];
						array[boneWeight.boneIndex0] += boneWeight.weight0;
						array[boneWeight.boneIndex1] += boneWeight.weight1;
						array[boneWeight.boneIndex2] += boneWeight.weight2;
						array[boneWeight.boneIndex3] += boneWeight.weight3;
					}
					int num = Array.IndexOf(array, array.Max());
					transform = skinnedMeshRenderer.bones[num];
					bind = mesh.bindposes[num];
				}
			}
			else
			{
				mesh = renderer.GetComponent<MeshFilter>()?.sharedMesh;
			}
			if (!mesh || !transform)
			{
				continue;
			}
			Vector3[] array3 = mesh.vertices.Select((Vector3 v) => bind.MultiplyPoint3x4(v)).ToArray();
			Vector3 widthAxis;
			if (array3.Length != 0)
			{
				Bounds bounds = new Bounds(array3[0], Vector3.zero);
				Vector3[] array4 = array3;
				foreach (Vector3 point in array4)
				{
					bounds.Encapsulate(point);
				}
				Vector3 lengthAxis = Axis(bounds.size);
				Vector3 s = bounds.size - Vector3.Scale(bounds.size, lengthAxis);
				widthAxis = Axis(s);
				float half = Vector3.Dot(bounds.extents, lengthAxis);
				float center = Vector3.Dot(bounds.center, lengthAxis);
				Vector3[] array5 = array3.Where((Vector3 v) => Vector3.Dot(v, lengthAxis) < center - half * 0.4f).ToArray();
				Vector3[] array6 = array3.Where((Vector3 v) => Vector3.Dot(v, lengthAxis) > center + half * 0.4f).ToArray();
				Vector3[] array7 = ((Width(array6) >= Width(array5)) ? array6 : array5);
				if (array7.Length == 0)
				{
					array7 = array3;
				}
				Bounds bounds2 = new Bounds(array7[0], Vector3.zero);
				array4 = array7;
				foreach (Vector3 point2 in array4)
				{
					bounds2.Encapsulate(point2);
				}
				Vector3 center2 = bounds2.center;
				float num2 = Vector3.Dot(bounds2.extents, widthAxis) * 0.8f;
				GameObject obj = new GameObject("CF classic axe sweep " + blades.Count);
				obj.layer = renderer.gameObject.layer;
				obj.transform.SetParent(frame, worldPositionStays: false);
				MeshFilter meshFilter = obj.AddComponent<MeshFilter>();
				Mesh mesh2 = new Mesh
				{
					name = "Classic axe pose ribbon"
				};
				mesh2.MarkDynamic();
				meshFilter.sharedMesh = mesh2;
				MeshRenderer meshRenderer = obj.AddComponent<MeshRenderer>();
				meshRenderer.sharedMaterial = material;
				meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
				meshRenderer.receiveShadows = false;
				meshRenderer.enabled = false;
				blades.Add(new Blade
				{
					bone = transform,
					a = center2 - widthAxis * num2,
					b = center2 + widthAxis * num2,
					mesh = mesh2,
					renderer = meshRenderer
				});
			}
			float Width(Vector3[] set)
			{
				if (set.Length == 0)
				{
					return 0f;
				}
				return set.Max((Vector3 v) => Vector3.Dot(v, widthAxis)) - set.Min((Vector3 v) => Vector3.Dot(v, widthAxis));
			}
		}
	}

	private void ResetClip(string name)
	{
		clip = name;
		heavy = (name ?? "").IndexOf("bigshot", StringComparison.OrdinalIgnoreCase) >= 0;
		windows.Clear();
		WorldTimingFallback = false;
		foreach (Blade blade in blades)
		{
			blade.stamps.Clear();
			if ((bool)blade.mesh)
			{
				blade.mesh.Clear();
			}
			if ((bool)blade.renderer)
			{
				blade.renderer.enabled = false;
			}
		}
	}

	private void AddWindow(float time)
	{
		windows.Add(new Vector2(Mathf.Max(0f, time - 0.12f), time + 0.1f));
	}

	private void Cycle(string name)
	{
		ResetClip(name);
		if (!native || name == null || (!name.StartsWith("combo", StringComparison.OrdinalIgnoreCase) && !heavy))
		{
			return;
		}
		CFSourceAnimation cFSourceAnimation = native.motion.animations.FirstOrDefault((CFSourceAnimation a) => a.name == name);
		if (cFSourceAnimation == null)
		{
			return;
		}
		for (int num = 0; num < cFSourceAnimation.events.Length; num++)
		{
			if (cFSourceAnimation.events[num].IndexOf("KnifeAttack", StringComparison.OrdinalIgnoreCase) >= 0)
			{
				AddWindow((float)cFSourceAnimation.times[num] * 0.001f);
			}
		}
	}

	private void WorldClip()
	{
		ResetClip(body.CurrentClip);
		if (clip == null || clip.IndexOf("dual_axe", StringComparison.OrdinalIgnoreCase) < 0 || (!clip.Contains("combo") && !heavy))
		{
			return;
		}
		try
		{
			using BinaryReader binaryReader = new BinaryReader(new MemoryStream(body.libraries[body.libraryIndex].clips[body.clipIndex].bytes));
			CFCharacterPlayer.ReadString(binaryReader);
			int num = binaryReader.ReadInt32();
			int[] array = new int[num];
			for (int i = 0; i < num; i++)
			{
				array[i] = binaryReader.ReadInt32();
			}
			binaryReader.BaseStream.Position += 12L;
			int num2 = binaryReader.ReadInt32();
			for (int j = 0; j < num2; j++)
			{
				for (int k = 0; k < 2; k++)
				{
					int num3 = binaryReader.ReadInt32();
					binaryReader.BaseStream.Position += (long)num3 * 4L;
				}
			}
			int num4 = binaryReader.ReadInt32();
			for (int l = 0; l < num4; l++)
			{
				string text = CFCharacterPlayer.ReadString(binaryReader);
				if (l < array.Length && text.IndexOf("KnifeAttack", StringComparison.OrdinalIgnoreCase) >= 0)
				{
					AddWindow((float)array[l] * 0.001f);
				}
			}
		}
		catch (EndOfStreamException)
		{
		}
		if (windows.Count == 0)
		{
			WorldTimingFallback = true;
			float time = body.Duration * (heavy ? 0.56f : 0.4f);
			AddWindow(time);
			if (!heavy)
			{
				AddWindow(body.Duration * 0.61f);
			}
		}
	}

	private void LateUpdate()
	{
		if (PauseMenu.isPaused || !frame)
		{
			return;
		}
		if ((bool)body && body.CurrentClip != clip)
		{
			WorldClip();
		}
		float time = (native ? native.sourceTime : (body ? body.TimeSeconds : 0f));
		bool flag = windows.Any((Vector2 w) => time >= w.x && time <= w.y) && (!actor || actor.Alive);
		float ttl = (heavy ? 0.17f : 0.12f);
		foreach (Blade blade in blades)
		{
			if (!blade.bone || !blade.renderer)
			{
				continue;
			}
			Vector3 vector = frame.InverseTransformPoint(blade.bone.TransformPoint(blade.a));
			Vector3 b = frame.InverseTransformPoint(blade.bone.TransformPoint(blade.b));
			if (flag && (blade.stamps.Count == 0 || (vector - blade.stamps[blade.stamps.Count - 1].a).sqrMagnitude > 1E-06f))
			{
				blade.stamps.Add(new Stamp
				{
					a = vector,
					b = b,
					time = Time.time
				});
				if (blade.stamps.Count > 24)
				{
					blade.stamps.RemoveAt(0);
				}
			}
			blade.stamps.RemoveAll((Stamp s) => Time.time - s.time > ttl);
			blade.vertices.Clear();
			blade.colors.Clear();
			blade.uv.Clear();
			blade.triangles.Clear();
			for (int num = 0; num < blade.stamps.Count; num++)
			{
				Stamp stamp = blade.stamps[num];
				float num2 = Mathf.Pow(Mathf.Clamp01(1f - (Time.time - stamp.time) / ttl), 2f);
				Color item = (heavy ? new Color(1f, 0.9f, 0.7f, num2 * 0.48f) : new Color(0.9f, 0.95f, 1f, num2 * 0.34f));
				blade.vertices.Add(stamp.a);
				blade.vertices.Add(stamp.b);
				blade.colors.Add(item);
				blade.colors.Add(item);
				blade.uv.Add(new Vector2((float)num / 24f, 0f));
				blade.uv.Add(new Vector2((float)num / 24f, 1f));
				if (num > 0)
				{
					int num3 = num * 2;
					blade.triangles.AddRange(new int[6]
					{
						num3 - 2,
						num3 - 1,
						num3,
						num3,
						num3 - 1,
						num3 + 1
					});
				}
			}
			blade.mesh.Clear();
			if (blade.vertices.Count >= 4)
			{
				blade.mesh.SetVertices(blade.vertices);
				blade.mesh.SetColors(blade.colors);
				blade.mesh.SetUVs(0, blade.uv);
				blade.mesh.SetTriangles(blade.triangles, 0);
				blade.mesh.RecalculateBounds();
				blade.renderer.enabled = true;
			}
			else
			{
				blade.renderer.enabled = false;
			}
		}
	}

	private void OnDisable()
	{
		if ((bool)native)
		{
			native.AnimationCycleStarted -= Cycle;
		}
		foreach (Blade blade in blades)
		{
			if ((bool)blade.renderer)
			{
				blade.renderer.enabled = false;
				UnityEngine.Object.Destroy(blade.renderer.gameObject);
			}
			if ((bool)blade.mesh)
			{
				UnityEngine.Object.Destroy(blade.mesh);
			}
		}
		blades.Clear();
		windows.Clear();
	}
}
