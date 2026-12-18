using UnityEngine;

namespace cowsins;

public class LookAt : MonoBehaviour
{
	[SerializeField]
	private Transform player;

	private Vector3 lookAtPos;

	private void Awake()
	{
		if (player == null && Camera.main != null)
		{
			player = Camera.main.transform;
		}
	}

	private void Update()
	{
		if (player == null)
		{
			if (!(Camera.main != null))
			{
				return;
			}
			player = Camera.main.transform;
		}
		Vector3 position = base.transform.position;
		lookAtPos = new Vector3(player.position.x, position.y, player.position.z);
		Vector3 vector = lookAtPos - position;
		if (vector != Vector3.zero)
		{
			base.transform.rotation = Quaternion.LookRotation(vector);
		}
	}
}
