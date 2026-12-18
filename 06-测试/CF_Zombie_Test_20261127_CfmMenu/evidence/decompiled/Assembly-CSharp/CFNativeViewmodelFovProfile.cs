using System;

[Serializable]
public class CFNativeViewmodelFovProfile
{
	public int weaponIndex;

	public int sourceLine;

	public string weaponName;

	public string pviewModel;

	public string sourceBlockSHA256;

	public bool isDummy;

	public bool hasDeclaredFov;

	public bool hasWomanOverride;

	public float fovDegrees;

	public float womanFovDegrees;

	public float[] position;

	public float[] rotation;

	public float[] womanPosition;

	public float[] womanRotation;

	public bool TryDeclaredFov(bool womanOverride, out float degrees)
	{
		if (womanOverride && hasWomanOverride)
		{
			degrees = womanFovDegrees;
			return true;
		}
		degrees = fovDegrees;
		return hasDeclaredFov;
	}
}
