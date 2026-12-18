using UnityEngine;

namespace cowsins;

public class DestroyMe : MonoBehaviour
{
	public float timeToDestroy;

	private void Start()
	{
		Invoke("DestroyMeObj", timeToDestroy);
	}

	private void DestroyMeObj()
	{
		Object.Destroy(base.gameObject);
	}
}
