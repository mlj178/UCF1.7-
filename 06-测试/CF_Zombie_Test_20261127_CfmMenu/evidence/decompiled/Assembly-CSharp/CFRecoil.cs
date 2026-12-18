using UnityEngine;
using cowsins;

[DefaultExecutionOrder(-200)]
public class CFRecoil : MonoBehaviour
{
	public CFRecoilProfile profile;

	[Header("CF per-shot camera kick")]
	private Vector2 screenSpring;

	private float shotPunchAt = -100f;

	public float shotPunchScale = 0.3f;

	public float shotPunchReturn = 24f;

	private WeaponController controller;

	private PlayerDependencies dependencies;

	private WeaponIdentification id;

	private bool held;

	public Vector2 ScreenSpringDegrees => screenSpring;

	public CFRecoilState State { get; private set; }

	public Vector2 AppliedCameraDegrees { get; set; }

	public bool Equipped
	{
		get
		{
			if ((bool)controller && controller.Id == id && base.isActiveAndEnabled)
			{
				return profile;
			}
			return false;
		}
	}

	public int Posture { get; private set; }

	public Vector2 CameraDegrees
	{
		get
		{
			if (State == null)
			{
				return Vector2.zero;
			}
			return State.Degrees * profile.visualMultiplier + screenSpring;
		}
	}

	private void Awake()
	{
		id = GetComponent<WeaponIdentification>();
		if ((bool)profile)
		{
			State = new CFRecoilState(profile);
		}
	}

	private void Start()
	{
		controller = GetComponentInParent<WeaponController>();
		if (!controller)
		{
			WeaponController[] array = Object.FindObjectsByType<WeaponController>();
			foreach (WeaponController weaponController in array)
			{
				if ((bool)weaponController.WeaponHolder && base.transform.IsChildOf(weaponController.WeaponHolder))
				{
					controller = weaponController;
					break;
				}
			}
		}
		if ((bool)controller)
		{
			dependencies = controller.GetComponent<PlayerDependencies>();
			controller.Events.OnShootHitscanProjectile.AddListener(OnShot);
			controller.Events.OnStartReload.AddListener(OnReload);
		}
	}

	private void Update()
	{
		if (Equipped && State != null && !(dependencies == null))
		{
			IPlayerMovementStateProvider playerMovementState = dependencies.PlayerMovementState;
			bool flag = playerMovementState.CurrentVelocityMagnitude > 0.2f;
			Posture = ((!playerMovementState.Grounded) ? 4 : ((!playerMovementState.IsCrouching) ? (flag ? 2 : 0) : ((!flag) ? 1 : 3)));
			bool flag2 = dependencies.InputManager.Shooting && !controller.IsReloading;
			if (flag2 && !held)
			{
				State.BeginTrigger(Time.time);
			}
			if (!flag2 && held)
			{
				State.EndTrigger();
			}
			held = flag2;
			State.Tick(Time.deltaTime, Posture);
			if (Time.time > shotPunchAt)
			{
				screenSpring *= Mathf.Exp((0f - Mathf.Max(1f, shotPunchReturn)) * Time.deltaTime);
			}
			if (screenSpring.sqrMagnitude < 1E-06f)
			{
				screenSpring = Vector2.zero;
			}
		}
	}

	private void OnShot()
	{
		if (Equipped && State != null)
		{
			State.Fire(Time.time, Posture, Random.value, Random.value);
			CFArsenalItem component = GetComponent<CFArsenalItem>();
			if (!component || (!(component.category == "Melee") && !(component.category == "Grenade")))
			{
				float num = ((Posture == 1 || Posture == 3) ? 0.8f : 1f);
				float num2 = (controller.IsAiming ? 0.4f : 1f);
				Vector2 vector = new Vector2(State.pitchTarget - State.pitch, State.yawTarget - State.yaw) * 57.29578f;
				vector.x = Mathf.Clamp(vector.x, -2.5f, 0f);
				vector.y = Mathf.Clamp(vector.y, -1.5f, 1.5f);
				screenSpring += vector * (shotPunchScale * num * num2);
				screenSpring = new Vector2(Mathf.Clamp(screenSpring.x, -1.2f, 0f), Mathf.Clamp(screenSpring.y, -0.45f, 0.45f));
				shotPunchAt = Time.time;
			}
		}
	}

	private void OnReload()
	{
		if (Equipped && State != null)
		{
			State.EndTrigger();
			held = false;
		}
	}

	private void OnDisable()
	{
		State?.Reset();
		held = false;
		screenSpring = Vector2.zero;
		shotPunchAt = -100f;
	}

	private void OnDestroy()
	{
		if ((bool)controller)
		{
			controller.Events.OnShootHitscanProjectile.RemoveListener(OnShot);
			controller.Events.OnStartReload.RemoveListener(OnReload);
		}
	}

	public Vector3 ShotDirection(Transform view)
	{
		Vector3 eulerAngles = view.eulerAngles;
		if (eulerAngles.x > 180f)
		{
			eulerAngles.x -= 360f;
		}
		Quaternion quaternion = Quaternion.Euler(eulerAngles.x - AppliedCameraDegrees.x, eulerAngles.y - AppliedCameraDegrees.y, eulerAngles.z);
		Vector2 degrees = State.Degrees;
		Quaternion quaternion2 = quaternion * Quaternion.Euler(degrees.x, degrees.y, 0f);
		float num = State.Spread(Posture);
		CFArsenalItem component = GetComponent<CFArsenalItem>();
		if ((bool)component && component.scoped && controller.IsAiming)
		{
			num *= 0.015f;
		}
		float num2 = Random.Range(0f - num, num);
		float num3 = Random.Range(0f - num, num);
		if (State.direction == 1)
		{
			num2 = Mathf.Abs(num2);
		}
		else if (State.direction == -1)
		{
			num2 = 0f - Mathf.Abs(num2);
		}
		return (quaternion2 * (Vector3.forward + Vector3.right * num2 + Vector3.up * num3)).normalized;
	}
}
