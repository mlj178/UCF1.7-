using System;
using UnityEngine;
using UnityEngine.Events;

namespace cowsins;

public class TurretProjectile : MonoBehaviour
{
	private Turret.TargetType targetType;

	private Vector3 direction;

	private float damage;

	private float speed;

	private float lifetime;

	private LayerMask obstacleLayers;

	public UnityEvent<TurretProjectile> destroyEvent;

	public void Initialize(Turret.TargetType targetType, Vector3 direction, float damage, float speed, float duration, LayerMask obstacleLayers, Action<TurretProjectile> returnToPool)
	{
		this.targetType = targetType;
		this.direction = direction;
		this.damage = damage;
		this.speed = speed;
		lifetime = duration;
		this.obstacleLayers = obstacleLayers;
		destroyEvent.RemoveAllListeners();
		destroyEvent.AddListener(delegate(TurretProjectile proj)
		{
			returnToPool(proj);
		});
		CancelInvoke();
		Invoke("DestroyProjectile", lifetime);
	}

	private void Update()
	{
		base.transform.Translate(direction * speed * Time.deltaTime, Space.World);
	}

	private void OnTriggerEnter(Collider other)
	{
		if (((1 << other.gameObject.layer) & (int)obstacleLayers) != 0)
		{
			DestroyProjectile();
		}
		else if (IsValidTarget(other))
		{
			if (targetType == Turret.TargetType.Player && other.TryGetComponent<PlayerStats>(out var component))
			{
				DamageService.RequestDamage(component, damage, isHeadshot: false);
			}
			if (targetType == Turret.TargetType.Enemies && other.TryGetComponent<IDamageable>(out var component2))
			{
				DamageService.RequestDamage(component2, damage, isHeadshot: false);
			}
			DestroyProjectile();
		}
	}

	private bool IsValidTarget(Collider other)
	{
		if (targetType == Turret.TargetType.Player)
		{
			return other.CompareTag("Player");
		}
		if (targetType == Turret.TargetType.Enemies)
		{
			return other.CompareTag("Enemy");
		}
		return false;
	}

	private void DestroyProjectile()
	{
		destroyEvent?.Invoke(this);
	}
}
