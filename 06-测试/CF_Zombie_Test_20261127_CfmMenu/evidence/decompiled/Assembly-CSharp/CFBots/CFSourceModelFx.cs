using System.Linq;
using UnityEngine;

namespace CFBots;

public sealed class CFSourceModelFx : MonoBehaviour
{
	private CFHeroFxKey key;

	private Transform parentFrame;

	private Quaternion initialRotation;

	private Quaternion normalRotation;

	private CFNativeWeaponPlayer[] models;

	private float[] lengths;

	public CFHeroFxKey SourceKey => key;

	public void Initialize(CFHeroFxKey source, Transform frame)
	{
		key = source;
		parentFrame = frame;
		initialRotation = frame.rotation;
		Vector3 forward = ((source.modelNormal.sqrMagnitude > 1E-06f) ? source.modelNormal.normalized : Vector3.forward);
		Vector3 upwards = ((Mathf.Abs(forward.y) > 0.9999f) ? Vector3.right : Vector3.up);
		normalRotation = Quaternion.LookRotation(forward, upwards);
		models = GetComponentsInChildren<CFNativeWeaponPlayer>();
		lengths = new float[models.Length];
		for (int i = 0; i < models.Length; i++)
		{
			CFNativeWeaponPlayer cFNativeWeaponPlayer = models[i];
			CFSourceAnimation cFSourceAnimation = cFNativeWeaponPlayer.motion?.animations.FirstOrDefault((CFSourceAnimation a) => a.name == source.modelAnimation) ?? cFNativeWeaponPlayer.motion?.animations.FirstOrDefault();
			if (cFSourceAnimation != null)
			{
				cFNativeWeaponPlayer.Play(cFSourceAnimation.name);
				lengths[i] = ((cFSourceAnimation.times.Length != 0) ? ((float)cFSourceAnimation.times[cFSourceAnimation.times.Length - 1] * 0.001f) : 0f);
			}
			cFNativeWeaponPlayer.enabled = false;
		}
		Sample(0f, 0f);
	}

	public float Sample(float age, float phase)
	{
		float value = phase;
		for (int i = 0; i < models.Length; i++)
		{
			float num = lengths[i];
			float num2 = age;
			if (key.syncModelToKey)
			{
				num2 = Mathf.Clamp01(phase) * Mathf.Max(0f, num - 0.001f);
			}
			else
			{
				if (key.overrideModelLength)
				{
					float num3 = ((key.modelAnimationLength > 0f) ? key.modelAnimationLength : Mathf.Max(0.001f, key.end - key.start));
					num2 *= num / num3;
				}
				num2 = ((!(num > 0f)) ? 0f : (num2 % num));
			}
			models[i].sourceTime = num2;
			models[i].Sample(num2);
			if (key.syncKeyToModel && !key.syncModelToKey)
			{
				value = ((num > 0f) ? (num2 / num) : 0f);
			}
		}
		Quaternion quaternion = (((key.sourceSocketOrientation || key.facing == 2) && (bool)parentFrame) ? parentFrame.rotation : initialRotation);
		if (key.facing == 0)
		{
			Camera camera = (parentFrame ? parentFrame.GetComponentInParent<Camera>() : null);
			if (!camera)
			{
				camera = Camera.main;
			}
			if ((bool)camera)
			{
				quaternion = camera.transform.rotation;
			}
		}
		base.transform.rotation = quaternion * Quaternion.Euler(key.rotation * age) * normalRotation;
		return Mathf.Clamp01(value);
	}
}
