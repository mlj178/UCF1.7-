using System;
using System.Collections.Generic;
using UnityEngine;

public class CFNativeViewmodelFovCatalog : ScriptableObject
{
	[Serializable]
	private class Document
	{
		public CFNativeViewmodelFovProfile[] profiles;
	}

	public TextAsset profilesJson;

	private Document document;

	private Dictionary<int, CFNativeViewmodelFovProfile> index;

	public IReadOnlyList<CFNativeViewmodelFovProfile> Profiles
	{
		get
		{
			Load();
			return document.profiles;
		}
	}

	private void Load()
	{
		if (index == null)
		{
			if (!profilesJson)
			{
				throw new InvalidOperationException("Missing CF viewmodel FOV data");
			}
			document = JsonUtility.FromJson<Document>(profilesJson.text);
			index = new Dictionary<int, CFNativeViewmodelFovProfile>();
			CFNativeViewmodelFovProfile[] profiles = document.profiles;
			foreach (CFNativeViewmodelFovProfile cFNativeViewmodelFovProfile in profiles)
			{
				index.Add(cFNativeViewmodelFovProfile.weaponIndex, cFNativeViewmodelFovProfile);
			}
		}
	}

	public CFNativeViewmodelFovProfile Find(int weaponIndex)
	{
		Load();
		if (!index.TryGetValue(weaponIndex, out var value))
		{
			return null;
		}
		return value;
	}

	public static float NativeRenderScale(float degrees)
	{
		if (float.IsNaN(degrees) || float.IsInfinity(degrees) || degrees <= 0f || degrees >= 180f)
		{
			throw new ArgumentOutOfRangeException("degrees");
		}
		if (degrees == 45f)
		{
			return 1f;
		}
		return Mathf.Tan(degrees * 0.5f * (MathF.PI / 180f)) / Mathf.Tan(MathF.PI / 8f);
	}

	public void ClearCache()
	{
		document = null;
		index = null;
	}
}
