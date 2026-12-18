using System;
using System.Linq;
using UnityEngine;

namespace CFBots;

public class CFNanoCombatArt : ScriptableObject
{
	[Serializable]
	public class Role
	{
		public string name;

		public Texture2D background;

		public Texture2D line;

		public Sprite effect;
	}

	[Serializable]
	public class Icon
	{
		public string name;

		public Texture2D texture;
	}

	public Material additive;

	public Role[] roles;

	public Icon[] icons;

	public GameObject vitals;

	public GameObject row;

	public GameObject damage;

	public Sprite board;

	public Sprite focus;

	public Texture2D star;

	public Texture2D star100;

	public Texture2D star500;

	public Texture2D goal;

	public Texture2D score;

	public Texture2D[] killFrames;

	public static CFNanoCombatArt Load()
	{
		return Resources.Load<CFNanoCombatArt>("CFNanoCombatArt");
	}

	public Role FindRole(string key)
	{
		return roles.FirstOrDefault((Role x) => string.Equals(x.name, key, StringComparison.OrdinalIgnoreCase)) ?? roles.FirstOrDefault((Role x) => x.name == "NewSwat");
	}

	public Texture2D FindIcon(string key)
	{
		return icons.FirstOrDefault((Icon x) => x.name == key)?.texture;
	}
}
