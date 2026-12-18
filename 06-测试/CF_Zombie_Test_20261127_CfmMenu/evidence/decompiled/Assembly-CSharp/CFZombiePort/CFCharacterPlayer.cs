using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Events;

namespace CFZombiePort;

public class CFCharacterPlayer : MonoBehaviour
{
	private class Cached
	{
		public string name;

		public int[] times;

		public string[] events;

		public Vector3 shift;

		public float[][] p;

		public float[][] q;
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

	[NonSerialized]
	public bool[] CpuBoneMask;

	public UnityEvent<string> onSourceEvent;

	private readonly Dictionary<Vector2Int, Cached> clipCache = new Dictionary<Vector2Int, Cached>();

	private static readonly Dictionary<(TextAsset, string), Cached> sharedClips = new Dictionary<(TextAsset, string), Cached>();

	private static readonly Queue<(TextAsset, string)> sharedOrder = new Queue<(TextAsset, string)>();

	private string rigKey;

	private int loadedLibrary = -1;

	private int loadedClip = -1;

	private int[] times;

	private string[] events;

	private Vector3 shift;

	private float[][] positions;

	private float[][] rotations;

	public string CurrentClip { get; private set; }

	public float Duration { get; private set; }

	public float TimeSeconds { get; private set; }

	public void OnCFSourceEvent(string value)
	{
		onSourceEvent?.Invoke(value);
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ClearDecodedClips()
	{
		sharedClips.Clear();
		sharedOrder.Clear();
	}

	private void OnEnable()
	{
		loadedLibrary = (loadedClip = -1);
		times = null;
		positions = (rotations = null);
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
		Load(library, clip);
		TimeSeconds = 0f;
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
		if (rigKey == null)
		{
			rigKey = string.Join("|", Array.ConvertAll(bones, (Transform b) => (!b) ? "" : b.name));
		}
		Vector2Int key = new Vector2Int(libraryIndex, clipIndex);
		(TextAsset, string) tuple = (cFMotionLibrary.clips[clipIndex], rigKey);
		if (clipCache.TryGetValue(key, out var value) || sharedClips.TryGetValue(tuple, out value))
		{
			clipCache[key] = value;
			CurrentClip = value.name;
			times = value.times;
			events = value.events;
			shift = value.shift;
			positions = value.p;
			rotations = value.q;
			Duration = ((times.Length == 0) ? 0f : ((float)times[times.Length - 1] * 0.001f));
			loadedLibrary = libraryIndex;
			loadedClip = clipIndex;
			return;
		}
		using (BinaryReader binaryReader = new BinaryReader(new MemoryStream(cFMotionLibrary.clips[clipIndex].bytes)))
		{
			CurrentClip = ReadString(binaryReader);
			times = new int[binaryReader.ReadInt32()];
			for (int num = 0; num < times.Length; num++)
			{
				times[num] = binaryReader.ReadInt32();
			}
			shift = new Vector3(binaryReader.ReadSingle(), binaryReader.ReadSingle(), 0f - binaryReader.ReadSingle()) * 0.01f;
			int num2 = binaryReader.ReadInt32();
			if (cFMotionLibrary.boneNames == null || cFMotionLibrary.boneNames.Length != num2)
			{
				throw new InvalidDataException("Source animation bone names do not match its channel count");
			}
			Dictionary<string, int> dictionary = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
			for (int num3 = 0; num3 < bones.Length; num3++)
			{
				if ((bool)bones[num3])
				{
					dictionary.Add(bones[num3].name, num3);
				}
			}
			positions = new float[bones.Length][];
			rotations = new float[bones.Length][];
			for (int num4 = 0; num4 < bones.Length; num4++)
			{
				positions[num4] = Array.Empty<float>();
				rotations[num4] = Array.Empty<float>();
			}
			for (int num5 = 0; num5 < num2; num5++)
			{
				float[] array = ReadFloats(binaryReader);
				float[] array2 = NormalizeKeys(ReadFloats(binaryReader));
				if (dictionary.TryGetValue(cFMotionLibrary.boneNames[num5], out var value2))
				{
					positions[value2] = array;
					rotations[value2] = array2;
				}
			}
			events = new string[binaryReader.ReadInt32()];
			for (int num6 = 0; num6 < events.Length; num6++)
			{
				events[num6] = ReadString(binaryReader);
			}
			if (binaryReader.BaseStream.Position != binaryReader.BaseStream.Length)
			{
				throw new InvalidDataException("Animation trailing bytes");
			}
		}
		Duration = ((times.Length == 0) ? 0f : ((float)times[times.Length - 1] * 0.001f));
		loadedLibrary = libraryIndex;
		loadedClip = clipIndex;
		if (clipCache.Count >= 32)
		{
			clipCache.Clear();
		}
		Cached value3 = new Cached
		{
			name = CurrentClip,
			times = times,
			events = events,
			shift = shift,
			p = positions,
			q = rotations
		};
		clipCache[key] = value3;
		while (sharedClips.Count >= 512 && sharedOrder.Count > 0)
		{
			sharedClips.Remove(sharedOrder.Dequeue());
		}
		sharedClips[tuple] = value3;
		sharedOrder.Enqueue(tuple);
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

	public void SampleLocalPose(float seconds, Vector3[] p, Quaternion[] q)
	{
		if (times == null || times.Length == 0)
		{
			return;
		}
		float num = Mathf.Clamp(seconds, 0f, Duration) * 1000f;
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
			p[i] = Vector3.Lerp(P(positions[i], num4, bindPositions[i]), P(positions[i], num3, bindPositions[i]), t);
			if (i == 0)
			{
				p[i] += shift;
			}
			if ((flags[i] & 2) != 0)
			{
				p[i] = bindPositions[i];
			}
			q[i] = Quaternion.Slerp(Q(rotations[i], num4, bindRotations[i]), Q(rotations[i], num3, bindRotations[i]), t);
		}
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
			if ((bool)transform && (CpuBoneMask == null || i >= CpuBoneMask.Length || CpuBoneMask[i]))
			{
				Vector3 localPosition = Vector3.Lerp(P(positions[i], num4, bindPositions[i]), P(positions[i], num3, bindPositions[i]), t);
				if (i == 0)
				{
					localPosition += shift;
				}
				if ((flags[i] & 2) != 0)
				{
					localPosition = bindPositions[i];
				}
				transform.localPosition = localPosition;
				transform.localRotation = Quaternion.Slerp(Q(rotations[i], num4, bindRotations[i]), Q(rotations[i], num3, bindRotations[i]), t);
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
					goto IL_00c4;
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
			goto IL_00c4;
			IL_00c4:
			onSourceEvent?.Invoke(events[i]);
		}
		Sample(num);
	}
}
