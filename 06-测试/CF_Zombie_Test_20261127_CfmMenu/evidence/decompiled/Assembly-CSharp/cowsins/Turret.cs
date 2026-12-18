using UnityEngine;

namespace cowsins;

public class Turret : MonoBehaviour
{
	public enum TargetType
	{
		Player,
		Enemies
	}

	public enum RangeShape
	{
		Sphere,
		Cube,
		Cone
	}

	[SerializeField]
	[Title("Target Settings", true, 0f)]
	[Tooltip("Choose whether this turret targets the Player or Enemies.")]
	private TargetType targetType;

	[SerializeField]
	private bool displayGizmos = true;

	[SerializeField]
	private Animator animator;

	[SerializeField]
	[Tooltip("The part of the turret that rotates.")]
	private Transform turretHead;

	[SerializeField]
	[Title("Range Shape", true, 0f)]
	[Tooltip("Select the detection range shape.")]
	private RangeShape rangeShape;

	[SerializeField]
	[Tooltip("Distance within the player is detectable (Sphere mode).")]
	private float detectionRadius = 10f;

	[SerializeField]
	[Tooltip("Bounds of the cube detection area.")]
	private Vector3 cubeBounds = new Vector3(10f, 10f, 10f);

	[SerializeField]
	[Tooltip("Maximum distance of cone detection.")]
	private float coneRange = 15f;

	[SerializeField]
	[Tooltip("Angle of the cone in degrees.")]
	[Range(0f, 180f)]
	private float coneAngle = 60f;

	[SerializeField]
	[Tooltip("If true, cone uses a fixed direction. If false, cone rotates with turret head.")]
	private bool coneStaticDirection;

	[SerializeField]
	[Tooltip("Horizontal rotation angle (0-360 degrees).")]
	[Range(0f, 360f)]
	private float coneHorizontalAngle;

	[SerializeField]
	[Tooltip("Vertical rotation angle (-90 to 90 degrees).")]
	[Range(-90f, 90f)]
	private float coneVerticalAngle;

	[SerializeField]
	[Tooltip("Enable vertical movement.")]
	[Title("Basic Settings", true, 0f)]
	private bool allowVerticalMovement;

	[SerializeField]
	[Tooltip("Speed of rotation interpolation.")]
	private float lerpSpeed = 5f;

	[SerializeField]
	[Tooltip("Check for line of sight to target. If blocked, turret won't track.")]
	private bool requireLineOfSight;

	[SerializeField]
	[Tooltip("Layers that block line of sight.")]
	private LayerMask obstacleLayers;

	[SerializeField]
	[Title("Projectile Settings", true, 0f)]
	private GameObject projectilePrefab;

	[SerializeField]
	[Min(0f)]
	private float projectileSpeed;

	[SerializeField]
	[Min(0f)]
	private float projectileDamage;

	[SerializeField]
	[Min(0f)]
	private float projectileDuration;

	[SerializeField]
	private Transform firePoint;

	[SerializeField]
	private GameObject muzzleFlash;

	[SerializeField]
	[Tooltip("Shots per second.")]
	[Title("Shooting", true, 0f)]
	private float fireRate = 2f;

	[SerializeField]
	[Title("Pool Settings", true, 0f)]
	private int projectilePoolSize;

	private bool canShoot;

	private float fireCooldown;

	private Transform target;

	private Vector3 targetDirection;

	private Quaternion targetRotation;

	private void Start()
	{
		InitializeTarget();
		PoolManager.Instance.RegisterPool(projectilePrefab, projectilePoolSize);
		PoolManager.Instance.RegisterPool(muzzleFlash, projectilePoolSize);
	}

	private void Update()
	{
		UpdateTarget();
		if (!(target == null))
		{
			Vector3 direction = target.position - base.transform.position;
			if (!allowVerticalMovement)
			{
				direction.y = 0f;
			}
			if (IsTargetInRange(target.position) && HasLineOfSight(target.position))
			{
				AimAtTarget(direction);
				Shoot(direction);
			}
			else
			{
				canShoot = false;
				fireCooldown = fireRate;
			}
		}
	}

	private void InitializeTarget()
	{
		if (targetType == TargetType.Player)
		{
			FindClosestPlayer();
		}
	}

	private void UpdateTarget()
	{
		if (targetType == TargetType.Player)
		{
			FindClosestPlayer();
		}
		else if (targetType == TargetType.Enemies)
		{
			FindClosestEnemy();
		}
	}

	private void FindClosestPlayer()
	{
		GameObject[] array = GameObject.FindGameObjectsWithTag("Player");
		float num = float.PositiveInfinity;
		target = null;
		GameObject[] array2 = array;
		foreach (GameObject gameObject in array2)
		{
			if (IsTargetInRange(gameObject.transform.position) && HasLineOfSight(gameObject.transform.position))
			{
				float num2 = Vector3.Distance(base.transform.position, gameObject.transform.position);
				if (num2 < num)
				{
					num = num2;
					target = gameObject.transform;
				}
			}
		}
	}

	private bool IsTargetInRange(Vector3 targetPosition)
	{
		return rangeShape switch
		{
			RangeShape.Sphere => IsInSphereRange(targetPosition), 
			RangeShape.Cube => IsInCubeRange(targetPosition), 
			RangeShape.Cone => IsInConeRange(targetPosition), 
			_ => false, 
		};
	}

	private bool IsInSphereRange(Vector3 targetPosition)
	{
		return Vector3.Distance(base.transform.position, targetPosition) <= detectionRadius;
	}

	private bool IsInCubeRange(Vector3 targetPosition)
	{
		Vector3 vector = base.transform.InverseTransformPoint(targetPosition);
		if (Mathf.Abs(vector.x) <= cubeBounds.x / 2f && Mathf.Abs(vector.y) <= cubeBounds.y / 2f)
		{
			return Mathf.Abs(vector.z) <= cubeBounds.z / 2f;
		}
		return false;
	}

	private bool IsInConeRange(Vector3 targetPosition)
	{
		Vector3 to = targetPosition - base.transform.position;
		if (to.magnitude > coneRange)
		{
			return false;
		}
		return Vector3.Angle(GetConeForwardDirection(), to) <= coneAngle / 2f;
	}

	private Vector3 GetConeForwardDirection()
	{
		if (coneStaticDirection)
		{
			Quaternion quaternion = Quaternion.Euler(coneVerticalAngle, coneHorizontalAngle, 0f);
			return base.transform.TransformDirection(quaternion * Vector3.forward);
		}
		if (!(turretHead != null))
		{
			return base.transform.forward;
		}
		return turretHead.forward;
	}

	private bool HasLineOfSight(Vector3 targetPosition)
	{
		if (!requireLineOfSight)
		{
			return true;
		}
		Vector3 vector = targetPosition - base.transform.position;
		float magnitude = vector.magnitude;
		if (Physics.Raycast(base.transform.position, vector.normalized, out var _, magnitude, obstacleLayers))
		{
			return false;
		}
		return true;
	}

	private void AimAtTarget(Vector3 direction)
	{
		canShoot = true;
		Quaternion to = Quaternion.LookRotation(direction);
		turretHead.rotation = Quaternion.RotateTowards(turretHead.rotation, to, lerpSpeed * 100f * Time.deltaTime);
	}

	private void Shoot(Vector3 direction)
	{
		fireCooldown -= Time.deltaTime;
		if (canShoot && !(fireCooldown > 0f))
		{
			fireCooldown = fireRate;
			animator?.SetTrigger("Fire");
			PoolManager.Instance.GetFromPool(muzzleFlash, firePoint.position, firePoint.rotation);
			PoolManager.Instance.GetFromPool(projectilePrefab, firePoint.position, Quaternion.identity).GetComponent<TurretProjectile>().Initialize(targetType, direction.normalized, projectileDamage, projectileSpeed, projectileDuration, obstacleLayers, ReturnProjectileToPool);
		}
	}

	private void ReturnProjectileToPool(TurretProjectile proj)
	{
		proj.destroyEvent.RemoveAllListeners();
		PoolManager.Instance?.ReturnToPool(proj.gameObject, projectilePrefab);
	}

	private void FindClosestEnemy()
	{
		GameObject[] array = GameObject.FindGameObjectsWithTag("Enemy");
		float num = float.PositiveInfinity;
		target = null;
		GameObject[] array2 = array;
		foreach (GameObject gameObject in array2)
		{
			if (gameObject == base.gameObject)
			{
				continue;
			}
			EnemyHealth component = gameObject.GetComponent<EnemyHealth>();
			if (!(component == null) && !component.IsDead && IsTargetInRange(gameObject.transform.position) && HasLineOfSight(gameObject.transform.position))
			{
				float num2 = Vector3.Distance(base.transform.position, gameObject.transform.position);
				if (num2 < num)
				{
					num = num2;
					target = gameObject.transform;
				}
			}
		}
	}

	private void OnDrawGizmosSelected()
	{
		if (displayGizmos)
		{
			Gizmos.color = Color.yellow;
			switch (rangeShape)
			{
			case RangeShape.Sphere:
				DrawSphereGizmo();
				break;
			case RangeShape.Cube:
				DrawCubeGizmo();
				break;
			case RangeShape.Cone:
				DrawConeGizmo();
				break;
			}
		}
	}

	private void DrawSphereGizmo()
	{
		Gizmos.matrix = Matrix4x4.TRS(base.transform.position, Quaternion.identity, Vector3.one);
		Gizmos.DrawWireSphere(Vector3.zero, detectionRadius);
	}

	private void DrawCubeGizmo()
	{
		Gizmos.matrix = Matrix4x4.TRS(base.transform.position, base.transform.rotation, Vector3.one);
		Gizmos.DrawWireCube(Vector3.zero, cubeBounds);
	}

	private void DrawConeGizmo()
	{
		Vector3 vector;
		if (coneStaticDirection)
		{
			Quaternion quaternion = Quaternion.Euler(coneVerticalAngle, coneHorizontalAngle, 0f);
			vector = base.transform.TransformDirection(quaternion * Vector3.forward);
		}
		else
		{
			vector = ((turretHead != null) ? turretHead.forward : base.transform.forward);
		}
		Vector3 position = base.transform.position;
		int num = 16;
		float angle = coneAngle / 2f;
		Vector3 vector2 = Vector3.Cross(vector, Vector3.up);
		if (vector2.sqrMagnitude < 0.001f)
		{
			vector2 = Vector3.Cross(vector, Vector3.right);
		}
		vector2.Normalize();
		Vector3[] array = new Vector3[num + 1];
		for (int i = 0; i <= num; i++)
		{
			Vector3 axis = Quaternion.AngleAxis((float)i / (float)num * 360f, vector) * vector2;
			Vector3 vector3 = Quaternion.AngleAxis(angle, axis) * vector;
			array[i] = vector3;
		}
		for (int j = 0; j < num; j++)
		{
			Gizmos.DrawLine(position + array[j] * coneRange, position + array[j + 1] * coneRange);
		}
		for (int k = 0; k <= num; k += num / 4)
		{
			Gizmos.DrawLine(position, position + array[k] * coneRange);
		}
		Gizmos.DrawLine(position, position + vector * coneRange);
	}
}
