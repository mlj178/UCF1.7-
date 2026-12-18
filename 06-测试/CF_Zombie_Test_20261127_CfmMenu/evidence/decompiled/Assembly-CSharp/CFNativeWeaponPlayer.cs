using System;
using UnityEngine;

public class CFNativeWeaponPlayer : MonoBehaviour
{
	public CFWeaponMotion motion;

	public Transform[] bones;

	public int[] sourceNodeIndices;

	public int[] flags;

	public Vector3[] bindLocalPositions;

	public string currentAnimation = "idle_0";

	public bool playing = true;

	public bool loop = true;

	public float speed = 1f;

	public float sourceTime;

	private int eventFrame = -1;

	private CFSourceAnimation cachedAnimation;

	private CFWeaponMotion cachedMotion;

	private Vector3[] blendPositions;

	private Quaternion[] blendRotations;

	private float blendDuration;

	private float blendElapsed;

	private bool hasSampled;

	public event Action<string> SourceEvent;

	public event Action<string> AnimationCycleStarted;

	private CFSourceAnimation Animation()
	{
		if (cachedMotion == motion && cachedAnimation != null && cachedAnimation.name == currentAnimation)
		{
			return cachedAnimation;
		}
		cachedMotion = motion;
		cachedAnimation = null;
		if (motion != null)
		{
			for (int i = 0; i < motion.animations.Length; i++)
			{
				if (motion.animations[i].name == currentAnimation)
				{
					cachedAnimation = motion.animations[i];
					break;
				}
			}
		}
		return cachedAnimation;
	}

	public bool CrossFade(string name, float seconds, bool repeat = false)
	{
		if (blendPositions == null || blendPositions.Length != bones.Length)
		{
			blendPositions = new Vector3[bones.Length];
			blendRotations = new Quaternion[bones.Length];
		}
		for (int i = 0; i < bones.Length; i++)
		{
			blendPositions[i] = bones[i].localPosition;
			blendRotations[i] = bones[i].localRotation;
		}
		if (!Play(name, repeat))
		{
			return false;
		}
		blendDuration = Mathf.Max(0f, seconds);
		blendElapsed = 0f;
		Sample(0f);
		return true;
	}

	public bool Play(string name, bool repeat = false)
	{
		if (motion == null)
		{
			return false;
		}
		CFSourceAnimation cFSourceAnimation = null;
		for (int i = 0; i < motion.animations.Length; i++)
		{
			if (motion.animations[i].name == name)
			{
				cFSourceAnimation = motion.animations[i];
				break;
			}
		}
		if (cFSourceAnimation == null)
		{
			return false;
		}
		bool flag = hasSampled && currentAnimation != name && cFSourceAnimation.interpolationMs > 0;
		if (flag)
		{
			if (blendPositions == null || blendPositions.Length != bones.Length)
			{
				blendPositions = new Vector3[bones.Length];
				blendRotations = new Quaternion[bones.Length];
			}
			for (int j = 0; j < bones.Length; j++)
			{
				blendPositions[j] = bones[j].localPosition;
				blendRotations[j] = bones[j].localRotation;
			}
		}
		cachedMotion = motion;
		cachedAnimation = cFSourceAnimation;
		blendDuration = (flag ? ((float)cFSourceAnimation.interpolationMs * 0.001f) : 0f);
		blendElapsed = 0f;
		currentAnimation = name;
		sourceTime = 0f;
		playing = true;
		loop = repeat;
		eventFrame = -1;
		this.AnimationCycleStarted?.Invoke(name);
		Sample(0f);
		EmitThrough(0f);
		return true;
	}

	private void Start()
	{
		if (!hasSampled && motion != null && motion.animations.Length != 0 && !Play(currentAnimation, repeat: true))
		{
			Play(motion.animations[0].name, repeat: true);
		}
	}

	private void Update()
	{
		Advance(Mathf.Max(0f, Time.deltaTime * speed));
	}

	public void Advance(float seconds)
	{
		if (!float.IsFinite(seconds) || seconds < 0f)
		{
			throw new ArgumentOutOfRangeException("seconds");
		}
		if (!playing || motion == null)
		{
			return;
		}
		CFSourceAnimation cFSourceAnimation = Animation();
		if (cFSourceAnimation == null || cFSourceAnimation.times.Length == 0)
		{
			return;
		}
		blendElapsed += seconds;
		float num = (float)cFSourceAnimation.times[^1] * 0.001f;
		float num2 = sourceTime + seconds;
		if (num <= 0f)
		{
			Sample(0f);
			EmitThrough(0f);
			playing = false;
			return;
		}
		while (loop && num2 >= num)
		{
			sourceTime = num;
			Sample(num);
			EmitThrough(num);
			num2 -= num;
			sourceTime = 0f;
			eventFrame = -1;
			this.AnimationCycleStarted?.Invoke(currentAnimation);
			Sample(0f);
			EmitThrough(0f);
		}
		sourceTime = Mathf.Min(num2, num);
		Sample(sourceTime);
		EmitThrough(sourceTime);
		if (!loop && num2 >= num)
		{
			playing = false;
		}
	}

	private void EmitThrough(float seconds)
	{
		CFSourceAnimation cFSourceAnimation = Animation();
		if (cFSourceAnimation == null)
		{
			return;
		}
		float num = seconds * 1000f + 0.001f;
		while (eventFrame + 1 < cFSourceAnimation.times.Length && (float)cFSourceAnimation.times[eventFrame + 1] <= num)
		{
			eventFrame++;
			if (!string.IsNullOrWhiteSpace(cFSourceAnimation.events[eventFrame]))
			{
				this.SourceEvent?.Invoke(cFSourceAnimation.events[eventFrame]);
			}
		}
	}

	public static Quaternion NativeSlerp(Quaternion a, Quaternion b, float t)
	{
		float num = Quaternion.Dot(a, b);
		if (num < 0f)
		{
			num = 0f - num;
			b = new Quaternion(0f - b.x, 0f - b.y, 0f - b.z, 0f - b.w);
		}
		float num2 = 1f - t;
		float num3 = t;
		if (1f - num > 0.0001f)
		{
			float num4 = Mathf.Acos(Mathf.Clamp(num, -1f, 1f));
			float num5 = 1f / Mathf.Sin(num4);
			num2 = Mathf.Sin((1f - t) * num4) * num5;
			num3 = Mathf.Sin(t * num4) * num5;
		}
		return new Quaternion(a.x * num2 + b.x * num3, a.y * num2 + b.y * num3, a.z * num2 + b.z * num3, a.w * num2 + b.w * num3).normalized;
	}

	public static Vector3 P(float[] v, int frame)
	{
		if (v.Length == 0)
		{
			return Vector3.zero;
		}
		int num = ((v.Length != 3) ? (frame * 3) : 0);
		return new Vector3(v[num], v[num + 1], v[num + 2]);
	}

	public static Quaternion Q(float[] v, int frame)
	{
		if (v.Length == 0)
		{
			return Quaternion.identity;
		}
		int num = ((v.Length != 4) ? (frame * 4) : 0);
		return new Quaternion(v[num], v[num + 1], v[num + 2], v[num + 3]);
	}

	public void Sample(float seconds)
	{
		CFSourceAnimation cFSourceAnimation = Animation();
		if (cFSourceAnimation == null || cFSourceAnimation.times.Length == 0)
		{
			return;
		}
		float num = Mathf.Clamp(seconds * 1000f, 0f, cFSourceAnimation.times[^1]);
		int i;
		for (i = 0; i + 1 < cFSourceAnimation.times.Length && (float)cFSourceAnimation.times[i + 1] <= num; i++)
		{
		}
		int num2 = Mathf.Min(i + 1, cFSourceAnimation.times.Length - 1);
		float t = ((num2 == i) ? 0f : ((num - (float)cFSourceAnimation.times[i]) / (float)(cFSourceAnimation.times[num2] - cFSourceAnimation.times[i])));
		for (int j = 0; j < bones.Length; j++)
		{
			int num3 = sourceNodeIndices[j];
			if (num3 >= 0)
			{
				CFSourceChannel cFSourceChannel = cFSourceAnimation.channels[num3];
				Vector3 vector = Vector3.LerpUnclamped(P(cFSourceChannel.positions, i), P(cFSourceChannel.positions, num2), t);
				if (motion.nodes[num3].parent < 0)
				{
					vector += cFSourceAnimation.translation;
				}
				Vector3 vector2 = (((flags[j] & 2) != 0) ? bindLocalPositions[j] : (vector * 0.01f));
				Quaternion quaternion = NativeSlerp(Q(cFSourceChannel.rotations, i), Q(cFSourceChannel.rotations, num2), t);
				float num4 = ((blendDuration > 0f) ? Mathf.Clamp01(blendElapsed / blendDuration) : 1f);
				bones[j].localPosition = ((num4 < 1f) ? Vector3.LerpUnclamped(blendPositions[j], vector2, num4) : vector2);
				bones[j].localRotation = ((num4 < 1f) ? Quaternion.SlerpUnclamped(blendRotations[j], quaternion, num4) : quaternion);
			}
		}
		hasSampled = true;
	}
}
