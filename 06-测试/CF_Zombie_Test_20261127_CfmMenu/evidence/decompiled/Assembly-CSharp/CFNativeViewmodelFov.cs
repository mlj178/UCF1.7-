using UnityEngine;

public class CFNativeViewmodelFov : MonoBehaviour
{
	public CFNativeViewmodelFovCatalog catalog;

	public Transform modelScaleRoot;

	private Transform capturedRoot;

	private Vector3 originalScale;

	public float CurrentNativeDegrees { get; private set; }

	public int CurrentWeaponIndex { get; private set; } = -1;

	public bool ApplyWeapon(int weaponIndex, bool womanOverride = false)
	{
		CFNativeViewmodelFovProfile cFNativeViewmodelFovProfile = (catalog ? catalog.Find(weaponIndex) : null);
		if (cFNativeViewmodelFovProfile == null || !cFNativeViewmodelFovProfile.TryDeclaredFov(womanOverride, out var degrees))
		{
			return false;
		}
		if (!SetNativeFov(degrees))
		{
			return false;
		}
		CurrentWeaponIndex = weaponIndex;
		return true;
	}

	public bool SetNativeFov(float degrees)
	{
		float num = CFNativeViewmodelFovCatalog.NativeRenderScale(degrees);
		if (!modelScaleRoot)
		{
			return false;
		}
		if (capturedRoot != modelScaleRoot)
		{
			RestoreScale();
			capturedRoot = modelScaleRoot;
			originalScale = modelScaleRoot.localScale;
		}
		capturedRoot.localScale = originalScale * num;
		CurrentNativeDegrees = degrees;
		return true;
	}

	public void RestoreScale()
	{
		if ((bool)capturedRoot)
		{
			capturedRoot.localScale = originalScale;
		}
		capturedRoot = null;
		CurrentWeaponIndex = -1;
		CurrentNativeDegrees = 0f;
	}

	private void OnDisable()
	{
		RestoreScale();
	}
}
