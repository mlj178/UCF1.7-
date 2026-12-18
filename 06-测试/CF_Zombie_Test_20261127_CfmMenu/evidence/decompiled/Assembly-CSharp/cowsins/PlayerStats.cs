using System;
using CFBots;
using UnityEngine;
using UnityEngine.Events;

namespace cowsins;

[Serializable]
[DefaultExecutionOrder(10)]
public class PlayerStats : MonoBehaviour, IDamageable, IPlayerStatsProvider, IFallHeightProvider, IPlayerStatsEventsProvider
{
	[Serializable]
	public class UserStatsEvents
	{
		public UnityEvent OnDeath;

		public UnityEvent OnDamage;

		public UnityEvent OnHeal;
	}

	[ReadOnly]
	public float health;

	[ReadOnly]
	public float shield;

	public float maxHealth;

	public float maxShield;

	[Tooltip("If enabled, makes the rigidbody kinematic on death. Player loses control either way.")]
	[SerializeField]
	private bool freezePlayerOnDeath;

	[Tooltip("Turn on to apply damage on falling from great height")]
	[SerializeField]
	private bool takesFallDamage;

	[Tooltip("Minimum height ( in units ) the player has to fall from in order to take damage")]
	[SerializeField]
	[Min(1f)]
	private float minimumHeightDifferenceToApplyDamage;

	[Tooltip("How the damage will increase on landing if the damage on fall is going to be applied")]
	[SerializeField]
	private float fallDamageMultiplier;

	[SerializeField]
	private bool enableAutoHeal;

	[SerializeField]
	[Min(0f)]
	private float healRate;

	[SerializeField]
	private float healAmount;

	[SerializeField]
	private bool restartAutoHealAfterBeingDamaged;

	[SerializeField]
	private float restartAutoHealTime;

	private float? currentFallHeight;

	private bool isDead;

	private PlayerDependencies playerDependencies;

	private IPlayerMovementStateProvider player;

	private IPlayerMovementEventsProvider playerEvents;

	private IPlayerMultipliers multipliers;

	public UserStatsEvents userEvents;

	private bool wasHealthOverridden;

	public bool IsDead => isDead;

	public float Health => health;

	public float MaxHealth => maxHealth;

	public float Shield => shield;

	public float MaxShield => maxShield;

	public float? CurrentFallHeight => currentFallHeight;

	public bool FreezePlayerOnDeath => freezePlayerOnDeath;

	public bool TakesFallDamage => takesFallDamage;

	public bool EnableAutoHeal => enableAutoHeal;

	public bool RestartAutoHealAfterBeingDamaged => restartAutoHealAfterBeingDamaged;

	public PlayerStatsEvents Events { get; } = new PlayerStatsEvents();

	public event Action OnDie;

	public void AddOnDieListener(Action listener)
	{
		OnDie += listener;
	}

	public void RemoveOnDieListener(Action listener)
	{
		OnDie -= listener;
	}

	private void Awake()
	{
		GetAllReferences();
	}

	private void Start()
	{
		if (!wasHealthOverridden)
		{
			health = maxHealth;
			shield = maxShield;
		}
		Events.OnInitializeHealth?.Invoke(this);
		if (enableAutoHeal)
		{
			StartAutoHeal();
		}
	}

	private void Update()
	{
		if (takesFallDamage && !player.IsClimbing && !IsDead)
		{
			ManageFallDamage();
		}
	}

	public void Damage(float _damage, bool isHeadshot)
	{
		CFNanoActor component = GetComponent<CFNanoActor>();
		if ((bool)component && (bool)component.Mode)
		{
			component.ReceiveEnvironment(_damage);
			return;
		}
		if (player == null)
		{
			player = playerDependencies.PlayerMovementState;
		}
		if (player == null || !player.IsDashing || !player.DamageProtectionWhileDashing)
		{
			if (multipliers == null && playerDependencies != null)
			{
				multipliers = playerDependencies.PlayerMultipliers;
			}
			float num = ((multipliers != null) ? Mathf.Max(0f, multipliers.DamageTakenMultiplier.Value) : 1f);
			float num2 = Mathf.Abs(_damage * num);
			userEvents.OnDamage.Invoke();
			Events.OnDamageTaken?.Invoke(num2);
			if (num2 <= shield)
			{
				shield -= num2;
			}
			else
			{
				num2 -= shield;
				shield = 0f;
				health -= num2;
			}
			Events.OnHealthChanged?.Invoke(health, shield, arg2: true);
			if (health <= 0f && !IsDead)
			{
				Die();
			}
			if (enableAutoHeal && restartAutoHealAfterBeingDamaged)
			{
				CancelInvoke("AutoHeal");
				InvokeRepeating("AutoHeal", restartAutoHealTime, healRate);
			}
		}
	}

	public void Heal(float healAmount)
	{
		float num = Mathf.Abs(healAmount * ((multipliers != null) ? multipliers.HealMultiplier.Value : 1f));
		if ((!(maxShield > 0f) || shield != maxShield) && (maxShield != 0f || health != maxHealth))
		{
			userEvents.OnHeal.Invoke();
			float num2 = Mathf.Min(num, maxHealth - health);
			health += num2;
			float num3 = num - num2;
			if (num3 > 0f && maxShield > 0f)
			{
				shield = Mathf.Min(shield + num3, maxShield);
			}
			Events.OnHealthChanged?.Invoke(health, shield, arg2: false);
		}
	}

	public void HealFull()
	{
		if (!IsFullyHealed())
		{
			health = maxHealth;
			shield = maxShield;
			Events.OnHealthChanged?.Invoke(health, shield, arg2: false);
		}
	}

	public bool IsFullyHealed()
	{
		if (MaxShield > 0f)
		{
			if (shield >= MaxShield)
			{
				return health >= MaxHealth;
			}
			return false;
		}
		return health >= MaxHealth;
	}

	private void Die()
	{
		isDead = true;
		this.OnDie?.Invoke();
		userEvents.OnDeath.Invoke();
	}

	public void SetDead()
	{
		if (!isDead)
		{
			Die();
		}
	}

	private void GetAllReferences()
	{
		playerDependencies = GetComponent<PlayerDependencies>();
		player = playerDependencies.PlayerMovementState;
		playerEvents = playerDependencies.PlayerMovementEvents;
		multipliers = playerDependencies.PlayerMultipliers;
	}

	private void ManageFallDamage()
	{
		if ((!player.Grounded && base.transform.position.y > currentFallHeight) || (!player.Grounded && !currentFallHeight.HasValue))
		{
			currentFallHeight = base.transform.position.y;
		}
		if (player.Grounded && currentFallHeight.HasValue && base.transform.position.y < currentFallHeight)
		{
			float y = base.transform.position.y;
			float num = currentFallHeight.GetValueOrDefault() - y;
			if (num > minimumHeightDifferenceToApplyDamage)
			{
				Damage(num * fallDamageMultiplier, isHeadshot: false);
			}
			currentFallHeight = null;
		}
	}

	public void SetFallHeight(float newFallHeight)
	{
		currentFallHeight = newFallHeight;
	}

	private void StartAutoHeal()
	{
		InvokeRepeating("AutoHeal", healRate, healRate);
	}

	private void AutoHeal()
	{
		if (!(shield >= maxShield) || !(health >= maxHealth))
		{
			Heal(healAmount);
		}
	}

	public void Respawn(Vector3 respawnPosition)
	{
		isDead = false;
		HealFull();
		if (player == null || playerEvents == null)
		{
			GetAllReferences();
		}
		playerEvents.Events.OnRespawn?.Invoke(respawnPosition, player.Orientation.Rotation, arg2: true, arg3: true);
	}

	public void SuspendAutoHealForMode()
	{
		enableAutoHeal = false;
		CancelInvoke("AutoHeal");
	}

	public void OverrideHealth(float health, float maxHealth, float shield, float maxShield)
	{
		this.health = health;
		this.maxHealth = maxHealth;
		this.shield = shield;
		this.maxShield = maxShield;
		wasHealthOverridden = true;
	}
}
