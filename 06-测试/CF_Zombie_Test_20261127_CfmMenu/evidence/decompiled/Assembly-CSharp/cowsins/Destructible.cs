using System;
using UnityEngine;

namespace cowsins;

public class Destructible : Identifiable, IDamageable
{
	[SaveField]
	protected float health;

	[Tooltip("Initial health of the destructible")]
	[SerializeField]
	protected float maxHealth;

	[Tooltip("Instantiate something cool when the object is destroyed, such as coins, a weapon, or any kind of loot, whatever you want! If this is empty, no reward will be instantiated")]
	[SerializeField]
	protected GameObject lootInside;

	[SerializeField]
	protected AudioClip destroyedSFX;

	public Action OnWillDie;

	public Action OnDamaged;

	public AudioClip DestroyedSFX => destroyedSFX;

	public float Health => health;

	public float Shield => 0f;

	public bool IsDead => health <= 0f;

	public float MaxHealth => maxHealth;

	private void Start()
	{
		health = maxHealth;
	}

	private void Update()
	{
		if (health <= 0f)
		{
			Die();
		}
	}

	public void Damage(float damage, bool isHeadshot)
	{
		health -= damage;
		if (health <= 0f)
		{
			health = 0f;
		}
		OnDamaged?.Invoke();
	}

	public virtual void Die()
	{
		OnWillDie?.Invoke();
		if (lootInside != null)
		{
			SpawnService.Spawn(lootInside, base.transform.position, Quaternion.identity);
		}
		SpawnService.Despawn(base.gameObject);
	}

	public void Restore()
	{
		health = maxHealth;
	}
}
