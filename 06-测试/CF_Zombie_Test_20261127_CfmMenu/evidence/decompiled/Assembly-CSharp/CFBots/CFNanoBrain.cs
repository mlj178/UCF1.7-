using System;
using System.Collections.Generic;
using System.Linq;
using CFHUD;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.AI;
using cowsins;

namespace CFBots;

public class CFNanoBrain : MonoBehaviour
{
	private struct DropCandidate
	{
		public Vector3 takeoff;

		public Vector3 landing;

		public float approachLength;

		public float afterLength;

		public float score;
	}

	private static readonly ProfilerMarker profileCampTick = new ProfilerMarker("CF.Zombie.CFNanoBrain.Camp.CampTick");

	private static readonly ProfilerMarker profileAcquireCamp = new ProfilerMarker("CF.Zombie.CFNanoBrain.Camp.AcquireCamp");

	private static readonly ProfilerMarker profileStayAtCamp = new ProfilerMarker("CF.Zombie.CFNanoBrain.Camp.StayAtCamp");

	private CFCampDirector campDirector;

	private float previousCampStoppingDistance = -1f;

	private float nextCampRetry;

	private bool campHeld;

	private bool campSearchDeferred;

	private float crowdBlockedSince;

	private float nextCrowdHop;

	private const float MaxPursuitDrop = 18f;

	private const float DropGravity = 24f;

	private float nextDropProbe;

	private bool dropApproaching;

	private Vector3 dropApproach;

	private Vector3 dropGoal;

	private CFBotLinkTraversal dropTraversal;

	private static int dropBudgetFrame;

	private static int dropProbesThisFrame;

	private readonly List<DropCandidate> dropCandidates = new List<DropCandidate>(12);

	private float fleeUntil;

	private float nextEscapeSearch;

	private float escapeGoalUntil;

	private Vector3 escapeGoal;

	private bool hasEscapeGoal;

	private static readonly ProfilerMarker profileSelectTarget = new ProfilerMarker("CF.Zombie.CFNanoBrain.Tactics.SelectTarget");

	private static readonly ProfilerMarker profileRecoverStuck = new ProfilerMarker("CF.Zombie.CFNanoBrain.Tactics.RecoverStuck");

	private static readonly ProfilerMarker profileUseTacticalSkills = new ProfilerMarker("CF.Zombie.CFNanoBrain.Tactics.UseTacticalSkills");

	private NavMeshPath cachedPath;

	private readonly Vector3[] cornerProbe = new Vector3[2];

	private CFNanoActor blockedTarget;

	private float blockedUntil;

	private float targetRefreshAt;

	private float forcePathAt;

	private Vector3 lastDestination;

	private bool targetVisible;

	private static readonly ProfilerMarker profileChooseGuard = new ProfilerMarker("CF.Zombie.CFNanoBrain.ChooseGuard");

	public CFNanoActor actor;

	private float nextThink;

	private float nextPath;

	private float repathAt;

	private float stuckAt;

	private Vector3 progress;

	private int variation;

	private bool hasGuard;

	public string DropDiagnostic { get; private set; } = "";

	public bool EvadingZombie
	{
		get
		{
			if (!actor.Zombie)
			{
				return Time.time < fleeUntil;
			}
			return false;
		}
	}

	private NavMeshPath queryPath => cachedPath ?? (cachedPath = new NavMeshPath());

	public string Decision { get; private set; } = "Chọn điểm thủ";

	public CFNanoActor Target { get; private set; }

	public Vector3 GuardPoint { get; private set; }

	public static int WorldMask => CFBloodSurfaces.WorldMask & ~LayerMask.GetMask("Player", "Enemy");

	private void RetryAvailableCamp(CFNanoActor threat)
	{
		if (!actor.Zombie && !campHeld && !(Time.time < nextCampRetry))
		{
			nextCampRetry = Time.time + 1.25f + (float)(actor.Index % 5) * 0.04f;
			AcquireCamp(threat);
		}
	}

	private void ReleaseCamp()
	{
		if ((bool)campDirector)
		{
			campDirector.Release(actor);
		}
		if (previousCampStoppingDistance >= 0f && (bool)actor && (bool)actor.Agent)
		{
			actor.Agent.stoppingDistance = previousCampStoppingDistance;
		}
		previousCampStoppingDistance = -1f;
		campHeld = false;
	}

	private void CampTick()
	{
		using (profileCampTick.Auto())
		{
			if (!campDirector)
			{
				return;
			}
			CFCampPoint point;
			Vector3 destination;
			if (!actor || !actor.Alive || actor.Zombie)
			{
				ReleaseCamp();
			}
			else if (campDirector.Get(actor, out point, out destination))
			{
				GuardPoint = destination;
				if (campHeld && (bool)actor.Agent && actor.Agent.stoppingDistance > 0.2f)
				{
					actor.Agent.stoppingDistance = 0.12f;
				}
			}
			else if (campHeld && !campDirector.Pending(actor))
			{
				ReleaseCamp();
				hasGuard = false;
			}
		}
	}

	private bool AcquireCamp(CFNanoActor threat)
	{
		using (profileAcquireCamp.Auto())
		{
			campSearchDeferred = false;
			if (!actor || actor.Zombie)
			{
				return false;
			}
			if (!campDirector)
			{
				campDirector = CFCampDirector.For(actor.Mode.Match);
			}
			campHeld = campDirector.Acquire(actor, threat, out var destination);
			campSearchDeferred = !campHeld && campDirector.Pending(actor);
			if (!campHeld)
			{
				if (!campSearchDeferred)
				{
					ReleaseCamp();
				}
				return false;
			}
			if (previousCampStoppingDistance < 0f)
			{
				previousCampStoppingDistance = actor.Agent.stoppingDistance;
			}
			actor.Agent.stoppingDistance = 0.12f;
			GuardPoint = destination;
			hasGuard = true;
			return true;
		}
	}

	private bool StayAtCamp()
	{
		using (profileStayAtCamp.Auto())
		{
			if (actor.Zombie)
			{
				return false;
			}
			if (!campDirector || !campDirector.Get(actor, out var _, out var destination))
			{
				if (!AcquireCamp(null))
				{
					return campSearchDeferred;
				}
				destination = GuardPoint;
			}
			GuardPoint = destination;
			hasGuard = true;
			if (Vector3.Distance(base.transform.position, destination) > 0.2f)
			{
				RecoverStuck(actor.Agent);
				Move(destination);
			}
			else
			{
				actor.Agent.isStopped = true;
			}
			Decision = "Giữ điểm camp đã phân chỗ";
			return true;
		}
	}

	private bool CampBlocksFallback(Vector3 p)
	{
		if (!campDirector)
		{
			return false;
		}
		foreach (CFCampPoint point in campDirector.Points)
		{
			if ((bool)point && point.isActiveAndEnabled && point.available && Mathf.Abs(p.y - point.transform.position.y) < 1f && Vector3.ProjectOnPlane(p - point.transform.position, Vector3.up).magnitude < point.radius + 0.75f)
			{
				return true;
			}
		}
		return false;
	}

	private Vector3 CampFacing(Vector3 fallback)
	{
		if ((bool)campDirector && !actor.Zombie && (!Target || !Target.Alive || !targetVisible) && campDirector.Get(actor, out var point, out var destination) && Vector3.Distance(base.transform.position, destination) < 0.3f)
		{
			return point.Forward;
		}
		return fallback;
	}

	private void OnDisable()
	{
		ReleaseCamp();
	}

	private void OnDestroy()
	{
		ReleaseCamp();
	}

	private bool TryPassCampCrowd()
	{
		NavMeshAgent agent = actor.Agent;
		if (actor.Zombie || !campHeld || !agent.hasPath || agent.pathPending || agent.isOnOffMeshLink || agent.remainingDistance < 0.5f || Time.time < nextCrowdHop || agent.velocity.sqrMagnitude > 0.16f)
		{
			crowdBlockedSince = 0f;
			return false;
		}
		if (crowdBlockedSince == 0f)
		{
			crowdBlockedSince = Time.time;
			return false;
		}
		if (Time.time - crowdBlockedSince < 0.8f)
		{
			return false;
		}
		nextCrowdHop = Time.time + 1.5f;
		Vector3 position = base.transform.position;
		Vector3 normalized = Vector3.ProjectOnPlane(agent.steeringTarget - position, Vector3.up).normalized;
		if (normalized.sqrMagnitude < 0.1f)
		{
			return false;
		}
		bool flag = false;
		foreach (CFNanoActor actor in actor.Mode.Actors)
		{
			if ((bool)actor && !(actor == this.actor) && (bool)actor.Bot && actor.Alive && !actor.Zombie && !(actor.Agent.velocity.sqrMagnitude > 0.25f))
			{
				Vector3 vector = actor.transform.position - position;
				if (Mathf.Abs(vector.y) < 0.5f && vector.sqrMagnitude < 6.25f && Vector3.Dot(normalized, vector.normalized) > 0.4f)
				{
					flag = true;
					break;
				}
			}
		}
		if (!flag)
		{
			return false;
		}
		NavMeshQueryFilter filter = new NavMeshQueryFilter
		{
			agentTypeID = agent.agentTypeID,
			areaMask = agent.areaMask
		};
		if (agent.remainingDistance > 3f && (!NavMesh.FindClosestEdge(position, out var hit, filter) || hit.distance > 0.85f))
		{
			return false;
		}
		CFBotLinkTraversal component = GetComponent<CFBotLinkTraversal>();
		if (!component)
		{
			return false;
		}
		float num = ((agent.remainingDistance < 3f && Mathf.Abs(GuardPoint.y - position.y) < 0.4f) ? Vector3.ProjectOnPlane(GuardPoint - position, Vector3.up).magnitude : 0f);
		float[] obj = new float[7] { 0f, 1.2f, 1.8f, 2.4f, 3.5f, 4.5f, 5.5f };
		obj[0] = num;
		float[] array = obj;
		foreach (float num2 in array)
		{
			if (num2 < 0.35f || !NavMesh.SamplePosition(position + normalized * num2, out var hit2, 0.45f, filter) || Mathf.Abs(hit2.position.y - position.y) > 0.4f || !CFStairGeometry.Supported(position, hit2.position))
			{
				continue;
			}
			bool flag2 = false;
			foreach (CFNanoActor actor2 in this.actor.Mode.Actors)
			{
				if ((bool)actor2 && actor2 != this.actor && actor2.Alive)
				{
					float num3 = agent.radius + (actor2.Agent ? actor2.Agent.radius : 0.5f) + 0.02f;
					if ((actor2.transform.position - hit2.position).sqrMagnitude < num3 * num3)
					{
						flag2 = true;
						break;
					}
				}
			}
			if (!flag2 && CFStairGeometry.NearbyFloor(hit2.position, out var floor) && !(Mathf.Abs(floor.y - hit2.position.y) > 0.2f))
			{
				Vector3[] array2 = new Vector3[41];
				for (int j = 0; j < array2.Length; j++)
				{
					float num4 = (float)j / (float)(array2.Length - 1);
					array2[j] = Vector3.Lerp(position, hit2.position, num4) + Vector3.up * Mathf.Sin(num4 * MathF.PI) * Mathf.Min(1.3f, CFBotJumpEnvelope.NormalApex(this.actor.Mode.Match));
				}
				if (component.TryBeginCrowdHop(array2, Mathf.Clamp(num2 / 5f, 0.45f, 1.1f)))
				{
					nextCrowdHop = Time.time + 3f;
					nextPath = 0f;
					crowdBlockedSince = 0f;
					Decision = "Nhảy vượt đồng đội ở lối camp hẹp";
					return true;
				}
			}
		}
		return false;
	}

	private bool TryDropPursuit()
	{
		if (actor.Zombie && (bool)Target && Target.Alive)
		{
			return TryDropTo(NavigationPoint(Target), escaping: false);
		}
		return false;
	}

	private bool TryDropTo(Vector3 target, bool escaping)
	{
		if (escaping && (!Target || !CloseZombieThreat(Vector3.Distance(base.transform.position, Target.transform.position))))
		{
			dropApproaching = false;
			return false;
		}
		NavMeshAgent agent = actor.Agent;
		if ((bool)agent && agent.enabled && agent.isOnNavMesh && !agent.isOnOffMeshLink)
		{
			CFZombieRuntime zombieRuntime = actor.ZombieRuntime;
			if ((object)zombieRuntime == null || zombieRuntime.Special?.Charging != true)
			{
				Vector3 position = base.transform.position;
				if (position.y - target.y < 0.8f || Vector3.ProjectOnPlane(position - target, Vector3.up).sqrMagnitude > 576f)
				{
					dropApproaching = false;
					return false;
				}
				if (Time.time < nextDropProbe)
				{
					if (dropApproaching && Vector3.Distance(target, dropGoal) < 3f)
					{
						Decision = "Tiếp cận mép để nhảy xuống";
						Move(dropApproach);
						return true;
					}
					return false;
				}
				if (dropBudgetFrame != Time.frameCount)
				{
					dropBudgetFrame = Time.frameCount;
					dropProbesThisFrame = 0;
				}
				if (dropProbesThisFrame >= 2)
				{
					nextDropProbe = Time.time + 0.08f + (float)(actor.Index % 5) * 0.01f;
					if (dropApproaching)
					{
						Move(dropApproach);
						return true;
					}
					return false;
				}
				dropProbesThisFrame++;
				nextDropProbe = Time.time + 0.35f + (float)(actor.Index % 7) * 0.035f;
				NavMeshQueryFilter filter = new NavMeshQueryFilter
				{
					agentTypeID = agent.agentTypeID,
					areaMask = agent.areaMask
				};
				Vector3 position2;
				if (NavMesh.SamplePosition(target, out var hit, 1f, filter) && Mathf.Abs(hit.position.y - target.y) < 0.6f)
				{
					position2 = hit.position;
				}
				else
				{
					if (!Physics.Raycast(target + Vector3.up * 0.25f, Vector3.down, out var hitInfo, 20f, WorldMask, QueryTriggerInteraction.Ignore) || !(hitInfo.normal.y > 0.65f) || !NavMesh.SamplePosition(hitInfo.point, out hit, 0.65f, filter) || !(Mathf.Abs(hit.position.y - hitInfo.point.y) < 0.5f))
					{
						dropApproaching = false;
						DropDiagnostic = "Mục tiêu chưa có mặt sàn đáp hợp lệ";
						return false;
					}
					position2 = hit.position;
				}
				float num = position.y - position2.y;
				if (num < 0.9f || num > 18f)
				{
					dropApproaching = false;
					return false;
				}
				float num2 = ((agent.CalculatePath(position2, queryPath) && queryPath.status == NavMeshPathStatus.PathComplete) ? DropPathLength(queryPath) : float.PositiveInfinity);
				float num3 = Mathf.Max(1f, agent.speed);
				float num4 = (escaping ? float.PositiveInfinity : (num2 / num3));
				Vector3 vector = Vector3.ProjectOnPlane(position2 - position, Vector3.up);
				if (vector.sqrMagnitude < 4f && NavMesh.FindClosestEdge(position, out var hit2, filter))
				{
					vector = Vector3.ProjectOnPlane(hit2.position - position, Vector3.up);
				}
				if (vector.sqrMagnitude < 0.001f)
				{
					vector = base.transform.forward;
				}
				vector.Normalize();
				dropCandidates.Clear();
				float[] array = new float[3] { 0f, -35f, 35f };
				for (int i = 0; i < array.Length; i++)
				{
					Vector3 vector2 = Quaternion.AngleAxis(array[i], Vector3.up) * vector;
					if (!FindDropEdge(position, vector2, filter, out var takeoff, out var gap) || !agent.CalculatePath(takeoff, queryPath) || queryPath.status != NavMeshPathStatus.PathComplete)
					{
						continue;
					}
					float num5 = DropPathLength(queryPath);
					float[] array2 = new float[4] { 0.65f, 1.5f, 3f, 5f };
					foreach (float num6 in array2)
					{
						if (!Physics.Raycast(gap + vector2 * num6 + Vector3.up * 0.4f, Vector3.down, out var hitInfo2, 19f, WorldMask, QueryTriggerInteraction.Ignore) || hitInfo2.normal.y < 0.65f)
						{
							continue;
						}
						float num7 = takeoff.y - hitInfo2.point.y;
						if (num7 < 0.9f || num7 > 18f || !NavMesh.SamplePosition(hitInfo2.point, out var landing, 0.65f, filter) || Mathf.Abs(landing.position.y - hitInfo2.point.y) > 0.45f || !NavMesh.CalculatePath(landing.position, position2, filter, queryPath) || queryPath.status != NavMeshPathStatus.PathComplete)
						{
							continue;
						}
						float num8 = DropPathLength(queryPath);
						float num9 = DropTime(takeoff.y - landing.position.y, 4.5f);
						if (!(Vector3.ProjectOnPlane(landing.position - takeoff, Vector3.up).magnitude > Mathf.Max(5f, num3 * 1.1f) * num9))
						{
							float num10 = (num5 + num8) / num3 + num9;
							if (!(num10 + 0.65f >= num4) && !dropCandidates.Exists((DropCandidate c) => Vector3.Distance(c.landing, landing.position) < 1f))
							{
								dropCandidates.Add(new DropCandidate
								{
									takeoff = takeoff,
									landing = landing.position,
									approachLength = num5,
									afterLength = num8,
									score = num10
								});
							}
						}
					}
				}
				dropCandidates.Sort((DropCandidate a, DropCandidate b) => a.score.CompareTo(b.score));
				if (!dropTraversal)
				{
					dropTraversal = GetComponent<CFBotLinkTraversal>();
				}
				if (!dropTraversal)
				{
					dropApproaching = false;
					return false;
				}
				string reason = "Không có chỗ đáp tạo được đường ngắn hơn";
				for (int num11 = 0; num11 < Mathf.Min(3, dropCandidates.Count); num11++)
				{
					DropCandidate dropCandidate = dropCandidates[num11];
					bool flag = Vector3.Distance(position, dropCandidate.takeoff) <= 0.7f;
					Vector3 vector3 = (flag ? position : dropCandidate.takeoff);
					array = new float[2] { 4.5f, 10.5f };
					foreach (float lift in array)
					{
						float num12 = DropTime(vector3.y - dropCandidate.landing.y, lift);
						if ((dropCandidate.approachLength + dropCandidate.afterLength) / num3 + num12 + 0.65f >= num4)
						{
							continue;
						}
						Vector3[] points = DropArc(vector3, dropCandidate.landing, num12, lift);
						if (!dropTraversal.ValidateDrop(points, out reason))
						{
							continue;
						}
						DropDiagnostic = "Nhảy xuống " + (vector3.y - dropCandidate.landing.y).ToString("0.0") + "m; đường cũ " + num2.ToString("0.0") + "m";
						if (flag)
						{
							dropApproaching = false;
							if (dropTraversal.TryBeginDrop(points, num12))
							{
								Decision = (escaping ? "Nhảy xuống tránh zombie" : "Nhảy xuống đuổi mục tiêu");
								return true;
							}
							continue;
						}
						if (!dropApproaching || (dropApproach - dropCandidate.takeoff).sqrMagnitude > 0.16f)
						{
							nextPath = 0f;
						}
						dropApproaching = true;
						dropApproach = dropCandidate.takeoff;
						dropGoal = target;
						Decision = "Tiếp cận mép để nhảy xuống";
						Move(dropApproach);
						return true;
					}
				}
				dropApproaching = false;
				nextDropProbe = Time.time + 0.85f + (float)(actor.Index % 7) * 0.03f;
				DropDiagnostic = reason;
				return false;
			}
		}
		return false;
	}

	private bool FindDropEdge(Vector3 source, Vector3 direction, NavMeshQueryFilter filter, out Vector3 takeoff, out Vector3 gap)
	{
		takeoff = source;
		gap = source;
		Vector3 sourcePosition = source;
		for (int i = 1; i <= 18; i++)
		{
			Vector3 vector = source + direction * ((float)i * 0.35f);
			if (Physics.Raycast(vector + Vector3.up * 0.35f, Vector3.down, out var hitInfo, 0.95f, WorldMask, QueryTriggerInteraction.Ignore) && hitInfo.normal.y > 0.65f && Mathf.Abs(hitInfo.point.y - source.y) < 0.55f)
			{
				sourcePosition = hitInfo.point;
				continue;
			}
			gap = vector;
			if (!NavMesh.SamplePosition(sourcePosition, out var hit, 0.8f, filter) || Mathf.Abs(hit.position.y - source.y) > 0.6f)
			{
				return false;
			}
			takeoff = hit.position;
			return true;
		}
		return false;
	}

	private static float DropTime(float height, float lift)
	{
		return (lift + Mathf.Sqrt(lift * lift + 48f * Mathf.Max(0.1f, height))) / 24f;
	}

	private static Vector3[] DropArc(Vector3 from, Vector3 to, float seconds, float lift)
	{
		Vector3[] array = new Vector3[33];
		for (int i = 0; i < array.Length; i++)
		{
			float num = (float)i / (float)(array.Length - 1);
			float num2 = num * seconds;
			Vector3 vector = Vector3.Lerp(from, to, num);
			vector.y = from.y + lift * num2 - 12f * num2 * num2;
			array[i] = vector;
		}
		array[^1] = to;
		return array;
	}

	private static float DropPathLength(NavMeshPath path)
	{
		Vector3[] corners = path.corners;
		float num = 0f;
		for (int i = 1; i < corners.Length; i++)
		{
			num += Vector3.Distance(corners[i - 1], corners[i]);
		}
		return num;
	}

	private bool CloseZombieThreat(float distance)
	{
		if ((bool)Target && Target.Alive && Target.Zombie && distance < 3.5f && Mathf.Abs(Target.transform.position.y - base.transform.position.y) < 1.6f)
		{
			return targetVisible;
		}
		return false;
	}

	private bool EscapeCamp(float distance)
	{
		bool flag = CloseZombieThreat(distance);
		if (flag)
		{
			bool num = Time.time >= fleeUntil;
			fleeUntil = Time.time + 3.5f;
			if (num)
			{
				ReleaseCamp();
				hasGuard = false;
				hasEscapeGoal = false;
				nextPath = (nextDropProbe = 0f);
			}
		}
		if (Time.time >= fleeUntil)
		{
			return false;
		}
		if (!flag)
		{
			hasEscapeGoal = false;
			dropApproaching = false;
		}
		if (hasEscapeGoal && Time.time < escapeGoalUntil && Vector3.Distance(base.transform.position, escapeGoal) > 0.7f)
		{
			if (TryDropTo(escapeGoal, escaping: true))
			{
				return true;
			}
			if (base.transform.position.y - escapeGoal.y < 0.8f)
			{
				Decision = "Chạy khỏi vị trí bị áp sát";
				Move(escapeGoal);
				return true;
			}
		}
		if (flag && Time.time >= nextEscapeSearch)
		{
			nextEscapeSearch = Time.time + 0.65f + (float)(actor.Index % 5) * 0.035f;
			hasEscapeGoal = false;
			Vector3 position = base.transform.position;
			Vector3 position2 = Target.transform.position;
			Vector3 vector = Vector3.ProjectOnPlane(position - position2, Vector3.up).normalized;
			if (vector.sqrMagnitude < 0.1f)
			{
				vector = base.transform.forward;
			}
			float num2 = float.NegativeInfinity;
			NavMeshQueryFilter filter = new NavMeshQueryFilter
			{
				agentTypeID = actor.Agent.agentTypeID,
				areaMask = actor.Agent.areaMask
			};
			float[] array = new float[6] { 0f, -45f, 45f, -90f, 90f, 180f };
			foreach (float angle in array)
			{
				float[] array2 = new float[3] { 3f, 6f, 10f };
				foreach (float num3 in array2)
				{
					Vector3 vector2 = Quaternion.AngleAxis(angle, Vector3.up) * vector;
					if (!Physics.Raycast(position + vector2 * num3 + Vector3.up * 0.4f, Vector3.down, out var hitInfo, 19f, WorldMask, QueryTriggerInteraction.Ignore) || hitInfo.normal.y < 0.7f)
					{
						continue;
					}
					float num4 = position.y - hitInfo.point.y;
					if (num4 < 0.9f || num4 > 18f || !NavMesh.SamplePosition(hitInfo.point, out var hit, 0.6f, filter) || Mathf.Abs(hit.position.y - hitInfo.point.y) > 0.35f || !CFStairGeometry.CapsuleClear(hit.position, actor.Agent.radius, actor.Agent.height))
					{
						continue;
					}
					float num5 = Vector3.Distance(hit.position, position2);
					if (!(num5 < 5f) && !(num5 < distance + 1f))
					{
						float num6 = num5 * 0.7f - Vector3.Distance(position, hit.position) * 0.25f - num4 * 0.12f;
						if (!(num6 <= num2))
						{
							num2 = num6;
							escapeGoal = hit.position;
							hasEscapeGoal = true;
						}
					}
				}
			}
			if (hasEscapeGoal)
			{
				escapeGoalUntil = Time.time + 3f;
				if (TryDropTo(escapeGoal, escaping: true))
				{
					return true;
				}
				hasEscapeGoal = false;
			}
		}
		if (flag && (Time.time > repathAt || !hasGuard || Vector3.Distance(base.transform.position, GuardPoint) < 1f))
		{
			ChooseGuard(Target);
			repathAt = Time.time + 1.2f;
			nextPath = 0f;
			if (Vector3.Distance(GuardPoint, base.transform.position) < 1f)
			{
				Vector3 normalized = Vector3.ProjectOnPlane(base.transform.position - Target.transform.position, Vector3.up).normalized;
				float num7 = distance;
				NavMeshQueryFilter filter2 = new NavMeshQueryFilter
				{
					agentTypeID = actor.Agent.agentTypeID,
					areaMask = actor.Agent.areaMask
				};
				float[] array = new float[5] { 0f, -45f, 45f, -90f, 90f };
				foreach (float angle2 in array)
				{
					if (NavMesh.SamplePosition(base.transform.position + Quaternion.AngleAxis(angle2, Vector3.up) * normalized * 8f, out var hit2, 2f, filter2) && !(Mathf.Abs(hit2.position.y - base.transform.position.y) > 1f) && actor.Agent.CalculatePath(hit2.position, queryPath) && queryPath.status == NavMeshPathStatus.PathComplete)
					{
						float num8 = Vector3.Distance(hit2.position, Target.transform.position);
						if (num8 > num7)
						{
							num7 = num8;
							GuardPoint = hit2.position;
						}
					}
				}
			}
		}
		Decision = "Rút khỏi điểm camp bị zombie áp sát";
		Move(GuardPoint);
		return true;
	}

	private void SelectTarget(NavMeshAgent agent)
	{
		using (profileSelectTarget.Auto())
		{
			if ((bool)Target && Target.Alive && Target.Zombie != actor.Zombie && Time.time < targetRefreshAt)
			{
				return;
			}
			targetRefreshAt = Time.time + UnityEngine.Random.Range(0.8f, 1.3f);
			CFNanoActor cFNanoActor = null;
			CFNanoActor cFNanoActor2 = null;
			float num = float.PositiveInfinity;
			float num2 = float.PositiveInfinity;
			foreach (CFNanoActor actor in actor.Mode.Actors)
			{
				if (!actor || !actor.Alive || actor == this.actor || actor.Zombie == this.actor.Zombie || (!this.actor.Zombie && actor.GetComponent<CFZombieSpecialSkills>()?.AppearanceOverride != null))
				{
					continue;
				}
				float num3 = (actor.transform.position - base.transform.position).sqrMagnitude;
				if (!actor.Hidden || !(num3 > 25f))
				{
					if (actor == Target)
					{
						num3 *= 0.75f;
					}
					if (actor == blockedTarget && Time.time < blockedUntil)
					{
						num3 *= 4f;
					}
					if (num3 < num)
					{
						cFNanoActor2 = cFNanoActor;
						num2 = num;
						num = num3;
						cFNanoActor = actor;
					}
					else if (num3 < num2)
					{
						num2 = num3;
						cFNanoActor2 = actor;
					}
				}
			}
			Target = cFNanoActor;
			NavMeshQueryFilter filter;
			if (this.actor.Zombie && (bool)cFNanoActor && (bool)cFNanoActor2)
			{
				filter = new NavMeshQueryFilter
				{
					agentTypeID = agent.agentTypeID,
					areaMask = agent.areaMask
				};
				if (!Complete(cFNanoActor) && Complete(cFNanoActor2))
				{
					Target = cFNanoActor2;
				}
			}
			bool Complete(CFNanoActor a)
			{
				if (NavMesh.SamplePosition(NavigationPoint(a), out var hit, 1.5f, filter) && agent.CalculatePath(hit.position, queryPath))
				{
					return queryPath.status == NavMeshPathStatus.PathComplete;
				}
				return false;
			}
		}
	}

	private bool WideApproach(NavMeshAgent agent, Vector3 target)
	{
		NavMeshQueryFilter filter = new NavMeshQueryFilter
		{
			agentTypeID = agent.agentTypeID,
			areaMask = agent.areaMask
		};
		if (NavMesh.FindClosestEdge(base.transform.position, out var hit, filter) && hit.distance > 1.25f && NavMesh.FindClosestEdge(target, out var hit2, filter))
		{
			return hit2.distance > 1.25f;
		}
		return false;
	}

	private IEnumerable<Vector3> GuardSamples(Vector3[] points)
	{
		int count = Mathf.Min(12, points.Length);
		int start = UnityEngine.Random.Range(0, points.Length);
		for (int i = 0; i < count; i++)
		{
			yield return points[(start + i * Mathf.Max(1, points.Length / count)) % points.Length];
		}
	}

	private void RecoverStuck(NavMeshAgent agent)
	{
		using (profileRecoverStuck.Auto())
		{
			if (!(Time.time < stuckAt))
			{
				if ((progress - base.transform.position).sqrMagnitude < 0.04f && agent.hasPath && agent.remainingDistance > 2f)
				{
					hasGuard = false;
					nextPath = (forcePathAt = 0f);
					variation++;
					targetRefreshAt = 0f;
					blockedTarget = Target;
					blockedUntil = Time.time + 4f;
					agent.avoidancePriority = 15 + (actor.Index * 7 + variation * 13) % 70;
				}
				progress = base.transform.position;
				stuckAt = Time.time + 2f;
			}
		}
	}

	private void UseTacticalSkills(float distance)
	{
		using (profileUseTacticalSkills.Auto())
		{
			CFZombieRuntime zombieRuntime = actor.ZombieRuntime;
			if (!zombieRuntime || !CFNanoBotControls.AttacksAllowed(actor) || !Target)
			{
				return;
			}
			bool flag = targetVisible && distance < 28f;
			bool flag2 = distance > 3f && distance < 22f && (targetVisible || distance < 9f);
			if ((bool)zombieRuntime.Viper && zombieRuntime.Viper.Supports(0))
			{
				if (zombieRuntime.Viper.Burrowing || flag2)
				{
					zombieRuntime.Viper.BotUse(Target);
				}
			}
			else if ((bool)zombieRuntime.Utility && zombieRuntime.Utility.Supports(0))
			{
				if (zombieRuntime.Utility.Held || zombieRuntime.Utility.DreadCharging || (flag && distance < 18f))
				{
					zombieRuntime.Utility.BotUse(Target);
				}
			}
			else if ((bool)zombieRuntime.Special && zombieRuntime.Special.Supports(0))
			{
				if (zombieRuntime.Special.Charging || (flag && distance > 3f))
				{
					zombieRuntime.Special.BotUse(Target);
				}
			}
			else if (!(Time.time < actor.SkillReadyAt) && flag2)
			{
				actor.UseSkill();
			}
		}
	}

	public static bool Visible(CFNanoActor from, CFNanoActor to)
	{
		if (!from || !to)
		{
			return false;
		}
		if (!CFZombieSmoke.Occludes(from.Eye, to.AimPoint))
		{
			return !Physics.Linecast(from.Eye, to.AimPoint, WorldMask, QueryTriggerInteraction.Ignore);
		}
		return false;
	}

	private void Update()
	{
		if (!actor || !actor.Mode || !actor.Alive)
		{
			ReleaseCamp();
			return;
		}
		CampTick();
		CFQQDemonRework cFQQDemonRework = actor.ZombieRuntime?.Demon;
		if ((object)cFQQDemonRework != null && (cFQQDemonRework.IsDiveBusy || cFQQDemonRework.IsDashing))
		{
			return;
		}
		CFBotLinkTraversal component = GetComponent<CFBotLinkTraversal>();
		if ((object)component != null && component.OwnsMovement)
		{
			return;
		}
		CFNanoMode mode = actor.Mode;
		NavMeshAgent agent = actor.Agent;
		if (!agent || !agent.enabled || !agent.isOnNavMesh)
		{
			return;
		}
		if (Time.time < actor.FrozenUntil || Time.time < actor.GunKnockUntil || PauseMenu.isPaused || mode.Phase == CFNanoPhase.Resolution || mode.Phase == CFNanoPhase.Finished || mode.Match.AnimationTestActive)
		{
			agent.isStopped = true;
			agent.velocity = Vector3.zero;
			if ((bool)actor.Bot.animationPlayer && actor.Bot.animationPlayer.enabled && !mode.Match.AnimationTestActive)
			{
				actor.Bot.animationPlayer.Locomotion(Vector3.zero, run: false);
			}
			return;
		}
		bool freezeMovement = mode.Match.FreezeMovement;
		if (freezeMovement)
		{
			agent.isStopped = true;
			agent.velocity = Vector3.zero;
		}
		else
		{
			agent.isStopped = false;
		}
		agent.speed = actor.BotBaseSpeed * actor.MovementSpeedScale;
		agent.updateRotation = false;
		UpdateFacing();
		if ((bool)actor.Bot.animationPlayer && actor.Bot.animationPlayer.enabled)
		{
			actor.Bot.animationPlayer.Locomotion(freezeMovement ? Vector3.zero : agent.velocity);
		}
		if (Time.time < actor.InfiniteAmmoUntil)
		{
			actor.BotReserve = Mathf.Max(actor.BotReserve, 300);
			actor.Bot.ForceAmmo(actor.Bot.weapon.magazineSize);
		}
		if (CFNanoBotControls.AttacksAllowed(actor) && mode.Fighting && actor.Role == CFNanoRole.Soldier && (bool)Target && Target.Alive)
		{
			actor.Bot.NanoShoot(Target.Member, ref actor.BotReserve);
		}
		if (Time.time < nextThink)
		{
			return;
		}
		nextThink = Time.time + UnityEngine.Random.Range(0.13f, 0.28f) * Mathf.Lerp(1.7f, 0.65f, Mathf.Clamp01(actor.Bot.abilityLevel));
		if (TryPassCampCrowd())
		{
			return;
		}
		if (!mode.Fighting)
		{
			Decision = "Tìm vị trí phòng thủ";
			RetryAvailableCamp(null);
			if (!hasGuard || (!campHeld && Vector3.Distance(base.transform.position, GuardPoint) < 1f))
			{
				ChooseGuard(null);
			}
			Move(GuardPoint);
			return;
		}
		CFZombieRuntime zombieRuntime = actor.ZombieRuntime;
		if ((object)zombieRuntime != null && zombieRuntime.Viper?.Burrowing == true)
		{
			CFViperZombieSkills viper = actor.ZombieRuntime.Viper;
			agent.speed = actor.BotBaseSpeed * actor.MovementSpeedScale;
			Decision = "Độn thổ tới vị trí đã chọn";
			viper.BotUse(Target);
			if (viper.Burrowing)
			{
				Move(viper.BurrowDestination);
			}
			return;
		}
		SelectTarget(agent);
		if (!Target)
		{
			if (actor.Zombie || !StayAtCamp())
			{
				Decision = "Tìm kiếm người chơi";
				if (!hasGuard || Vector3.Distance(base.transform.position, GuardPoint) < 1f)
				{
					hasGuard = false;
					ChooseGuard(null);
				}
				Move(GuardPoint);
			}
			return;
		}
		targetVisible = Visible(actor, Target);
		RecoverStuck(agent);
		float num = Vector3.Distance(base.transform.position, Target.transform.position);
		if (actor.Zombie)
		{
			CFZombieStage zombieStage = actor.ZombieStage;
			if (zombieStage != null && zombieStage.resource.StartsWith("QueenTerminator"))
			{
				actor.ZombieRuntime?.TryAbsorb();
			}
			CFMechanicTurret cFMechanicTurret = CFMechanicTurret.Near(actor);
			if ((bool)cFMechanicTurret)
			{
				agent.isStopped = true;
				Vector3 forward = cFMechanicTurret.transform.position - base.transform.position;
				forward.y = 0f;
				if (forward.sqrMagnitude > 0.01f)
				{
					base.transform.rotation = Quaternion.LookRotation(forward);
				}
				actor.Attack(null);
				Decision = "Phá trụ Cơ giới";
				return;
			}
			agent.speed = actor.BotBaseSpeed * actor.MovementSpeedScale;
			UseTacticalSkills(num);
			if (actor.Role == CFNanoRole.Terminator && mode.HeroReady && actor.InfectScore > 0)
			{
				actor.BecomeMaster();
			}
			if (CFNanoBotControls.AttacksAllowed(actor) && actor.ZombieStage == null && actor.Role == CFNanoRole.MasterTerminator && num < 10f)
			{
				actor.Roar();
			}
			if (CFNanoBotControls.AttacksAllowed(actor) && actor.ZombieStage == null && actor.Role == CFNanoRole.MasterTerminator && num > 7f && num < 35f && targetVisible)
			{
				CFNanoFireball.TryFire(actor, Target);
			}
			Decision = ((num < 2.7f) ? "Cào lây nhiễm" : "Truy đuổi / tiếp cận cạnh sườn");
			if (num < 2.7f && targetVisible)
			{
				agent.isStopped = true;
				if (CFNanoBotControls.AttacksAllowed(actor))
				{
					actor.Attack(Target);
				}
			}
			else if (!TryDropPursuit())
			{
				Vector3 vector = NavigationPoint(Target);
				if (num > 5f && Mathf.Abs(Target.transform.position.y - base.transform.position.y) < 1.1f && WideApproach(agent, vector))
				{
					float f = ((float)actor.Index * 137.508f + (float)(variation * 53)) * (MathF.PI / 180f);
					vector += new Vector3(Mathf.Cos(f), 0f, Mathf.Sin(f)) * Mathf.Min(2.2f, num * 0.18f);
				}
				Move(vector);
			}
			return;
		}
		if (actor.Role == CFNanoRole.Hero)
		{
			agent.speed = actor.BotBaseSpeed * actor.MovementSpeedScale;
			CFNanoHeroProfile heroProfile = actor.HeroProfile;
			if (heroProfile != null && heroProfile.kind == CFNanoHeroKind.SubtletyHero)
			{
				CFSubtletyHeroSkills skill = actor.GetComponent<CFSubtletyHeroSkills>();
				if ((bool)skill && !skill.Busy)
				{
					if (skill.Cooldown <= 0f && !skill.Boomerang && num > 8f && num < 25f && targetVisible)
					{
						actor.HeroRuntime.UseUtility(Target);
					}
					else if (skill.Ammo == 0)
					{
						int form = Enumerable.Range(0, 3).FirstOrDefault((int i) => skill.AmmoFor(i) > 0);
						actor.HeroRuntime.SelectWeaponForm(form);
					}
					else if (Target.Role == CFNanoRole.MasterTerminator && num < 12f && actor.HeroRuntime.FormIndex != 2 && skill.AmmoFor(2) > 0)
					{
						actor.HeroRuntime.SelectWeaponForm(2);
					}
				}
			}
			Decision = actor.HeroProfile?.label ?? "Anh Hùng";
			CFNanoHeroProfile heroProfile2 = actor.HeroProfile;
			if (heroProfile2 != null && heroProfile2.kind == CFNanoHeroKind.MechanicHero && actor.HeroRuntime.FormIndex != ((num > 6f) ? 1 : 0))
			{
				actor.HeroRuntime.SelectWeaponForm((num > 6f) ? 1 : 0);
			}
			if (actor.HeroProfile != null && actor.HeroRuntime.UsesRanged)
			{
				if (num < 30f && targetVisible)
				{
					agent.isStopped = freezeMovement || num > 8f;
					if (CFNanoBotControls.AttacksAllowed(actor))
					{
						actor.Attack(Target);
					}
					if (CFNanoBotControls.AttacksAllowed(actor) && actor.HeroProfile.ranged && num > 8f)
					{
						actor.HeroRuntime.Fire(Target, heavy: true);
					}
					if (num < 8f)
					{
						Move(base.transform.position + (base.transform.position - Target.transform.position).normalized * 5f);
					}
				}
				else
				{
					Move(Target.transform.position);
				}
				if (CFNanoBotControls.AttacksAllowed(actor) && Time.time >= actor.SkillReadyAt)
				{
					actor.UseSkill();
				}
				return;
			}
			if (num < 3.4f && targetVisible)
			{
				agent.isStopped = true;
				if (CFNanoBotControls.AttacksAllowed(actor))
				{
					actor.Attack(Target, heavy: true);
				}
			}
			else
			{
				Move(Target.transform.position);
			}
			if (CFNanoBotControls.AttacksAllowed(actor) && num < 6f && Time.time >= actor.SkillReadyAt)
			{
				actor.UseSkill();
			}
			return;
		}
		agent.speed = actor.BotBaseSpeed * actor.MovementSpeedScale;
		if (EscapeCamp(num))
		{
			return;
		}
		RetryAvailableCamp(Target);
		if (CFNanoBotControls.AttacksAllowed(actor) && actor.Bot.weapon == mode.assets.launcher && num > 5f && num < 32f && targetVisible)
		{
			CFNanoGrenadeLauncher.FireBot(actor, Target);
		}
		CFNanoSupply cFNanoSupply = (from s in mode.Supplies
			where (bool)s && !s.Red && s.Landed
			orderby Vector3.Distance(s.transform.position, base.transform.position)
			select s).FirstOrDefault();
		if (actor.BotReserve <= 0 && (bool)cFNanoSupply)
		{
			Decision = "Tìm hòm tiếp tế để lấy đạn";
			ReleaseCamp();
			Move(cFNanoSupply.transform.position);
		}
		else if (CloseZombieThreat(num))
		{
			Decision = "Rút lui khỏi điểm bị áp sát";
			if (Time.time > repathAt || Vector3.Distance(base.transform.position, GuardPoint) < 2f)
			{
				ChooseGuard(Target);
				repathAt = Time.time + 2f;
			}
			Move(GuardPoint);
		}
		else
		{
			Decision = "Giữ vị trí, ngắm cửa vào";
			if (!hasGuard)
			{
				ChooseGuard(Target);
			}
			if (Vector3.Distance(base.transform.position, GuardPoint) > (campHeld ? 0.2f : 1.3f))
			{
				Move(GuardPoint);
			}
			else
			{
				agent.isStopped = true;
			}
		}
		if (CFNanoBotControls.AttacksAllowed(actor) && targetVisible)
		{
			actor.Bot.NanoShoot(Target.Member, ref actor.BotReserve);
		}
		if (Time.time > stuckAt)
		{
			if (Vector3.Distance(progress, base.transform.position) < 0.2f && agent.hasPath && agent.remainingDistance > 2f)
			{
				hasGuard = false;
				nextPath = 0f;
				variation++;
			}
			progress = base.transform.position;
			stuckAt = Time.time + 2f;
		}
	}

	private void UpdateFacing()
	{
		Vector3 fallback = actor.Agent.velocity;
		bool flag = (bool)Target && Target.Alive && Vector3.Distance(base.transform.position, Target.transform.position) < 3.4f;
		if ((bool)Target && Target.Alive)
		{
			if (!flag)
			{
				CFZombieRuntime zombieRuntime = actor.ZombieRuntime;
				if (((object)zombieRuntime == null || zombieRuntime.Special?.Charging != true) && (actor.Zombie || !targetVisible))
				{
					goto IL_00e6;
				}
			}
			fallback = Target.transform.position - base.transform.position;
		}
		goto IL_00e6;
		IL_00e6:
		fallback = CampFacing(fallback);
		fallback = Vector3.ProjectOnPlane(fallback, Vector3.up);
		if (fallback.sqrMagnitude > 0.04f)
		{
			base.transform.rotation = Quaternion.RotateTowards(base.transform.rotation, Quaternion.LookRotation(fallback), 540f * Time.deltaTime);
		}
	}

	private void ChooseGuard(CFNanoActor threat)
	{
		using (profileChooseGuard.Auto())
		{
			if (AcquireCamp(threat))
			{
				return;
			}
			if (campSearchDeferred)
			{
				GuardPoint = base.transform.position;
				hasGuard = false;
				return;
			}
			Vector3[] patrolPoints = actor.Mode.Match.patrolPoints;
			if (patrolPoints == null || patrolPoints.Length == 0)
			{
				GuardPoint = base.transform.position;
				hasGuard = true;
				return;
			}
			NavMeshAgent agent = actor.Agent;
			Vector3 guardPoint = base.transform.position;
			float num = float.NegativeInfinity;
			foreach (Vector3 p in GuardSamples(patrolPoints))
			{
				if (CampBlocksFallback(p))
				{
					continue;
				}
				if ((bool)campDirector && !campDirector.TrySpendNavigationBudget())
				{
					break;
				}
				NavMeshPath navMeshPath = queryPath;
				if (!agent.CalculatePath(p, navMeshPath) || navMeshPath.status != NavMeshPathStatus.PathComplete)
				{
					continue;
				}
				if (!actor.Zombie && !threat)
				{
					if ((bool)campDirector && !campDirector.TrySpendNavigationBudget())
					{
						break;
					}
					if (!NavMesh.CalculatePath(p, base.transform.position, new NavMeshQueryFilter
					{
						agentTypeID = agent.agentTypeID,
						areaMask = agent.areaMask
					}, navMeshPath) || navMeshPath.status != NavMeshPathStatus.PathComplete)
					{
						continue;
					}
				}
				float a = (threat ? Vector3.Distance(p, threat.transform.position) : 10f);
				float num2 = actor.Mode.Actors.Count((CFNanoActor cFNanoActor) => (bool)cFNanoActor && cFNanoActor != actor && !cFNanoActor.Zombie && Vector3.Distance(cFNanoActor.transform.position, p) < 4f);
				float num3 = 0f;
				Vector3[] array = new Vector3[4]
				{
					Vector3.forward,
					Vector3.back,
					Vector3.left,
					Vector3.right
				};
				foreach (Vector3 direction in array)
				{
					if (Physics.Raycast(p + Vector3.up * 1.6f, direction, 3f, WorldMask, QueryTriggerInteraction.Ignore))
					{
						num3 += 1f;
					}
				}
				float num5 = p.y * 0.25f + Mathf.Min(a, 35f) * 0.6f + num3 * 2f - num2 * 6f - Vector3.Distance(p, base.transform.position) * 0.14f + UnityEngine.Random.value * 8f;
				if (num5 > num)
				{
					num = num5;
					guardPoint = p;
				}
			}
			GuardPoint = guardPoint;
			hasGuard = !float.IsNegativeInfinity(num);
		}
	}

	public void RefreshNavigationDestinations()
	{
		ReleaseCamp();
		nextCampRetry = 0f;
		hasGuard = false;
		hasEscapeGoal = false;
		crowdBlockedSince = (nextCrowdHop = 0f);
		fleeUntil = (escapeGoalUntil = (nextEscapeSearch = 0f));
		dropApproaching = false;
		nextDropProbe = 0f;
		nextPath = 0f;
		targetRefreshAt = 0f;
		Target = null;
		targetVisible = false;
		nextThink = Time.time + (float)(Mathf.Abs(actor.Index) % 16) * 0.02f;
		stuckAt = Time.time + 2f;
	}

	private static Vector3 NavigationPoint(CFNanoActor a)
	{
		Vector3 position = a.transform.position;
		if ((bool)a.Player)
		{
			CapsuleCollider component = a.GetComponent<CapsuleCollider>();
			if ((bool)component)
			{
				position.y = component.bounds.min.y;
			}
		}
		return position;
	}

	private void Move(Vector3 p)
	{
		CFViperConfusion component = actor.GetComponent<CFViperConfusion>();
		if (!actor.Zombie && (bool)component && component.Active)
		{
			Vector3 vector = base.transform.InverseTransformDirection(p - base.transform.position);
			Vector2 vector2 = component.Rotate(new Vector2(vector.x, vector.z).normalized);
			p = base.transform.position + base.transform.TransformDirection(new Vector3(vector2.x, 0f, vector2.y)) * Mathf.Min(4f, Vector3.Distance(p, base.transform.position));
			Decision = "Mất phương hướng vì hộp giả";
		}
		NavMeshAgent agent = actor.Agent;
		if (!agent || !agent.isActiveAndEnabled || !agent.isOnNavMesh)
		{
			return;
		}
		if (!CFNanoBotControls.MovementAllowed(actor))
		{
			if ((bool)agent && agent.enabled && agent.isOnNavMesh)
			{
				agent.isStopped = true;
				agent.velocity = Vector3.zero;
			}
		}
		else
		{
			if (Time.time < nextPath)
			{
				return;
			}
			nextPath = Time.time + UnityEngine.Random.Range(0.4f, 0.65f);
			NavMeshQueryFilter filter = new NavMeshQueryFilter
			{
				agentTypeID = agent.agentTypeID,
				areaMask = agent.areaMask
			};
			if (NavMesh.SamplePosition(p, out var hit, 1.5f, filter))
			{
				if (agent.hasPath && !agent.isPathStale && (lastDestination - hit.position).sqrMagnitude < 0.16f && Time.time < forcePathAt)
				{
					agent.isStopped = false;
				}
				else if (agent.CalculatePath(hit.position, queryPath) && queryPath.status != NavMeshPathStatus.PathInvalid && queryPath.GetCornersNonAlloc(cornerProbe) >= 2)
				{
					agent.isStopped = false;
					agent.SetPath(queryPath);
					lastDestination = hit.position;
					forcePathAt = Time.time + 2f;
				}
			}
		}
	}
}
