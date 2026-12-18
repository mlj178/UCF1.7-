using UnityEngine;

namespace cowsins;

public static class SpawnService
{
	private sealed class DefaultSpawnService : ISpawnService
	{
		public static readonly DefaultSpawnService Instance = new DefaultSpawnService();

		public GameObject Spawn(GameObject prefab, Vector3 position, Quaternion rotation)
		{
			return Object.Instantiate(prefab, position, rotation);
		}

		public void Despawn(GameObject obj)
		{
			Object.Destroy(obj);
		}
	}

	private static ISpawnService provider;

	public static ISpawnService Provider
	{
		get
		{
			return provider ?? DefaultSpawnService.Instance;
		}
		set
		{
			provider = value;
		}
	}

	public static GameObject Spawn(GameObject prefab, Vector3 position, Quaternion rotation)
	{
		return Provider.Spawn(prefab, position, rotation);
	}

	public static void Despawn(GameObject obj)
	{
		Provider.Despawn(obj);
	}

	public static void Reset()
	{
		provider = null;
	}
}
