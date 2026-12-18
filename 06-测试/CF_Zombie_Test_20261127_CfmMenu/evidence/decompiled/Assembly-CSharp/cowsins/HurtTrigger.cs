using UnityEngine;

namespace cowsins;

public class HurtTrigger : Trigger
{
	[SerializeField]
	private float damage;

	[SerializeField]
	private float cooldown = 1f;

	private float timer;

	private void Awake()
	{
		timer = 0f;
	}

	private void Update()
	{
		if (timer > 0f)
		{
			timer -= Time.deltaTime;
		}
	}

	public override void TriggerStay(Collider other)
	{
		if (timer <= 0f && other.TryGetComponent<IDamageable>(out var component) && !(component is PlayerStats { IsDead: not false }) && !(component is EnemyHealth { IsDead: not false }))
		{
			DamageService.EnvironmentalContext = true;
			DamageService.RequestDamage(component, damage, isHeadshot: false);
			timer = cooldown;
		}
	}
}
