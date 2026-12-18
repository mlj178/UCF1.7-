using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Events;

namespace CFPort;

public class CFCharacterPlayer : MonoBehaviour
{
	private sealed class ClipData
	{
		public string name;

		public int[] times;

		public string[] events;

		public Vector3 shift;

		public float[][] positions;

		public float[][] rotations;
	}

	public Transform[] bones;

	public int[] flags;

	public Vector3[] bindPositions;

	public Quaternion[] bindRotations;

	public CFMotionLibrary[] libraries;

	public int libraryIndex;

	public int clipIndex;

	public bool playAutomatically = true;

	public bool loop = true;

	public float speed = 1f;

	public UnityEvent<string> onSourceEvent;

	private int loadedLibrary = -1;

	private int loadedClip = -1;

	private int[] times;

	private string[] events;

	private Vector3 shift;

	private float[][] positions;

	private float[][] rotations;

	private static readonly Dictionary<TextAsset, ClipData> cache = new Dictionary<TextAsset, ClipData>();

	private Vector3[] blendPositions;

	private Quaternion[] blendRotations;

	private float blendDuration;

	private float blendTime;

	public string CurrentClip { get; private set; }

	public float Duration { get; private set; }

	public float TimeSeconds { get; private set; }

	public void OnCFSourceEvent(string value)
	{
		onSourceEvent?.Invoke(value);
	}

	private void OnEnable()
	{
		loadedLibrary = (loadedClip = -1);
		times = null;
		positions = (rotations = null);
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ClearDecodedClips()
	{
		cache.Clear();
	}

	public static string ReadString(BinaryReader r)
	{
		return Encoding.UTF8.GetString(r.ReadBytes(r.ReadInt32()));
	}

	private static float[] ReadFloats(BinaryReader r)
	{
		float[] array = new float[r.ReadInt32()];
		for (int i = 0; i < array.Length; i++)
		{
			array[i] = r.ReadSingle();
		}
		return array;
	}

	public void Play(int library, int clip)
	{
		blendDuration = 0f;
		Load(library, clip);
		TimeSeconds = 0f;
		Sample(0f);
	}

	public void CrossFade(int library, int clip, float seconds = 0.12f)
	{
		if (blendPositions == null)
		{
			blendPositions = new Vector3[bones.Length];
			blendRotations = new Quaternion[bones.Length];
		}
		for (int i = 0; i < bones.Length; i++)
		{
			if ((bool)bones[i])
			{
				blendPositions[i] = bones[i].localPosition;
				blendRotations[i] = bones[i].localRotation;
			}
		}
		Play(library, clip);
		blendDuration = seconds;
		blendTime = 0f;
		Sample(0f);
	}

	public void Load(int library, int clip)
	{
		if (libraries == null || libraries.Length == 0)
		{
			return;
		}
		libraryIndex = Mathf.Clamp(library, 0, libraries.Length - 1);
		CFMotionLibrary cFMotionLibrary = libraries[libraryIndex];
		if (cFMotionLibrary.clips.Length == 0)
		{
			return;
		}
		clipIndex = Mathf.Clamp(clip, 0, cFMotionLibrary.clips.Length - 1);
		if (cache.TryGetValue(cFMotionLibrary.clips[clipIndex], out var value))
		{
			CurrentClip = value.name;
			times = value.times;
			events = value.events;
			shift = value.shift;
			positions = value.positions;
			rotations = value.rotations;
			Duration = ((times.Length == 0) ? 0f : ((float)times[times.Length - 1] * 0.001f));
			loadedLibrary = libraryIndex;
			loadedClip = clipIndex;
			return;
		}
		using (BinaryReader binaryReader = new BinaryReader(new MemoryStream(cFMotionLibrary.clips[clipIndex].bytes)))
		{
			CurrentClip = ReadString(binaryReader);
			times = new int[binaryReader.ReadInt32()];
			for (int i = 0; i < times.Length; i++)
			{
				times[i] = binaryReader.ReadInt32();
			}
			shift = new Vector3(binaryReader.ReadSingle(), binaryReader.ReadSingle(), 0f - binaryReader.ReadSingle()) * 0.01f;
			int num = binaryReader.ReadInt32();
			if (num != bones.Length)
			{
				throw new InvalidDataException("Animation skeleton size mismatch");
			}
			positions = new float[num][];
			rotations = new float[num][];
			for (int j = 0; j < num; j++)
			{
				positions[j] = ReadFloats(binaryReader);
				rotations[j] = NormalizeKeys(ReadFloats(binaryReader));
			}
			events = new string[binaryReader.ReadInt32()];
			for (int k = 0; k < events.Length; k++)
			{
				events[k] = ReadString(binaryReader);
			}
			if (binaryReader.BaseStream.Position != binaryReader.BaseStream.Length)
			{
				throw new InvalidDataException("Animation trailing bytes");
			}
		}
		Duration = ((times.Length == 0) ? 0f : ((float)times[times.Length - 1] * 0.001f));
		loadedLibrary = libraryIndex;
		loadedClip = clipIndex;
		cache[cFMotionLibrary.clips[clipIndex]] = new ClipData
		{
			name = CurrentClip,
			times = times,
			events = events,
			shift = shift,
			positions = positions,
			rotations = rotations
		};
	}

	private static Vector3 P(float[] a, int i, Vector3 fallback)
	{
		if (a.Length == 0)
		{
			return fallback;
		}
		int num = ((a.Length != 3) ? (i * 3) : 0);
		return new Vector3(a[num], a[num + 1], 0f - a[num + 2]) * 0.01f;
	}

	private static float[] NormalizeKeys(float[] keys)
	{
		for (int i = 0; i + 3 < keys.Length; i += 4)
		{
			Quaternion normalized = new Quaternion(keys[i], keys[i + 1], keys[i + 2], keys[i + 3]).normalized;
			keys[i] = normalized.x;
			keys[i + 1] = normalized.y;
			keys[i + 2] = normalized.z;
			keys[i + 3] = normalized.w;
		}
		return keys;
	}

	private static Quaternion Q(float[] a, int i, Quaternion fallback)
	{
		if (a.Length == 0)
		{
			return fallback;
		}
		int num = ((a.Length != 4) ? (i * 4) : 0);
		return new Quaternion(0f - a[num], 0f - a[num + 1], a[num + 2], a[num + 3]);
	}

	public void Sample(float seconds)
	{
		if (times == null || positions == null || rotations == null)
		{
			Load(libraryIndex, clipIndex);
		}
		if (times == null || times.Length == 0)
		{
			return;
		}
		TimeSeconds = Mathf.Clamp(seconds, 0f, Duration);
		float num = TimeSeconds * 1000f;
		int num2 = Array.BinarySearch(times, (int)num);
		if (num2 < 0)
		{
			num2 = ~num2;
		}
		int num3 = Mathf.Clamp(num2, 0, times.Length - 1);
		int num4 = Mathf.Max(0, num3 - 1);
		float t = ((times[num3] == times[num4]) ? 0f : ((num - (float)times[num4]) / (float)(times[num3] - times[num4])));
		for (int i = 0; i < bones.Length; i++)
		{
			Transform transform = bones[i];
			if ((bool)transform)
			{
				Vector3 vector = Vector3.Lerp(P(positions[i], num4, bindPositions[i]), P(positions[i], num3, bindPositions[i]), t);
				if (i == 0)
				{
					vector += shift;
				}
				if ((flags[i] & 2) != 0)
				{
					vector = bindPositions[i];
				}
				Quaternion quaternion = Quaternion.Slerp(Q(rotations[i], num4, bindRotations[i]), Q(rotations[i], num3, bindRotations[i]), t);
				float num5 = ((blendDuration > 0f) ? Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(blendTime / blendDuration)) : 1f);
				transform.localPosition = ((num5 < 1f) ? Vector3.LerpUnclamped(blendPositions[i], vector, num5) : vector);
				transform.localRotation = ((num5 < 1f) ? Quaternion.SlerpUnclamped(blendRotations[i], quaternion, num5) : quaternion);
			}
		}
	}

	private void Start()
	{
		if (playAutomatically && libraries.Length != 0)
		{
			Play(libraryIndex, clipIndex);
		}
	}

	private void Update()
	{
		if (!playAutomatically || libraries.Length == 0)
		{
			return;
		}
		if (loadedLibrary != libraryIndex || loadedClip != clipIndex)
		{
			Play(libraryIndex, clipIndex);
		}
		blendTime += Time.deltaTime;
		float timeSeconds = TimeSeconds;
		float num = TimeSeconds + Time.deltaTime * speed;
		if (Duration > 0f && loop)
		{
			num = Mathf.Repeat(num, Duration);
		}
		for (int i = 0; i < times.Length; i++)
		{
			float num2 = (float)times[i] * 0.001f;
			if (string.IsNullOrEmpty(events[i]))
			{
				continue;
			}
			bool num3;
			if (!(num >= timeSeconds))
			{
				if (num2 > timeSeconds)
				{
					goto IL_00d6;
				}
				num3 = num2 <= num;
			}
			else
			{
				if (!(num2 > timeSeconds))
				{
					continue;
				}
				num3 = num2 <= num;
			}
			if (!num3)
			{
				continue;
			}
			goto IL_00d6;
			IL_00d6:
			onSourceEvent?.Invoke(events[i]);
		}
		Sample(num);
	}
}
