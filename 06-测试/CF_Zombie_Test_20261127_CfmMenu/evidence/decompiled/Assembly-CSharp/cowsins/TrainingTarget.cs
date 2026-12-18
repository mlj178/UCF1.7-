using UnityEngine;

namespace cowsins;

public class TrainingTarget : EnemyHealth
{
	[SerializeField]
	private float timeToRevive;

	private Animator animator;

	private CompassElement compassElement;

	public override void Start()
	{
		animator = GetComponent<Animator>();
		compassElement = base.transform.parent.GetComponent<CompassElement>();
		base.Start();
	}

	public override void Damage(float damage, bool isHeadshot)
	{
		if (!isDead)
		{
			animator.Play("Target_Hit");
			base.Damage(damage, isHeadshot);
		}
	}

	public override void Die()
	{
		if (!isDead)
		{
			isDead = true;
			events.OnDeath?.Invoke();
			Invoke("Revive", timeToRevive);
			if (enemyStatusContainer != null)
			{
				enemyStatusContainer.gameObject.SetActive(value: false);
			}
			if (showKillFeed)
			{
				UIEvents.onEnemyKilled?.Invoke(_name);
			}
			if (compassElement != null)
			{
				compassElement.Remove();
			}
			animator.Play("Target_Die");
			if (playDieSFX)
			{
				SoundManager.Instance.PlaySound(dieSFX, 0f, 0f, randomPitch: false);
			}
		}
	}

	private new void Revive()
	{
		isDead = false;
		animator.Play("Target_Revive");
		health = maxHealth;
		shield = maxShield;
		if (enemyStatusContainer != null)
		{
			enemyStatusContainer.gameObject.SetActive(value: true);
		}
		if (compassElement != null)
		{
			compassElement.Add();
		}
		if (healthBar != null)
		{
			healthBar.fillAmount = 1f;
		}
		if (shieldBar != null)
		{
			shieldBar.fillAmount = 1f;
		}
	}
}
