using System.Collections.Generic;
using UnityEngine;

namespace cowsins;

public class Bullet : MonoBehaviour, IBullet
{
	[SerializeField]
	private LayerMask projectileHitLayer;

	private bool projectileHasAlreadyHit;

	[HideInInspector]
	public float Speed { get; set; }

	[HideInInspector]
	public float Damage { get; set; }

	[HideInInspector]
	public Vector3 Destination { get; set; }

	[HideInInspector]
	public bool Gravity { get; set; }

	[HideInInspector]
	public Transform Player { get; set; }

	[HideInInspector]
	public bool HurtsPlayer { get; set; }

	[HideInInspector]
	public bool ExplosionOnHit { get; set; }

	[HideInInspector]
	public GameObject ExplosionVFX { get; set; }

	[HideInInspector]
	public float ExplosionRadius { get; set; }

	[HideInInspector]
	public float ExplosionForce { get; set; }

	[HideInInspector]
	public float CriticalMultiplier { get; set; }

	[HideInInspector]
	public float Duration { get; set; }

	private void Start()
	{
		base.transform.LookAt(Destination);
		Invoke("DestroyProjectile", Duration);
	}

	private void Update()
	{
		base.transform.Translate(0f, 0f, Speed * Time.deltaTime);
	}

	private void OnTriggerEnter(Collider other)
	{
		if (projectileHasAlreadyHit || other.gameObject.layer == LayerMask.NameToLayer("Effects"))
		{
			return;
		}
		IDamageable component = other.GetComponent<IDamageable>();
		if (other.CompareTag("Critical"))
		{
			if (Player == null || other.transform.root != Player.root)
			{
				DamageTarget(CowsinsUtilities.GatherDamageableParent(other.transform), Damage * CriticalMultiplier, isCritical: false);
			}
		}
		else if (other.CompareTag("BodyShot"))
		{
			if (Player == null || other.transform.root != Player.root)
			{
				DamageTarget(CowsinsUtilities.GatherDamageableParent(other.transform), Damage, isCritical: false);
			}
		}
		else if (component != null && (Player == null || other.transform.root != Player.root))
		{
			DamageTarget(component, Damage, isCritical: false);
		}
		else if (IsGroundOrObstacleLayer(other.gameObject.layer))
		{
			DestroyProjectile();
		}
	}

	private void DamageTarget(IDamageable target, float dmg, bool isCritical)
	{
		if (target != null)
		{
			DamageService.RequestDamage(target, dmg, isCritical);
			projectileHasAlreadyHit = true;
			DestroyProjectile();
		}
	}

	private bool IsGroundOrObstacleLayer(int layer)
	{
		return (projectileHitLayer.value & (1 << layer)) != 0;
	}

	private void DestroyProjectile()
	{
		if (ExplosionOnHit)
		{
			if (ExplosionVFX != null)
			{
				Vector3 position = GetComponent<Collider>().ClosestPoint(base.transform.position);
				Object.Instantiate(ExplosionVFX, position, Quaternion.identity);
			}
			Collider[] array = Physics.OverlapSphere(base.transform.position, ExplosionRadius);
			HashSet<IDamageable> hashSet = new HashSet<IDamageable>();
			Collider[] array2 = array;
			foreach (Collider collider in array2)
			{
				IDamageable damageable = collider.GetComponent<IDamageable>() ?? CowsinsUtilities.GatherDamageableParent(collider.transform);
				PlayerMovement component = collider.GetComponent<PlayerMovement>();
				Rigidbody component2 = collider.GetComponent<Rigidbody>();
				if (damageable != null && hashSet.Add(damageable))
				{
					float num = 1f - Mathf.Clamp01(Vector3.Distance(collider.transform.position, base.transform.position) / ExplosionRadius);
					float damage = Damage * num;
					if (Player != null && collider.transform.root == Player.root && !HurtsPlayer)
					{
						continue;
					}
					DamageService.RequestDamage(damageable, damage, isHeadshot: false);
				}
				if (component != null)
				{
					CameraEffects component3 = component.GetComponent<CameraEffects>();
					component3.ExplosionShake(Vector3.Distance(component3.transform.position, base.transform.position));
				}
				if (component2 != null && collider != this)
				{
					component2.AddExplosionForce(ExplosionForce, base.transform.position, ExplosionRadius, 5f, ForceMode.Force);
				}
			}
		}
		SpawnService.Despawn(base.gameObject);
	}
}
