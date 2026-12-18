using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CFBots;

public static class CFSeverMesh
{
	private struct Vertex
	{
		public Vector3 p;

		public Vector3 n;

		public Vector3 baked;

		public Vector2 uv;

		public BoneWeight w;

		public float score;
	}

	public sealed class Result
	{
		public Mesh remaining;

		public Mesh detached;
	}

	private sealed class Builder
	{
		private readonly bool baked;

		private readonly List<Vertex> vertices = new List<Vertex>();

		private readonly List<int>[] triangles;

		private readonly List<Vertex[]> seams = new List<Vertex[]>();

		private readonly Matrix4x4[] bind;

		public Builder(bool b, int materials, Matrix4x4[] poses)
		{
			baked = b;
			bind = poses;
			triangles = new List<int>[materials + 1];
			for (int i = 0; i < triangles.Length; i++)
			{
				triangles[i] = new List<int>();
			}
		}

		public void Triangle(Vertex a, Vertex b, Vertex c, int sm, bool keep)
		{
			Vertex[] array = new Vertex[3] { a, b, c };
			List<Vertex> list = new List<Vertex>(4);
			List<Vertex> list2 = new List<Vertex>(2);
			for (int i = 0; i < 3; i++)
			{
				Vertex vertex = array[i];
				Vertex b2 = array[(i + 1) % 3];
				bool num = (keep ? (vertex.score >= 0f) : (vertex.score <= 0f));
				bool flag = (keep ? (b2.score >= 0f) : (b2.score <= 0f));
				if (num)
				{
					list.Add(vertex);
				}
				if (num != flag)
				{
					Vertex item = Lerp(vertex, b2, vertex.score / (vertex.score - b2.score));
					list.Add(item);
					list2.Add(item);
				}
			}
			if (list.Count >= 3)
			{
				int count = vertices.Count;
				vertices.AddRange(list);
				for (int j = 1; j + 1 < list.Count; j++)
				{
					triangles[sm].AddRange(new int[3]
					{
						count,
						count + j,
						count + j + 1
					});
				}
				if (list2.Count == 2)
				{
					seams.Add(list2.ToArray());
				}
			}
		}

		public Mesh Finish(string name)
		{
			if (seams.Count > 0)
			{
				Vertex item = seams[0][0];
				item.p = (item.baked = Vector3.zero);
				foreach (Vertex[] seam in seams)
				{
					item.p += seam[0].p + seam[1].p;
					item.baked += seam[0].baked + seam[1].baked;
				}
				item.p /= (float)(seams.Count * 2);
				item.baked /= (float)(seams.Count * 2);
				foreach (Vertex[] seam2 in seams)
				{
					int count = vertices.Count;
					vertices.Add(item);
					vertices.Add(seam2[0]);
					vertices.Add(seam2[1]);
					triangles[triangles.Length - 1].AddRange(new int[6]
					{
						count,
						count + 1,
						count + 2,
						count,
						count + 2,
						count + 1
					});
				}
			}
			Mesh mesh = new Mesh
			{
				name = name
			};
			if (vertices.Count > 65535)
			{
				mesh.indexFormat = IndexFormat.UInt32;
			}
			Vector3[] array = new Vector3[vertices.Count];
			Vector3[] array2 = new Vector3[array.Length];
			Vector2[] array3 = new Vector2[array.Length];
			BoneWeight[] array4 = new BoneWeight[array.Length];
			for (int i = 0; i < array.Length; i++)
			{
				array[i] = (baked ? vertices[i].baked : vertices[i].p);
				array2[i] = vertices[i].n;
				array3[i] = vertices[i].uv;
				array4[i] = vertices[i].w;
			}
			mesh.vertices = array;
			mesh.uv = array3;
			mesh.normals = array2;
			if (!baked)
			{
				mesh.boneWeights = array4;
				mesh.bindposes = bind;
			}
			mesh.subMeshCount = triangles.Length;
			for (int j = 0; j < triangles.Length; j++)
			{
				mesh.SetTriangles(triangles[j], j);
			}
			mesh.RecalculateNormals();
			mesh.RecalculateBounds();
			return mesh;
		}
	}

	public static Mesh BakeWorld(SkinnedMeshRenderer renderer, Mesh source, Vector3 origin)
	{
		Mesh mesh = UnityEngine.Object.Instantiate(source);
		mesh.name = source.name + " world fragment";
		Matrix4x4[] matrices = new Matrix4x4[renderer.bones.Length];
		Matrix4x4[] bindposes = source.bindposes;
		for (int i = 0; i < matrices.Length; i++)
		{
			matrices[i] = renderer.bones[i].localToWorldMatrix * bindposes[i];
		}
		Vector3[] vertices = source.vertices;
		Vector3[] normals = source.normals;
		BoneWeight[] boneWeights = source.boneWeights;
		for (int j = 0; j < vertices.Length; j++)
		{
			Vector3 p = vertices[j];
			Vector3 n = normals[j];
			BoneWeight boneWeight = boneWeights[j];
			Vector3 point = Vector3.zero;
			Vector3 normal = Vector3.zero;
			Add(boneWeight.boneIndex0, boneWeight.weight0);
			Add(boneWeight.boneIndex1, boneWeight.weight1);
			Add(boneWeight.boneIndex2, boneWeight.weight2);
			Add(boneWeight.boneIndex3, boneWeight.weight3);
			vertices[j] = point - origin;
			normals[j] = normal.normalized;
			void Add(int bone, float weight)
			{
				if (!(weight <= 0f))
				{
					point += matrices[bone].MultiplyPoint3x4(p) * weight;
					normal += matrices[bone].MultiplyVector(n) * weight;
				}
			}
		}
		mesh.vertices = vertices;
		mesh.normals = normals;
		mesh.RecalculateBounds();
		return mesh;
	}

	private static BoneWeight Blend(BoneWeight a, BoneWeight b, float t)
	{
		Dictionary<int, float> weights = new Dictionary<int, float>();
		Add(a.boneIndex0, a.weight0 * (1f - t));
		Add(a.boneIndex1, a.weight1 * (1f - t));
		Add(a.boneIndex2, a.weight2 * (1f - t));
		Add(a.boneIndex3, a.weight3 * (1f - t));
		Add(b.boneIndex0, b.weight0 * t);
		Add(b.boneIndex1, b.weight1 * t);
		Add(b.boneIndex2, b.weight2 * t);
		Add(b.boneIndex3, b.weight3 * t);
		List<KeyValuePair<int, float>> list = new List<KeyValuePair<int, float>>(weights);
		list.Sort((KeyValuePair<int, float> x, KeyValuePair<int, float> y) => y.Value.CompareTo(x.Value));
		BoneWeight result = default(BoneWeight);
		float num = 0f;
		for (int num2 = 0; num2 < Mathf.Min(4, list.Count); num2++)
		{
			num += list[num2].Value;
		}
		for (int num3 = 0; num3 < Mathf.Min(4, list.Count); num3++)
		{
			int key = list[num3].Key;
			float num4 = list[num3].Value / num;
			if (num3 == 0)
			{
				result.boneIndex0 = key;
				result.weight0 = num4;
			}
			if (num3 == 1)
			{
				result.boneIndex1 = key;
				result.weight1 = num4;
			}
			if (num3 == 2)
			{
				result.boneIndex2 = key;
				result.weight2 = num4;
			}
			if (num3 == 3)
			{
				result.boneIndex3 = key;
				result.weight3 = num4;
			}
		}
		return result;
		void Add(int i, float w)
		{
			if (w > 0f)
			{
				weights.TryGetValue(i, out var value);
				weights[i] = value + w;
			}
		}
	}

	private static Vertex Lerp(Vertex a, Vertex b, float t)
	{
		return new Vertex
		{
			p = Vector3.Lerp(a.p, b.p, t),
			baked = Vector3.Lerp(a.baked, b.baked, t),
			n = Vector3.Lerp(a.n, b.n, t).normalized,
			uv = Vector2.Lerp(a.uv, b.uv, t),
			w = Blend(a.w, b.w, t),
			score = 0f
		};
	}

	public static Result Split(SkinnedMeshRenderer renderer, Func<string, bool> selected)
	{
		Mesh sharedMesh = renderer.sharedMesh;
		Vector3[] vertices = sharedMesh.vertices;
		Vector3[] array = vertices;
		Vector3[] normals = sharedMesh.normals;
		Vector2[] uv = sharedMesh.uv;
		BoneWeight[] boneWeights = sharedMesh.boneWeights;
		float[] array2 = new float[renderer.bones.Length];
		for (int i = 0; i < array2.Length; i++)
		{
			array2[i] = (selected(renderer.bones[i].name) ? 1 : 0);
		}
		Vertex[] array3 = new Vertex[vertices.Length];
		for (int j = 0; j < array3.Length; j++)
		{
			BoneWeight w = boneWeights[j];
			float score = array2[w.boneIndex0] * w.weight0 + array2[w.boneIndex1] * w.weight1 + array2[w.boneIndex2] * w.weight2 + array2[w.boneIndex3] * w.weight3 - 0.5f;
			array3[j] = new Vertex
			{
				p = vertices[j],
				baked = array[j],
				n = normals[j],
				uv = uv[j],
				w = w,
				score = score
			};
		}
		Builder builder = new Builder(b: false, sharedMesh.subMeshCount, sharedMesh.bindposes);
		Builder builder2 = new Builder(b: false, sharedMesh.subMeshCount, sharedMesh.bindposes);
		for (int k = 0; k < sharedMesh.subMeshCount; k++)
		{
			int[] triangles = sharedMesh.GetTriangles(k);
			for (int l = 0; l < triangles.Length; l += 3)
			{
				Vertex a = array3[triangles[l]];
				Vertex b = array3[triangles[l + 1]];
				Vertex c = array3[triangles[l + 2]];
				builder.Triangle(a, b, c, k, keep: false);
				builder2.Triangle(a, b, c, k, keep: true);
			}
		}
		return new Result
		{
			remaining = builder.Finish(sharedMesh.name + " severed"),
			detached = builder2.Finish(sharedMesh.name + " detached")
		};
	}
}
