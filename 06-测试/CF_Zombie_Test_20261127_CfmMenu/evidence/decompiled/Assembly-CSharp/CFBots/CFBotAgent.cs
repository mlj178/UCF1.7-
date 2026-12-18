using System;
using System.Collections;
using System.Collections.Generic;
using CFHUD;
using UnityEngine;
using UnityEngine.AI;
using cowsins;

namespace CFBots;

[RequireComponent(typeof(NavMeshAgent), typeof(CFTeamMember))]
public class CFBotAgent : MonoBehaviour, IDamageable
{
	private struct Traffic
	{
		public Vector3 position;

		public Vector3 destination;

		public Vector3 ahead;

		public bool reserved;
	}

	private System.Random navigationRandom;

	private NavMeshPath candidateRoute;

	private float roamDistance;

	private float routeReviewAt;

	private Vector3 flankOffset;

	public CFBotAnimation animationPlayer;

	public CFBotWeaponVisual weaponVisual;

	public Weapon_SO weapon;

	public CFTeamMember member;

	[Range(0f, 1f)]
	public float abilityLevel = 0.5f;

	public float maxHealth = 100f;

	public float viewDistance = 45f;

	public float combatDistance = 16f;

	public float respawnDelay = 5f;

	public float maxArmor = 100f;

	public bool hasVest = true;

	public bool hasHelmet = true;

	public bool respawn = true;

	public bool shootingEnabled = true;

	public float standingHeight = 2.75f;

	public float runSpeed = 5.5f;

	public float walkSpeed = 3.6f;

	public float crouchSpeed = 2.1f;

	public bool allowCombatCrouch = true;

	public Vector3[] patrolPoints;

	public int slotIndex;

	private Transform headBone;

	private SphereCollider headCollider;

	private CapsuleCollider bodyCollider;

	private float crouchUntil;

	private float nextCrouch;

	private float nextSight;

	private float progressAt;

	private Vector3 progressPoint;

	private NavMeshPath route;

	private Vector3 spawn;

	private Vector3 lastSeen;

	private Vector3 aimDirection;

	private Quaternion spawnRotation;

	private float nextScan;

	private float nextPath;

	private float nextShot;

	private float reactAt;

	private float lastSeenTime;

	private float reloadUntil;

	private float respawnAt;

	private float strafeUntil;

	private Vector3 strafePoint;

	private int patrolIndex;

	private readonly RaycastHit[] hits = new RaycastHit[64];

	private Collider[] hitboxes;

	public CFBotMatch match;

	public float RoamSpeedScale { get; private set; } = 1f;

	public float RoamStartDelay { get; private set; }

	public Vector3 PersonalDestination { get; private set; }

	public int PersonalRouteChoices { get; private set; }

	public float Armor { get; private set; }

	public float Health { get; private set; }

	public float Shield => Armor;

	public bool IsDead
	{
		get
		{
			CFNanoActor component = GetComponent<CFNanoActor>();
			if ((object)component == null || !component.Mode)
			{
				return Health <= 0f;
			}
			return !component.Alive;
		}
	}

	public CFBotState State { get; private set; }

	public CFTeamMember Target { get; private set; }

	public int Ammo { get; private set; }

	public int ShotsFired { get; private set; }

	public int Kills { get; private set; }

	public int Deaths { get; private set; }

	public CFKillDetails LastKill { get; private set; }

	public int DamageEvents { get; private set; }

	public float LastDamage { get; private set; }

	public float LastArmorDamage { get; private set; }

	public CFHitZone LastHitZone { get; private set; }

	public int LastDamageFrame { get; private set; } = -1;

	public bool HasLineOfSight { get; private set; }

	public bool IsCrouching { get; private set; }

	public Vector3 EyePoint
	{
		get
		{
			if (!animationPlayer || !animationPlayer.native)
			{
				return base.transform.position + Vector3.up * standingHeight * 0.88f;
			}
			return HeadPoint();
		}
	}

	public Vector3 ChestPoint => base.transform.position + Vector3.up * standingHeight * (IsCrouching ? 0.43f : 0.65f);

	public int NavigationRecoveries { get; private set; }

	public float ZoomSpeed => Mathf.Lerp(5f, 10f, abilityLevel);

	public float ShootAccuracy => Mathf.Lerp(0.6f, 0.9f, abilityLevel);

	public float RecoilControl => Mathf.Lerp(0.5f, 0.9f, abilityLevel);

	public float RecoilRange => Mathf.Lerp(0.25f, 0.1f, abilityLevel);

	public NavMeshAgent Agent { get; private set; }

	public float FireInterval => Mathf.Max(0.06f, weapon ? weapon.fireRate : 0.1f);

	public static event Action<CFBotAgent, CFTeamMember, bool, Weapon_SO> PlayerKilledEnemy;

	private float PersonalRandom(float min, float max)
	{
		return Mathf.Lerp(min, max, (float)navigationRandom.NextDouble());
	}

	private void InitializeIndependentRoaming()
	{
		navigationRandom = new System.Random((slotIndex + 1) * 73856093 + (int)(member.team + 1) * 19349663 + Time.frameCount * 83);
		candidateRoute = new NavMeshPath();
		roamDistance = PersonalRandom(12f, 28f);
		RoamSpeedScale = PersonalRandom(0.92f, 1.08f);
		RoamStartDelay = PersonalRandom(0.05f, 1.8f);
		nextPath = Time.time + RoamStartDelay;
		routeReviewAt = Time.time + PersonalRandom(2f, 4f);
		float f = PersonalRandom(0f, MathF.PI * 2f);
		flankOffset = new Vector3(Mathf.Cos(f), 0f, Mathf.Sin(f)) * PersonalRandom(3f, 7f);
	}

	private void ChoosePatrolRoute()
	{
		if ((bool)match && (match.FreezeMovement || match.AnimationTestActive))
		{
			return;
		}
		Vector3[] array = ((match != null) ? match.NavigationRoamPoints : null);
		if (array == null || array.Length == 0)
		{
			array = patrolPoints;
		}
		if (array == null || array.Length == 0)
		{
			return;
		}
		List<Traffic> list = new List<Traffic>();
		if ((bool)match)
		{
			foreach (CFBotAgent bot in match.Bots)
			{
				if ((bool)bot && !(bot == this) && !bot.IsDead && bot.member.team == member.team && (bool)bot.Agent && bot.Agent.isOnNavMesh)
				{
					Vector3 position = bot.transform.position;
					Vector3 vector = Vector3.ProjectOnPlane(bot.Agent.steeringTarget - position, Vector3.up);
					list.Add(new Traffic
					{
						position = position,
						destination = bot.PersonalDestination,
						reserved = (bot.State == CFBotState.Patrol && bot.PersonalRouteChoices > 0 && bot.Agent.hasPath),
						ahead = position + vector.normalized * Mathf.Min(6f, vector.magnitude)
					});
				}
			}
		}
		Vector3 vector2 = base.transform.position;
		float num = float.PositiveInfinity;
		int num2 = (((bool)match && match.Bots.Count > 32) ? 32 : 40);
		for (int i = 0; i < num2; i++)
		{
			Vector3 sourcePosition = array[navigationRandom.Next(array.Length)];
			if (i % 3 == 0)
			{
				float f = PersonalRandom(0f, MathF.PI * 2f);
				sourcePosition = base.transform.position + new Vector3(Mathf.Cos(f), 0f, Mathf.Sin(f)) * PersonalRandom(6f, roamDistance);
			}
			if (!NavMesh.SamplePosition(sourcePosition, out var hit, 1.5f, Agent.areaMask))
			{
				continue;
			}
			sourcePosition = hit.position;
			float num3 = Vector3.Distance(base.transform.position, sourcePosition);
			if (num3 < 5f || num3 > 45f)
			{
				continue;
			}
			bool flag = false;
			foreach (Traffic item in list)
			{
				if (item.reserved && (sourcePosition - item.destination).sqrMagnitude < 4f)
				{
					flag = true;
					break;
				}
			}
			if (flag || !Agent.CalculatePath(sourcePosition, candidateRoute) || candidateRoute.status != NavMeshPathStatus.PathComplete)
			{
				continue;
			}
			Vector3[] corners = candidateRoute.corners;
			if (corners.Length < 2)
			{
				continue;
			}
			float num4 = 0f;
			for (int j = 1; j < corners.Length; j++)
			{
				num4 += Vector3.Distance(corners[j - 1], corners[j]);
			}
			if (num4 > 65f)
			{
				continue;
			}
			Vector3 vector3 = PathPoint(corners, 6f);
			float num5 = Mathf.Abs(num4 - roamDistance) * 0.45f + num4 * 0.08f + PersonalRandom(0f, 5f);
			foreach (Traffic item2 in list)
			{
				if (item2.reserved)
				{
					num5 += 25f / (1f + (sourcePosition - item2.destination).sqrMagnitude * 0.2f);
				}
				num5 += 18f / (1f + (sourcePosition - item2.position).sqrMagnitude * 0.25f);
				if (Vector3.Distance(base.transform.position, item2.position) < 14f)
				{
					num5 += 24f / (1f + (vector3 - item2.ahead).sqrMagnitude * 0.3f);
				}
			}
			if (num5 < num)
			{
				num = num5;
				vector2 = sourcePosition;
			}
		}
		if (num < float.PositiveInfinity && SetDestination(vector2))
		{
			PersonalDestination = vector2;
			PersonalRouteChoices++;
			routeReviewAt = Time.time + PersonalRandom(2.5f, 5f);
		}
	}

	private static Vector3 PathPoint(Vector3[] corners, float distance)
	{
		for (int i = 1; i < corners.Length; i++)
		{
			float num = Vector3.Distance(corners[i - 1], corners[i]);
			if (num >= distance)
			{
				return Vector3.Lerp(corners[i - 1], corners[i], distance / Mathf.Max(0.001f, num));
			}
			distance -= num;
		}
		return corners[^1];
	}

	private bool ShouldDiversifyRoute()
	{
		if (Time.time < routeReviewAt)
		{
			return false;
		}
		routeReviewAt = Time.time + PersonalRandom(2f, 4f);
		if (!match || Agent.velocity.sqrMagnitude < 1f)
		{
			return false;
		}
		Vector3 normalized = Agent.velocity.normalized;
		foreach (CFBotAgent bot in match.Bots)
		{
			if ((bool)bot && !(bot == this) && !bot.IsDead && bot.member.team == member.team && !(bot.Agent.velocity.sqrMagnitude < 1f))
			{
				Vector3 vector = bot.transform.position - base.transform.position;
				float num = Vector3.Dot(vector, normalized);
				if (num > 0.8f && num < 5f && (vector - normalized * num).sqrMagnitude < 1.5f && Vector3.Dot(normalized, bot.Agent.velocity.normalized) > 0.85f)
				{
					return true;
				}
			}
		}
		return false;
	}

	private void ChoosePersonalChase(Vector3 enemy)
	{
		Vector3 vector = enemy + flankOffset;
		if (Vector3.Distance(base.transform.position, vector) < 1.5f && !HasLineOfSight)
		{
			float f = PersonalRandom(0f, MathF.PI * 2f);
			flankOffset = new Vector3(Mathf.Cos(f), 0f, Mathf.Sin(f)) * PersonalRandom(3f, 7f);
			vector = enemy + flankOffset;
		}
		if (!SetDestination(vector))
		{
			SetDestination(enemy);
		}
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetKillListeners()
	{
		CFBotAgent.PlayerKilledEnemy = null;
	}

	private void Start()
	{
		if (!GetComponent<CFBotLinkTraversal>())
		{
			base.gameObject.AddComponent<CFBotLinkTraversal>();
		}
		route = new NavMeshPath();
		Agent = GetComponent<NavMeshAgent>();
		member = GetComponent<CFTeamMember>();
		member.bot = this;
		Health = maxHealth;
		Armor = ((hasVest || hasHelmet) ? maxArmor : 0f);
		Ammo = (weapon ? weapon.magazineSize : 30);
		spawn = base.transform.position;
		spawnRotation = base.transform.rotation;
		hitboxes = GetComponentsInChildren<Collider>();
		animationPlayer.Initialize();
		aimDirection = base.transform.forward;
		State = CFBotState.Patrol;
		bodyCollider = GetComponent<CapsuleCollider>();
		Transform[] bones = animationPlayer.native.bones;
		foreach (Transform transform in bones)
		{
			if (transform.name == "M-bone Head")
			{
				headBone = transform;
			}
		}
		CFBotHitbox[] componentsInChildren = GetComponentsInChildren<CFBotHitbox>();
		foreach (CFBotHitbox cFBotHitbox in componentsInChildren)
		{
			if (cFBotHitbox.head)
			{
				headCollider = cFBotHitbox.GetComponent<SphereCollider>();
			}
		}
		InitializeIndependentRoaming();
		nextCrouch = Time.time + (float)UnityEngine.Random.Range(3, 6);
		Agent.autoTraverseOffMeshLink = false;
		Agent.updateRotation = false;
		Agent.autoRepath = true;
		Agent.acceleration = 24f;
		Agent.stoppingDistance = 0.35f;
		Agent.obstacleAvoidanceType = ObstacleAvoidanceType.HighQualityObstacleAvoidance;
		Agent.avoidancePriority = 20 + (slotIndex * 7 + (int)member.team * 13) % 60;
		viewDistance = Mathf.Max(viewDistance, 60f);
		combatDistance = Mathf.Max(combatDistance, 24f);
		progressAt = Time.time;
		progressPoint = base.transform.position;
		CFBotHitboxRig cFBotHitboxRig = GetComponent<CFBotHitboxRig>();
		if (!cFBotHitboxRig)
		{
			cFBotHitboxRig = base.gameObject.AddComponent<CFBotHitboxRig>();
		}
		cFBotHitboxRig.Initialize(this);
		nextScan = Time.time + UnityEngine.Random.Range(0f, 0.1f);
		if ((bool)match && (bool)match.GameFlow && patrolPoints != null && patrolPoints.Length != 0)
		{
			patrolIndex = UnityEngine.Random.Range(0, patrolPoints.Length);
		}
		if ((bool)match)
		{
			match.ApplyArmorOptions(this);
			match.ApplyTrainingOptions(this);
		}
		Debug.Log($"[CF Bot] Spawn {base.name}, {member.team}, {animationPlayer.native.bones.Length} CF bones, navigation={Agent.isOnNavMesh}");
	}

	private void Update()
	{
		if (IsDead)
		{
			if (respawn && Time.time >= respawnAt && (bool)match)
			{
				match.ReplaceBot(this);
			}
		}
		else
		{
			if (!Agent || !Agent.enabled || !Agent.isOnNavMesh)
			{
				return;
			}
			CFBotLinkTraversal component = GetComponent<CFBotLinkTraversal>();
			if ((object)component != null && component.OwnsMovement)
			{
				return;
			}
			if (animationPlayer.IsPreviewing)
			{
				Agent.isStopped = true;
				return;
			}
			if ((bool)match && match.FreezeMovement)
			{
				Agent.isStopped = true;
			}
			if (Agent.isOnOffMeshLink)
			{
				return;
			}
			if (State == CFBotState.Reload)
			{
				if (Time.time < reloadUntil || animationPlayer.IsReloading)
				{
					return;
				}
				Ammo = (weapon ? weapon.magazineSize : 30);
				State = CFBotState.Patrol;
				if (!match || !match.FreezeMovement)
				{
					Agent.isStopped = false;
				}
			}
			if (Time.time >= nextScan)
			{
				Scan();
				int count = CFTeamMember.All.Count;
				nextScan = Time.time + ((count <= 8) ? UnityEngine.Random.Range(0.08f, 0.15f) : ((count <= 16) ? UnityEngine.Random.Range(0.12f, 0.22f) : UnityEngine.Random.Range(0.25f, 0.4f)));
			}
			if ((bool)Target && !Target.Alive)
			{
				Target = null;
				HasLineOfSight = false;
			}
			if (Ammo <= 0)
			{
				BeginReload();
				return;
			}
			if ((bool)Target)
			{
				if (Time.time >= nextSight)
				{
					HasLineOfSight = CanSee(Target, checkFov: false);
					nextSight = Time.time + UnityEngine.Random.Range(0.08f, 0.14f);
				}
				if (HasLineOfSight)
				{
					lastSeen = Target.transform.position;
					lastSeenTime = Time.time;
				}
				else if (Time.time - lastSeenTime > 6f)
				{
					Target = null;
				}
			}
			if ((bool)Target)
			{
				Vector3 vector = Target.AimPoint - member.Eye;
				Vector3 forward = Vector3.ProjectOnPlane(vector, Vector3.up);
				if (forward.sqrMagnitude > 0.01f)
				{
					base.transform.rotation = Quaternion.Slerp(base.transform.rotation, Quaternion.LookRotation(forward), Mathf.Clamp01(Time.deltaTime * ZoomSpeed));
				}
				aimDirection = Vector3.Slerp(aimDirection, vector.normalized, Mathf.Clamp01(Time.deltaTime * ZoomSpeed));
				float num = Vector3.Distance(base.transform.position, lastSeen);
				if (HasLineOfSight && num < combatDistance)
				{
					State = CFBotState.Attack;
					if (allowCombatCrouch && num > 5f && Time.time >= nextCrouch)
					{
						nextCrouch = Time.time + (float)UnityEngine.Random.Range(6, 10);
						Vector3 vector2 = base.transform.position + Vector3.up * standingHeight * 0.55f;
						if (FirstHit(vector2, (Target.AimPoint - vector2).normalized, viewDistance, out var nearest) && nearest.collider.GetComponentInParent<CFTeamMember>() == Target)
						{
							crouchUntil = Time.time + UnityEngine.Random.Range(1.2f, 2.4f);
							SetCrouched(value: true);
						}
					}
					if (IsCrouching && Time.time >= crouchUntil)
					{
						SetCrouched(value: false);
					}
					Agent.speed = (IsCrouching ? crouchSpeed : walkSpeed);
					if (Time.time >= strafeUntil)
					{
						strafeUntil = Time.time + UnityEngine.Random.Range(1f, 2.5f);
						strafePoint = base.transform.position + base.transform.right * UnityEngine.Random.Range(-2.5f, 2.5f);
						SetDestination(strafePoint);
					}
					if (shootingEnabled && (!match || !match.DisableShooting) && Time.time >= reactAt && Time.time >= nextShot && Vector3.Dot(aimDirection, vector.normalized) >= Mathf.Cos(0.17453292f))
					{
						Fire();
					}
				}
				else
				{
					SetCrouched(value: false);
					Agent.speed = runSpeed * RoamSpeedScale;
					State = CFBotState.Chase;
					if (Time.time >= nextPath)
					{
						ChoosePersonalChase(lastSeen);
						nextPath = Time.time + UnityEngine.Random.Range(0.25f, 0.5f);
					}
				}
			}
			else
			{
				if (State != CFBotState.Patrol)
				{
					Agent.ResetPath();
					nextPath = Time.time + 0.2f;
				}
				State = CFBotState.Patrol;
				SetCrouched(value: false);
				Agent.speed = runSpeed * RoamSpeedScale;
				if (Time.time >= nextPath && !Agent.pathPending && (!Agent.hasPath || Agent.remainingDistance < 1f || ShouldDiversifyRoute()))
				{
					ChoosePatrolRoute();
					nextPath = Time.time + UnityEngine.Random.Range(0.25f, 0.5f);
				}
				Vector3 vector3 = Vector3.ProjectOnPlane(Agent.velocity, Vector3.up);
				if (vector3.sqrMagnitude > 0.1f)
				{
					base.transform.rotation = Quaternion.Slerp(base.transform.rotation, Quaternion.LookRotation(vector3.normalized), Mathf.Clamp01(Time.deltaTime * ZoomSpeed));
				}
			}
			if (!Target)
			{
				Vector3 vector4 = Vector3.ProjectOnPlane(Agent.velocity, Vector3.up);
				if (vector4.sqrMagnitude > 0.1f)
				{
					aimDirection = Vector3.Slerp(aimDirection, vector4.normalized, Mathf.Clamp01(Time.deltaTime * ZoomSpeed));
				}
			}
			CheckNavigationProgress();
			animationPlayer.Locomotion(((bool)match && match.FreezeMovement) ? Vector3.zero : Agent.velocity, State == CFBotState.Patrol || State == CFBotState.Chase);
			animationPlayer.AimDirection = aimDirection;
		}
	}

	private Vector3 HeadPoint()
	{
		if (!headCollider)
		{
			if (!headBone)
			{
				return base.transform.position + Vector3.up * standingHeight * (IsCrouching ? 0.55f : 0.88f);
			}
			return headBone.position + base.transform.forward * 0.08f;
		}
		return headCollider.transform.TransformPoint(headCollider.center) + base.transform.forward * 0.08f;
	}

	public void SetCrouched(bool value)
	{
		if (!IsDead && value != IsCrouching)
		{
			IsCrouching = value;
			animationPlayer.SetCrouched(value);
			if ((bool)Agent)
			{
				Agent.height = standingHeight * (value ? 0.78f : 1f);
			}
			if ((bool)bodyCollider)
			{
				bodyCollider.height = standingHeight * (value ? 0.65f : 0.87f);
				bodyCollider.center = Vector3.up * bodyCollider.height * 0.5f;
			}
		}
	}

	private bool SetDestination(Vector3 target)
	{
		if ((bool)match && (match.FreezeMovement || match.AnimationTestActive))
		{
			if (Agent.isOnNavMesh)
			{
				Agent.isStopped = true;
			}
			return false;
		}
		if (!Agent.isOnNavMesh || !NavMesh.SamplePosition(target, out var hit, 2f, Agent.areaMask))
		{
			return false;
		}
		if (route == null)
		{
			route = new NavMeshPath();
		}
		if (!Agent.CalculatePath(hit.position, route) || route.status != NavMeshPathStatus.PathComplete)
		{
			return false;
		}
		Agent.isStopped = false;
		return Agent.SetPath(route);
	}

	private void CheckNavigationProgress()
	{
		if ((!match || (!match.FreezeMovement && !match.AnimationTestActive)) && State != CFBotState.Reload)
		{
			CFBotLinkTraversal component = GetComponent<CFBotLinkTraversal>();
			if ((object)component == null || !component.OwnsMovement)
			{
				if (!Agent.hasPath || Agent.remainingDistance < 1f || Vector3.Distance(base.transform.position, progressPoint) > 0.5f)
				{
					progressAt = Time.time;
					progressPoint = base.transform.position;
				}
				else
				{
					if (Time.time - progressAt < 2f)
					{
						return;
					}
					NavigationRecoveries++;
					progressAt = Time.time;
					progressPoint = base.transform.position;
					Agent.ResetPath();
					for (int i = 0; i < 8; i++)
					{
						float f = (float)(slotIndex * 37 + i * 45) * (MathF.PI / 180f);
						Vector3 destination = base.transform.position + new Vector3(Mathf.Cos(f), 0f, Mathf.Sin(f)) * UnityEngine.Random.Range(2, 4);
						if (SetDestination(destination))
						{
							nextPath = Time.time + 0.5f;
							strafeUntil = Time.time + 1f;
							return;
						}
					}
					nextPath = Time.time + 0.3f;
				}
				return;
			}
		}
		progressAt = Time.time;
		progressPoint = base.transform.position;
	}

	public bool CanSee(CFTeamMember target, bool checkFov = true)
	{
		if (!target || target == member || target.team == member.team || !target.Alive)
		{
			return false;
		}
		Vector3 vector = target.AimPoint - member.Eye;
		float magnitude = vector.magnitude;
		if (magnitude > viewDistance)
		{
			return false;
		}
		if (checkFov && magnitude > 3f && Vector3.Dot(base.transform.forward, vector.normalized) < Mathf.Cos(MathF.PI / 4f))
		{
			return false;
		}
		if (FirstHit(member.Eye, vector.normalized, magnitude + 0.2f, out var nearest))
		{
			return ResolveShotMember(nearest.collider) == target;
		}
		return false;
	}

	private static CFTeamMember ResolveShotMember(Collider shape)
	{
		if ((bool)CFNanoMode.Active && shape.TryGetComponent<CFNanoHitbox>(out var component) && (bool)component.actor)
		{
			return component.actor.Member;
		}
		return shape.GetComponentInParent<CFTeamMember>();
	}

	private bool FirstHit(Vector3 origin, Vector3 direction, float distance, out RaycastHit nearest)
	{
		int num = Physics.RaycastNonAlloc(origin, direction, hits, distance, -69, QueryTriggerInteraction.Ignore);
		nearest = default(RaycastHit);
		float num2 = float.PositiveInfinity;
		for (int i = 0; i < num; i++)
		{
			RaycastHit raycastHit = hits[i];
			if (!(ResolveShotMember(raycastHit.collider) == member) && raycastHit.distance < num2)
			{
				num2 = raycastHit.distance;
				nearest = raycastHit;
			}
		}
		return num2 < float.PositiveInfinity;
	}

	private void Scan()
	{
		CFTeamMember cFTeamMember = (((bool)Target && Target.Alive && CanSee(Target, checkFov: false)) ? Target : null);
		float num = (cFTeamMember ? (cFTeamMember.transform.position - base.transform.position).sqrMagnitude : float.PositiveInfinity);
		foreach (CFTeamMember item in CFTeamMember.All)
		{
			if ((bool)item && item.Alive && item.team != member.team)
			{
				float sqrMagnitude = (item.transform.position - base.transform.position).sqrMagnitude;
				if (!(sqrMagnitude >= num) && CanSee(item))
				{
					cFTeamMember = item;
					num = sqrMagnitude;
				}
			}
		}
		if ((bool)cFTeamMember && cFTeamMember != Target)
		{
			Target = cFTeamMember;
			lastSeen = cFTeamMember.transform.position;
			lastSeenTime = Time.time;
			reactAt = Time.time + UnityEngine.Random.Range(0.1f, 0.3f);
		}
	}

	private void Fire()
	{
		if (State == CFBotState.Reload || IsDead || Ammo <= 0 || !HasLineOfSight || ((bool)match && (match.DisableShooting || match.AnimationTestActive)))
		{
			return;
		}
		Ammo--;
		ShotsFired++;
		nextShot = Time.time + FireInterval;
		animationPlayer.Fire();
		weaponVisual.Fire();
		Vector3 vector = aimDirection;
		float num = (1f - ShootAccuracy) * 4f + UnityEngine.Random.Range(0f - RecoilRange, RecoilRange) * (1f - RecoilControl);
		vector = Quaternion.AngleAxis(UnityEngine.Random.Range(0f - num, num), base.transform.up) * Quaternion.AngleAxis(UnityEngine.Random.Range(0f - num, num), base.transform.right) * vector;
		if (!FirstHit(member.Eye, vector, viewDistance, out var nearest))
		{
			return;
		}
		CFViperWeakpoint component = nearest.collider.GetComponent<CFViperWeakpoint>();
		if ((bool)component)
		{
			component.Damage(weapon ? weapon.damagePerBullet : 25f, head: false);
			return;
		}
		CFZombieBarrier component2 = nearest.collider.GetComponent<CFZombieBarrier>();
		if ((bool)component2)
		{
			component2.Damage(weapon ? weapon.damagePerBullet : 25f, head: false);
			return;
		}
		CFNanoHitbox component3 = nearest.collider.GetComponent<CFNanoHitbox>();
		CFNanoActor cFNanoActor = (component3 ? component3.actor : nearest.collider.GetComponentInParent<CFNanoActor>());
		if ((bool)cFNanoActor && (bool)CFNanoMode.Active)
		{
			cFNanoActor.ReceiveHit(weapon ? weapon.damagePerBullet : 25f, weapon, GetComponent<CFNanoActor>(), (!component3) ? CFHitZone.Chest : component3.zone, nearest.distance);
			return;
		}
		CFTeamMember componentInParent = nearest.collider.GetComponentInParent<CFTeamMember>();
		if (!componentInParent || componentInParent.team == member.team || !componentInParent.Alive)
		{
			return;
		}
		float damage = (weapon ? weapon.damagePerBullet : 25f);
		bool flag = nearest.collider.GetComponent<CFBotHitbox>()?.head ?? false;
		if ((bool)componentInParent.bot)
		{
			bool num2 = !componentInParent.bot.IsDead;
			componentInParent.bot.ReceiveWeaponHit(damage, weapon, nearest.collider.GetComponent<CFBotHitbox>(), member, nearest.distance, vector);
			if (num2)
			{
				CFBloodFeedback.EmitBotImpact(componentInParent.bot, nearest.point, nearest.normal, vector);
				if (componentInParent.bot.IsDead)
				{
					Kills++;
				}
			}
		}
		else if ((bool)componentInParent.player)
		{
			bool num3 = !componentInParent.player.IsDead;
			damage = CFDamageRules.Evaluate(weapon, damage, (!flag) ? CFHitZone.Chest : CFHitZone.Head, nearest.distance, 0f, vest: false, helmet: false).health;
			if ((bool)match)
			{
				match.NotifyPlayerDamage(member, flag, weapon);
			}
			componentInParent.player.Damage(damage, flag);
			if (num3 && componentInParent.player.IsDead)
			{
				Kills++;
			}
		}
	}

	public void BeginReload()
	{
		if (!IsDead && State != CFBotState.Reload)
		{
			State = CFBotState.Reload;
			if ((bool)Agent && Agent.isOnNavMesh)
			{
				Agent.isStopped = true;
			}
			animationPlayer.Locomotion(Vector3.zero, run: false);
			animationPlayer.Reload();
			weaponVisual.Reload();
			reloadUntil = Time.time + Mathf.Max(0.25f, animationPlayer.ReloadDuration);
		}
	}

	public void Damage(float damage, bool isHeadshot)
	{
		Damage(damage, isHeadshot, null);
	}

	public void Damage(float damage, bool isHeadshot, CFBotHitbox hitbox)
	{
		CFNanoActor component = GetComponent<CFNanoActor>();
		if ((bool)component && (bool)component.Mode)
		{
			component.ReceiveHit(damage, component.Mode.PlayerActor.CurrentWeapon, component.Mode.PlayerActor, hitbox ? hitbox.Zone : ((!isHeadshot) ? CFHitZone.Chest : CFHitZone.Head), 0f);
			return;
		}
		CFTeamMember cFTeamMember = (match ? match.PlayerMember : null);
		if (DamageService.EnvironmentalContext || !cFTeamMember || cFTeamMember.team != member.team)
		{
			WeaponController weaponController = (((bool)cFTeamMember && (bool)cFTeamMember.player) ? cFTeamMember.player.GetComponent<WeaponController>() : null);
			CFHitZone cFHitZone = (hitbox ? hitbox.Zone : ((!isHeadshot) ? CFHitZone.Chest : CFHitZone.Head));
			CFDamageRules.Result result = CFDamageRules.Evaluate(weaponController ? weaponController.Weapon : null, damage, cFHitZone, 0f, Armor, hasVest, hasHelmet);
			ReceiveDamage(result.health, cFHitZone == CFHitZone.Head, cFTeamMember, hitbox, weaponController ? weaponController.Weapon : null, ((bool)weaponController && (bool)weaponController.MainCamera) ? weaponController.MainCamera.transform.forward : base.transform.forward, result.armor, cFHitZone);
		}
	}

	public void ReceiveWeaponHit(float damage, Weapon_SO sourceWeapon, CFBotHitbox hitbox, CFTeamMember attacker, float distance, Vector3 direction, bool throughWall = false)
	{
		CFNanoActor component = GetComponent<CFNanoActor>();
		if ((bool)component && (bool)component.Mode)
		{
			component.ReceiveHit(damage, sourceWeapon, attacker ? attacker.GetComponent<CFNanoActor>() : null, (!hitbox) ? CFHitZone.Chest : hitbox.Zone, distance);
		}
		else if (!IsDead && (!attacker || attacker.team != member.team))
		{
			CFHitZone cFHitZone = ((!hitbox) ? CFHitZone.Chest : hitbox.Zone);
			CFDamageRules.Result result = CFDamageRules.Evaluate(sourceWeapon, damage, cFHitZone, distance, Armor, hasVest, hasHelmet);
			ReceiveDamage(result.health, cFHitZone == CFHitZone.Head, attacker, hitbox, sourceWeapon, direction, result.armor, cFHitZone, throughWall);
		}
	}

	public void ReceiveExplosion(float damage, Weapon_SO sourceWeapon, CFTeamMember attacker, Vector3 direction)
	{
		CFNanoActor component = GetComponent<CFNanoActor>();
		if ((bool)component && (bool)component.Mode)
		{
			component.ReceiveHit(damage, sourceWeapon, attacker ? attacker.GetComponent<CFNanoActor>() : null, CFHitZone.Chest, 0f);
			return;
		}
		CFDamageRules.Result result = CFDamageRules.Mitigate(damage, CFHitZone.Chest, CFDamageRules.Find(sourceWeapon)?.armorPenetration ?? 0.8f, Armor, hasVest, hasHelmet);
		ReceiveDamage(result.health, headshot: false, attacker, null, sourceWeapon, direction, result.armor);
	}

	public void ConfigureArmor(float points, bool vest, bool helmet)
	{
		maxArmor = Mathf.Clamp(points, 0f, 100f);
		hasVest = vest;
		hasHelmet = helmet;
		Armor = ((vest || helmet) ? maxArmor : 0f);
	}

	public void RestoreVitals()
	{
		if (!IsDead)
		{
			Health = maxHealth;
			Armor = ((hasVest || hasHelmet) ? maxArmor : 0f);
		}
	}

	public void ReceiveDamage(float damage, bool headshot, CFTeamMember attacker, CFBotHitbox hitbox = null, Weapon_SO damageWeapon = null, Vector3 direction = default(Vector3), float armorDamage = 0f, CFHitZone zone = CFHitZone.Chest, bool throughWall = false)
	{
		CFNanoActor component = GetComponent<CFNanoActor>();
		if ((bool)component && (bool)component.Mode)
		{
			component.ReceiveHit(damage, damageWeapon, attacker ? attacker.GetComponent<CFNanoActor>() : null, zone, 0f);
		}
		else
		{
			if (((bool)match && (bool)match.GameFlow && !match.GameFlow.Running) || IsDead || damage <= 0f || float.IsNaN(damage) || float.IsInfinity(damage) || ((bool)attacker && attacker.team == member.team))
			{
				return;
			}
			float armor = Armor;
			float health = Health;
			Health = Mathf.Max(0f, Health - damage);
			LastArmorDamage = Mathf.Min(Armor, Mathf.Max(0f, armorDamage));
			Armor -= LastArmorDamage;
			LastHitZone = ((!headshot) ? zone : CFHitZone.Head);
			DamageEvents++;
			LastDamage = health - Health;
			LastDamageFrame = Time.frameCount;
			bool flag = (bool)attacker && (bool)attacker.player && !DamageService.EnvironmentalContext;
			if (flag)
			{
				UIEvents.onEnemyHit?.Invoke(headshot, arg2: false, ChestPoint, LastDamage, arg5: false);
				if ((bool)match)
				{
					match.ConfirmPlayerHit(this, headshot);
				}
			}
			if (Health > 0f)
			{
				animationPlayer.Hit(attacker ? attacker.transform.position : (base.transform.position + base.transform.forward));
				if ((bool)attacker && attacker.Alive)
				{
					Target = attacker;
					lastSeen = attacker.transform.position;
					lastSeenTime = Time.time;
					reactAt = Time.time + UnityEngine.Random.Range(0.1f, 0.3f);
				}
				return;
			}
			LastKill = CFKillDetails.Create(damageWeapon, headshot, hasHelmet && armor > 0f, throughWall);
			Deaths++;
			State = CFBotState.Dead;
			Target = null;
			if ((bool)Agent && Agent.isOnNavMesh)
			{
				Agent.isStopped = true;
				Agent.ResetPath();
			}
			Agent.enabled = false;
			Collider[] componentsInChildren = GetComponentsInChildren<Collider>();
			foreach (Collider collider in componentsInChildren)
			{
				if ((bool)collider)
				{
					collider.enabled = false;
				}
			}
			CFBotDismemberment component2 = GetComponent<CFBotDismemberment>();
			if ((bool)component2)
			{
				component2.OnFatalHit(hitbox, headshot, damageWeapon, direction);
			}
			animationPlayer.Die(headshot, attacker ? attacker.transform.position : (base.transform.position + base.transform.forward));
			weaponVisual.Silence();
			respawnAt = Time.time + respawnDelay;
			if ((bool)damageWeapon && damageWeapon.bulletsPerFire > 1 && damageWeapon.timeBetweenShots <= 0f)
			{
				StartCoroutine(ShotgunDeathPush(direction));
			}
			if (flag)
			{
				UIEvents.onEnemyKilled?.Invoke(base.name);
				CFBotAgent.PlayerKilledEnemy?.Invoke(this, attacker, headshot, damageWeapon);
			}
			if ((bool)match)
			{
				match.RecordDeath(this, attacker, damageWeapon, headshot);
			}
			Debug.Log($"[CF Bot] Death {base.name}, headshot={headshot}, motion={animationPlayer.CurrentMotion}");
		}
	}

	public void ForceAmmo(int count)
	{
		Ammo = Mathf.Clamp(count, 0, weapon ? weapon.magazineSize : 30);
	}

	private IEnumerator ShotgunDeathPush(Vector3 direction)
	{
		direction = Vector3.ProjectOnPlane(direction, Vector3.up).normalized;
		if (direction.sqrMagnitude < 0.01f)
		{
			yield break;
		}
		float elapsed = 0f;
		float travelled = 0f;
		float height = 0f;
		while (elapsed < 0.35f)
		{
			yield return null;
			elapsed = Mathf.Min(0.35f, elapsed + Time.deltaTime);
			float num = elapsed / 0.35f;
			float num2 = 0.85f * (1f - (1f - num) * (1f - num));
			float num3 = num2 - travelled;
			travelled = num2;
			if (Physics.SphereCast(base.transform.position + Vector3.up * 0.65f, 0.2f, direction, out var hitInfo, num3 + 0.08f, CFBloodSurfaces.WorldMask, QueryTriggerInteraction.Ignore))
			{
				num3 = Mathf.Max(0f, hitInfo.distance - 0.08f);
			}
			float num4 = Mathf.Sin(num * MathF.PI) * 0.12f;
			base.transform.position += direction * num3 + Vector3.up * (num4 - height);
			height = num4;
		}
	}

	public void NanoInitializeBase()
	{
		if (!Agent)
		{
			Start();
		}
		base.enabled = false;
	}

	public void NanoEquip(Weapon_SO value)
	{
		weapon = value;
		Ammo = value.magazineSize;
		State = CFBotState.Patrol;
		reloadUntil = 0f;
		nextShot = Time.time + 0.1f;
	}

	public void NanoShoot(CFTeamMember target, ref int reserve)
	{
		if (!target || !target.Alive || IsDead)
		{
			return;
		}
		if (State == CFBotState.Reload)
		{
			if (Time.time < reloadUntil || animationPlayer.IsReloading)
			{
				return;
			}
			int num = (Ammo = Mathf.Min(weapon ? weapon.magazineSize : 30, reserve));
			reserve -= num;
			State = CFBotState.Patrol;
			if ((bool)Agent && Agent.isOnNavMesh)
			{
				Agent.isStopped = false;
			}
		}
		if (Ammo <= 0)
		{
			if (reserve > 0)
			{
				BeginReload();
			}
		}
		else if (!(Time.time < nextShot))
		{
			Target = target;
			aimDirection = (target.AimPoint - member.Eye).normalized;
			HasLineOfSight = CanSee(target, checkFov: false);
			animationPlayer.AimDirection = aimDirection;
			if (HasLineOfSight)
			{
				Fire();
			}
		}
	}
}
