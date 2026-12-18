using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;

namespace CFBots;

public sealed class CFCampDirector : MonoBehaviour
{
	private sealed class SlotGrid
	{
		public Vector3 position;

		public Quaternion rotation;

		public float radius;

		public float spacing;

		public Vector3[] candidates;

		public Vector3[] nav;

		public byte[] status;

		public int validated;

		public int limit;

		public int[] order;
	}

	private sealed class SearchState
	{
		public Vector3 origin;

		public CFNanoActor threat;

		public float retryAt;

		public bool pending = true;

		public readonly Dictionary<CFCampPoint, int> cursors = new Dictionary<CFCampPoint, int>();
	}

	private sealed class Lease
	{
		public CFCampPoint point;

		public Vector3 destination;

		public float expires;
	}

	private readonly Dictionary<(CFCampPoint, int, int, int), SlotGrid> slotGrids = new Dictionary<(CFCampPoint, int, int, int), SlotGrid>();

	private readonly Dictionary<CFNanoActor, SearchState> searches = new Dictionary<CFNanoActor, SearchState>();

	private int queryFrame = -1;

	private int queriesThisFrame;

	private double searchFrameStarted;

	private readonly Dictionary<CFNanoActor, Lease> leases = new Dictionary<CFNanoActor, Lease>();

	private readonly Dictionary<CFCampPoint, CFCampRecord> sceneDefaults = new Dictionary<CFCampPoint, CFCampRecord>();

	private readonly List<CFCampPoint> spawned = new List<CFCampPoint>();

	private readonly List<CFNanoActor> expired = new List<CFNanoActor>();

	private NavMeshPath path;

	private List<CFCampPoint> points = new List<CFCampPoint>();

	private int revision = -1;

	private int playerFrame = -1;

	private CFCampProfile profile;

	private CFBotMatch match;

	private Transform anchor;

	private bool playerPresent;

	private Vector3 playerFoot;

	private float playerRadius;

	public int QueriesThisFrame
	{
		get
		{
			if (queryFrame != Time.frameCount)
			{
				return 0;
			}
			return queriesThisFrame;
		}
	}

	public string LastError { get; private set; } = "";

	public IReadOnlyList<CFCampPoint> Points
	{
		get
		{
			if (revision != CFCampPoint.Revision)
			{
				points = (from p in CFCampStorage.Points(base.gameObject.scene)
					orderby p.label, p.id
					select p).ToList();
				revision = CFCampPoint.Revision;
			}
			return points;
		}
	}

	public bool Pending(CFNanoActor actor)
	{
		if ((bool)actor && searches.TryGetValue(actor, out var value))
		{
			return value.pending;
		}
		return false;
	}

	public bool TrySpendNavigationBudget()
	{
		if (queryFrame != Time.frameCount)
		{
			queryFrame = Time.frameCount;
			queriesThisFrame = 0;
			searchFrameStarted = Time.realtimeSinceStartupAsDouble;
		}
		if (queriesThisFrame >= 6 || (queriesThisFrame > 0 && Time.realtimeSinceStartupAsDouble - searchFrameStarted > 0.002))
		{
			return false;
		}
		queriesThisFrame++;
		return true;
	}

	private SearchState SearchFor(CFNanoActor actor, CFNanoActor threat = null)
	{
		if (!searches.TryGetValue(actor, out var value) || (actor.transform.position - value.origin).sqrMagnitude > 4f || value.threat != threat || (!value.pending && Time.unscaledTime >= value.retryAt))
		{
			value = new SearchState
			{
				origin = actor.transform.position,
				threat = threat
			};
			searches[actor] = value;
		}
		return value;
	}

	private SlotGrid GridFor(CFCampPoint point, NavMeshAgent agent)
	{
		float num = Mathf.Max(0.7f, agent.radius * 2f + 0.08f);
		(CFCampPoint, int, int, int) key = (point, agent.agentTypeID, agent.areaMask, Mathf.RoundToInt(num * 10000f));
		if (slotGrids.TryGetValue(key, out var value) && value.position == point.transform.position && value.rotation == point.transform.rotation && Mathf.Approximately(value.radius, point.radius) && value.limit == point.maxBots)
		{
			return value;
		}
		List<Vector3> list = new List<Vector3> { point.transform.position };
		for (int i = 1; i <= 18; i++)
		{
			float num2 = (float)i * num * 0.5f;
			if (num2 > point.radius + 0.001f)
			{
				break;
			}
			int num3 = Mathf.Max(16, Mathf.CeilToInt(MathF.PI * 2f * num2 / (num * 0.5f)));
			for (int j = 0; j < num3; j++)
			{
				float f = MathF.PI * 2f * (float)j / (float)num3;
				list.Add(point.transform.position + point.transform.rotation * new Vector3(Mathf.Cos(f), 0f, Mathf.Sin(f)) * num2);
			}
		}
		value = new SlotGrid
		{
			position = point.transform.position,
			rotation = point.transform.rotation,
			radius = point.radius,
			spacing = num,
			limit = point.maxBots,
			candidates = list.ToArray(),
			nav = new Vector3[list.Count],
			status = new byte[list.Count]
		};
		slotGrids[key] = value;
		return value;
	}

	private static void PlanSlots(SlotGrid grid)
	{
		List<int> list = new List<int>();
		int i;
		for (i = 0; i < grid.nav.Length; i++)
		{
			if (grid.status[i] == 2 && !list.Any((int j) => (grid.nav[j] - grid.nav[i]).sqrMagnitude < 0.01f))
			{
				list.Add(i);
			}
		}
		list.Sort((int a, int b) => (grid.nav[a] - grid.position).sqrMagnitude.CompareTo((grid.nav[b] - grid.position).sqrMagnitude));
		List<int> best = new List<int>();
		float num = float.PositiveInfinity;
		float num2 = grid.spacing * grid.spacing * 0.98f;
		foreach (int item in list)
		{
			List<int> list2 = new List<int> { item };
			foreach (int item2 in list)
			{
				if (list2.Count >= grid.limit)
				{
					break;
				}
				bool flag = true;
				foreach (int item3 in list2)
				{
					if ((grid.nav[item2] - grid.nav[item3]).sqrMagnitude < num2)
					{
						flag = false;
						break;
					}
				}
				if (flag)
				{
					list2.Add(item2);
				}
			}
			float num3 = 0f;
			foreach (int item4 in list2)
			{
				num3 += (grid.nav[item4] - grid.position).sqrMagnitude;
			}
			if (list2.Count > best.Count || (list2.Count == best.Count && num3 < num))
			{
				best = list2;
				num = num3;
			}
		}
		grid.order = best.Concat(list.Where((int item) => !best.Contains(item))).ToArray();
	}

	private bool FindBudgetedSlot(CFNanoActor actor, CFCampPoint point, SearchState s, out Vector3 destination)
	{
		destination = default(Vector3);
		s.pending = false;
		NavMeshAgent agent = actor.Agent;
		if (!agent || !agent.isActiveAndEnabled || !agent.isOnNavMesh)
		{
			return false;
		}
		SlotGrid slotGrid = GridFor(point, agent);
		s.cursors.TryGetValue(point, out var value);
		NavMeshQueryFilter filter = new NavMeshQueryFilter
		{
			agentTypeID = agent.agentTypeID,
			areaMask = agent.areaMask
		};
		if (path == null)
		{
			path = new NavMeshPath();
		}
		while (slotGrid.validated < slotGrid.candidates.Length)
		{
			if (!TrySpendNavigationBudget())
			{
				s.pending = true;
				return false;
			}
			int num = slotGrid.validated++;
			NavMeshHit hit;
			bool flag = NavMesh.SamplePosition(slotGrid.candidates[num], out hit, 0.45f, filter) && Mathf.Abs(hit.position.y - slotGrid.position.y) <= 0.55f && Vector3.ProjectOnPlane(hit.position - slotGrid.position, Vector3.up).sqrMagnitude <= (point.radius + 0.02f) * (point.radius + 0.02f) && CFStairGeometry.StandingOrStepClear(hit.position, agent.radius, agent.height);
			slotGrid.status[num] = (byte)((!flag) ? 1u : 2u);
			if (flag)
			{
				slotGrid.nav[num] = hit.position;
			}
		}
		if (slotGrid.order == null)
		{
			PlanSlots(slotGrid);
		}
		while (value < slotGrid.order.Length)
		{
			Vector3 vector = slotGrid.nav[slotGrid.order[value]];
			bool flag2 = PlayerBlocks(actor, vector);
			if (!flag2)
			{
				foreach (Lease value2 in leases.Values)
				{
					if ((value2.destination - vector).sqrMagnitude < slotGrid.spacing * slotGrid.spacing * 0.98f)
					{
						flag2 = true;
						break;
					}
				}
			}
			if (!flag2)
			{
				if (!TrySpendNavigationBudget())
				{
					s.pending = true;
					s.cursors[point] = value;
					return false;
				}
				if (agent.CalculatePath(vector, path) && path.status == NavMeshPathStatus.PathComplete)
				{
					destination = vector;
					return true;
				}
			}
			value++;
			s.cursors[point] = value;
		}
		return false;
	}

	public bool Acquire(CFNanoActor actor, CFNanoActor threat, out Vector3 destination)
	{
		destination = default(Vector3);
		if (!actor || !actor.Bot || !actor.Alive || actor.Zombie || !actor.Agent || !actor.Agent.isActiveAndEnabled || !actor.Agent.isOnNavMesh)
		{
			return false;
		}
		Prune();
		SearchState searchState = SearchFor(actor, threat);
		if (!searchState.pending && Time.unscaledTime < searchState.retryAt)
		{
			return false;
		}
		leases.Remove(actor);
		if (Points.Count == 0)
		{
			searchState.pending = false;
			searchState.retryAt = Time.unscaledTime + 2f;
			return false;
		}
		Dictionary<CFCampPoint, int> counts = new Dictionary<CFCampPoint, int>();
		foreach (Lease value4 in leases.Values)
		{
			counts.TryGetValue(value4.point, out var value);
			counts[value4.point] = value + 1;
		}
		searchState.pending = false;
		int value3;
		foreach (CFCampPoint item in from p in Points
			where (bool)p && p.isActiveAndEnabled && p.available && !p.deleted
			orderby counts.TryGetValue(p, out value3) ? value3 : 0, (p.transform.position - actor.transform.position).sqrMagnitude
			select p)
		{
			if ((counts.TryGetValue(item, out var value2) ? value2 : 0) < item.maxBots && (!threat || !((item.transform.position - threat.transform.position).sqrMagnitude < 49f)))
			{
				if (FindBudgetedSlot(actor, item, searchState, out destination))
				{
					leases[actor] = new Lease
					{
						point = item,
						destination = destination,
						expires = Time.unscaledTime + 15f
					};
					searches.Remove(actor);
					return true;
				}
				if (searchState.pending)
				{
					return false;
				}
			}
		}
		searchState.pending = false;
		searchState.retryAt = Time.unscaledTime + 2f;
		return false;
	}

	private bool FindSlot(CFNanoActor actor, CFCampPoint point, out Vector3 destination)
	{
		SearchState s = SearchFor(actor);
		bool num = FindBudgetedSlot(actor, point, s, out destination);
		if (num)
		{
			searches.Remove(actor);
		}
		return num;
	}

	public static CFCampDirector For(CFBotMatch match)
	{
		CFCampDirector cFCampDirector = match.GetComponent<CFCampDirector>();
		if ((bool)cFCampDirector && (bool)cFCampDirector.match)
		{
			return cFCampDirector;
		}
		if (!cFCampDirector)
		{
			cFCampDirector = match.gameObject.AddComponent<CFCampDirector>();
		}
		cFCampDirector.match = match;
		cFCampDirector.anchor = CFCampStorage.Anchor(match.gameObject.scene);
		cFCampDirector.Reload();
		return cFCampDirector;
	}

	public int Count(CFCampPoint point)
	{
		Prune();
		return leases.Values.Count((Lease l) => l.point == point);
	}

	public bool Get(CFNanoActor actor, out CFCampPoint point, out Vector3 destination)
	{
		point = null;
		destination = default(Vector3);
		if (!actor || !leases.TryGetValue(actor, out var value))
		{
			return false;
		}
		if (!Valid(actor, value))
		{
			leases.Remove(actor);
			return false;
		}
		if ((bool)actor.Agent && actor.Agent.enabled && actor.Agent.isOnNavMesh && PlayerBlocks(actor, value.destination))
		{
			if (!FindSlot(actor, value.point, out var destination2))
			{
				if (!Pending(actor))
				{
					leases.Remove(actor);
				}
				return false;
			}
			value.destination = destination2;
		}
		value.expires = Time.unscaledTime + 15f;
		point = value.point;
		destination = value.destination;
		return true;
	}

	private bool PlayerBlocks(CFNanoActor actor, Vector3 spot)
	{
		if (playerFrame != Time.frameCount)
		{
			playerFrame = Time.frameCount;
			CFNanoActor cFNanoActor = (actor.Mode ? actor.Mode.PlayerActor : null);
			playerPresent = (bool)cFNanoActor && cFNanoActor.Alive;
			if (playerPresent)
			{
				CapsuleCollider component = cFNanoActor.GetComponent<CapsuleCollider>();
				playerFoot = cFNanoActor.transform.position;
				if ((bool)component)
				{
					playerFoot.y = component.bounds.min.y;
					playerRadius = Mathf.Max(component.bounds.extents.x, component.bounds.extents.z);
				}
				else
				{
					playerRadius = 0.4f;
				}
			}
		}
		if (playerPresent && Mathf.Abs(spot.y - playerFoot.y) < 1.2f)
		{
			return Vector3.ProjectOnPlane(spot - playerFoot, Vector3.up).sqrMagnitude < Mathf.Pow(playerRadius + actor.Agent.radius + 0.2f, 2f);
		}
		return false;
	}

	private bool Valid(CFNanoActor a, Lease l)
	{
		if ((bool)a && a.Alive && !a.Zombie && (bool)a.Mode && a.Mode.Match == match && (bool)l.point && l.point.isActiveAndEnabled && l.point.available && !l.point.deleted)
		{
			return Time.unscaledTime < l.expires;
		}
		return false;
	}

	private void Prune()
	{
		expired.Clear();
		foreach (KeyValuePair<CFNanoActor, Lease> lease in leases)
		{
			if (!Valid(lease.Key, lease.Value))
			{
				expired.Add(lease.Key);
			}
		}
		foreach (CFNanoActor item in expired)
		{
			leases.Remove(item);
		}
	}

	public void Release(CFNanoActor actor)
	{
		if ((object)actor != null)
		{
			leases.Remove(actor);
			if (!actor || !actor.Alive || actor.Zombie)
			{
				searches.Remove(actor);
			}
		}
	}

	public void Changed()
	{
		leases.Clear();
		searches.Clear();
		slotGrids.Clear();
		revision = -1;
		if (!match)
		{
			return;
		}
		foreach (CFBotAgent bot in match.Bots)
		{
			if ((bool)bot)
			{
				bot.GetComponent<CFNanoBrain>()?.RefreshNavigationDestinations();
			}
		}
	}

	public bool HasNavMesh(CFCampPoint p)
	{
		NavMeshAgent component = match.grPrefab.GetComponent<NavMeshAgent>();
		if (NavMesh.SamplePosition(p.transform.position, out var hit, 0.6f, new NavMeshQueryFilter
		{
			agentTypeID = component.agentTypeID,
			areaMask = -1
		}))
		{
			return Mathf.Abs(hit.position.y - p.transform.position.y) < 0.55f;
		}
		return false;
	}

	public void Reload()
	{
		try
		{
			foreach (CFCampPoint item in spawned)
			{
				if ((bool)item)
				{
					item.deleted = true;
					item.gameObject.SetActive(value: false);
					UnityEngine.Object.Destroy(item.gameObject);
				}
			}
			spawned.Clear();
			foreach (CFCampPoint item2 in from p in CFCampStorage.Points(base.gameObject.scene)
				where !p.profileSpawned
				select p)
			{
				if (!sceneDefaults.ContainsKey(item2))
				{
					item2.EnsureId();
					sceneDefaults[item2] = CFCampStorage.Capture(item2, anchor);
				}
			}
			foreach (KeyValuePair<CFCampPoint, CFCampRecord> sceneDefault in sceneDefaults)
			{
				if ((bool)sceneDefault.Key)
				{
					CFCampStorage.Apply(sceneDefault.Key, sceneDefault.Value, anchor);
				}
			}
			profile = CFCampStorage.Load(base.gameObject.scene.path);
			foreach (CFCampRecord r in profile.points)
			{
				if (string.IsNullOrEmpty(r.id))
				{
					continue;
				}
				CFCampPoint cFCampPoint = sceneDefaults.Keys.FirstOrDefault((CFCampPoint p) => (bool)p && p.id == r.id);
				if (!cFCampPoint)
				{
					if (r.deleted)
					{
						continue;
					}
					cFCampPoint = Create(r.label);
					cFCampPoint.profileSpawned = true;
					spawned.Add(cFCampPoint);
				}
				CFCampStorage.Apply(cFCampPoint, r, anchor);
			}
			LastError = "";
			Changed();
		}
		catch (Exception ex)
		{
			LastError = ex.Message;
			Debug.LogWarning("CF Camp: " + ex.Message);
		}
	}

	public CFCampPoint Create(string label)
	{
		GameObject obj = new GameObject(label);
		obj.transform.SetParent(anchor ? anchor : base.transform, worldPositionStays: false);
		CFCampPoint cFCampPoint = obj.AddComponent<CFCampPoint>();
		cFCampPoint.label = label;
		cFCampPoint.profileSpawned = true;
		return cFCampPoint;
	}

	public CFCampPoint Add(Vector3 world, Vector3 forward)
	{
		CFCampPoint cFCampPoint = Create("Camp " + (Points.Count + 1));
		cFCampPoint.transform.SetPositionAndRotation(world, (forward.sqrMagnitude > 0.001f) ? Quaternion.LookRotation(forward) : Quaternion.identity);
		spawned.Add(cFCampPoint);
		Changed();
		return cFCampPoint;
	}

	public void Delete(CFCampPoint p)
	{
		if ((bool)p)
		{
			if (profile == null)
			{
				profile = new CFCampProfile
				{
					scene = base.gameObject.scene.path
				};
			}
			profile.points.RemoveAll((CFCampRecord r) => r.id == p.id);
			profile.points.Add(new CFCampRecord
			{
				id = p.id,
				label = p.label,
				deleted = true
			});
			p.deleted = true;
			p.available = false;
			p.gameObject.SetActive(value: false);
			spawned.Remove(p);
			UnityEngine.Object.Destroy(p.gameObject);
			Changed();
		}
	}

	public void Save()
	{
		if (profile == null)
		{
			profile = new CFCampProfile
			{
				scene = base.gameObject.scene.path
			};
		}
		List<CFCampRecord> list = (from p in Points
			where (bool)p && !p.deleted
			select CFCampStorage.Capture(p, anchor)).ToList();
		HashSet<string> ids = new HashSet<string>(list.Select((CFCampRecord p) => p.id));
		list.AddRange(profile.points.Where((CFCampRecord p) => p.deleted && !ids.Contains(p.id)));
		profile.points = list;
		CFCampStorage.Write(profile);
	}
}
