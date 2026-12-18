using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace cowsins;

public class PoolManager : MonoBehaviour
{
	public static PoolManager Instance;

	[SerializeField]
	[Title("Pool Sizes", true, 0f)]
	private int defaultSize = 5;

	[SerializeField]
	private int weaponEffectsSize;

	[SerializeField]
	private int damagePopUpsSize;

	[SerializeField]
	private int bulletGraphicsSize;

	[SerializeField]
	[Title("Return Times", true, 0f, upMargin = 10f)]
	private float defaultReturnTime = 3f;

	[SerializeField]
	private float damagePopUpsReturnTime = 0.4f;

	private Dictionary<GameObject, Queue<GameObject>> poolDictionary = new Dictionary<GameObject, Queue<GameObject>>();

	private Dictionary<GameObject, List<GameObject>> activeObjects = new Dictionary<GameObject, List<GameObject>>();

	public int WeaponEffectsSize => weaponEffectsSize;

	public int DamagePopUpsSize => damagePopUpsSize;

	public int BulletGraphicsSize => bulletGraphicsSize;

	public float DefaultReturnTime => defaultReturnTime;

	public float DamagePopUpsReturnTime => damagePopUpsReturnTime;

	private void Awake()
	{
		if (Instance == null)
		{
			Instance = this;
		}
		else
		{
			Object.Destroy(base.gameObject);
		}
	}

	public void RegisterPool(GameObject prefab, int size)
	{
		if (!(prefab == null) && !poolDictionary.ContainsKey(prefab))
		{
			Queue<GameObject> queue = new Queue<GameObject>();
			List<GameObject> value = new List<GameObject>();
			for (int i = 0; i < size; i++)
			{
				GameObject gameObject = Object.Instantiate(prefab, base.transform);
				gameObject?.SetActive(value: false);
				queue.Enqueue(gameObject);
			}
			poolDictionary[prefab] = queue;
			activeObjects[prefab] = value;
		}
	}

	public GameObject GetFromPool(GameObject prefab, Vector3 position, Quaternion rotation)
	{
		return GetFromPool(prefab, position, rotation, defaultReturnTime);
	}

	public GameObject GetFromPool(GameObject prefab, Vector3 position, Quaternion rotation, float returnToPool)
	{
		if (prefab == null)
		{
			return null;
		}
		if (!poolDictionary.ContainsKey(prefab))
		{
			RegisterPool(prefab, defaultSize);
		}
		while (poolDictionary[prefab].Count > 0)
		{
			GameObject gameObject = poolDictionary[prefab].Dequeue();
			if (gameObject != null)
			{
				gameObject.transform.position = position;
				gameObject.transform.rotation = rotation;
				gameObject.SetActive(value: true);
				if (activeObjects.ContainsKey(prefab))
				{
					activeObjects[prefab].Add(gameObject);
				}
				HandleVFXAutoReturn(gameObject, prefab, returnToPool);
				return gameObject;
			}
		}
		ExpandPool(prefab);
		return GetFromPool(prefab, position, rotation, returnToPool);
	}

	public void ReturnToPool(GameObject obj, GameObject prefab)
	{
		if (obj == null || prefab == null)
		{
			return;
		}
		if (!poolDictionary.ContainsKey(prefab))
		{
			Object.Destroy(obj);
			return;
		}
		obj.SetActive(value: false);
		obj.transform.SetParent(base.transform);
		poolDictionary[prefab].Enqueue(obj);
		if (activeObjects.ContainsKey(prefab))
		{
			activeObjects[prefab].Remove(obj);
		}
	}

	private void ExpandPool(GameObject prefab)
	{
		GameObject gameObject = Object.Instantiate(prefab, base.transform);
		gameObject.SetActive(value: false);
		poolDictionary[prefab].Enqueue(gameObject);
	}

	private void HandleVFXAutoReturn(GameObject obj, GameObject prefab, float returnToPool)
	{
		ParticleSystem component = obj.GetComponent<ParticleSystem>();
		if (component != null)
		{
			component.Play();
			if (returnToPool > 0f)
			{
				StartCoroutine(ReturnAfterDelay(obj, prefab, component.main.duration));
			}
		}
		else if (returnToPool > 0f)
		{
			StartCoroutine(ReturnAfterDelay(obj, prefab, returnToPool));
		}
	}

	private IEnumerator ReturnAfterDelay(GameObject obj, GameObject prefab, float delay)
	{
		yield return new WaitForSeconds(delay);
		ReturnToPool(obj, prefab);
	}

	public void RemovePool(GameObject prefab)
	{
		if (!poolDictionary.ContainsKey(prefab))
		{
			return;
		}
		foreach (GameObject item in activeObjects[prefab])
		{
			Object.Destroy(item);
		}
		activeObjects.Remove(prefab);
		foreach (GameObject item2 in poolDictionary[prefab])
		{
			Object.Destroy(item2);
		}
		poolDictionary.Remove(prefab);
	}
}
