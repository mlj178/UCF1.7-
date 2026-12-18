using UnityEngine;

namespace cowsins;

public class ExplosiveBarrel : Destructible
{
	[SerializeField]
	private float explosionRadius;

	[SerializeField]
	private float explosionForce;

	[SerializeField]
	private bool hurtPlayer = true;

	[Tooltip("Damage dealt on explosion to any Damageable object within the radius.NOTE:Damage will be scaled depending on how far the object is from the center of the explosion ")]
	[SerializeField]
	private float damage;

	[Header("Effects")]
	[Tooltip("Instantiate this when the barrel explodes")]
	[SerializeField]
	private GameObject destroyedObject;

	[Header("Effects")]
	[Tooltip("Instantiate this when the barrel explodes")]
	[SerializeField]
	private GameObject explosionVFX;

	public override void Die()
	{
		SoundManager.Instance.PlaySoundAtPosition(destroyedSFX, base.transform.position, 0f, 0.1f, randomPitch: true);
		Collider[] array = Physics.OverlapSphere(base.transform.position, explosionRadius);
		Object.Instantiate(destroyedObject, base.transform.position, Quaternion.identity);
		Object.Instantiate(explosionVFX, base.transform.position, Quaternion.identity);
		Collider[] array2 = array;
		foreach (Collider collider in array2)
		{
			if ((collider.CompareTag("Player") || (collider.CompareTag("Enemy") && collider.GetComponentInParent<PlayerStats>() != null)) && !hurtPlayer)
			{
				continue;
			}
			if (collider.TryGetComponent<Rigidbody>(out var component))
			{
				component.AddExplosionForce(explosionForce / (Vector3.Distance(collider.transform.position, base.transform.position) + 0.1f), base.transform.position, explosionRadius, 5f, ForceMode.Impulse);
			}
			float num = damage / (Vector3.Distance(collider.transform.position, base.transform.position) + 0.1f);
			if (collider.CompareTag("BodyShot"))
			{
				IDamageable damageable = CowsinsUtilities.GatherDamageableParent(collider.transform);
				if (damageable != null)
				{
					DamageService.EnvironmentalContext = true;
					DamageService.RequestDamage(damageable, num, isHeadshot: false);
				}
			}
			else if (collider.GetComponent<IDamageable>() != null)
			{
				DamageService.EnvironmentalContext = true;
				DamageService.RequestDamage(collider.GetComponent<IDamageable>(), num, isHeadshot: false);
				if (collider.GetComponent<IPlayerMovementStateProvider>() != null)
				{
					CameraEffects component2 = collider.GetComponent<CameraEffects>();
					component2.ExplosionShake(Vector3.Distance(component2.transform.position, base.transform.position));
				}
			}
		}
		base.Die();
	}
}
