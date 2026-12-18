using System;
using UnityEngine;
using cowsins;

namespace CFBots;

public sealed class CFNanoUnityFxAssets : ScriptableObject
{
	[Serializable]
	public struct Entry
	{
		public string name;

		public GameObject prefab;
	}

	[Serializable]
	public class Attachment
	{
		public string model;

		public string kind;

		public string node;

		public string effect;

		public Vector3 offset;

		public Vector3 euler;

		public bool oro;
	}

	[Serializable]
	public class Socket
	{
		public string model;

		public string name;

		public string node;

		public bool firstPerson;

		public Vector3 offset;

		public Vector3 euler;
	}

	[Serializable]
	public class GroupItem
	{
		public string effect;

		public string socket;

		public float size;

		public Vector3 offset;

		public Vector3 euler;
	}

	[Serializable]
	public class Group
	{
		public string name;

		public int attachType;

		public bool parent;

		public GroupItem[] items;
	}

	[Serializable]
	public class Attribute
	{
		public int id;

		public string name;

		public string description;

		public Texture2D icon;
	}

	[Serializable]
	public class WorldEvent
	{
		public string model;

		public string clip;

		public string group;

		public float time;
	}

	public Attribute[] attributes = Array.Empty<Attribute>();

	public Weapon_SO supplyFal;

	public Entry[] effects = Array.Empty<Entry>();

	public Texture2D asceticBase;

	public Texture2D asceticBlast;

	public WorldEvent[] worldEvents = Array.Empty<WorldEvent>();

	public Attachment[] attachments = Array.Empty<Attachment>();

	public Socket[] sockets = Array.Empty<Socket>();

	public Group[] groups = Array.Empty<Group>();

	private static CFNanoUnityFxAssets cached;

	public static CFNanoUnityFxAssets Load()
	{
		if (!cached)
		{
			return cached = Resources.Load<CFNanoUnityFxAssets>("CFNanoUnityFX");
		}
		return cached;
	}

	public GameObject Find(string name)
	{
		Entry[] array = effects;
		for (int i = 0; i < array.Length; i++)
		{
			Entry entry = array[i];
			if (entry.name == name)
			{
				return entry.prefab;
			}
		}
		return null;
	}
}
