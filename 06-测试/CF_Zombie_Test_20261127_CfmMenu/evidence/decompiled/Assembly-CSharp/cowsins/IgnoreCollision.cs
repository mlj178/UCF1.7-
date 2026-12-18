using UnityEngine;

namespace cowsins;

public class IgnoreCollision : MonoBehaviour
{
	private void OnCollisionEnter(Collision collision)
	{
		if (collision.transform.CompareTag("Player"))
		{
			Physics.IgnoreCollision(collision.collider, GetComponent<Collider>());
		}
	}
}
