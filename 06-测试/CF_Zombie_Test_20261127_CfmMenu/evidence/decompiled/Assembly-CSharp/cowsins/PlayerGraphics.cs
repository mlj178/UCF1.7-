using UnityEngine;

namespace cowsins;

public class PlayerGraphics : MonoBehaviour
{
	[SerializeField]
	private PlayerDependencies playerDependencies;

	[SerializeField]
	private float crouchYOffset = 0.25f;

	private Transform playerTransform;

	private IPlayerMovementStateProvider playerMovementStateProvider;

	private void Start()
	{
		playerTransform = playerDependencies.transform;
		playerMovementStateProvider = playerDependencies.PlayerMovementState;
	}

	private void Update()
	{
		if (playerMovementStateProvider != null)
		{
			Vector3 position = playerTransform.position;
			if (playerMovementStateProvider.IsCrouching)
			{
				position.y += crouchYOffset;
			}
			base.transform.position = position;
			base.transform.rotation = playerMovementStateProvider.Orientation.Rotation;
		}
	}
}
