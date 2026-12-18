using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace cowsins;

public class EnemyHealth : Identifiable, IDamageable
{
	[Serializable]
	public class Events
	{
		public UnityEvent OnSpawn;

		public UnityEvent OnDamaged;

		public UnityEvent OnDeath;
	}

	[Tooltip("Name of the enemy. This will appear on the killfeed")]
	[SerializeField]
	protected string _name;

	[ReadOnly]
	[SaveField]
	public float health;

	[ReadOnly]
	[SaveField]
	public float shield;

	[Tooltip("initial enemy health ")]
	[SerializeField]
	protected float maxHealth;

	[Tooltip("initial enemy shield")]
	[SerializeField]
	protected float maxShield;

	[Tooltip("When the object dies, decide if it should be destroyed or not.")]
	[SerializeField]
	private bool destroyOnDie;

	[Tooltip("When the enemy dies, remove EnemyHealthComponent if true.")]
	[SerializeField]
	private bool destroyComponentOnDie;

	[SerializeField]
	private GameObject deathEffect;

	[Tooltip("Object that Contains Health & Shield Bar")]
	[SerializeField]
	public GameObject enemyStatusContainer;

	[Tooltip("display enemy status via UI")]
	[SerializeField]
	public Image healthBar;

	[Tooltip("display enemy status via UI")]
	[SerializeField]
	public Image shieldBar;

	[Tooltip("If true, it will display the UI with the shield and health sliders.")]
	[SerializeField]
	private bool showUI;

	public bool showDamagePopUps;

	[Tooltip("If true, it will display the KillFeed UI.")]
	[SerializeField]
	protected bool showKillFeed;

	[SerializeField]
	protected AudioClip dieSFX;

	[Tooltip("If true, plays dieSFX when dying. Set to false in multiplayer to let killer accolade audio handle sound.")]
	[SerializeField]
	protected bool playDieSFX = true;

	public Events events;

	protected bool isDead;

	private Coroutine healthLerpCoroutine;

	private Coroutine shieldLerpCoroutine;

	public string Name => _name;

	public float Health => health;

	public float Shield => shield;

	public bool PlayDieSFX
	{
		get
		{
			return playDieSFX;
		}
		set
		{
			playDieSFX = value;
		}
	}

	public AudioClip DieSFX
	{
		get
		{
			return dieSFX;
		}
		set
		{
			dieSFX = value;
		}
	}

	public bool IsDead => isDead;

	public bool DestroyOnDie => destroyOnDie;

	public bool ShowUI => showUI;

	public Image HealthSlider => healthBar;

	public Image ShieldSlider => shieldBar;

	public virtual void Start()
	{
		health = maxHealth;
		shield = maxShield;
		events.OnSpawn.Invoke();
		if (healthBar != null)
		{
			healthBar.fillAmount = health / maxHealth;
		}
		if (shieldBar != null)
		{
			shieldBar.fillAmount = shield / maxShield;
		}
	}

	public virtual void Damage(float _damage, bool isHeadshot)
	{
		if (!isDead)
		{
			float num = Mathf.Abs(_damage);
			float arg = num;
			bool arg2 = shield > 0f;
			if (num <= shield)
			{
				shield -= num;
			}
			else
			{
				num -= shield;
				shield = 0f;
				health -= num;
				UpdateHealthBar();
			}
			UpdateShieldBar();
			events.OnDamaged.Invoke();
			UIEvents.onEnemyHit?.Invoke(isHeadshot, showDamagePopUps, base.transform.position, arg, arg2);
			if (health <= 0f && !isDead)
			{
				Die();
			}
		}
	}

	public virtual void UpdateHealthBar()
	{
		if (healthBar != null)
		{
			if (healthLerpCoroutine != null)
			{
				StopCoroutine(healthLerpCoroutine);
			}
			healthLerpCoroutine = StartCoroutine(LerpBar(healthBar, healthBar.fillAmount, health / maxHealth, 0.2f));
		}
	}

	public virtual void UpdateShieldBar()
	{
		if (shieldBar != null)
		{
			if (shieldLerpCoroutine != null)
			{
				StopCoroutine(shieldLerpCoroutine);
			}
			shieldLerpCoroutine = StartCoroutine(LerpBar(shieldBar, shieldBar.fillAmount, shield / maxShield, 0.15f));
		}
	}

	public virtual void Die()
	{
		isDead = true;
		events.OnDeath.Invoke();
		if (enemyStatusContainer != null)
		{
			enemyStatusContainer.SetActive(value: false);
		}
		if (playDieSFX)
		{
			SoundManager.Instance.PlaySound(dieSFX, 0f, 1f, randomPitch: false);
		}
		if (showKillFeed)
		{
			UIEvents.onEnemyKilled?.Invoke(_name);
		}
		if ((bool)deathEffect)
		{
			UnityEngine.Object.Instantiate(deathEffect, base.transform.position, Quaternion.identity);
		}
		if (destroyOnDie)
		{
			UnityEngine.Object.Destroy(base.gameObject);
		}
		else if (destroyComponentOnDie)
		{
			UnityEngine.Object.Destroy(this);
		}
	}

	private IEnumerator LerpBar(Image bar, float startValue, float targetValue, float duration)
	{
		float time = 0f;
		while (time < duration)
		{
			if (bar == null)
			{
				yield break;
			}
			time += Time.deltaTime;
			float t = time / duration;
			bar.fillAmount = Mathf.Lerp(startValue, targetValue, t);
			yield return null;
		}
		bar.fillAmount = targetValue;
	}

	public virtual void Revive()
	{
		isDead = false;
		health = maxHealth;
		shield = maxShield;
		if (enemyStatusContainer != null)
		{
			enemyStatusContainer.SetActive(value: true);
		}
		if (healthLerpCoroutine != null)
		{
			StopCoroutine(healthLerpCoroutine);
			healthLerpCoroutine = null;
		}
		if (shieldLerpCoroutine != null)
		{
			StopCoroutine(shieldLerpCoroutine);
			shieldLerpCoroutine = null;
		}
		if (healthBar != null)
		{
			healthBar.fillAmount = ((maxHealth > 0f) ? (health / maxHealth) : 0f);
		}
		if (shieldBar != null)
		{
			shieldBar.fillAmount = ((maxShield > 0f) ? (shield / maxShield) : 0f);
		}
	}
}
