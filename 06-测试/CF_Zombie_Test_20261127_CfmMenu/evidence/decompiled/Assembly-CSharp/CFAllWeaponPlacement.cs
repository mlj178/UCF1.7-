using System.Globalization;
using UnityEngine;

public class CFAllWeaponPlacement : MonoBehaviour
{
	public CFAllWeaponDefinition definition;

	public bool applyOnStart = true;

	public Vector3 nativePosition;

	public Vector3 nativeRotationRadians;

	private Vector3 originalPosition;

	private Quaternion originalRotation;

	private bool applied;

	public static Quaternion NativeEuler(Vector3 angles)
	{
		float num = Mathf.Cos(angles.y);
		float num2 = Mathf.Sin(angles.y);
		float num3 = Mathf.Cos(angles.x);
		float num4 = Mathf.Sin(angles.x);
		float num5 = Mathf.Cos(angles.z);
		float num6 = Mathf.Sin(angles.z);
		Matrix4x4 identity = Matrix4x4.identity;
		identity.m00 = num5 * num + num6 * num4 * num2;
		identity.m01 = (0f - num6) * num + num5 * num4 * num2;
		identity.m02 = num3 * num2;
		identity.m10 = num6 * num3;
		identity.m11 = num5 * num3;
		identity.m12 = 0f - num4;
		identity.m20 = (0f - num5) * num2 + num6 * num4 * num;
		identity.m21 = num6 * num2 + num5 * num4 * num;
		identity.m22 = num3 * num;
		return identity.rotation;
	}

	public bool Apply()
	{
		if (applied || !definition)
		{
			return false;
		}
		string[] array = definition.Field("PVPosAndRotAndFovDefault");
		if (array.Length < 6)
		{
			return false;
		}
		float[] array2 = new float[6];
		for (int i = 0; i < array2.Length; i++)
		{
			if (!float.TryParse(array[i], NumberStyles.Float, CultureInfo.InvariantCulture, out array2[i]) || !float.IsFinite(array2[i]))
			{
				return false;
			}
		}
		originalPosition = base.transform.localPosition;
		originalRotation = base.transform.localRotation;
		nativePosition = new Vector3(array2[0], array2[1], array2[2]);
		nativeRotationRadians = new Vector3(array2[3], array2[4], array2[5]);
		base.transform.localPosition = originalPosition + nativePosition * 0.01f;
		base.transform.localRotation = originalRotation * NativeEuler(nativeRotationRadians);
		applied = true;
		return true;
	}

	private void Start()
	{
		if (applyOnStart)
		{
			Apply();
		}
	}

	public void Restore()
	{
		if (applied)
		{
			base.transform.localPosition = originalPosition;
			base.transform.localRotation = originalRotation;
			applied = false;
		}
	}

	private void OnDisable()
	{
		Restore();
	}
}
