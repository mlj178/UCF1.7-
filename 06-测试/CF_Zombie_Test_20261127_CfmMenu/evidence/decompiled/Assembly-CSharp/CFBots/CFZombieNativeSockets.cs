using System;
using System.Linq;
using UnityEngine;

namespace CFBots;

public static class CFZombieNativeSockets
{
	[Serializable]
	private class Socket
	{
		public string name;

		public string bone;

		public float[] position;

		public float[] rotation;
	}

	[Serializable]
	private class Model
	{
		public string resource;

		public Socket[] sockets;
	}

	[Serializable]
	private class Data
	{
		public Model[] models;
	}

	private static Data data;

	public static Transform Resolve(Transform rig, string resource, string name)
	{
		if (string.IsNullOrEmpty(name))
		{
			return rig;
		}
		Transform transform = rig.GetComponentsInChildren<Transform>(includeInactive: true).FirstOrDefault((Transform t) => t.name == "CF native socket " + name);
		if ((bool)transform)
		{
			return transform;
		}
		if (data == null)
		{
			TextAsset textAsset = Resources.Load<TextAsset>("CFZombieNativeSockets");
			data = (textAsset ? JsonUtility.FromJson<Data>(textAsset.text) : new Data
			{
				models = Array.Empty<Model>()
			});
		}
		Socket item = data.models.FirstOrDefault((Model m) => m.resource == resource)?.sockets.FirstOrDefault((Socket s) => s.name == name);
		if (item == null)
		{
			return rig;
		}
		Transform transform2 = rig.GetComponentsInChildren<Transform>(includeInactive: true).FirstOrDefault((Transform t) => t.name == item.bone);
		if (!transform2)
		{
			return rig;
		}
		Transform transform3 = new GameObject("CF native socket " + name).transform;
		transform3.SetParent(transform2, worldPositionStays: false);
		transform3.gameObject.layer = rig.gameObject.layer;
		transform3.localPosition = new Vector3(item.position[0], item.position[1], item.position[2]) * 0.01f;
		transform3.localRotation = new Quaternion(item.rotation[0], item.rotation[1], item.rotation[2], item.rotation[3]);
		return transform3;
	}
}
