using System;
using System.Collections.Generic;
using UnityEngine;

namespace cowsins;

public static class CowsinsUtilities
{
	public const string CRITICAL_TAG = "Critical";

	public const string BODY_SHOT_TAG = "BodyShot";

	private const string logPrefix = "<color=red>[COWSINS]</color>";

	public static bool IsDamageableHitbox(Component c)
	{
		if (c != null)
		{
			if (!c.CompareTag("Critical"))
			{
				return c.CompareTag("BodyShot");
			}
			return true;
		}
		return false;
	}

	public static Vector3 GetSpreadDirection(float amount, Transform origin)
	{
		float x = UnityEngine.Random.Range(0f - amount, amount);
		float y = UnityEngine.Random.Range(0f - amount, amount);
		Vector3 vector = origin.TransformDirection(new Vector3(x, y, 0f));
		return (origin.forward + vector).normalized;
	}

	public static void PlayAnim(int animHash, Animator animator)
	{
		animator.SetTrigger(animHash);
	}

	public static void ForcePlayAnim(int animHash, Animator animator)
	{
		animator.Play(animHash, 0, 0f);
	}

	public static void StartAnim(int animHash, Animator animated)
	{
		animated.SetBool(animHash, value: true);
	}

	public static void StopAnim(int animHash, Animator animated)
	{
		animated.SetBool(animHash, value: false);
	}

	public static IDamageable GatherDamageableParent(Transform child)
	{
		DamageForwarder componentInParent = child.GetComponentInParent<DamageForwarder>();
		if (componentInParent != null && componentInParent.targetStats != null)
		{
			return componentInParent.targetStats;
		}
		if (child.TryGetComponent<IDamageable>(out var component))
		{
			return component;
		}
		Transform parent = child.parent;
		while (parent != null)
		{
			if (parent.TryGetComponent<IDamageable>(out var component2))
			{
				return component2;
			}
			parent = parent.parent;
		}
		return null;
	}

	public static bool InvokeFunc(Func<bool> del, bool defaultValue = true)
	{
		if (del == null)
		{
			return defaultValue;
		}
		Delegate[] invocationList = del.GetInvocationList();
		for (int i = 0; i < invocationList.Length; i++)
		{
			if (!((Func<bool>)invocationList[i])())
			{
				return false;
			}
		}
		return true;
	}

	public static bool IsFloor(Vector3 v, float maxSlopeAngle)
	{
		return Vector3.Angle(Vector3.up, v) < maxSlopeAngle;
	}

	public static (bool found, Attachment attachment, int index) CompatibleAttachment(WeaponIdentification weaponIdentification, AttachmentIdentifier_SO identifier)
	{
		if (weaponIdentification == null)
		{
			return (found: false, attachment: null, index: -1);
		}
		if (weaponIdentification.weapon?.weaponObject == null || identifier == null)
		{
			return (found: false, attachment: null, index: -1);
		}
		CompatibleAttachments compatibleAttachments = weaponIdentification.compatibleAttachments;
		foreach (AttachmentType value in Enum.GetValues(typeof(AttachmentType)))
		{
			IReadOnlyList<Attachment> compatible = compatibleAttachments.GetCompatible(value);
			for (int i = 0; i < compatible.Count; i++)
			{
				if (compatible[i]?.attachmentIdentifier == identifier)
				{
					return (found: true, attachment: compatible[i], index: i);
				}
			}
		}
		return (found: false, attachment: null, index: -1);
	}

	public static AudioClip[] GetSoundsForLayer(this PlayerMovementSettings.FootStepsSounds footsteps, int layer)
	{
		foreach (PlayerMovementSettings.FootstepSoundEntry surfaceSound in footsteps.surfaceSounds)
		{
			if (surfaceSound.cachedLayerIndex == -1)
			{
				surfaceSound.cachedLayerIndex = LayerMask.NameToLayer(surfaceSound.layerName);
			}
			if (surfaceSound.cachedLayerIndex == layer && surfaceSound.sounds.Length != 0)
			{
				return surfaceSound.sounds;
			}
		}
		return footsteps.defaultStep;
	}

	public static GameObject GetImpactForLayer(this WeaponControllerSettings.ImpactEffects impactEffects, int layer)
	{
		foreach (WeaponControllerSettings.ImpactEffectEntry impact in impactEffects.impacts)
		{
			if (impact.cachedLayerIndex == -1)
			{
				impact.cachedLayerIndex = LayerMask.NameToLayer(impact.layerName);
			}
			if (impact.cachedLayerIndex == layer && impact.impact != null)
			{
				return impact.impact;
			}
		}
		return impactEffects.defaultImpact;
	}

	public static GameObject GetBulletHoleForLayer(this BulletHoleImpact bulletHoles, int layer)
	{
		foreach (BulletHoleImpactEntry item in bulletHoles.bulletHoleImpact)
		{
			if (item.cachedLayerIndex == -1)
			{
				item.cachedLayerIndex = LayerMask.NameToLayer(item.layerName);
			}
			if (item.cachedLayerIndex == layer && item.bulletHoleImpact != null)
			{
				return item.bulletHoleImpact;
			}
		}
		return bulletHoles.defaultImpact;
	}

	private static void Log(LogType type, string message, UnityEngine.Object context = null)
	{
		switch (type)
		{
		case LogType.Log:
			if (context == null)
			{
				Debug.Log(Format(message));
			}
			else
			{
				Debug.Log(Format(message), context);
			}
			break;
		case LogType.Warning:
			if (context == null)
			{
				Debug.LogWarning(Format(message));
			}
			else
			{
				Debug.LogWarning(Format(message), context);
			}
			break;
		case LogType.Error:
			if (context == null)
			{
				Debug.LogError(Format(message));
			}
			else
			{
				Debug.LogError(Format(message), context);
			}
			break;
		case LogType.Exception:
			if (context == null)
			{
				Debug.LogError(Format(message));
			}
			else
			{
				Debug.LogError(Format(message), context);
			}
			break;
		case LogType.Assert:
			break;
		}
	}

	private static string Format(string message)
	{
		return "<color=red>[COWSINS]</color> " + message;
	}

	public static void Log(string message, UnityEngine.Object context = null)
	{
		Log(LogType.Log, message, context);
	}

	public static void LogWarning(string message, UnityEngine.Object context = null)
	{
		Log(LogType.Warning, message, context);
	}

	public static void LogError(string message, UnityEngine.Object context = null)
	{
		Log(LogType.Error, message, context);
	}

	public static void LogErrorFormat(string message, params object[] args)
	{
		Debug.LogErrorFormat(Format(message), args);
	}

	public static void SetLinearVelocity(this Rigidbody rb, Vector3 velocity)
	{
		rb.linearVelocity = velocity;
	}

	public static Vector3 GetLinearVelocity(this Rigidbody rb)
	{
		return rb.linearVelocity;
	}
}
