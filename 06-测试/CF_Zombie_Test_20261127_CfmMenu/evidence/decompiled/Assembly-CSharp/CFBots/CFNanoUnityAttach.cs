using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace CFBots;

public static class CFNanoUnityAttach
{
	public static Transform Bone(Transform root, string name)
	{
		if (!root)
		{
			return null;
		}
		if (string.IsNullOrEmpty(name))
		{
			return root;
		}
		return root.GetComponentsInChildren<Transform>(includeInactive: true).FirstOrDefault((Transform t) => t.name == name);
	}

	public static Transform Socket(Transform root, string model, string name, bool firstPerson)
	{
		Transform transform = Bone(root, "Unity socket " + name);
		if ((bool)transform)
		{
			return transform;
		}
		CFNanoUnityFxAssets.Socket socket = CFNanoUnityFxAssets.Load()?.sockets?.FirstOrDefault((CFNanoUnityFxAssets.Socket x) => x.model == model && x.name == name && x.firstPerson == firstPerson);
		if (socket == null)
		{
			return null;
		}
		Transform transform2 = Bone(root, socket.node);
		if (!transform2)
		{
			Debug.LogWarning("[Unity Nano FX] Missing socket bone " + model + "/" + socket.node);
			return null;
		}
		Transform transform3 = new GameObject("Unity socket " + name).transform;
		transform3.SetParent(transform2, worldPositionStays: false);
		Vector3 offset = socket.offset;
		if (firstPerson && model == "EvilTerminator" && name == "FireBall")
		{
			offset.x = 0f - offset.x;
		}
		transform3.localPosition = offset;
		transform3.localRotation = Quaternion.Euler(socket.euler);
		return transform3;
	}

	public static GameObject Spawn(string effect, Transform anchor, Vector3 offset, Vector3 euler, bool firstPerson)
	{
		GameObject gameObject = CFNanoUnityFxAssets.Load()?.Find(effect);
		if (!gameObject || !anchor)
		{
			return null;
		}
		GameObject gameObject2 = UnityEngine.Object.Instantiate(gameObject, anchor, worldPositionStays: false);
		gameObject2.name = effect;
		gameObject2.AddComponent<CFNanoUnityEffectTag>();
		gameObject2.transform.localPosition = offset;
		gameObject2.transform.localRotation = Quaternion.Euler(euler);
		if (firstPerson)
		{
			Transform[] componentsInChildren = gameObject2.GetComponentsInChildren<Transform>(includeInactive: true);
			for (int i = 0; i < componentsInChildren.Length; i++)
			{
				componentsInChildren[i].gameObject.layer = 6;
			}
		}
		return gameObject2;
	}

	public static void SourceScale(Transform root, float size)
	{
		root.localScale = Vector3.one * size;
		foreach (Transform item in root)
		{
			item.localScale = Vector3.one * size;
		}
	}

	public static void GroupScale(GameObject effect, float size)
	{
		effect.transform.localScale = Vector3.one * size;
		ParticleSystem[] componentsInChildren = effect.GetComponentsInChildren<ParticleSystem>(includeInactive: true);
		ParticleSystem[] array = componentsInChildren;
		for (int i = 0; i < array.Length; i++)
		{
			array[i].Stop(withChildren: false, ParticleSystemStopBehavior.StopEmittingAndClear);
		}
		array = componentsInChildren;
		foreach (ParticleSystem particleSystem in array)
		{
			if (particleSystem.gameObject.activeInHierarchy)
			{
				particleSystem.Play(withChildren: false);
			}
		}
	}

	public static GameObject[] Group(CFNanoActor actor, CFNativeWeaponPlayer rig, string model, string name)
	{
		CFNanoUnityFxAssets.Group obj = CFNanoUnityFxAssets.Load()?.groups?.FirstOrDefault((CFNanoUnityFxAssets.Group g) => g.name == name);
		if (obj == null || !rig)
		{
			return Array.Empty<GameObject>();
		}
		List<GameObject> list = new List<GameObject>();
		CFNanoUnityFxAssets.GroupItem[] items = obj.items;
		foreach (CFNanoUnityFxAssets.GroupItem groupItem in items)
		{
			Transform transform = Socket(rig.transform, model, groupItem.socket, firstPerson: true);
			if ((bool)transform)
			{
				GameObject gameObject = Spawn(groupItem.effect, transform, groupItem.offset, groupItem.euler, firstPerson: true);
				if ((bool)gameObject)
				{
					GroupScale(gameObject, groupItem.size);
					gameObject.AddComponent<CFNanoUnityFxLifetime>().Initialize(actor, 3f);
					list.Add(gameObject);
				}
			}
		}
		if (model == "MasterHero")
		{
			Debug.Log("[Unity Nano FX] Master slash group=" + name + " effects=" + list.Count);
		}
		return list.ToArray();
	}
}
