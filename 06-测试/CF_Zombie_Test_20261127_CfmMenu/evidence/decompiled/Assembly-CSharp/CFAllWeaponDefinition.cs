using System;
using UnityEngine;

public class CFAllWeaponDefinition : ScriptableObject
{
	public string sourceKey;

	public string displayName;

	public string provenance;

	public int weaponIndex;

	public CFNativeField[] nativeFields;

	public CFWeaponRole[] models;

	public CFWeaponSound[] sounds;

	public CFWeaponEffect[] effects;

	public CFWeaponItemIdentity[] items;

	[TextArea]
	public string[] limitations;

	public string[] Field(string name)
	{
		return Array.Find(nativeFields, (CFNativeField x) => x.name == name)?.values ?? Array.Empty<string>();
	}
}
