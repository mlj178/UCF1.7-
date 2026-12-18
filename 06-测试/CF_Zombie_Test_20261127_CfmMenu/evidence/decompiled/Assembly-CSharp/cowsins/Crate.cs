using UnityEngine;

namespace cowsins;

public class Crate : Destructible
{
	[Tooltip("Instantiate your destroyed object once it is destroyed.")]
	[SerializeField]
	private GameObject destroyedObject;

	public override void Die()
	{
		Object.Instantiate(destroyedObject, base.transform.position, Quaternion.identity);
		if (destroyedSFX != null)
		{
			SoundManager.Instance.PlaySoundAtPosition(destroyedSFX, base.transform.position, 0f, 0.1f, randomPitch: true);
		}
		base.Die();
	}
}
