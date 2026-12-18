using System;
using UnityEngine;

public class CFWeaponSoundSet : ScriptableObject
{
	public string family;

	public string sourceMappingEvidence;

	public CFWeaponSoundEntry[] sourceClips;

	public CFWeaponSoundBinding[] bindings;

	public string[] unresolvedSourceEvents;

	public AudioClip Find(string role, int variant = 0)
	{
		CFWeaponSoundBinding cFWeaponSoundBinding = Array.Find(bindings, (CFWeaponSoundBinding x) => string.Equals(x.role, role, StringComparison.OrdinalIgnoreCase));
		if (cFWeaponSoundBinding != null && cFWeaponSoundBinding.clips.Length != 0)
		{
			return cFWeaponSoundBinding.clips[Mathf.Clamp(variant, 0, cFWeaponSoundBinding.clips.Length - 1)];
		}
		return null;
	}
}
