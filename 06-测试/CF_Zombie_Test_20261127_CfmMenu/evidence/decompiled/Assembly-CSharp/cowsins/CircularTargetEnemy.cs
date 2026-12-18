using UnityEngine;

namespace cowsins;

public class CircularTargetEnemy : EnemyHealth
{
	[Tooltip("Direction of the movement. Whenever it reaches the end, it will go the opposite direction")]
	[SerializeField]
	private Vector3 movementDirection;

	[Tooltip("Amount of time that the target will keep moving on the same direction")]
	[SerializeField]
	private float directionDuration;

	[Tooltip("Target velocity magnitude")]
	[SerializeField]
	private float speed;

	[SerializeField]
	private float timeToRevive;

	private Vector3 movementDir;

	private float movementTimer;

	private Collider col;

	public override void Start()
	{
		base.Start();
		movementDir = movementDirection;
		movementTimer = directionDuration;
		col = GetComponent<Collider>();
	}

	public void Update()
	{
		if (!isDead)
		{
			base.transform.position = Vector3.MoveTowards(base.transform.position, base.transform.position + base.transform.TransformDirection(movementDir), speed * Time.deltaTime);
			movementTimer -= Time.deltaTime;
			if (movementTimer <= 0f)
			{
				ResetMovement();
			}
		}
	}

	private void ResetMovement()
	{
		movementDir = -movementDir;
		movementTimer = directionDuration;
	}

	public override void Damage(float damage, bool isHeadshot)
	{
		if (!isDead)
		{
			base.Damage(damage, isHeadshot);
		}
	}

	public override void Die()
	{
		if (isDead)
		{
			return;
		}
		isDead = true;
		events.OnDeath.Invoke();
		for (int i = 0; i < base.transform.childCount; i++)
		{
			GameObject gameObject = base.transform.GetChild(i).gameObject;
			if (gameObject != null)
			{
				gameObject.SetActive(value: false);
			}
		}
		col.enabled = false;
		if (playDieSFX)
		{
			SoundManager.Instance.PlaySound(dieSFX, 0f, 0f, randomPitch: false);
		}
		Invoke("Revive", timeToRevive);
	}

	private new void Revive()
	{
		isDead = false;
		health = maxHealth;
		shield = maxShield;
		for (int i = 0; i < base.transform.childCount; i++)
		{
			GameObject gameObject = base.transform.GetChild(i).gameObject;
			if (gameObject != null)
			{
				gameObject.SetActive(value: true);
			}
		}
		col.enabled = true;
	}
}
