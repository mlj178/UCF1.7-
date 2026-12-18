using System;
using UnityEngine;
using cowsins;

[CreateAssetMenu(menuName = "CF/Arsenal catalog")]
public class CFArsenalCatalog : ScriptableObject
{
	[Serializable]
	public class Entry
	{
		public string name;

		public string category;

		public string evidence;

		public Weapon_SO weapon;
	}

	public Entry[] entries;
}
