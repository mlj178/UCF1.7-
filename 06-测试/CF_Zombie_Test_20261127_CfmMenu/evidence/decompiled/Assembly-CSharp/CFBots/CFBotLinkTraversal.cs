using System;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;
using cowsins;

namespace CFBots;

[DefaultExecutionOrder(-50)]
public sealed class CFBotLinkTraversal : MonoBehaviour
{
	private bool directDrop;

	private bool crowdHop;

	private CFBotAgent bot;

	private NavMeshAgent agent;

	private CFNanoActor actor;

	private CFNavigationWorkshop workshop;

	private Vector3[] path;

	private Vector3[] approachPath;

	private float elapsed;

	private float duration;

	private float testDeadline;

	private float standingHeight;

	private float pathHeight;

	private float approachDuration;

	private float nextStanceCheck;

	private Vector3 approachStart;

	private Vector3 origin;

	private Vector3 testEnd;

	private bool active;

	private bool oldUpdate;

	private bool oldAuto;

	private bool usedLink;

	private bool walkingLink;

	private int roleAtStart;

	private string requestedJumpID;

	public int CompletedCrowdHops { get; private set; }

	public int CompletedDrops { get; private set; }

	public bool DirectDropping
	{
		get
		{
			if (active)
			{
				return directDrop;
			}
			return false;
		}
	}

	public string LastJumpID { get; private set; } = "";

	public bool TestUsedRequestedLink { get; private set; }

	public bool RequiresCrouch { get; private set; }

	public bool Testing { get; private set; }

	public bool Traversing => active;

	public bool OwnsMovement
	{
		get
		{
			if (!active)
			{
				return Testing;
			}
			return true;
		}
	}

	public int CompletedLinks { get; private set; }

	public string LastResult { get; private set; } = "";

	private bool Frozen
	{
		get
		{
			if (!PauseMenu.isPaused && (!bot || !bot.match || (!bot.match.AnimationTestActive && (!bot.match.FreezeMovement || Testing))))
			{
				if ((bool)actor)
				{
					return Time.time < actor.FrozenUntil;
				}
				return false;
			}
			return true;
		}
	}

	public bool TryBeginCrowdHop(Vector3[] points, float seconds)
	{
		if (!TryBeginDrop(points, seconds))
		{
			return false;
		}
		crowdHop = true;
		LastJumpID = "camp-crowd-hop";
		LastResult = "Nhảy vượt đồng đội để thông lối camp hẹp";
		return true;
	}

	public bool ValidateDrop(Vector3[] points, out string reason)
	{
		Resolve();
		reason = "";
		if (!agent || points == null || points.Length < 3)
		{
			reason = "Thiếu agent / quỹ đạo.";
			return false;
		}
		if ((bool)actor && (bool)actor.Mode && !CFBotJumpEnvelope.Validate(points, CFBotJumpEnvelope.NormalApex(bot.match), out reason))
		{
			return false;
		}
		if ((bool)workshop)
		{
			return workshop.ValidatePath(points, agent.radius, Mathf.Min(standingHeight, agent.height), out reason);
		}
		for (int i = 1; i < points.Length; i++)
		{
			if (!Clear(points[i - 1], points[i]))
			{
				reason = "Có vật cản trên đường nhảy xuống.";
				return false;
			}
		}
		return true;
	}

	public bool TryBeginDrop(Vector3[] points, float seconds)
	{
		Resolve();
		if (active || Testing || Frozen || !actor || !actor.Alive || !agent || !agent.enabled || !agent.isOnNavMesh || agent.isOnOffMeshLink || seconds < 0.1f || seconds > 3f || points == null || points.Length < 3 || Vector3.Distance(base.transform.position, points[0]) > 0.7f)
		{
			return false;
		}
		if (!ValidateDrop(points, out var reason))
		{
			LastResult = reason;
			return false;
		}
		crowdHop = false;
		path = points;
		duration = seconds;
		pathHeight = Mathf.Min(standingHeight, agent.height);
		approachStart = (origin = base.transform.position);
		approachDuration = (elapsed = 0f);
		oldUpdate = agent.updatePosition;
		oldAuto = agent.autoTraverseOffMeshLink;
		agent.updatePosition = false;
		agent.autoTraverseOffMeshLink = false;
		active = (directDrop = true);
		walkingLink = false;
		roleAtStart = (int)actor.Role;
		LastJumpID = "opportunistic-drop";
		LastResult = (actor.Zombie ? "Tự nhảy xuống đường ngắn hơn để đuổi mục tiêu" : "Nhảy khỏi điểm camp để thoát zombie");
		Vector3 forward = Vector3.ProjectOnPlane(points[^1] - points[0], Vector3.up);
		if (forward.sqrMagnitude > 0.01f)
		{
			base.transform.rotation = Quaternion.LookRotation(forward);
		}
		actor.Visual?.NavigationJump(duration, pathHeight < standingHeight - 0.1f);
		return true;
	}

	private void FinishMotion()
	{
		Vector3 vector = path[path.Length - 1];
		base.transform.position = vector;
		if (directDrop)
		{
			agent.updatePosition = oldUpdate;
			if (!agent.Warp(vector))
			{
				Abort("Không đưa được bot lên NavMesh ở chỗ đáp.");
				return;
			}
			agent.ResetPath();
			if (crowdHop)
			{
				CompletedCrowdHops++;
			}
			else
			{
				CompletedDrops++;
			}
			directDrop = (crowdHop = false);
		}
		else
		{
			if (agent.isOnNavMesh && agent.isOnOffMeshLink)
			{
				agent.CompleteOffMeshLink();
			}
			agent.updatePosition = oldUpdate;
			CompletedLinks++;
		}
		agent.autoTraverseOffMeshLink = oldAuto;
		active = false;
		if ((bool)actor && (bool)actor.Visual)
		{
			actor.Visual.ResumeTrainingAnimation();
		}
	}

	private void Awake()
	{
		bot = GetComponent<CFBotAgent>();
		agent = GetComponent<NavMeshAgent>();
		standingHeight = (agent ? agent.height : 2.75f);
	}

	private void Resolve()
	{
		if (!bot)
		{
			bot = GetComponent<CFBotAgent>();
		}
		if (!agent)
		{
			agent = GetComponent<NavMeshAgent>();
		}
		actor = GetComponent<CFNanoActor>();
		if (!workshop && (bool)bot && (bool)bot.match)
		{
			workshop = bot.match.GetComponent<CFNavigationWorkshop>();
		}
	}

	private void Update()
	{
		Resolve();
		if (!bot || !agent)
		{
			return;
		}
		UpdateStance();
		if (bot.IsDead || !agent.enabled)
		{
			if (active)
			{
				Abort("Bot chết hoặc navigation bị tắt.");
			}
			if (Testing)
			{
				FinishTest("Test dừng: bot chết / agent tắt.");
			}
		}
		else if (active)
		{
			if ((bool)actor && actor.Role != (CFNanoRole)roleAtStart)
			{
				Abort("Đổi vai trò giữa cú nhảy.");
			}
			else
			{
				if (Frozen)
				{
					return;
				}
				float num = Mathf.Min(duration, elapsed + Time.deltaTime);
				Vector3 vector = ((num < 0f) ? Sample(approachPath, Mathf.InverseLerp(0f - approachDuration, 0f, num)) : Sample(path, num / duration));
				if (!Clear(base.transform.position, vector))
				{
					Abort("Đã chặn cú nhảy: có vật cản mới.");
					return;
				}
				if (walkingLink)
				{
					Vector3 vector2 = (vector - base.transform.position) / Mathf.Max(0.001f, Time.deltaTime);
					if ((bool)actor && (bool)actor.Visual)
					{
						actor.Visual.PlayLocomotion(vector2, RequiresCrouch, airborne: false);
					}
					else if ((bool)bot.animationPlayer)
					{
						bot.animationPlayer.Locomotion(vector2);
					}
				}
				base.transform.position = vector;
				elapsed = num;
				if (elapsed >= duration)
				{
					FinishMotion();
				}
			}
		}
		else
		{
			if (!agent.isOnNavMesh || Frozen)
			{
				return;
			}
			if (agent.isOnOffMeshLink)
			{
				BeginLink();
			}
			else if (Testing)
			{
				agent.isStopped = false;
				if (Time.time > testDeadline)
				{
					FinishTest("Hết thời gian: bot chưa vượt được link.");
				}
				else if (!agent.pathPending && (!agent.hasPath || agent.remainingDistance <= agent.stoppingDistance + 0.05f) && Vector3.Distance(base.transform.position, testEnd) < 0.4f)
				{
					FinishTest(TestUsedRequestedLink ? "PASS: bot đã vượt link đang chọn và đáp xuống." : (usedLink ? "Bot dùng link khác để tới B; link đang chọn chưa được thử." : "Bot chọn đường đi bộ; link chưa được sử dụng trong lần thử."));
				}
				else if ((bool)actor && (bool)actor.Visual)
				{
					actor.Visual.PlayLocomotion(agent.velocity, crouched: false, airborne: false);
				}
				else if ((bool)bot.animationPlayer)
				{
					bot.animationPlayer.Locomotion(agent.velocity);
				}
			}
		}
	}

	private void UpdateStance()
	{
		if (!agent || !agent.enabled || ((bool)bot && bot.IsDead) || ((bool)bot && (bool)bot.match && bot.match.AnimationTestActive) || (!active && Time.time < nextStanceCheck))
		{
			return;
		}
		nextStanceCheck = Time.time + 0.08f;
		bool requiresCrouch = RequiresCrouch;
		float num = (workshop ? Mathf.Clamp(workshop.Data.floorHeight, 1.6f, standingHeight) : 2f);
		float num2 = (active ? pathHeight : (((bool)bot && bot.IsCrouching) ? (standingHeight * 0.78f) : standingHeight));
		bool flag = active && num2 < standingHeight - 0.1f;
		if (!active && (bool)workshop && workshop.NearLearnedFloor(base.transform.position))
		{
			Vector3 vector = base.transform.position + Vector3.ProjectOnPlane(agent.velocity, Vector3.up) * 0.12f;
			Vector3[] points = new Vector3[2]
			{
				vector,
				vector + Vector3.up * 0.001f
			};
			if (workshop.ValidatePath(points, agent.radius, num, out var reason) && !workshop.ValidatePath(points, agent.radius, standingHeight, out reason))
			{
				num2 = num;
				flag = true;
			}
		}
		RequiresCrouch = flag;
		agent.height = num2;
		if ((bool)bot && (bool)bot.animationPlayer && (flag || requiresCrouch))
		{
			bot.animationPlayer.SetCrouched(flag || bot.IsCrouching);
		}
	}

	private bool Clear(Vector3 a, Vector3 b)
	{
		Vector3 vector = b - a;
		if (vector.sqrMagnitude < 1E-06f)
		{
			return true;
		}
		float num = Mathf.Max(0.15f, agent.radius * 0.9f);
		float num2 = Mathf.Max(num * 2f + 0.1f, agent.height);
		return !Physics.CapsuleCast(a + Vector3.up * (num + 0.12f), a + Vector3.up * (num2 - num + 0.05f), num, vector.normalized, vector.magnitude, CFNanoBrain.WorldMask, QueryTriggerInteraction.Ignore);
	}

	private void BeginLink()
	{
		directDrop = false;
		OffMeshLinkData link = agent.currentOffMeshLinkData;
		if (!link.valid)
		{
			if (Testing)
			{
				FinishTest("Link không còn hợp lệ.");
			}
			return;
		}
		bool reverse = false;
		CFNavigationWorkshop.Jump jump = (workshop ? workshop.MatchJump(link, out reverse) : null);
		LastJumpID = ((jump != null) ? jump.id : "");
		if (Testing && LastJumpID == requestedJumpID)
		{
			TestUsedRequestedLink = true;
		}
		walkingLink = jump?.walking ?? false;
		if (jump != null)
		{
			path = workshop.PathFor(jump, reverse);
			duration = jump.duration;
		}
		else
		{
			duration = 0.65f;
			path = Enumerable.Range(0, 33).Select(delegate(int i)
			{
				float num4 = (float)i / 32f;
				return Vector3.Lerp(link.startPos, link.endPos, num4) + Vector3.up * Mathf.Sin(num4 * MathF.PI) * Mathf.Max(0.8f, Mathf.Abs(link.endPos.y - link.startPos.y) * 0.65f);
			}).ToArray();
		}
		if ((bool)actor && (bool)actor.Mode && !walkingLink && !CFBotJumpEnvelope.Validate(path, CFBotJumpEnvelope.NormalApex(bot.match), out var reason))
		{
			LastResult = reason;
			agent.ResetPath();
			Debug.LogWarning("[CF Jump Audit] Rejected " + LastJumpID + ": " + reason);
			if (Testing)
			{
				FinishTest(reason);
			}
			return;
		}
		pathHeight = (((bool)workshop && jump != null) ? workshop.ClearanceHeight(jump) : standingHeight);
		approachStart = base.transform.position;
		approachPath = new Vector3[2]
		{
			approachStart,
			path[0]
		};
		if ((bool)workshop && walkingLink && !workshop.ValidatePath(approachPath, agent.radius, pathHeight, out var reason2) && Mathf.Abs(path[0].y - approachStart.y) <= 0.65f)
		{
			float y = Mathf.Max(approachStart.y, path[0].y) + 0.025f;
			Vector3[] array = new Vector3[4]
			{
				approachStart,
				new Vector3(approachStart.x, y, approachStart.z),
				new Vector3(path[0].x, y, path[0].z),
				path[0]
			};
			bool flag = true;
			for (int num = 1; num < array.Length; num++)
			{
				if (!CFStairGeometry.Supported(array[num - 1], array[num]))
				{
					flag = false;
				}
			}
			if (flag && workshop.ValidatePath(array, agent.radius, pathHeight, out reason2))
			{
				approachPath = array;
			}
		}
		float num2 = 0f;
		for (int num3 = 1; num3 < approachPath.Length; num3++)
		{
			num2 += Vector3.Distance(approachPath[num3 - 1], approachPath[num3]);
		}
		approachDuration = num2 / Mathf.Max(1f, agent.speed);
		if ((bool)workshop && (!workshop.ValidatePath(path, agent.radius, pathHeight, out var reason3) || !workshop.ValidatePath(approachPath, agent.radius, pathHeight, out reason3)))
		{
			LastResult = reason3;
			agent.Warp(link.startPos);
			agent.ResetPath();
			if (Testing)
			{
				FinishTest("Test không hợp lệ: " + reason3);
			}
			return;
		}
		oldUpdate = agent.updatePosition;
		oldAuto = agent.autoTraverseOffMeshLink;
		agent.autoTraverseOffMeshLink = false;
		agent.updatePosition = false;
		elapsed = 0f - approachDuration;
		active = true;
		UpdateStance();
		usedLink = true;
		origin = link.startPos;
		roleAtStart = (int)(actor ? actor.Role : ((CFNanoRole)(-1)));
		Vector3 forward = link.endPos - link.startPos;
		forward.y = 0f;
		if (forward.sqrMagnitude > 0.01f)
		{
			base.transform.rotation = Quaternion.LookRotation(forward);
		}
		if (walkingLink)
		{
			if ((bool)actor && (bool)actor.Visual)
			{
				actor.Visual.NavigationWalk(duration + approachDuration);
			}
		}
		else if ((bool)actor && (bool)actor.Visual)
		{
			actor.Visual.NavigationJump(duration + approachDuration, RequiresCrouch);
		}
		else if ((bool)bot.animationPlayer)
		{
			bot.animationPlayer.Jump(duration + approachDuration);
		}
	}

	public static Vector3 Sample(Vector3[] points, float t)
	{
		float num = Mathf.Clamp01(t) * (float)(points.Length - 1);
		int num2 = Mathf.Min(points.Length - 2, Mathf.FloorToInt(num));
		return Vector3.Lerp(points[num2], points[num2 + 1], num - (float)num2);
	}

	public bool BeginTest(CFNavigationWorkshop owner, CFNavigationWorkshop.Jump entry)
	{
		Resolve();
		if (!agent || !agent.enabled || !entry.enabled)
		{
			return false;
		}
		workshop = owner;
		if ((bool)actor && (bool)actor.Mode && !entry.walking && !CFBotJumpEnvelope.Validate(owner.PathFor(entry, reverse: false), CFBotJumpEnvelope.NormalApex(bot.match), out var reason))
		{
			LastResult = reason;
			return false;
		}
		Vector3 newPosition = owner.World(entry.start);
		Vector3 destination = owner.World(entry.end);
		if (!owner.ValidatePath(owner.PathFor(entry, reverse: false), agent.radius, owner.ClearanceHeight(entry), out var reason2))
		{
			LastResult = reason2;
			return false;
		}
		CancelTest();
		if (!agent.Warp(newPosition))
		{
			LastResult = "Không đưa được bot về A trên NavMesh.";
			return false;
		}
		Testing = true;
		usedLink = false;
		requestedJumpID = entry.id;
		TestUsedRequestedLink = false;
		testEnd = destination;
		testDeadline = Time.time + 20f;
		agent.autoTraverseOffMeshLink = false;
		agent.isStopped = false;
		agent.stoppingDistance = 0.1f;
		agent.ResetPath();
		if (!agent.SetDestination(destination))
		{
			FinishTest("Không có đường đến B.");
			return false;
		}
		LastResult = "Đang thử link";
		return true;
	}

	private void FinishTest(string result)
	{
		Testing = false;
		LastResult = result;
		if ((bool)agent && agent.enabled && agent.isOnNavMesh)
		{
			agent.ResetPath();
			agent.isStopped = (bool)bot.match && bot.match.FreezeMovement;
			agent.stoppingDistance = 0.35f;
		}
		if ((bool)workshop)
		{
			workshop.BotTestFinished(result);
		}
	}

	public void CancelTest()
	{
		if (active)
		{
			Abort("Đã hủy thử link.");
		}
		if (Testing)
		{
			FinishTest("Đã dừng bot thử.");
		}
	}

	private void Abort(string reason)
	{
		active = (directDrop = false);
		LastResult = reason;
		if ((bool)agent)
		{
			agent.updatePosition = oldUpdate;
			agent.autoTraverseOffMeshLink = oldAuto;
			if (agent.enabled && NavMesh.SamplePosition(origin, out var hit, 2f, new NavMeshQueryFilter
			{
				agentTypeID = agent.agentTypeID,
				areaMask = agent.areaMask
			}))
			{
				agent.Warp(hit.position);
			}
		}
		if ((bool)actor && (bool)actor.Visual)
		{
			actor.Visual.ResumeTrainingAnimation();
		}
		if (Testing)
		{
			FinishTest(reason);
		}
	}

	private void OnDisable()
	{
		if (active)
		{
			Abort("Đã ngừng điều khiển link.");
		}
		if (Testing)
		{
			FinishTest("Bot test ngừng hoạt động.");
		}
		if ((bool)agent)
		{
			agent.height = standingHeight;
		}
	}
}
