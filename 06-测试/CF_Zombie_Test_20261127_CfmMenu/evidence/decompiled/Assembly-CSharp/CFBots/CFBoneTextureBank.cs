using System;
using System.Collections.Generic;
using CFZombiePort;
using UnityEngine;

namespace CFBots;

public sealed class CFBoneTextureBank : IDisposable
{
	public sealed class Clip
	{
		public int first;

		public int frames;

		public float duration;

		public Vector4 At(float time)
		{
			float num = ((duration > 0f) ? (Mathf.Clamp01(time / duration) * (float)(frames - 1)) : 0f);
			int num2 = Mathf.FloorToInt(num);
			return new Vector4(first + num2, first + Mathf.Min(num2 + 1, frames - 1), num - (float)num2, 0f);
		}
	}

	public readonly GameObject template;

	public readonly Texture2D atlas;

	public readonly int bones;

	private readonly GameObject scratch;

	private readonly CFCharacterPlayer sampler;

	private readonly Dictionary<Vector2Int, Clip> clips = new Dictionary<Vector2Int, Clip>();

	private readonly Queue<Vector2Int> requests = new Queue<Vector2Int>();

	private readonly HashSet<Vector2Int> queued = new HashSet<Vector2Int>();

	private Color[] pixels;

	private int rows;

	private int capacity;

	private Clip working;

	private Vector2Int workingKey;

	private int sample;

	public int ClipCount => clips.Count;

	public int PendingCount => requests.Count + ((working != null) ? 1 : 0);

	public long TextureBytes => (long)atlas.width * (long)atlas.height * 8;

	public CFBoneTextureBank(GameObject source, CFCharacterPlayer native)
	{
		CFCharacterPlayer native2 = native;
		base._002Ector();
		CFBoneTextureBank cFBoneTextureBank = this;
		template = source;
		bones = native2.bones.Length;
		capacity = 64;
		atlas = new Texture2D(bones * 3, capacity, TextureFormat.RGBAHalf, mipChain: false, linear: true)
		{
			name = "CF shared bone atlas " + source.name,
			filterMode = FilterMode.Point,
			wrapMode = TextureWrapMode.Clamp,
			hideFlags = HideFlags.DontSave
		};
		pixels = new Color[bones * 3 * capacity];
		atlas.SetPixels(pixels);
		atlas.Apply(updateMipmaps: false, makeNoLongerReadable: false);
		scratch = new GameObject("CF bone bake scratch " + source.name)
		{
			hideFlags = HideFlags.HideAndDontSave
		};
		scratch.SetActive(value: false);
		Dictionary<Transform, Transform> map = new Dictionary<Transform, Transform> { { native2.transform, scratch.transform } };
		sampler = scratch.AddComponent<CFCharacterPlayer>();
		sampler.enabled = false;
		sampler.playAutomatically = false;
		sampler.libraries = native2.libraries;
		sampler.flags = native2.flags;
		sampler.bindPositions = native2.bindPositions;
		sampler.bindRotations = native2.bindRotations;
		sampler.bones = new Transform[bones];
		for (int i = 0; i < bones; i++)
		{
			sampler.bones[i] = Clone(native2.bones[i]);
		}
		Transform Clone(Transform t)
		{
			if (map.TryGetValue(t, out var value))
			{
				return value;
			}
			if (!t || !t.IsChildOf(native2.transform))
			{
				return scratch.transform;
			}
			Transform parent = Clone(t.parent);
			value = new GameObject(t.name).transform;
			value.SetParent(parent, worldPositionStays: false);
			value.localPosition = t.localPosition;
			value.localRotation = t.localRotation;
			value.localScale = t.localScale;
			map[t] = value;
			return value;
		}
	}

	public Clip Request(int library, int animation)
	{
		Vector2Int vector2Int = new Vector2Int(library, animation);
		if (clips.TryGetValue(vector2Int, out var value))
		{
			return value;
		}
		if (queued.Add(vector2Int))
		{
			requests.Enqueue(vector2Int);
		}
		return null;
	}

	public bool Step()
	{
		if (working == null)
		{
			if (requests.Count == 0)
			{
				return false;
			}
			workingKey = requests.Dequeue();
			sampler.Play(workingKey.x, workingKey.y);
			working = new Clip
			{
				first = rows,
				duration = sampler.Duration,
				frames = Mathf.Max(2, Mathf.CeilToInt(sampler.Duration * 60f) + 1)
			};
			int num = rows + working.frames;
			if (num > SystemInfo.maxTextureSize)
			{
				queued.Remove(workingKey);
				working = null;
				return false;
			}
			if (num > capacity)
			{
				capacity = Mathf.NextPowerOfTwo(num);
				Array.Resize(ref pixels, bones * 3 * capacity);
			}
			sample = 0;
		}
		float seconds = working.duration * (float)sample / (float)(working.frames - 1);
		sampler.Sample(seconds);
		for (int i = 0; i < bones; i++)
		{
			Matrix4x4 localToWorldMatrix = sampler.bones[i].localToWorldMatrix;
			int num2 = ((working.first + sample) * bones + i) * 3;
			pixels[num2] = localToWorldMatrix.GetRow(0);
			pixels[num2 + 1] = localToWorldMatrix.GetRow(1);
			pixels[num2 + 2] = localToWorldMatrix.GetRow(2);
		}
		sample++;
		if (sample >= working.frames)
		{
			if (atlas.height != capacity)
			{
				atlas.Reinitialize(bones * 3, capacity, TextureFormat.RGBAHalf, hasMipMap: false);
			}
			atlas.SetPixels(pixels);
			atlas.Apply(updateMipmaps: false, makeNoLongerReadable: false);
			rows += working.frames;
			clips[workingKey] = working;
			queued.Remove(workingKey);
			working = null;
		}
		return true;
	}

	public Matrix4x4 MatrixAt(int bone, Vector4 frame)
	{
		Matrix4x4 result = default(Matrix4x4);
		for (int i = 0; i < 3; i++)
		{
			Color pixel = atlas.GetPixel(bone * 3 + i, (int)frame.x);
			Color pixel2 = atlas.GetPixel(bone * 3 + i, (int)frame.y);
			result.SetRow(i, Vector4.Lerp((Vector4)pixel, (Vector4)pixel2, frame.z));
		}
		result.SetRow(3, new Vector4(0f, 0f, 0f, 1f));
		return result;
	}

	public void Dispose()
	{
		if ((bool)scratch)
		{
			UnityEngine.Object.Destroy(scratch);
		}
		if ((bool)atlas)
		{
			UnityEngine.Object.Destroy(atlas);
		}
	}
}
