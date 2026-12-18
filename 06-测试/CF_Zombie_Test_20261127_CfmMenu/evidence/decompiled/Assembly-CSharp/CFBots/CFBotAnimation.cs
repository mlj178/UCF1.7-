using System;
using System.Collections.Generic;
using System.IO;
using CFPort;
using UnityEngine;

namespace CFBots;

[DefaultExecutionOrder(1050)]
public class CFBotAnimation : MonoBehaviour
{
	public CFCharacterPlayer native;

	public string pose = "M4A1";

	public float transitionSeconds = 0.2f;

	public float locomotionMultiplier = 1.2f;

	public float crouchGroundOffset = 0.45f;

	private Vector3 visualBasePosition;

	private float groundOffset;

	private float groundFrom;

	private float groundTarget;

	public float hitLayerWeight = 1f;

	public float hitFadeOut = 0.08f;

	private readonly Dictionary<string, Vector2Int> clips = new Dictionary<string, Vector2Int>(StringComparer.OrdinalIgnoreCase);

	private readonly Dictionary<string, float> durations = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);

	private CFCharacterPlayer upperPose;

	private CFCharacterPlayer weaponLayer;

	private CFCharacterPlayer hitLayer;

	private bool[] upperMask;

	private Vector3[] oldPositions;

	private Vector3[] hitReferencePositions;

	private Quaternion[] oldRotations;

	private Quaternion[] hitReferenceRotations;

	private Transform spine;

	private Transform spine1;

	private bool initialized;

	private bool looping = true;

	private string lowerName;

	private string upperName;

	private string weaponName;

	private string hitName;

	private float lowerTime;

	private float lowerDuration;

	private float lowerRate = 1f;

	private float blendTime;

	private float upperTime;

	private float weaponTime = -1f;

	private float weaponDuration;

	private float hitTime = -1f;

	private float hitDuration;

	private float jumpUntil;

	private Vector3 velocity;

	private float previewTime;

	private int previewKind;

	public float LocomotionRate => lowerRate;

	public string CurrentMotion
	{
		get
		{
			if (!Dead)
			{
				if (!IsReloading)
				{
					return lowerName;
				}
				return weaponName;
			}
			return lowerName;
		}
	}

	public string LowerMotion => lowerName;

	public string UpperMotion => upperName;

	public string WeaponMotion
	{
		get
		{
			if (!(weaponTime >= 0f))
			{
				return null;
			}
			return weaponName;
		}
	}

	public string HitMotion
	{
		get
		{
			if (!(hitTime >= 0f))
			{
				return null;
			}
			return hitName;
		}
	}

	public bool UpperActive => weaponTime >= 0f;

	public bool Dead { get; private set; }

	public bool Crouched { get; private set; }

	public bool Running { get; private set; }

	public bool IsReloading { get; private set; }

	public bool Jumping
	{
		get
		{
			if (!Dead)
			{
				return Time.time < jumpUntil;
			}
			return false;
		}
	}

	public float ReloadDuration => Duration("M-reload-" + pose);

	public Vector3 AimDirection { get; set; }

	public float AimPitch { get; private set; }

	public bool IsPreviewing { get; private set; }

	public bool PreviewPaused { get; set; }

	public float PreviewSpeed { get; set; } = 1f;

	public string PreviewMotion { get; private set; }

	public bool BeginPreview(string motion)
	{
		Initialize();
		if (Dead || Resolve(motion) == null)
		{
			return false;
		}
		IsPreviewing = true;
		PreviewMotion = motion;
		previewTime = 0f;
		previewKind = ((motion.StartsWith("M-shoot-") || motion.StartsWith("M-reload-")) ? 1 : (motion.StartsWith("M-hit") ? 2 : 0));
		Play(native, (previewKind == 0) ? motion : "M-idle");
		if (previewKind == 1)
		{
			Play(weaponLayer, motion);
		}
		if (previewKind == 2)
		{
			Play(hitLayer, motion);
			hitLayer.Sample(0f);
			for (int i = 0; i < hitReferencePositions.Length; i++)
			{
				hitReferencePositions[i] = hitLayer.bones[i].localPosition;
				hitReferenceRotations[i] = hitLayer.bones[i].localRotation;
			}
		}
		SetUpper((motion.StartsWith("M-c-") ? "M-c-idle-" : "M-idle-") + pose);
		return true;
	}

	public void EndPreview()
	{
		if (IsPreviewing)
		{
			IsPreviewing = false;
			PreviewMotion = null;
			weaponTime = (hitTime = -1f);
			IsReloading = false;
			jumpUntil = 0f;
			lowerName = null;
			upperName = null;
			AimPitch = 0f;
			Locomotion(Vector3.zero, run: false);
		}
	}

	private void SamplePreview(float dt)
	{
		if (!PreviewPaused)
		{
			previewTime += dt * PreviewSpeed;
		}
		float num = Duration(PreviewMotion);
		float length = Mathf.Max(0.2f, num) + ((previewKind > 0 || PreviewMotion.EndsWith("down")) ? 0.65f : 0f);
		float num2 = Mathf.Min(Mathf.Repeat(previewTime, length), num);
		native.Sample((previewKind == 0) ? num2 : 0f);
		if (previewKind > 0 || PreviewMotion == "M-idle" || PreviewMotion.StartsWith("M-walk") || PreviewMotion.StartsWith("M-run") || PreviewMotion.StartsWith("M-c-idle") || PreviewMotion.StartsWith("M-c-walk") || PreviewMotion == "M-jump")
		{
			upperPose.Sample(0f);
			CopyUpper(upperPose, 1f);
		}
		if (previewKind == 1)
		{
			weaponLayer.Sample(num2);
			CopyUpper(weaponLayer, 1f);
		}
		if (previewKind != 2)
		{
			return;
		}
		hitLayer.Sample(num2);
		float num3 = ((Mathf.Repeat(previewTime, length) <= num) ? hitLayerWeight : 0f);
		for (int i = 0; i < upperMask.Length; i++)
		{
			if (upperMask[i])
			{
				Transform obj = native.bones[i];
				obj.localPosition += (hitLayer.bones[i].localPosition - hitReferencePositions[i]) * num3;
				obj.localRotation *= Quaternion.Slerp(Quaternion.identity, Quaternion.Inverse(hitReferenceRotations[i]) * hitLayer.bones[i].localRotation, num3);
			}
		}
	}

	private CFCharacterPlayer Sampler(string name)
	{
		GameObject gameObject = new GameObject(name);
		gameObject.transform.SetParent(base.transform, worldPositionStays: false);
		CFCharacterPlayer cFCharacterPlayer = gameObject.AddComponent<CFCharacterPlayer>();
		cFCharacterPlayer.enabled = false;
		cFCharacterPlayer.playAutomatically = false;
		cFCharacterPlayer.libraries = native.libraries;
		cFCharacterPlayer.flags = native.flags;
		cFCharacterPlayer.bindPositions = native.bindPositions;
		cFCharacterPlayer.bindRotations = native.bindRotations;
		cFCharacterPlayer.bones = new Transform[native.bones.Length];
		for (int i = 0; i < cFCharacterPlayer.bones.Length; i++)
		{
			Transform transform = new GameObject(native.bones[i].name).transform;
			transform.SetParent(gameObject.transform, worldPositionStays: false);
			cFCharacterPlayer.bones[i] = transform;
		}
		return cFCharacterPlayer;
	}

	public void Initialize()
	{
		if (initialized)
		{
			return;
		}
		initialized = true;
		visualBasePosition = native.transform.localPosition;
		native.playAutomatically = false;
		for (int i = 0; i < native.libraries.Length; i++)
		{
			for (int j = 0; j < native.libraries[i].clipNames.Length; j++)
			{
				clips.TryAdd(native.libraries[i].clipNames[j], new Vector2Int(i, j));
			}
		}
		upperPose = Sampler("CF upper pose keys");
		weaponLayer = Sampler("CF weapon keys");
		hitLayer = Sampler("CF hit keys");
		int num = native.bones.Length;
		upperMask = new bool[num];
		oldPositions = new Vector3[num];
		oldRotations = new Quaternion[num];
		hitReferencePositions = new Vector3[num];
		hitReferenceRotations = new Quaternion[num];
		for (int k = 0; k < num; k++)
		{
			string text = native.bones[k].name.ToLowerInvariant();
			upperMask[k] = text.Contains("spine") || text.Contains("neck") || text.Contains("head") || text.Contains("clavicle") || text.Contains("arm") || text.Contains("hand") || text.Contains("finger");
			if (text == "m-bone spine")
			{
				spine = native.bones[k];
			}
			if (text == "m-bone spine1")
			{
				spine1 = native.bones[k];
			}
		}
		SetBase("M-idle", loop: true);
		SetUpper("M-idle-" + pose);
	}

	public bool HasMotion(string name)
	{
		Initialize();
		return clips.ContainsKey(name);
	}

	private string Resolve(string name)
	{
		if (clips.ContainsKey(name))
		{
			return name;
		}
		string text = name.Replace(pose, "M4A1");
		if (!clips.ContainsKey(text))
		{
			return null;
		}
		return text;
	}

	private bool Play(CFCharacterPlayer track, string name)
	{
		string text = Resolve(name);
		if (text == null)
		{
			return false;
		}
		Vector2Int vector2Int = clips[text];
		track.Play(vector2Int.x, vector2Int.y);
		durations[text] = track.Duration;
		return true;
	}

	public float Duration(string name)
	{
		Initialize();
		string text = Resolve(name);
		if (text == null)
		{
			return 0f;
		}
		if (durations.TryGetValue(text, out var value))
		{
			return value;
		}
		Vector2Int vector2Int = clips[text];
		using BinaryReader binaryReader = new BinaryReader(new MemoryStream(native.libraries[vector2Int.x].clips[vector2Int.y].bytes));
		CFCharacterPlayer.ReadString(binaryReader);
		int num = binaryReader.ReadInt32();
		float num2 = 0f;
		for (int i = 0; i < num; i++)
		{
			num2 = (float)binaryReader.ReadInt32() * 0.001f;
		}
		durations[text] = num2;
		return num2;
	}

	public void SetBase(string name, bool loop)
	{
		Initialize();
		if (!(lowerName == name) && Resolve(name) != null)
		{
			groundFrom = groundOffset;
			groundTarget = (name.StartsWith("M-c-") ? crouchGroundOffset : 0f);
			for (int i = 0; i < oldPositions.Length; i++)
			{
				oldPositions[i] = native.bones[i].localPosition;
				oldRotations[i] = native.bones[i].localRotation;
			}
			Play(native, name);
			lowerName = name;
			lowerTime = 0f;
			lowerDuration = native.Duration;
			looping = loop;
			blendTime = 0f;
		}
	}

	private void SetUpper(string name)
	{
		if (!(upperName == name) && Play(upperPose, name))
		{
			upperName = name;
			upperTime = 0f;
		}
	}

	public void SetCrouched(bool value)
	{
		Initialize();
		if (!Dead && Crouched != value)
		{
			Crouched = value;
			Locomotion(velocity, Running);
		}
	}

	public void Locomotion(Vector3 movement)
	{
		Locomotion(movement, movement.magnitude > 2.5f);
	}

	public void Locomotion(Vector3 movement, bool run)
	{
		Initialize();
		if (!Dead)
		{
			velocity = movement;
			Running = run && !Crouched;
			float magnitude = movement.magnitude;
			string text = ((!(magnitude < 0.12f)) ? (Crouched ? "M-c-walk" : (Running ? "M-run" : "M-walk")) : (Crouched ? "M-c-idle" : "M-idle"));
			Vector3 vector = base.transform.InverseTransformDirection(movement);
			string text2 = ((magnitude < 0.12f) ? "" : ((!(Mathf.Abs(vector.x) > Mathf.Abs(vector.z))) ? ((vector.z < -0.1f) ? "-Bside" : "") : ((vector.x > 0f) ? "-Rside" : "-Lside")));
			if (!Jumping)
			{
				SetBase(text + text2, loop: true);
			}
			SetUpper((Resolve(text + text2 + "-" + pose) != null) ? (text + text2 + "-" + pose) : ((Crouched ? "M-c-idle-" : "M-idle-") + pose));
			lowerRate = ((magnitude < 0.12f) ? 1f : Mathf.Clamp(magnitude / (Crouched ? 1.8f : (Running ? 5f : 3.2f)) * locomotionMultiplier, 0.85f, 2.2f));
		}
	}

	public void Fire()
	{
		Initialize();
		if (!Dead && !IsReloading)
		{
			string text = "M-shoot-" + pose + "-upper";
			if (Play(weaponLayer, text))
			{
				weaponName = text;
				weaponTime = 0f;
				weaponDuration = weaponLayer.Duration;
			}
		}
	}

	public void Reload()
	{
		Initialize();
		if (!Dead)
		{
			string text = "M-reload-" + pose;
			if (Play(weaponLayer, text))
			{
				weaponName = text;
				weaponTime = 0f;
				weaponDuration = weaponLayer.Duration;
				IsReloading = true;
			}
		}
	}

	public void Jump(float seconds = 0.65f)
	{
		Initialize();
		if (!Dead)
		{
			jumpUntil = Time.time + Mathf.Max(0.15f, seconds);
			SetBase((Crouched && Resolve("M-c-SuperJump") != null) ? "M-c-SuperJump" : "M-jump", loop: false);
		}
	}

	public void Hit(Vector3 origin)
	{
		Initialize();
		if (Dead || (hitTime >= 0f && hitTime < hitDuration))
		{
			return;
		}
		string text = ((base.transform.InverseTransformDirection(origin - base.transform.position).z >= 0f) ? "M-hit01" : "M-hit02");
		if (Play(hitLayer, text))
		{
			hitName = text;
			hitTime = 0f;
			hitDuration = hitLayer.Duration;
			hitLayer.Sample(0f);
			for (int i = 0; i < hitReferencePositions.Length; i++)
			{
				hitReferencePositions[i] = hitLayer.bones[i].localPosition;
				hitReferenceRotations[i] = hitLayer.bones[i].localRotation;
			}
		}
	}

	public void Die(bool headshot)
	{
		Die(headshot, base.transform.position + base.transform.forward * 2f);
	}

	public void Die(bool headshot, Vector3 origin)
	{
		Initialize();
		Vector3 vector = base.transform.InverseTransformDirection(origin - base.transform.position);
		string text = ((!(Mathf.Abs(vector.x) > Mathf.Abs(vector.z))) ? ((vector.z >= 0f) ? "B" : "F") : ((vector.x > 0f) ? "L" : "R"));
		string text2 = "M-" + (Crouched ? "c-" : "") + (headshot ? "H" : "") + text + "down";
		Dead = true;
		weaponTime = (hitTime = -1f);
		IsReloading = false;
		jumpUntil = 0f;
		lowerRate = 1f;
		SetBase(text2, loop: false);
	}

	private void CopyUpper(CFCharacterPlayer track, float weight)
	{
		for (int i = 0; i < upperMask.Length; i++)
		{
			if (upperMask[i])
			{
				Transform obj = native.bones[i];
				obj.localPosition = Vector3.Lerp(obj.localPosition, track.bones[i].localPosition, weight);
				obj.localRotation = Quaternion.Slerp(obj.localRotation, track.bones[i].localRotation, weight);
			}
		}
	}

	private void LateUpdate()
	{
		Initialize();
		float deltaTime = Time.deltaTime;
		if (IsPreviewing && !Dead)
		{
			SamplePreview(deltaTime);
			groundOffset = (PreviewMotion.StartsWith("M-c-") ? crouchGroundOffset : 0f);
			native.transform.localPosition = visualBasePosition - Vector3.up * groundOffset;
			return;
		}
		lowerTime += deltaTime * lowerRate;
		blendTime += deltaTime;
		native.Sample((looping && lowerDuration > 0f) ? Mathf.Repeat(lowerTime, lowerDuration) : Mathf.Min(lowerTime, lowerDuration));
		if (!Dead)
		{
			upperTime += deltaTime * lowerRate;
			upperPose.Sample((upperPose.Duration > 0f) ? Mathf.Repeat(upperTime, upperPose.Duration) : 0f);
			CopyUpper(upperPose, 1f);
		}
		float num = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(blendTime / Mathf.Max(0.001f, transitionSeconds)));
		groundOffset = Mathf.Lerp(groundFrom, groundTarget, num);
		native.transform.localPosition = visualBasePosition - Vector3.up * groundOffset;
		if (num < 1f)
		{
			for (int i = 0; i < oldPositions.Length; i++)
			{
				Transform transform = native.bones[i];
				transform.localPosition = Vector3.Lerp(oldPositions[i], transform.localPosition, num);
				transform.localRotation = Quaternion.Slerp(oldRotations[i], transform.localRotation, num);
			}
		}
		if (Dead)
		{
			return;
		}
		if (weaponTime >= 0f)
		{
			weaponTime += deltaTime;
			weaponLayer.Sample(Mathf.Min(weaponTime, weaponDuration));
			CopyUpper(weaponLayer, Mathf.Clamp01((weaponDuration - weaponTime) / 0.06f));
			if (weaponTime >= weaponDuration)
			{
				weaponTime = -1f;
				IsReloading = false;
			}
		}
		if (hitTime >= 0f)
		{
			hitTime += deltaTime;
			hitLayer.Sample(Mathf.Min(hitTime, hitDuration));
			float num2 = hitLayerWeight * Mathf.Clamp01(1f - Mathf.Max(0f, hitTime - hitDuration) / Mathf.Max(0.001f, hitFadeOut));
			for (int j = 0; j < upperMask.Length; j++)
			{
				if (upperMask[j])
				{
					Transform obj = native.bones[j];
					obj.localPosition += (hitLayer.bones[j].localPosition - hitReferencePositions[j]) * num2;
					obj.localRotation *= Quaternion.Slerp(Quaternion.identity, Quaternion.Inverse(hitReferenceRotations[j]) * hitLayer.bones[j].localRotation, num2);
				}
			}
			if (hitTime >= hitDuration + hitFadeOut)
			{
				hitTime = -1f;
			}
		}
		if (AimDirection.sqrMagnitude > 0.1f)
		{
			float value = (0f - Mathf.Asin(Mathf.Clamp(AimDirection.normalized.y, -1f, 1f))) * 57.29578f;
			AimPitch = Mathf.Lerp(AimPitch, Mathf.Clamp(value, -55f, 55f), 1f - Mathf.Exp(-12f * deltaTime));
			if ((bool)spine)
			{
				spine.Rotate(base.transform.right, AimPitch * 0.55f, Space.World);
			}
			if ((bool)spine1)
			{
				spine1.Rotate(base.transform.right, AimPitch * 0.45f, Space.World);
			}
		}
	}
}
