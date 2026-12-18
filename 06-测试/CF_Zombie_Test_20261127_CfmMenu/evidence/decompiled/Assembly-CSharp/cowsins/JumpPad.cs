using UnityEngine;

namespace cowsins;

public class JumpPad : MonoBehaviour
{
	public enum ForceModeType
	{
		PlayerOrientation,
		PlayerMovementDirection,
		JumpPadLocalAxis
	}

	[SerializeField]
	private ForceModeType forceModeType;

	[SerializeField]
	private float verticalForceMagnitude = 200f;

	[SerializeField]
	private float horizontalForceMagnitude = 200f;

	[SerializeField]
	private AudioClip jumpSound;

	private void OnTriggerEnter(Collider other)
	{
		if (other.CompareTag("Player") && other.TryGetComponent<Rigidbody>(out var component))
		{
			component.linearVelocity = Vector3.zero;
			if (other.TryGetComponent<PlayerMovement>(out var component2))
			{
				component2.movementContext.HasJumped = true;
			}
			other.TryGetComponent<IPlayerMovementStateProvider>(out var component3);
			Vector3 vector = Vector3.zero;
			Vector3 zero = Vector3.zero;
			switch (forceModeType)
			{
			case ForceModeType.PlayerOrientation:
				vector = component3.Orientation.Forward;
				zero = other.transform.up;
				break;
			case ForceModeType.PlayerMovementDirection:
				vector = component.linearVelocity.normalized;
				zero = other.transform.up;
				break;
			case ForceModeType.JumpPadLocalAxis:
				vector = base.transform.right;
				zero = base.transform.up;
				break;
			default:
				zero = other.transform.up;
				break;
			}
			component.AddForce(zero * verticalForceMagnitude, ForceMode.Impulse);
			component.AddForce(vector * horizontalForceMagnitude, ForceMode.Impulse);
			if (jumpSound != null)
			{
				SoundManager.Instance.PlaySoundAtPosition(jumpSound, base.transform.position, 0f, 0f, randomPitch: false);
			}
		}
	}
}
