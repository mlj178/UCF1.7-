using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.UI;
using cowsins;

namespace CFBots;

[DefaultExecutionOrder(1550)]
public class CFNavigationWorkshop : MonoBehaviour
{
	[Serializable]
	public class EdgeScanResult
	{
		public int boundaryEdges;

		public int samples;

		public int candidates;

		public int added;

		public int upward;

		public int downward;

		public int across;

		public int rejectedWalking;

		public int rejectedGeometry;

		public int rejectedRange;

		public int rejectedDuplicate;

		public int rejectedUnreachable;

		public bool cancelled;

		public float seconds;
	}

	private struct Edge
	{
		public Vector3 a;

		public Vector3 b;

		public Vector3 inside;

		public int count;
	}

	private struct EdgeSample
	{
		public Vector3 point;

		public Vector3 outward;
	}

	[Serializable]
	public class WalkRoute
	{
		public string id;

		public Vector3[] points = Array.Empty<Vector3>();

		public float height = 2f;
	}

	private struct FloorJoin
	{
		public Vector3 original;

		public Vector3 recorded;

		public float height;
	}

	[Serializable]
	public class Jump
	{
		public string id;

		public Vector3 start;

		public Vector3 end;

		public Vector3[] points;

		public float duration = 0.65f;

		public float clearanceHeight;

		public bool generated;

		public bool twoWay;

		public bool walking;

		public bool enabled = true;
	}

	[Serializable]
	public class Profile
	{
		public int version = 1;

		public int agentType;

		public string scene;

		public string surface;

		public bool bakeOnLoad;

		public List<Jump> jumps = new List<Jump>();

		public List<Vector3> floorAnchors = new List<Vector3>();

		public float floorHeight = 2f;

		public List<WalkRoute> walkRoutes = new List<WalkRoute>();

		public List<string> packagedJumpIds = new List<string>();

		public List<string> removedPackagedJumpIds = new List<string>();

		public List<string> packagedWalkIds = new List<string>();

		public List<string> removedPackagedWalkIds = new List<string>();
	}

	private class AgentState
	{
		public NavMeshAgent agent;

		public bool enabled;

		public Vector3 position;
	}

	private bool cancelScan;

	private bool committingScan;

	private Vector3[] originalPatrolPoints;

	private const float ScanSpacing = 1.25f;

	private const float MaxScanGap = 4f;

	private const float MaxScanRise = 2.5f;

	private const float MaxScanDrop = 3f;

	private const float MaxApexRise = 2.8f;

	private CFCampDirector camps;

	private GameObject campPanel;

	private GameObject campVisuals;

	private Text campInfo;

	private Text campStatus;

	private string selectedCampId;

	private bool showCamps = true;

	private readonly List<Action> campLabels = new List<Action>();

	private NavMeshData learnedFloorData;

	private NavMeshDataInstance learnedFloorHandle;

	private readonly List<Vector3> physicalFloorSamples = new List<Vector3>();

	private GameObject panel;

	private Canvas canvas;

	private Text stateLabel;

	private Text selectionLabel;

	private Text footer;

	private Text banner;

	private CanvasGroup legacyMenu;

	private float legacyAlpha;

	private bool legacyInteractable;

	private bool legacyRaycasts;

	private GameObject meshView;

	private GameObject visualRoot;

	private Material visualMaterial;

	private readonly List<Action> labels = new List<Action>();

	private float nextUI;

	private readonly List<Vector3> walkSegment = new List<Vector3>();

	private readonly List<WalkRoute> pendingWalks = new List<WalkRoute>();

	private readonly List<Jump> walkConnections = new List<Jump>();

	private readonly List<Bounds> walkBounds = new List<Bounds>();

	private readonly List<FloorJoin> walkFloorJoins = new List<FloorJoin>();

	private bool walkBreak;

	private bool finishWalkingRequested;

	private bool walkingAirborne;

	private float walkHeight = 2f;

	private float nextWalkStatus;

	private readonly Dictionary<NavMeshLink, Jump> linkOwners = new Dictionary<NavMeshLink, Jump>();

	private readonly HashSet<Jump> registeredJumps = new HashSet<Jump>();

	private readonly List<NavMeshLink> links = new List<NavMeshLink>();

	private readonly List<Vector3> raw = new List<Vector3>();

	private readonly List<float> rawTimes = new List<float>();

	private PlayerStats player;

	private PlayerMovement movement;

	private PlayerMovementEvents events;

	private Vector3 lastFloor;

	private Vector3 manualA;

	private bool hasManualA;

	private bool capturing;

	private bool landPending;

	private bool oldFreeze;

	private bool oldShooting;

	private float captureStart;

	private float lastSample;

	private float oldInvulnerability;

	private float captureHeight = 2f;

	private CFNanoActor protectedActor;

	private bool ready;

	private GameObject linkRoot;

	private NavMeshData runtimeData;

	private CFBotLinkTraversal testing;

	public bool Scanning { get; private set; }

	public EdgeScanResult LastScan { get; private set; }

	public bool SupportsAutoScan => Key == "CF_KhuVuc13_TDM";

	private CFCampPoint CampSelected => camps?.Points.FirstOrDefault((CFCampPoint p) => (bool)p && p.id == selectedCampId);

	public bool Walking { get; private set; }

	public int WalkSamples => pendingWalks.Sum((WalkRoute r) => r.points.Length) + walkSegment.Count;

	public int RejectedWalkSamples { get; private set; }

	public CFBotMatch Match { get; private set; }

	public NavMeshSurface Surface { get; private set; }

	public NavMeshData OriginalData { get; private set; }

	public Profile Data { get; private set; } = new Profile();

	public bool Editing { get; private set; }

	public bool Recording { get; private set; }

	public bool Busy { get; private set; }

	public bool MenuOpen
	{
		get
		{
			if ((bool)panel)
			{
				return panel.activeSelf;
			}
			return false;
		}
	}

	public bool ShowMesh { get; private set; }

	public bool ShowLinks { get; private set; } = true;

	public string Status { get; private set; } = "F9: chỉnh navigation • F10: ghi cú nhảy • F11: hiện NavMesh";

	public int SelectedIndex { get; private set; } = -1;

	public Jump Selected
	{
		get
		{
			if (SelectedIndex < 0 || SelectedIndex >= Data.jumps.Count)
			{
				return null;
			}
			return Data.jumps[SelectedIndex];
		}
	}

	public int LiveLinks => links.Count((NavMeshLink l) => (bool)l && l.isActiveAndEnabled);

	public int CapturedJumps { get; private set; }

	public string Key => Path.GetFileNameWithoutExtension(base.gameObject.scene.path);

	public string ProfilePath
	{
		get
		{
			if (!Application.isEditor)
			{
				return Path.Combine(Application.persistentDataPath, "NavigationProfiles", Key + ".json");
			}
			return Path.Combine(Application.dataPath, "CFGame/Resources/NavigationProfiles", Key + ".json");
		}
	}

	public NavMeshQueryFilter Filter => new NavMeshQueryFilter
	{
		agentTypeID = Surface.agentTypeID,
		areaMask = -1
	};

	public bool BotTestActive
	{
		get
		{
			if ((bool)testing)
			{
				return testing.Testing;
			}
			return false;
		}
	}

	public string LastBotTest { get; private set; } = "Chưa thử bot";

	public static event Action<CFNavigationWorkshop> EditorSaveRequested;

	public void AutoScanEdges()
	{
		if (!Busy)
		{
			if (Walking)
			{
				Tell("Dừng ghi bằng F12 trước khi quét mép.");
				return;
			}
			if (!SupportsAutoScan)
			{
				Tell("Quét mép tự động hiện dành cho Khu Vực 13 Workshop.");
				return;
			}
			BeginEditing();
			SetRecording(value: false);
			StopBotTest();
			StartCoroutine(ScanEdgesRoutine());
		}
	}

	public void CancelEdgeScan()
	{
		if (Scanning && !committingScan)
		{
			cancelScan = true;
		}
	}

	public void ClearGeneratedLinks()
	{
		if (!Busy)
		{
			StopBotTest();
			int num = Data.jumps.RemoveAll((Jump j) => j.generated);
			SelectedIndex = ((Data.jumps.Count <= 0) ? (-1) : 0);
			RefreshLinks();
			SaveProfile();
			Tell("Đã xóa " + num + " link tự sinh; giữ nguyên link tạo tay / ghi nhảy.");
		}
	}

	private static string VertexKey(Vector3 p)
	{
		return Mathf.RoundToInt(p.x * 1000f) + "," + Mathf.RoundToInt(p.y * 1000f) + "," + Mathf.RoundToInt(p.z * 1000f);
	}

	private Bounds ScanBounds()
	{
		Vector3[] array = (originalPatrolPoints ?? Match.patrolPoints).Concat(Match.grSpawns).Concat(Match.blSpawns).ToArray();
		Bounds result = new Bounds((array.Length != 0) ? array[0] : player.transform.position, Vector3.zero);
		Vector3[] array2 = array;
		foreach (Vector3 point in array2)
		{
			result.Encapsulate(point);
		}
		result.Expand(new Vector3(10f, 26f, 10f));
		return result;
	}

	private void UpdateAutomaticDestinations()
	{
		if (!Match)
		{
			return;
		}
		if (originalPatrolPoints == null)
		{
			originalPatrolPoints = Match.patrolPoints.ToArray();
		}
		List<Vector3> list = originalPatrolPoints.ToList();
		HashSet<string> hashSet = new HashSet<string>(from l in links
			where l
			select l.name);
		foreach (Jump item in Data.jumps.Where((Jump j) => j.enabled))
		{
			if (!hashSet.Contains("Recorded jump " + item.id))
			{
				continue;
			}
			Vector3[] array = new Vector3[2]
			{
				World(item.start),
				World(item.end)
			};
			foreach (Vector3 point in array)
			{
				if (!list.Any((Vector3 a) => Vector3.Distance(a, point) < 2f))
				{
					list.Add(point);
				}
			}
		}
		foreach (WalkRoute walkRoute in Data.walkRoutes)
		{
			if (walkRoute.points == null || walkRoute.points.Length <= 1)
			{
				continue;
			}
			Vector3[] array = new Vector3[2]
			{
				World(walkRoute.points[0]),
				World(walkRoute.points[walkRoute.points.Length - 1])
			};
			foreach (Vector3 p in array)
			{
				if (Snap(p, out var point2) && !list.Any((Vector3 n) => Vector3.Distance(n, point2) < 2f))
				{
					list.Add(point2);
				}
			}
		}
		Match.patrolPoints = list.ToArray();
		foreach (CFBotAgent item2 in Match.Bots.Where((CFBotAgent b) => b))
		{
			item2.patrolPoints = Match.patrolPoints;
			CFNanoBrain component = item2.GetComponent<CFNanoBrain>();
			if ((bool)component)
			{
				component.RefreshNavigationDestinations();
			}
		}
	}

	private bool SourceFloor(Vector3 point)
	{
		if (Physics.Raycast(point + Vector3.up * 0.4f, Vector3.down, out var hitInfo, 1f, CFNanoBrain.WorldMask, QueryTriggerInteraction.Ignore) && hitInfo.normal.y > 0.7f && Mathf.Abs(hitInfo.point.y - point.y) < 0.4f)
		{
			return hitInfo.collider.transform.IsChildOf(Surface.transform);
		}
		return false;
	}

	private bool TryAutomaticArc(Vector3 a, Vector3 b, float radius, float height, out Vector3[] points, out float duration)
	{
		points = null;
		duration = 0f;
		float num = b.y - a.y;
		float magnitude = Vector3.ProjectOnPlane(b - a, Vector3.up).magnitude;
		if (num > 2.5f || num < -3f || magnitude > 4f || magnitude < 0.65f)
		{
			return false;
		}
		float num2 = Mathf.Max(5f, Mathf.Abs(Physics.gravity.y) + 30.19f);
		float num3 = Mathf.Min(5.5f, Match.grPrefab.runSpeed);
		float[] array = new float[7] { 0.2f, 0.35f, 0.5f, 0.8f, 1.1f, 1.4f, 1.8f };
		foreach (float num4 in array)
		{
			float num5 = Mathf.Max(a.y, b.y) + num4;
			if (num5 - a.y > 2.8f)
			{
				continue;
			}
			float num6 = Mathf.Sqrt(2f * num2 * (num5 - a.y));
			float num7 = num6 / num2 + Mathf.Sqrt(2f * (num5 - b.y) / num2);
			if (num7 < 0.25f || num7 > 2.1f || magnitude / num7 > num3)
			{
				continue;
			}
			float[] array2 = ((!(num > 0.3f)) ? new float[1] { 1f } : new float[3] { 1f, 1.6f, 2f });
			foreach (float num8 in array2)
			{
				if (!(num8 * magnitude / num7 > num3))
				{
					Vector3[] array3 = new Vector3[41];
					for (int k = 0; k < array3.Length; k++)
					{
						float num9 = (float)k / (float)(array3.Length - 1);
						float num10 = num9 * num7;
						array3[k] = Vector3.Lerp(a, b, Mathf.Pow(num9, num8));
						array3[k].y = a.y + num6 * num10 - 0.5f * num2 * num10 * num10;
					}
					array3[0] = a;
					array3[^1] = b;
					if (ValidatePath(array3, radius, height, out var _))
					{
						points = array3;
						duration = num7;
						return true;
					}
				}
			}
		}
		return false;
	}

	private bool NearbyAuthored(Vector3 a, Vector3 b, IEnumerable<Jump> entries)
	{
		return entries.Any((Jump j) => (Vector3.Distance(World(j.start), a) < 1.45f && Vector3.Distance(World(j.end), b) < 1.45f) || (Vector3.Distance(World(j.start), b) < 1.45f && Vector3.Distance(World(j.end), a) < 1.45f));
	}

	private IEnumerator ScanEdgesRoutine()
	{
		CFNavigationWorkshop cFNavigationWorkshop = this;
		CFNavigationWorkshop cFNavigationWorkshop2 = this;
		bool scanning = true;
		cFNavigationWorkshop2.Busy = true;
		cFNavigationWorkshop.Scanning = scanning;
		CFNavigationWorkshop cFNavigationWorkshop3 = this;
		CFNavigationWorkshop cFNavigationWorkshop4 = this;
		scanning = false;
		cFNavigationWorkshop4.committingScan = false;
		cFNavigationWorkshop3.cancelScan = scanning;
		Stopwatch watch = Stopwatch.StartNew();
		EdgeScanResult result = (LastScan = new EdgeScanResult());
		List<Jump> retained = Data.jumps.Where((Jump j) => !j.generated || !j.enabled).ToList();
		List<Jump> staged = new List<Jump>();
		try
		{
			Tell("Đang đọc các mép NavMesh trong vùng chơi Khu 13…");
			NavMeshTriangulation nav = NavMesh.CalculateTriangulation();
			Bounds scope = ScanBounds();
			Dictionary<string, Edge> edges = new Dictionary<string, Edge>();
			for (int i = 0; i < nav.indices.Length; i += 3)
			{
				Vector3[] array = new Vector3[3]
				{
					nav.vertices[nav.indices[i]],
					nav.vertices[nav.indices[i + 1]],
					nav.vertices[nav.indices[i + 2]]
				};
				Vector3 vector = (array[0] + array[1] + array[2]) / 3f;
				if (!scope.Contains(vector))
				{
					continue;
				}
				for (int num = 0; num < 3; num++)
				{
					Vector3 vector2 = array[num];
					Vector3 vector3 = array[(num + 1) % 3];
					string text = VertexKey(vector2);
					string text2 = VertexKey(vector3);
					string key = ((string.CompareOrdinal(text, text2) < 0) ? (text + "/" + text2) : (text2 + "/" + text));
					if (edges.TryGetValue(key, out var value))
					{
						value.count++;
						edges[key] = value;
						continue;
					}
					edges[key] = new Edge
					{
						a = vector2,
						b = vector3,
						inside = vector,
						count = 1
					};
				}
				if (i % 6000 == 0)
				{
					yield return null;
					if (cancelScan)
					{
						yield break;
					}
				}
			}
			List<EdgeSample> samples = new List<EdgeSample>();
			foreach (Edge item2 in edges.Values.Where((Edge e) => e.count == 1))
			{
				result.boundaryEdges++;
				Vector3 vector4 = Vector3.ProjectOnPlane(item2.b - item2.a, Vector3.up);
				if (vector4.magnitude < 0.15f)
				{
					continue;
				}
				Vector3 vector5 = Vector3.ProjectOnPlane(item2.inside - (item2.a + item2.b) * 0.5f, Vector3.up);
				vector5 -= vector4.normalized * Vector3.Dot(vector5, vector4.normalized);
				if (vector5.sqrMagnitude < 1E-05f)
				{
					continue;
				}
				vector5.Normalize();
				int num2 = Mathf.Clamp(Mathf.CeilToInt(vector4.magnitude / 1.25f), 1, 120);
				for (int num3 = 0; num3 < num2; num3++)
				{
					Vector3 p = Vector3.Lerp(item2.a, item2.b, ((float)num3 + 0.5f) / (float)num2) + vector5 * 0.22f;
					if (Snap(p, out var point) && scope.Contains(point) && SourceFloor(point) && !samples.Any((EdgeSample s) => Vector3.Distance(s.point, point) < 0.55f))
					{
						samples.Add(new EdgeSample
						{
							point = point,
							outward = -vector5
						});
					}
				}
				if (result.boundaryEdges % 40 == 0)
				{
					yield return null;
					if (cancelScan)
					{
						yield break;
					}
				}
			}
			result.samples = samples.Count;
			Dictionary<Vector2Int, List<int>> buckets = new Dictionary<Vector2Int, List<int>>();
			for (int num4 = 0; num4 < samples.Count; num4++)
			{
				Vector2Int key2 = Cell(samples[num4].point);
				if (!buckets.TryGetValue(key2, out var value2))
				{
					value2 = (buckets[key2] = new List<int>());
				}
				value2.Add(num4);
			}
			NavMeshAgent agent = Match.grPrefab.GetComponent<NavMeshAgent>();
			NavMeshQueryFilter walkFilter = Filter;
			int areaFromName = NavMesh.GetAreaFromName("Jump");
			if (areaFromName >= 0)
			{
				walkFilter.areaMask &= ~(1 << areaFromName);
			}
			NavMeshPath walkingRoute = new NavMeshPath();
			for (int i2 = 0; i2 < samples.Count; i2++)
			{
				if (cancelScan)
				{
					yield break;
				}
				EdgeSample source = samples[i2];
				Vector2Int vector2Int = Cell(source.point);
				List<int> list2 = new List<int>();
				for (int num5 = -1; num5 <= 1; num5++)
				{
					for (int num6 = -1; num6 <= 1; num6++)
					{
						if (buckets.TryGetValue(vector2Int + new Vector2Int(num5, num6), out var value3))
						{
							list2.AddRange(value3);
						}
					}
				}
				foreach (int item3 in from j in list2
					where j != i2
					orderby Vector3.Distance(source.point, samples[j].point)
					select j)
				{
					EdgeSample edgeSample = samples[item3];
					Vector3 vector6 = Vector3.ProjectOnPlane(edgeSample.point - source.point, Vector3.up);
					float num7 = edgeSample.point.y - source.point.y;
					if (vector6.magnitude < 0.65f || vector6.magnitude > 4f || num7 > 2.5f || num7 < -3f || Vector3.Dot(vector6.normalized, source.outward) < 0.3f || Vector3.Dot(-vector6.normalized, edgeSample.outward) < 0.15f)
					{
						continue;
					}
					result.candidates++;
					if (NearbyAuthored(source.point, edgeSample.point, retained) || NearbyAuthored(source.point, edgeSample.point, staged))
					{
						result.rejectedDuplicate++;
						continue;
					}
					if (!NavMesh.Raycast(source.point, edgeSample.point, out var _, Filter))
					{
						result.rejectedWalking++;
						continue;
					}
					if (NavMesh.CalculatePath(source.point, edgeSample.point, walkFilter, walkingRoute) && walkingRoute.status == NavMeshPathStatus.PathComplete)
					{
						Vector3[] corners = walkingRoute.corners;
						float num8 = 0f;
						for (int num9 = 1; num9 < corners.Length; num9++)
						{
							num8 += Vector3.Distance(corners[num9 - 1], corners[num9]);
						}
						if (num8 <= Vector3.Distance(source.point, edgeSample.point) * 1.6f + 0.35f)
						{
							result.rejectedWalking++;
							continue;
						}
					}
					if (!TryAutomaticArc(source.point, edgeSample.point, agent.radius, agent.height, out var points, out var duration))
					{
						result.rejectedGeometry++;
						continue;
					}
					string reason;
					Jump item = new Jump
					{
						id = "auto-" + Guid.NewGuid().ToString("N"),
						generated = true,
						start = Local(source.point),
						end = Local(edgeSample.point),
						points = points.Select(Local).ToArray(),
						duration = duration,
						twoWay = (Mathf.Abs(num7) <= 2.5f && points.Max((Vector3 vector7) => vector7.y) - Mathf.Min(source.point.y, edgeSample.point.y) <= 2.8f && ValidatePath(points.Reverse().ToArray(), agent.radius, agent.height, out reason))
					};
					staged.Add(item);
					if (num7 > 0.3f)
					{
						result.upward++;
					}
					else if (num7 < -0.3f)
					{
						result.downward++;
					}
					else
					{
						result.across++;
					}
				}
				if (i2 % 8 == 0)
				{
					Tell("Quét mép " + (i2 + 1) + "/" + samples.Count + " · " + staged.Count + " link hợp lệ…");
					yield return null;
				}
			}
			committingScan = true;
			Data.jumps = retained.Concat(staged).ToList();
			SelectedIndex = Data.jumps.FindIndex((Jump j) => j.generated && j.enabled);
			RefreshLinks();
			yield return null;
			NavMeshPath route = new NavMeshPath();
			HashSet<Jump> unreachable = new HashSet<Jump>();
			Vector3 seed = Match.grSpawns[0];
			for (int i = 0; i < staged.Count; i++)
			{
				if (!NavMesh.CalculatePath(seed, World(staged[i].start), Filter, route) || route.status != NavMeshPathStatus.PathComplete)
				{
					unreachable.Add(staged[i]);
				}
				if (i % 32 == 0)
				{
					yield return null;
				}
			}
			result.rejectedUnreachable = unreachable.Count;
			staged.RemoveAll((Jump j) => unreachable.Contains(j));
			Data.jumps = retained.Concat(staged).ToList();
			result.added = staged.Count;
			result.upward = staged.Count((Jump j) => World(j.end).y - World(j.start).y > 0.3f);
			result.downward = staged.Count((Jump j) => World(j.end).y - World(j.start).y < -0.3f);
			result.across = result.added - result.upward - result.downward;
			SelectedIndex = Data.jumps.FindIndex((Jump j) => j.generated && j.enabled);
			RefreshLinks();
			SaveProfile();
			Tell("Đã sinh và lưu " + result.added + " link Khu 13 · lên " + result.upward + " / xuống " + result.downward + " / qua khe " + result.across + ". Chọn link rồi gọi bot thử.");
		}
		finally
		{
			CFNavigationWorkshop cFNavigationWorkshop5 = this;
			result.cancelled = cFNavigationWorkshop5.cancelScan;
			result.seconds = (float)watch.Elapsed.TotalSeconds;
			bool scanning2 = (cFNavigationWorkshop5.Busy = (cFNavigationWorkshop5.committingScan = false));
			cFNavigationWorkshop5.Scanning = scanning2;
			if (cFNavigationWorkshop5.cancelScan)
			{
				cFNavigationWorkshop5.Tell("Đã hủy quét; giữ nguyên profile trước khi quét.");
			}
			cFNavigationWorkshop5.RefreshUI(force: true);
		}
		static Vector2Int Cell(Vector3 vector7)
		{
			return new Vector2Int(Mathf.FloorToInt(vector7.x / 4f), Mathf.FloorToInt(vector7.z / 4f));
		}
	}

	public CFCampPoint AddCampAtPlayer()
	{
		if (Busy || !Snap(Foot(), out var nav))
		{
			Tell("Camp cần mặt sàn có NavMesh; tạo NavMesh / link trước.");
			return null;
		}
		Vector3 forward = player.GetComponent<WeaponController>().MainCamera.transform.forward;
		forward = Vector3.ProjectOnPlane(forward, Vector3.up).normalized;
		CFCampPoint cFCampPoint = camps.Add(nav, forward);
		selectedCampId = cFCampPoint.id;
		SaveCamps();
		return cFCampPoint;
	}

	public void SaveCamps()
	{
		try
		{
			camps.Save();
			Tell("Đã lưu camp theo map; tính cả chỗ đã có bot đang đi tới.");
			RefreshCampVisuals();
			RefreshCampUI();
		}
		catch (Exception ex)
		{
			Tell("Lưu camp thất bại: " + ex.Message);
		}
	}

	public void OpenCampPanel()
	{
		if (!Busy)
		{
			if (!camps)
			{
				camps = CFCampDirector.For(Match);
			}
			campPanel.SetActive(value: true);
			RefreshCampUI();
			RefreshCampVisuals();
		}
	}

	private void ChangeCamp(Action<CFCampPoint> apply)
	{
		CFCampPoint campSelected = CampSelected;
		if ((bool)campSelected && !Busy)
		{
			apply(campSelected);
			camps.Changed();
			SaveCamps();
		}
	}

	private void SelectCamp(int delta)
	{
		IReadOnlyList<CFCampPoint> points = camps.Points;
		if (points.Count == 0)
		{
			selectedCampId = null;
			return;
		}
		int num = points.ToList().FindIndex((CFCampPoint p) => p.id == selectedCampId);
		selectedCampId = points[(num + delta + points.Count) % points.Count].id;
		RefreshCampVisuals();
		RefreshCampUI();
	}

	private void BuildCampUI()
	{
		camps = CFCampDirector.For(Match);
		campPanel = CFGameUI.Image("Camp points panel", panel.transform, Vector2.zero, new Vector2(840f, 690f), new Color(0.025f, 0.045f, 0.055f, 1f)).gameObject;
		CFGameUI.Text("Camp title", campPanel.transform, "ĐIỂM CAMP · HUMAN ZOMBIE MODE", new Vector2(-30f, 290f), new Vector2(690f, 40f), 23);
		CFGameUI.Button("Back to navigation", campPanel.transform, "← NAVIGATION", new Vector2(325f, 290f), new Vector2(165f, 36f), delegate
		{
			campPanel.SetActive(value: false);
		});
		CFGameUI.Text("Camp guide", campPanel.transform, "Bot ưu tiên điểm ít người giữ chỗ nhất. Giới hạn tính cả bot đang đi tới.\nCamp cần NavMesh và đường tới hợp lệ; link nhảy không phải điểm camp.", new Vector2(0f, 233f), new Vector2(775f, 55f), 15);
		campInfo = CFGameUI.Text("Selected camp", campPanel.transform, "", new Vector2(0f, 166f), new Vector2(775f, 64f), 16);
		B("Previous camp", () => "◀ Camp trước", 0, 105f, delegate
		{
			SelectCamp(-1);
		});
		B("Next camp", () => "Camp sau ▶", 1, 105f, delegate
		{
			SelectCamp(1);
		});
		B("Add camp at feet", () => "THÊM TẠI CHÂN", 2, 105f, delegate
		{
			AddCampAtPlayer();
		});
		B("Delete camp", () => "Xóa camp", 3, 105f, delegate
		{
			CFCampPoint campSelected = CampSelected;
			if ((bool)campSelected)
			{
				camps.Delete(campSelected);
				selectedCampId = null;
				SaveCamps();
			}
		});
		B("Decrease camp radius", () => "Bán kính −0,25", 0, 50f, delegate
		{
			ChangeCamp(delegate(CFCampPoint p)
			{
				p.radius = Mathf.Max(0.25f, p.radius - 0.25f);
			});
		});
		B("Increase camp radius", () => "Bán kính +0,25", 1, 50f, delegate
		{
			ChangeCamp(delegate(CFCampPoint p)
			{
				p.radius += 0.25f;
			});
		});
		B("Decrease camp capacity", () => "Số bot tối đa −1", 2, 50f, delegate
		{
			ChangeCamp(delegate(CFCampPoint p)
			{
				p.maxBots = Mathf.Max(1, p.maxBots - 1);
			});
		});
		B("Increase camp capacity", () => "Số bot tối đa +1", 3, 50f, delegate
		{
			ChangeCamp(delegate(CFCampPoint p)
			{
				p.maxBots = Mathf.Min(64, p.maxBots + 1);
			});
		});
		B("Rotate camp left", () => "Hướng nhìn −15°", 0, -5f, delegate
		{
			ChangeCamp(delegate(CFCampPoint p)
			{
				p.transform.Rotate(Vector3.up, -15f, Space.World);
			});
		});
		B("Rotate camp right", () => "Hướng nhìn +15°", 1, -5f, delegate
		{
			ChangeCamp(delegate(CFCampPoint p)
			{
				p.transform.Rotate(Vector3.up, 15f, Space.World);
			});
		});
		B("Toggle camp", () => (!CampSelected || !CampSelected.available) ? "Camp: TẮT" : "Camp: BẬT", 2, -5f, delegate
		{
			ChangeCamp(delegate(CFCampPoint p)
			{
				p.available = !p.available;
			});
		});
		B("Move camp to feet", () => "Đổi chỗ tại chân", 3, -5f, delegate
		{
			ChangeCamp(delegate(CFCampPoint p)
			{
				if (Snap(Foot(), out var nav))
				{
					p.transform.position = nav;
				}
			});
		});
		B("Camp face current view", () => "Hướng đang nhìn", 0, -60f, delegate
		{
			ChangeCamp(delegate(CFCampPoint p)
			{
				Vector3 forward = Vector3.ProjectOnPlane(player.GetComponent<WeaponController>().MainCamera.transform.forward, Vector3.up);
				if (forward.sqrMagnitude > 0.01f)
				{
					p.transform.rotation = Quaternion.LookRotation(forward);
				}
			});
		});
		B("Check camp navigation", () => "Kiểm tra NavMesh", 1, -60f, delegate
		{
			Tell(((bool)CampSelected && camps.HasNavMesh(CampSelected)) ? "Điểm camp nằm trên NavMesh; bot còn cần đường đi thông và đủ chỗ đứng." : "Không có NavMesh sát điểm camp đang chọn.");
		});
		B("Redistribute campers", () => "Phân bố lại bot", 2, -60f, delegate
		{
			camps.Changed();
			Tell("Đã bỏ giữ chỗ cũ; bot sẽ chia lại theo điểm còn chỗ.");
		});
		B("Show camp markers", () => (!showCamps) ? "Điểm: ẨN" : "Điểm: HIỆN", 3, -60f, delegate
		{
			showCamps = !showCamps;
			RefreshCampVisuals();
		});
		B("Save camp profile", () => "Lưu camp theo map", 0, -120f, SaveCamps);
		B("Reload camp profile", () => "Nạp lại camp", 1, -120f, delegate
		{
			camps.Reload();
			Tell(string.IsNullOrEmpty(camps.LastError) ? "Đã nạp camp theo map." : camps.LastError);
			RefreshCampVisuals();
		});
		B("Finish and test camps", () => "CHƠI THỬ CAMP", 2, -120f, EndEditing);
		campStatus = CFGameUI.Text("Camp status", campPanel.transform, "", new Vector2(0f, -195f), new Vector2(775f, 85f), 15);
		CFGameUI.Text("Camp persistence", campPanel.transform, "Trong Scene: GameObject → CrossFire → Camp Point; kéo / xoay rồi lưu Scene.\nTrong game: lưu theo map. Editor sẽ đồng bộ điểm sau khi Stop Play.\nTDM giữ nguyên AI hiện tại; camp này dành cho human trong Zombie mode.", new Vector2(0f, -266f), new Vector2(780f, 64f), 14);
		CFGameUI.Button("Camp editing done", campPanel.transform, "KẾT THÚC CHỈNH · TRỞ LẠI GAMEPLAY", new Vector2(0f, -320f), new Vector2(550f, 40f), EndEditing);
		campPanel.SetActive(value: false);
		void B(string name, Func<string> text, int col, float y, Action action)
		{
			Button b = CFGameUI.Button(name, campPanel.transform, "", new Vector2(-282 + col * 188, y), new Vector2(178f, 39f), delegate
			{
				action();
				RefreshCampUI();
			});
			campLabels.Add(delegate
			{
				b.GetComponentInChildren<Text>().text = text();
				b.interactable = !Busy;
			});
		}
	}

	private void RefreshCampUI()
	{
		if (!campPanel || !camps)
		{
			return;
		}
		foreach (Action campLabel in campLabels)
		{
			campLabel();
		}
		if (campPanel.activeInHierarchy)
		{
			IReadOnlyList<CFCampPoint> points = camps.Points;
			CFCampPoint cFCampPoint = CampSelected;
			if (!cFCampPoint && points.Count > 0)
			{
				selectedCampId = points[0].id;
				cFCampPoint = points[0];
			}
			campInfo.text = (cFCampPoint ? (cFCampPoint.label + " · " + (points.ToList().IndexOf(cFCampPoint) + 1) + " / " + points.Count + " · " + (cFCampPoint.available ? "BẬT" : "TẮT") + "\nBán kính " + cFCampPoint.radius.ToString("0.00") + " m · Giữ chỗ " + camps.Count(cFCampPoint) + " / " + cFCampPoint.maxBots + " bot · " + (camps.HasNavMesh(cFCampPoint) ? "Có NavMesh" : "THIẾU NAVMESH")) : "Chưa có camp. Đóng F9, đứng trên sàn cần camp, mở F9 rồi thêm tại chân.");
			campStatus.text = Status + "\n" + string.Join(" · ", points.Select((CFCampPoint point) => point.label + " " + camps.Count(point) + "/" + point.maxBots));
		}
	}

	private void RefreshCampVisuals()
	{
		if ((bool)campVisuals)
		{
			UnityEngine.Object.Destroy(campVisuals);
		}
		if (!Editing || !showCamps || !camps)
		{
			return;
		}
		campVisuals = new GameObject("Camp point previews");
		campVisuals.transform.SetParent(base.transform, worldPositionStays: false);
		foreach (CFCampPoint p in camps.Points)
		{
			if ((bool)p)
			{
				Color color = ((!p.available) ? Color.gray : ((!camps.HasNavMesh(p)) ? Color.red : ((p == CampSelected) ? Color.yellow : Color.cyan)));
				Vector3 center = p.transform.position + Vector3.up * 0.07f;
				CampLine(p.label, (from i in Enumerable.Range(0, 33)
					select center + new Vector3(Mathf.Cos((float)i * MathF.PI / 16f), 0f, Mathf.Sin((float)i * MathF.PI / 16f)) * p.radius).ToArray(), color);
				Vector3 vector = center + p.Forward * Mathf.Min(p.radius, 1.5f);
				CampLine("Camp facing", new Vector3[5]
				{
					center,
					vector,
					vector - p.Forward * 0.35f + Vector3.Cross(Vector3.up, p.Forward) * 0.2f,
					vector,
					vector - p.Forward * 0.35f - Vector3.Cross(Vector3.up, p.Forward) * 0.2f
				}, color);
			}
		}
	}

	private void CampLine(string name, Vector3[] positions, Color color)
	{
		GameObject obj = new GameObject(name);
		obj.transform.SetParent(campVisuals.transform, worldPositionStays: false);
		LineRenderer lineRenderer = obj.AddComponent<LineRenderer>();
		lineRenderer.useWorldSpace = true;
		lineRenderer.positionCount = positions.Length;
		lineRenderer.SetPositions(positions);
		float startWidth = (lineRenderer.endWidth = 0.055f);
		lineRenderer.startWidth = startWidth;
		lineRenderer.sharedMaterial = Material();
		MaterialPropertyBlock materialPropertyBlock = new MaterialPropertyBlock();
		materialPropertyBlock.SetColor("_BaseColor", color);
		lineRenderer.SetPropertyBlock(materialPropertyBlock);
		lineRenderer.shadowCastingMode = ShadowCastingMode.Off;
		lineRenderer.receiveShadows = false;
	}

	private bool PhysicalFloor(Vector3 feet, out Vector3 floor)
	{
		floor = feet;
		if (!Physics.Raycast(feet + Vector3.up * 0.25f, Vector3.down, out var hitInfo, 0.9f, CFNanoBrain.WorldMask, QueryTriggerInteraction.Ignore) || hitInfo.normal.y < 0.75f)
		{
			return false;
		}
		floor = hitInfo.point;
		return Mathf.Abs(floor.y - feet.y) < 0.65f;
	}

	private bool RecordedSnap(Vector3 feet, out Vector3 point)
	{
		if (Snap(feet, out point))
		{
			return Mathf.Abs(point.y - feet.y) < 0.2f;
		}
		return false;
	}

	private bool EnsureRecordedFloor(Vector3 feet, out Vector3 point, out string reason)
	{
		reason = "";
		point = feet;
		if (!PhysicalFloor(feet, out var floor))
		{
			reason = "Không tìm thấy mặt sàn thật dưới chân ở điểm bật/đáp.";
			return false;
		}
		if (RecordedSnap(floor, out point))
		{
			return true;
		}
		NavMeshAgent component = Match.grPrefab.GetComponent<NavMeshAgent>();
		if (!ValidatePath(new Vector3[2]
		{
			floor,
			floor + Vector3.up * 0.001f
		}, component.radius, Mathf.Min(component.height, captureHeight), out reason))
		{
			return false;
		}
		Profile data = Data;
		if (data.floorAnchors == null)
		{
			data.floorAnchors = new List<Vector3>();
		}
		Data.floorHeight = Mathf.Clamp(Mathf.Min(Data.floorHeight, captureHeight), 1.6f, component.height);
		if (!Data.floorAnchors.Exists((Vector3 p) => Vector3.Distance(World(p), floor) < 0.4f))
		{
			Data.floorAnchors.Add(Local(floor));
		}
		RebuildRecordedFloors();
		if (RecordedSnap(floor, out point))
		{
			return true;
		}
		reason = "Mặt đáp quá hẹp hoặc thiếu khoảng trống cho bot; chưa tạo đường đi xuyên vật cản.";
		return false;
	}

	private void RebuildRecordedFloors()
	{
		var agents = (Match ? (from b in Match.Bots
			where (bool)b && (bool)b.Agent && b.Agent.enabled && b.Agent.isOnNavMesh
			select new
			{
				agent = b.Agent,
				position = b.transform.position,
				stopped = b.Agent.isStopped
			}).ToArray() : null);
		DisposeRecordedFloors();
		walkBounds.Clear();
		walkFloorJoins.Clear();
		if (!Surface || (Data.floorAnchors.Count == 0 && Data.walkRoutes.Count == 0))
		{
			RestoreAgents();
			return;
		}
		List<NavMeshBuildSource> list = new List<NavMeshBuildSource>();
		HashSet<string> hashSet = new HashSet<string>();
		NavMeshAgent component = Match.grPrefab.GetComponent<NavMeshAgent>();
		foreach (Vector3 floorAnchor in Data.floorAnchors)
		{
			Vector3 vector = World(floorAnchor);
			for (int num = -13; num <= 13; num++)
			{
				for (int num2 = -13; num2 <= 13; num2++)
				{
					if (!CFStairGeometry.NearbyFloor(vector + new Vector3((float)num * 0.15f, 0f, (float)num2 * 0.15f), out var floor) || !ValidatePath(new Vector3[2]
					{
						floor,
						floor + Vector3.up * 0.001f
					}, component.radius + 0.04f, Mathf.Clamp(Data.floorHeight, 1.6f, component.height), out var _))
					{
						continue;
					}
					bool flag = true;
					Vector3[] array = new Vector3[4]
					{
						new Vector3(-0.065f, 0f, -0.065f),
						new Vector3(-0.065f, 0f, 0.065f),
						new Vector3(0.065f, 0f, -0.065f),
						new Vector3(0.065f, 0f, 0.065f)
					};
					foreach (Vector3 vector2 in array)
					{
						if (!PhysicalFloor(floor + vector2, out var floor2) || Mathf.Abs(floor2.y - floor.y) > 0.06f)
						{
							flag = false;
							break;
						}
					}
					if (flag && hashSet.Add(VertexKey(floor)))
					{
						physicalFloorSamples.Add(floor);
						list.Add(new NavMeshBuildSource
						{
							shape = NavMeshBuildSourceShape.Box,
							size = new Vector3(0.15f, 0.05f, 0.15f),
							transform = Matrix4x4.TRS(floor - Vector3.up * 0.025f, Quaternion.identity, Vector3.one),
							area = 0
						});
					}
				}
			}
		}
		AddWalkingFloorSources(list, hashSet, 0.15f);
		if (list.Count == 0)
		{
			RestoreAgents();
			return;
		}
		Bounds localBounds = new Bounds(physicalFloorSamples[0], Vector3.zero);
		foreach (Vector3 physicalFloorSample in physicalFloorSamples)
		{
			localBounds.Encapsulate(physicalFloorSample);
		}
		localBounds.Expand(new Vector3(1f, 8f, 1f));
		NavMeshBuildSettings buildSettings = Surface.GetBuildSettings();
		buildSettings.agentHeight = Mathf.Clamp(Data.floorHeight, 1.6f, component.height);
		buildSettings.agentClimb = Mathf.Max(buildSettings.agentClimb, 0.62f);
		buildSettings.agentRadius = 0.001f;
		buildSettings.minRegionArea = 0.0001f;
		buildSettings.overrideVoxelSize = true;
		buildSettings.voxelSize = 0.02f;
		learnedFloorData = NavMeshBuilder.BuildNavMeshData(buildSettings, list, localBounds, Vector3.zero, Quaternion.identity);
		if ((bool)learnedFloorData)
		{
			learnedFloorData.name = "Recorded physical landing floors";
			learnedFloorHandle = NavMesh.AddNavMeshData(learnedFloorData);
			if (ShowMesh)
			{
				BuildMeshOverlay();
			}
		}
		RestoreAgents();
		void RestoreAgents()
		{
			if (agents != null)
			{
				var array2 = agents;
				foreach (var anon in array2)
				{
					if (NavMesh.SamplePosition(anon.position, out var hit, 1f, Filter))
					{
						anon.agent.Warp(hit.position);
						if (anon.agent.isOnNavMesh)
						{
							anon.agent.isStopped = anon.stopped || Match.FreezeMovement;
						}
					}
				}
			}
		}
	}

	private void DisposeRecordedFloors()
	{
		if (learnedFloorHandle.valid)
		{
			learnedFloorHandle.Remove();
		}
		if ((bool)learnedFloorData)
		{
			UnityEngine.Object.Destroy(learnedFloorData);
		}
		learnedFloorData = null;
		physicalFloorSamples.Clear();
	}

	private void BuildUI()
	{
		canvas = CFGameUI.Canvas("CF Navigation Workshop", 240, new Vector2(1280f, 720f));
		canvas.transform.SetParent(base.transform, worldPositionStays: false);
		panel = CFGameUI.Image("Navigation panel", canvas.transform, Vector2.zero, new Vector2(840f, 690f), new Color(0.025f, 0.045f, 0.055f, 0.98f)).gameObject;
		CFGameUI.Text("Navigation title", panel.transform, "NAVIGATION · " + CFMapInfo.CurrentTitle, new Vector2(-15f, 290f), new Vector2(750f, 45f), 24);
		CFGameUI.Button("Close navigation", panel.transform, "F9 · ĐÓNG", new Vector2(330f, 290f), new Vector2(130f, 36f), delegate
		{
			SetOpen(open: false);
		});
		CFGameUI.Text("Navigation guide", panel.transform, "F10: ghi nhảy · F12: ghi đường đi · F11: NavMesh\nĐóng F9: tiếp tục chơi. Khi đang ghi F10/F12 hoặc thử link, bot khác vẫn đứng yên.", new Vector2(0f, 231f), new Vector2(775f, 54f), 15);
		B("Record jumps", () => (!Recording) ? "GHI NHẢY: TẮT" : "GHI NHẢY: BẬT", 0, 165f, delegate
		{
			SetRecording(!Recording);
		});
		B("Mark jump A", () => "Đánh A tại chân", 1, 165f, MarkA);
		B("Mark jump B", () => "Đánh B tại chân", 2, 165f, MarkB);
		B("Cancel jump A", () => "Bỏ điểm A", 3, 165f, CancelA);
		selectionLabel = CFGameUI.Text("Selected jump", panel.transform, "", new Vector2(0f, 110f), new Vector2(760f, 46f), 16);
		B("Previous jump", () => "◀ Link trước", 0, 60f, delegate
		{
			Select(-1);
		});
		B("Next jump", () => "Link sau ▶", 1, 60f, delegate
		{
			Select(1);
		});
		B("Direction", delegate
		{
			Jump selected = Selected;
			return (selected == null || !selected.twoWay) ? "Một chiều →" : "Hai chiều ↔";
		}, 2, 60f, ToggleDirection);
		B("Enabled jump", delegate
		{
			Jump selected = Selected;
			return (selected == null || !selected.enabled) ? "Link: TẮT" : "Link: BẬT";
		}, 3, 60f, ToggleSelected);
		B("Test bot jump", () => "Gọi bot thử link", 0, 10f, delegate
		{
			TestSelected();
		});
		B("Stop bot test", () => "Dừng bot thử", 1, 10f, StopBotTest);
		B("Delete jump", () => "Xóa link đang chọn", 2, 10f, DeleteSelected);
		B("Toggle link overlay", () => (!ShowLinks) ? "Đường nhảy: ẨN" : "Đường nhảy: HIỆN", 3, 10f, delegate
		{
			ShowLinks = !ShowLinks;
			RefreshVisuals();
		});
		B("Bake runtime navigation", () => "Sinh lại NavMesh", 0, -50f, Rebuild);
		B("Toggle mesh overlay", () => (!ShowMesh) ? "NavMesh: ẨN" : "NavMesh: HIỆN", 1, -50f, ToggleMesh);
		B("Save navigation profile", () => "Lưu profile", 2, -50f, delegate
		{
			SaveProfile();
			Tell("Đã lưu profile theo map.");
		});
		B("Load navigation profile", () => "Nạp lại profile", 3, -50f, delegate
		{
			LoadProfile();
		});
		B("Auto scan Khu13 edges", () => "QUÉT MÉP KHU 13", 0, -100f, AutoScanEdges);
		Button cancel = CFGameUI.Button("Cancel edge scan", panel.transform, "Hủy quét", new Vector2(-94f, -100f), new Vector2(178f, 39f), CancelEdgeScan);
		labels.Add(delegate
		{
			cancel.interactable = Scanning && !committingScan;
		});
		B("Clear generated links", () => "Xóa link tự sinh", 2, -100f, ClearGeneratedLinks);
		B("Open camp points", () => "ĐIỂM CAMP", 3, -100f, OpenCampPanel);
		B("Record walking", () => (!Walking) ? "GHI ĐƯỜNG ĐI · F12" : "GHI ĐI: BẬT · F12", 0, -155f, delegate
		{
			SetWalking(!Walking);
		});
		B("Apply walking", () => "Dừng và tạo NavMesh", 1, -155f, delegate
		{
			SetWalking(value: false);
		});
		B("Cancel walking", () => "Hủy lượt ghi đi", 2, -155f, CancelWalking);
		B("Remove last walking", () => "Xóa tuyến đi cuối", 3, -155f, RemoveLastWalkRoute);
		stateLabel = CFGameUI.Text("Navigation status", panel.transform, "", new Vector2(0f, -215f), new Vector2(770f, 55f), 16);
		stateLabel.color = new Color(0.65f, 0.95f, 0.85f);
		stateLabel.horizontalOverflow = HorizontalWrapMode.Wrap;
		footer = CFGameUI.Text("Navigation profile", panel.transform, "", new Vector2(0f, -270f), new Vector2(760f, 32f), 13);
		CFGameUI.Button("Finish navigation editing", panel.transform, "KẾT THÚC CHỈNH · TRỞ LẠI GAMEPLAY", new Vector2(0f, -315f), new Vector2(550f, 42f), EndEditing);
		banner = CFGameUI.Text("Navigation recording banner", canvas.transform, "", new Vector2(0f, 245f), new Vector2(1000f, 86f), 17);
		banner.color = new Color(0.45f, 1f, 0.8f);
		banner.gameObject.SetActive(value: false);
		BuildCampUI();
		panel.SetActive(value: false);
		void B(string name, Func<string> label, int column, float y, Action action)
		{
			Button button = CFGameUI.Button(name, panel.transform, "", new Vector2(-282 + column * 188, y), new Vector2(178f, 39f), delegate
			{
				action();
				RefreshUI(force: true);
			});
			Text text = button.GetComponentInChildren<Text>();
			text.fontSize = 15;
			labels.Add(delegate
			{
				text.text = label();
				button.interactable = !Busy;
			});
		}
	}

	public void SetOpen(bool open, bool keepEditing = false)
	{
		if (!panel || MenuOpen == open || (!ready && open) || (Busy && !open))
		{
			return;
		}
		if (open)
		{
			BeginEditing();
			CFNanoMode component = GetComponent<CFNanoMode>();
			if ((bool)component)
			{
				component.CloseWeaponMenus();
			}
			Match.SetMenu(open: true);
			Transform transform = Match.transform.Find("CF Bot HUD/CF Bot Settings");
			if ((bool)transform)
			{
				legacyMenu = transform.GetComponent<CanvasGroup>();
				if (!legacyMenu)
				{
					legacyMenu = transform.gameObject.AddComponent<CanvasGroup>();
				}
				legacyAlpha = legacyMenu.alpha;
				legacyInteractable = legacyMenu.interactable;
				legacyRaycasts = legacyMenu.blocksRaycasts;
				legacyMenu.alpha = 0f;
				CanvasGroup canvasGroup = legacyMenu;
				bool interactable = (legacyMenu.blocksRaycasts = false);
				canvasGroup.interactable = interactable;
			}
		}
		else
		{
			if ((bool)legacyMenu)
			{
				legacyMenu.alpha = legacyAlpha;
				legacyMenu.interactable = legacyInteractable;
				legacyMenu.blocksRaycasts = legacyRaycasts;
				legacyMenu = null;
			}
			Match.SetMenu(open: false);
			if (PauseMenu.isPaused)
			{
				Cursor.lockState = CursorLockMode.None;
				Cursor.visible = true;
			}
		}
		panel.SetActive(open);
		if (!open && (bool)campPanel)
		{
			campPanel.SetActive(value: false);
		}
		if (!open && !keepEditing && Editing && !Recording && !Walking && !BotTestActive && !Busy)
		{
			EndEditing();
		}
		else
		{
			RefreshUI(force: true);
		}
	}

	private void RefreshUI(bool force = false)
	{
		if (!panel || (!force && Time.unscaledTime < nextUI))
		{
			return;
		}
		nextUI = Time.unscaledTime + 0.12f;
		foreach (Action label in labels)
		{
			label();
		}
		RefreshCampUI();
		if ((bool)stateLabel)
		{
			stateLabel.text = Status + (Busy ? "\nKhông thoát map trong lúc bake." : "");
		}
		if ((bool)selectionLabel)
		{
			selectionLabel.text = ((Selected == null) ? "Chưa có link. Bật GHI NHẢY hoặc đánh A rồi B." : ("Link " + (SelectedIndex + 1) + " / " + Data.jumps.Count + " · " + (Selected.twoWay ? "hai chiều" : "A → B") + " · " + Selected.duration.ToString("0.00") + "s" + (Selected.generated ? " · tự sinh" : "") + " · " + (Selected.enabled ? "bật" : "tắt")));
		}
		if ((bool)footer)
		{
			footer.text = Key + " · " + Data.jumps.Count + " link nhảy · " + Data.walkRoutes.Count + " tuyến đi · " + LiveLinks + " kết nối\n" + (Application.isEditor ? "Lưu trong Resources của project, giữ lại sau Stop Play và khi build." : "Profile trong persistentDataPath; giữ chỉnh sửa riêng và nhận link mới đi kèm game.");
		}
		if ((bool)banner)
		{
			banner.gameObject.SetActive(Editing && !MenuOpen);
			banner.text = (Walking ? ("● ĐANG GHI ĐƯỜNG ĐI · " + WalkSamples + " điểm") : (Recording ? "● ĐANG GHI NHẢY" : "CHẾ ĐỘ CHỈNH NAVIGATION")) + " · F9: mở bảng · F10: nhảy · F12: đi\n" + Status;
		}
	}

	private Material Material()
	{
		if ((bool)visualMaterial)
		{
			return visualMaterial;
		}
		visualMaterial = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
		visualMaterial.SetFloat("_Surface", 1f);
		visualMaterial.SetFloat("_SrcBlend", 5f);
		visualMaterial.SetFloat("_DstBlend", 10f);
		visualMaterial.SetFloat("_ZWrite", 0f);
		visualMaterial.SetFloat("_Cull", 0f);
		visualMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
		visualMaterial.renderQueue = 3000;
		return visualMaterial;
	}

	public void ToggleMesh()
	{
		ShowMesh = !ShowMesh;
		if (ShowMesh)
		{
			BuildMeshOverlay();
		}
		else if ((bool)meshView)
		{
			meshView.SetActive(value: false);
		}
	}

	private void BuildMeshOverlay()
	{
		if ((bool)meshView)
		{
			Mesh mesh = meshView.GetComponent<MeshFilter>()?.sharedMesh;
			if ((bool)mesh)
			{
				UnityEngine.Object.Destroy(mesh);
			}
			UnityEngine.Object.Destroy(meshView);
		}
		NavMeshTriangulation navMeshTriangulation = NavMesh.CalculateTriangulation();
		meshView = new GameObject("Navigation walkable wire", typeof(MeshFilter), typeof(MeshRenderer));
		meshView.transform.SetParent(base.transform, worldPositionStays: false);
		meshView.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
		Mesh mesh2 = new Mesh
		{
			name = "Runtime NavMesh wire",
			indexFormat = IndexFormat.UInt32
		};
		mesh2.vertices = navMeshTriangulation.vertices.Select((Vector3 v) => v + Vector3.up * 0.045f).ToArray();
		int[] array = new int[navMeshTriangulation.indices.Length * 2];
		for (int num = 0; num < navMeshTriangulation.indices.Length; num += 3)
		{
			int num2 = num * 2;
			array[num2] = navMeshTriangulation.indices[num];
			array[num2 + 1] = navMeshTriangulation.indices[num + 1];
			array[num2 + 2] = navMeshTriangulation.indices[num + 1];
			array[num2 + 3] = navMeshTriangulation.indices[num + 2];
			array[num2 + 4] = navMeshTriangulation.indices[num + 2];
			array[num2 + 5] = navMeshTriangulation.indices[num];
		}
		mesh2.SetIndices(array, MeshTopology.Lines, 0);
		mesh2.RecalculateBounds();
		meshView.GetComponent<MeshFilter>().sharedMesh = mesh2;
		MeshRenderer component = meshView.GetComponent<MeshRenderer>();
		component.sharedMaterial = Material();
		MaterialPropertyBlock materialPropertyBlock = new MaterialPropertyBlock();
		materialPropertyBlock.SetColor("_BaseColor", new Color(0.1f, 0.8f, 1f, 0.7f));
		component.SetPropertyBlock(materialPropertyBlock);
		component.shadowCastingMode = ShadowCastingMode.Off;
	}

	private void RefreshVisuals()
	{
		RefreshCampVisuals();
		if ((bool)visualRoot)
		{
			UnityEngine.Object.Destroy(visualRoot);
		}
		if (!ShowLinks || !Surface || !Editing)
		{
			return;
		}
		visualRoot = new GameObject("Navigation jump previews");
		visualRoot.transform.SetParent(base.transform, worldPositionStays: false);
		foreach (Jump jump in Data.jumps)
		{
			Vector3[] array = jump.points.Select((Vector3 p) => World(p) + Vector3.up * 0.06f).ToArray();
			Vector3 nav;
			string reason;
			bool flag = jump.enabled && Snap(World(jump.start), out nav) && Snap(World(jump.end), out nav) && ValidatePath(array, Match.grPrefab.GetComponent<NavMeshAgent>().radius, ClearanceHeight(jump), out reason) && NativeConnected(jump);
			Color color = ((jump == Selected) ? new Color(1f, 0.8f, 0.15f) : ((!jump.enabled) ? Color.gray : (flag ? new Color(0.2f, 1f, 0.5f) : new Color(1f, 0.25f, 0.2f))));
			DrawLine(jump.id, array, color, 0.045f);
			Vector3[] array2 = new Vector3[2]
			{
				array.First(),
				array.Last()
			};
			foreach (Vector3 point in array2)
			{
				Vector3[] points = (from i in Enumerable.Range(0, 17)
					select point + new Vector3(Mathf.Cos((float)i * MathF.PI / 8f), 0f, Mathf.Sin((float)i * MathF.PI / 8f)) * 0.25f).ToArray();
				DrawLine("endpoint", points, color, 0.04f);
			}
			Vector3 vector = array.Last();
			Vector3 normalized = (vector - array[^2]).normalized;
			nav = Vector3.Cross(normalized, Vector3.up);
			Vector3 normalized2 = nav.normalized;
			DrawLine("direction", new Vector3[3]
			{
				vector - normalized * 0.4f + normalized2 * 0.2f,
				vector,
				vector - normalized * 0.4f - normalized2 * 0.2f
			}, color, 0.055f);
		}
		DrawWalkRoutes();
	}

	private void DrawLine(string name, Vector3[] points, Color color, float width)
	{
		GameObject obj = new GameObject(name);
		obj.transform.SetParent(visualRoot.transform, worldPositionStays: false);
		LineRenderer lineRenderer = obj.AddComponent<LineRenderer>();
		lineRenderer.useWorldSpace = true;
		lineRenderer.positionCount = points.Length;
		lineRenderer.SetPositions(points);
		float startWidth = (lineRenderer.endWidth = width);
		lineRenderer.startWidth = startWidth;
		lineRenderer.sharedMaterial = Material();
		Color startColor = (lineRenderer.endColor = color);
		lineRenderer.startColor = startColor;
		MaterialPropertyBlock materialPropertyBlock = new MaterialPropertyBlock();
		materialPropertyBlock.SetColor("_BaseColor", color);
		lineRenderer.SetPropertyBlock(materialPropertyBlock);
		lineRenderer.shadowCastingMode = ShadowCastingMode.Off;
		lineRenderer.receiveShadows = false;
	}

	private void DisposeVisuals()
	{
		if ((bool)campVisuals)
		{
			UnityEngine.Object.Destroy(campVisuals);
		}
		if ((bool)meshView)
		{
			Mesh mesh = meshView.GetComponent<MeshFilter>()?.sharedMesh;
			if ((bool)mesh)
			{
				UnityEngine.Object.Destroy(mesh);
			}
			UnityEngine.Object.Destroy(meshView);
		}
		if ((bool)visualRoot)
		{
			UnityEngine.Object.Destroy(visualRoot);
		}
		if ((bool)visualMaterial)
		{
			UnityEngine.Object.Destroy(visualMaterial);
		}
	}

	public void SetWalking(bool value)
	{
		if (!ready || Busy || Walking == value)
		{
			return;
		}
		if (value)
		{
			StopBotTest();
			BeginEditing();
			Walking = true;
			walkBreak = false;
			walkingAirborne = false;
			finishWalkingRequested = false;
			walkSegment.Clear();
			pendingWalks.Clear();
			RejectedWalkSamples = 0;
			walkHeight = Mathf.Clamp(player.GetComponent<CapsuleCollider>().bounds.size.y, 1.6f, Match.grPrefab.GetComponent<NavMeshAgent>().height);
			Tell("F12 đang ghi đường đi. Đi qua lối hẹp, F12 lần nữa để tạo và lưu NavMesh; F10 ghi riêng phần nhảy.");
		}
		else
		{
			Walking = false;
			CloseWalkSegment();
			if (pendingWalks.Count == 0)
			{
				Tell("Chưa có đoạn đi hợp lệ đủ dài. Đứng trên sàn thật rồi đi ít nhất 0,5 m.");
				ResumeAfterWalking();
				return;
			}
			WalkRoute[] staged = pendingWalks.ToArray();
			pendingWalks.Clear();
			StartCoroutine(ApplyWalkingRoutine(delegate
			{
				Data.walkRoutes.AddRange(staged);
				Data.floorHeight = Mathf.Min(Data.floorHeight, staged.Min((WalkRoute r) => r.height));
			}, "Đã tạo và lưu " + staged.Length + " đoạn đi, " + staged.Sum((WalkRoute r) => r.points.Length) + " điểm chân."));
		}
		RefreshUI(force: true);
	}

	private void UpdateWalking()
	{
		if (!Walking || Busy || MenuOpen)
		{
			return;
		}
		if (!player || player.IsDead || PauseMenu.isPaused)
		{
			walkBreak = true;
			return;
		}
		Rigidbody component = player.GetComponent<Rigidbody>();
		Vector3 feet = Foot();
		bool flag = player.GetComponent<CFClassicMovement>()?.IsStepping ?? false;
		if (!PhysicalFloor(feet, out var floor))
		{
			walkBreak = true;
			return;
		}
		if (walkingAirborne)
		{
			if (!movement.Grounded || Mathf.Abs(feet.y - floor.y) > 0.16f || ((bool)component && Mathf.Abs(component.linearVelocity.y) > 0.8f))
			{
				return;
			}
			walkingAirborne = false;
		}
		if (flag && feet.y - floor.y > 0.16f)
		{
			return;
		}
		if ((!movement.Grounded && !flag) || Mathf.Abs(feet.y - floor.y) > 0.16f)
		{
			walkBreak = true;
			return;
		}
		float num = Mathf.Clamp(player.GetComponent<CapsuleCollider>().bounds.size.y, 1.6f, Match.grPrefab.GetComponent<NavMeshAgent>().height);
		NavMeshAgent component2 = Match.grPrefab.GetComponent<NavMeshAgent>();
		if (!CFStairGeometry.StandingOrStepClear(floor, component2.radius, num))
		{
			RejectedWalkSamples++;
			walkBreak = true;
			return;
		}
		if (walkBreak)
		{
			CloseWalkSegment();
			walkBreak = false;
		}
		if (walkSegment.Count > 0)
		{
			Vector3 a = World(walkSegment[walkSegment.Count - 1]);
			if (Vector3.Distance(a, floor) < 0.2f)
			{
				return;
			}
			if (Vector3.Distance(a, floor) > 1.35f || !TryWalkingMotion(a, floor, component2.radius, Mathf.Min(walkHeight, num), out var _))
			{
				CloseWalkSegment();
			}
		}
		if (walkSegment.Count == 0)
		{
			walkHeight = num;
		}
		else
		{
			walkHeight = Mathf.Min(walkHeight, num);
		}
		walkSegment.Add(Local(floor));
		if (Time.unscaledTime >= nextWalkStatus)
		{
			nextWalkStatus = Time.unscaledTime + 0.4f;
			Tell("Đang ghi đường đi: " + WalkSamples + " điểm · F12 để tạo/lưu NavMesh · F10 để ghi cú nhảy.");
		}
	}

	private void CloseWalkSegment()
	{
		if (walkSegment.Count >= 2)
		{
			float num = 0f;
			for (int i = 1; i < walkSegment.Count; i++)
			{
				num += Vector3.Distance(World(walkSegment[i - 1]), World(walkSegment[i]));
			}
			if (num >= 0.5f)
			{
				pendingWalks.Add(new WalkRoute
				{
					id = Guid.NewGuid().ToString("N"),
					points = walkSegment.ToArray(),
					height = walkHeight
				});
			}
		}
		walkSegment.Clear();
	}

	public void CancelWalking()
	{
		if (!Busy)
		{
			Walking = false;
			walkSegment.Clear();
			pendingWalks.Clear();
			finishWalkingRequested = false;
			if (Editing && !MenuOpen && !Recording && !BotTestActive)
			{
				EndEditing();
			}
			Tell("Đã hủy lượt ghi đường đi; dữ liệu đã lưu được giữ nguyên.");
		}
	}

	public void RemoveLastWalkRoute()
	{
		if (Busy || Walking)
		{
			return;
		}
		if (Data.walkRoutes.Count == 0)
		{
			Tell("Chưa có tuyến đi nào để xóa.");
			return;
		}
		BeginEditing();
		StartCoroutine(ApplyWalkingRoutine(delegate
		{
			Data.walkRoutes.RemoveAt(Data.walkRoutes.Count - 1);
		}, "Đã xóa tuyến đi cuối; giữ các link nhảy và điểm đáp cũ."));
	}

	private IEnumerator ApplyWalkingRoutine(Action apply, string result)
	{
		Busy = true;
		string backup = JsonUtility.ToJson(Data);
		Tell("Đang tạo NavMesh theo dấu chân…");
		yield return null;
		try
		{
			apply();
			RebuildRecordedFloors();
			RefreshLinks();
			SaveProfile();
			Tell(result + " Có thể bật F11 để xem vùng sàn mới.");
		}
		catch (Exception ex)
		{
			Data = JsonUtility.FromJson<Profile>(backup);
			RebuildRecordedFloors();
			RefreshLinks();
			Tell("Chưa áp dụng đường đi: " + ex.Message);
		}
		finally
		{
			Busy = false;
			ResumeAfterWalking();
			RefreshUI(force: true);
		}
	}

	private void ResumeAfterWalking()
	{
		bool num = finishWalkingRequested || (!MenuOpen && !Recording && !BotTestActive);
		finishWalkingRequested = false;
		if (num && Editing)
		{
			string status = Status;
			EndEditing();
			Tell(status);
		}
	}

	public bool NearLearnedFloor(Vector3 point)
	{
		foreach (Vector3 floorAnchor in Data.floorAnchors)
		{
			if ((World(floorAnchor) - point).sqrMagnitude < 36f)
			{
				return true;
			}
		}
		foreach (Bounds walkBound in walkBounds)
		{
			if (walkBound.Contains(point))
			{
				return true;
			}
		}
		return false;
	}

	private void AddWalkingFloorSources(List<NavMeshBuildSource> sources, HashSet<string> used, float cell)
	{
		walkBounds.Clear();
		walkFloorJoins.Clear();
		NavMeshAgent component = Match.grPrefab.GetComponent<NavMeshAgent>();
		foreach (WalkRoute walkRoute in Data.walkRoutes)
		{
			if (walkRoute.points == null || walkRoute.points.Length < 2)
			{
				continue;
			}
			Bounds item = new Bounds(World(walkRoute.points[0]), Vector3.zero);
			Vector3[] points = walkRoute.points;
			foreach (Vector3 local in points)
			{
				Vector3 vector = World(local);
				item.Encapsulate(vector);
				if (NavMesh.SamplePosition(vector, out var hit, 0.2f, Filter) && Mathf.Abs(hit.position.y - vector.y) < 0.15f)
				{
					walkFloorJoins.Add(new FloorJoin
					{
						original = hit.position,
						recorded = vector,
						height = walkRoute.height
					});
				}
				int num = Mathf.RoundToInt(vector.x / cell);
				int num2 = Mathf.RoundToInt(vector.z / cell);
				for (int j = -4; j <= 4; j++)
				{
					for (int k = -4; k <= 4; k++)
					{
						if (!CFStairGeometry.NearbyFloor(new Vector3((float)(num + j) * cell, vector.y, (float)(num2 + k) * cell), out var floor))
						{
							continue;
						}
						string item2 = VertexKey(floor);
						if (used.Contains(item2) || (NavMesh.SamplePosition(floor, out var hit2, 0.13f, Filter) && Mathf.Abs(hit2.position.y - floor.y) < 0.12f) || !CFStairGeometry.StandingOrStepClear(floor, component.radius + 0.025f, Mathf.Clamp(walkRoute.height, 1.6f, component.height)))
						{
							continue;
						}
						bool flag = true;
						Vector3[] array = new Vector3[4]
						{
							new Vector3(-0.065f, 0f, -0.065f),
							new Vector3(-0.065f, 0f, 0.065f),
							new Vector3(0.065f, 0f, -0.065f),
							new Vector3(0.065f, 0f, 0.065f)
						};
						foreach (Vector3 vector2 in array)
						{
							if (!PhysicalFloor(floor + vector2, out var floor2) || Mathf.Abs(floor2.y - floor.y) > 0.075f)
							{
								flag = false;
								break;
							}
						}
						if (flag)
						{
							used.Add(item2);
							physicalFloorSamples.Add(floor);
							sources.Add(new NavMeshBuildSource
							{
								shape = NavMeshBuildSourceShape.Box,
								size = new Vector3(cell, 0.05f, cell),
								transform = Matrix4x4.TRS(floor - Vector3.up * 0.025f, Quaternion.identity, Vector3.one),
								area = 0
							});
						}
					}
				}
			}
			item.Expand(new Vector3(6f, 6f, 6f));
			walkBounds.Add(item);
		}
	}

	private void BuildWalkingConnections()
	{
		walkConnections.Clear();
		foreach (FloorJoin walkFloorJoin in walkFloorJoins)
		{
			TryWalkingConnection(walkFloorJoin.original, walkFloorJoin.recorded, walkFloorJoin.height, "join");
		}
		foreach (WalkRoute walkRoute in Data.walkRoutes)
		{
			for (int i = 1; i < walkRoute.points.Length; i++)
			{
				TryWalkingConnection(World(walkRoute.points[i - 1]), World(walkRoute.points[i]), walkRoute.height, walkRoute.id + ":" + i);
			}
		}
		if (Data.walkRoutes.Count <= 0)
		{
			return;
		}
		HashSet<string> hashSet = new HashSet<string>();
		Queue<(Vector3, int)> queue = new Queue<(Vector3, int)>(from p in Data.walkRoutes.SelectMany((WalkRoute r) => r.points ?? Array.Empty<Vector3>()).Concat(Data.floorAnchors).Concat(Data.jumps.SelectMany((Jump j) => new Vector3[2] { j.start, j.end }))
			select (World(p), 0));
		while (queue.Count > 0 && hashSet.Count < 2048)
		{
			(Vector3, int) tuple = queue.Dequeue();
			Vector3 item = tuple.Item1;
			string item2 = Mathf.RoundToInt(item.x / 0.8f) + "," + Mathf.RoundToInt(item.y / 0.2f) + "," + Mathf.RoundToInt(item.z / 0.8f);
			if (!hashSet.Add(item2) || !Snap(item, out var nav) || Mathf.Abs(nav.y - item.y) > 0.25f)
			{
				continue;
			}
			for (int num = 0; num < 8; num++)
			{
				float[] array = new float[3] { 0.55f, 0.95f, 1.35f };
				foreach (float num3 in array)
				{
					float[] array2 = new float[3] { -0.56f, 0f, 0.56f };
					foreach (float y in array2)
					{
						float f = (float)num * MathF.PI / 4f;
						if (NavMesh.SamplePosition(nav + new Vector3(Mathf.Cos(f) * num3, y, Mathf.Sin(f) * num3), out var hit, 0.23f, Filter) && Mathf.Abs(hit.position.y - nav.y) <= 0.66f)
						{
							int count = walkConnections.Count;
							TryWalkingConnection(nav, hit.position, Data.floorHeight, "step");
							if (tuple.Item2 < 3 && (walkConnections.Count > count || (Mathf.Abs(hit.position.y - nav.y) < 0.08f && !NavMesh.Raycast(nav, hit.position, out var _, Filter))))
							{
								queue.Enqueue((hit.position, tuple.Item2 + 1));
							}
						}
					}
				}
			}
		}
	}

	private bool TryWalkingMotion(Vector3 a, Vector3 b, float radius, float height, out Vector3[] points)
	{
		points = new Vector3[2] { a, b };
		if (CFStairGeometry.Supported(a, b) && ValidatePath(points, radius, height, out var reason))
		{
			return true;
		}
		if (Mathf.Abs(b.y - a.y) > 0.65f)
		{
			return false;
		}
		float[] array = new float[2] { 0.025f, 0.05f };
		foreach (float num in array)
		{
			float y = Mathf.Max(a.y, b.y) + num;
			Vector3[] array2 = new Vector3[4]
			{
				a,
				new Vector3(a.x, y, a.z),
				new Vector3(b.x, y, b.z),
				b
			};
			bool flag = true;
			for (int j = 1; j < array2.Length; j++)
			{
				if (!CFStairGeometry.Supported(array2[j - 1], array2[j]))
				{
					flag = false;
					break;
				}
			}
			if (flag && ValidatePath(array2, radius, height, out reason))
			{
				points = array2;
				return true;
			}
		}
		return false;
	}

	private void TryWalkingConnection(Vector3 first, Vector3 last, float height, string key)
	{
		if (!Snap(first, out var nav) || !Snap(last, out var nav2) || Mathf.Abs(nav.y - first.y) > 0.2f || Mathf.Abs(nav2.y - last.y) > 0.2f || Vector3.Distance(nav, nav2) < 0.005f)
		{
			return;
		}
		NavMeshQueryFilter filter = Filter;
		int areaFromName = NavMesh.GetAreaFromName("Jump");
		if (areaFromName >= 0)
		{
			filter.areaMask &= ~(1 << areaFromName);
		}
		NavMeshPath navMeshPath = new NavMeshPath();
		float num = Vector3.Distance(nav, nav2);
		float num2 = 0f;
		if (NavMesh.CalculatePath(nav, nav2, filter, navMeshPath) && navMeshPath.status == NavMeshPathStatus.PathComplete)
		{
			for (int i = 1; i < navMeshPath.corners.Length; i++)
			{
				num2 += Vector3.Distance(navMeshPath.corners[i - 1], navMeshPath.corners[i]);
			}
			if (num2 <= num * 1.6f + 0.2f)
			{
				return;
			}
		}
		NavMeshAgent component = Match.grPrefab.GetComponent<NavMeshAgent>();
		if (num > 1.7f)
		{
			return;
		}
		float clearanceHeight = 0f;
		if (!TryWalkingMotion(nav, nav2, component.radius, component.height, out var points))
		{
			if (!TryWalkingMotion(nav, nav2, component.radius, height, out points))
			{
				return;
			}
			clearanceHeight = height;
		}
		Jump jump = new Jump
		{
			id = "walk-" + key + "-" + walkConnections.Count,
			start = Local(nav),
			end = Local(nav2),
			points = points.Select(Local).ToArray(),
			duration = Mathf.Max(0.05f, num / 4.4f),
			clearanceHeight = clearanceHeight,
			twoWay = true,
			walking = true
		};
		walkConnections.Add(jump);
		CreateNativeLink(jump, nav, nav2);
	}

	private void DrawWalkRoutes()
	{
		foreach (WalkRoute walkRoute in Data.walkRoutes)
		{
			if (walkRoute.points != null && walkRoute.points.Length > 1)
			{
				DrawLine("Walk route " + walkRoute.id, walkRoute.points.Select((Vector3 p) => World(p) + Vector3.up * 0.07f).ToArray(), new Color(0.25f, 0.8f, 1f), 0.045f);
			}
		}
	}

	public static bool IsEditing(CFBotMatch match)
	{
		CFNavigationWorkshop cFNavigationWorkshop = (match ? match.GetComponent<CFNavigationWorkshop>() : null);
		if ((bool)cFNavigationWorkshop)
		{
			if (!cFNavigationWorkshop.Editing)
			{
				return cFNavigationWorkshop.Busy;
			}
			return true;
		}
		return false;
	}

	private IEnumerator Start()
	{
		Match = GetComponent<CFBotMatch>();
		while ((bool)Match && !Match.PlayerMember)
		{
			yield return null;
		}
		if (!Match)
		{
			yield break;
		}
		player = Match.PlayerMember.player;
		movement = player.GetComponent<PlayerMovement>();
		events = player.GetComponent<PlayerDependencies>().PlayerMovementEvents.Events;
		Surface = UnityEngine.Object.FindObjectsByType<NavMeshSurface>().FirstOrDefault((NavMeshSurface s) => s.agentTypeID == Match.grPrefab.GetComponent<NavMeshAgent>().agentTypeID);
		if (!Surface)
		{
			base.enabled = false;
			yield break;
		}
		OriginalData = Surface.navMeshData;
		Data = Empty();
		linkRoot = new GameObject("CF authored jump links");
		linkRoot.transform.SetParent(base.transform, worldPositionStays: false);
		BuildUI();
		events.OnJump.AddListener(Jumped);
		events.OnLand.AddListener(Landed);
		LoadProfile();
		ready = true;
		if (Data.bakeOnLoad && !Application.isEditor)
		{
			yield return null;
			yield return null;
			yield return RebuildRoutine();
		}
	}

	private Profile Empty()
	{
		return new Profile
		{
			scene = base.gameObject.scene.path,
			surface = (Surface ? Surface.name : ""),
			agentType = (Surface ? Surface.agentTypeID : 0)
		};
	}

	public Vector3 World(Vector3 local)
	{
		return Surface.transform.TransformPoint(local);
	}

	public Vector3 Local(Vector3 world)
	{
		return Surface.transform.InverseTransformPoint(world);
	}

	private Vector3 Foot()
	{
		CapsuleCollider component = player.GetComponent<CapsuleCollider>();
		Vector3 position = player.transform.position;
		position.y = (component ? component.bounds.min.y : (position.y - 1f));
		return position;
	}

	public bool Snap(Vector3 p, out Vector3 nav)
	{
		nav = p;
		if (!float.IsFinite(p.x) || !float.IsFinite(p.y) || !float.IsFinite(p.z))
		{
			return false;
		}
		if (!Surface || !NavMesh.SamplePosition(p, out var hit, Mathf.Max(0.65f, Match.grPrefab.GetComponent<NavMeshAgent>().radius * 1.6f), Filter) || Mathf.Abs(hit.position.y - p.y) > 0.55f)
		{
			return false;
		}
		nav = hit.position;
		return true;
	}

	private void Tell(string text)
	{
		Status = text;
		RefreshUI();
	}

	private void Update()
	{
		if (!ready)
		{
			return;
		}
		Keyboard current = Keyboard.current;
		if (current != null && !PauseMenu.isPaused)
		{
			if (current.f9Key.wasPressedThisFrame)
			{
				SetOpen(!MenuOpen);
			}
			if (current.f10Key.wasPressedThisFrame)
			{
				SetRecording(!Recording);
				if (!Recording && !Walking && !MenuOpen && !BotTestActive && !Busy)
				{
					EndEditing();
				}
			}
			if (current.f11Key.wasPressedThisFrame)
			{
				ToggleMesh();
			}
			if (current.f12Key.wasPressedThisFrame)
			{
				SetWalking(!Walking);
			}
		}
		if (MenuOpen && (!Match.MenuOpen || PauseMenu.isPaused))
		{
			SetOpen(open: false);
		}
		if (Editing)
		{
			if (!Match.FreezeMovement)
			{
				Match.SetFreezeMovement(value: true);
			}
			if (!Match.DisableShooting)
			{
				Match.SetDisableShooting(value: true);
			}
			CFNanoActor component = player.GetComponent<CFNanoActor>();
			if ((bool)component && component != protectedActor)
			{
				protectedActor = component;
				oldInvulnerability = component.InvulnerableUntil;
			}
			if ((bool)component)
			{
				component.InvulnerableUntil = float.PositiveInfinity;
			}
		}
		if (movement.Grounded && !capturing && Snap(Foot(), out var nav))
		{
			lastFloor = nav;
		}
		if (capturing)
		{
			if (!player || player.IsDead || Time.time - captureStart > 4f || PauseMenu.isPaused)
			{
				CancelCapture();
				Tell("Đã hủy ghi: chết / quá thời gian / tạm dừng.");
			}
			else
			{
				if (Time.time - lastSample >= 0.02f)
				{
					raw.Add(Foot());
					rawTimes.Add(Time.time - captureStart);
					lastSample = Time.time;
				}
				if (landPending && movement.Grounded && Time.time - captureStart > 0.12f && LandingSettled())
				{
					landPending = false;
					FinishCapture();
				}
			}
		}
		UpdateWalking();
		RefreshUI();
	}

	public void BeginEditing()
	{
		if (!Editing && !Busy)
		{
			Editing = true;
			RefreshVisuals();
			oldFreeze = Match.FreezeMovement;
			oldShooting = Match.DisableShooting;
			Match.SetFreezeMovement(value: true);
			Match.SetDisableShooting(value: true);
			Tell("CHẾ ĐỘ CHỈNH: giữ thời gian hiệp, các bot khác đứng yên.");
		}
	}

	public void EndEditing()
	{
		if (Busy)
		{
			Tell("Đang dựng NavMesh, đợi hoàn tất.");
			return;
		}
		if (Walking)
		{
			finishWalkingRequested = true;
			SetWalking(value: false);
			return;
		}
		SetRecording(value: false);
		Editing = false;
		StopBotTest();
		SetOpen(open: false, keepEditing: true);
		ShowMesh = false;
		if ((bool)meshView)
		{
			meshView.SetActive(value: false);
		}
		RefreshVisuals();
		Match.SetFreezeMovement(oldFreeze);
		Match.SetDisableShooting(oldShooting);
		if ((bool)protectedActor)
		{
			protectedActor.InvulnerableUntil = oldInvulnerability;
		}
		protectedActor = null;
		Tell("Đã trở lại gameplay. Profile link được tự lưu.");
	}

	public void SetRecording(bool value)
	{
		if (ready && !Busy)
		{
			if (value)
			{
				BeginEditing();
			}
			Recording = value;
			CancelCapture();
			Tell(value ? "Đang ghi: đóng bảng F9, tự nhảy rồi đáp xuống; link hợp lệ sẽ tự lưu." : "Đã tắt ghi cú nhảy.");
		}
	}

	private bool LandingSettled()
	{
		Rigidbody component = player.GetComponent<Rigidbody>();
		if (!component || Mathf.Abs(component.linearVelocity.y) < 0.5f)
		{
			return Physics.Raycast(Foot() + Vector3.up * 0.1f, Vector3.down, 0.23f, CFNanoBrain.WorldMask, QueryTriggerInteraction.Ignore);
		}
		return false;
	}

	private void Jumped()
	{
		if (Walking)
		{
			walkingAirborne = true;
			walkBreak = true;
		}
		if (!Recording || MenuOpen || Busy)
		{
			return;
		}
		if (capturing)
		{
			if (!landPending || !PhysicalFloor(Foot(), out var _))
			{
				return;
			}
			FinishCapture();
		}
		if (!PhysicalFloor(Foot(), out var floor2))
		{
			Tell("Không ghi được: chưa có mặt sàn thật dưới chân.");
			return;
		}
		lastFloor = floor2;
		captureHeight = Mathf.Clamp(player.GetComponent<CapsuleCollider>().bounds.size.y, 1.6f, Match.grPrefab.GetComponent<NavMeshAgent>().height);
		capturing = true;
		landPending = false;
		captureStart = (lastSample = Time.time);
		raw.Clear();
		rawTimes.Clear();
		raw.Add(Foot());
		rawTimes.Add(0f);
		Tell("Đang ghi đường bay… đáp xuống và đợi xác nhận.");
	}

	private void Landed()
	{
		if (capturing)
		{
			landPending = true;
		}
	}

	private void CancelCapture()
	{
		capturing = (landPending = false);
		raw.Clear();
		rawTimes.Clear();
	}

	private void FinishCapture()
	{
		capturing = false;
		float num = Time.time - captureStart;
		Vector3 vector = Foot();
		if (!EnsureRecordedFloor(raw[0], out var point, out var reason) || !EnsureRecordedFloor(vector, out var point2, out reason))
		{
			CancelCapture();
			Tell(reason);
			return;
		}
		raw.Add(vector);
		rawTimes.Add(num);
		Vector3[] array = new Vector3[33];
		for (int i = 0; i < array.Length; i++)
		{
			float num2 = (float)i / (float)(array.Length - 1);
			float num3 = num2 * num;
			int j;
			for (j = 0; j < rawTimes.Count - 2 && rawTimes[j + 1] < num3; j++)
			{
			}
			float t = Mathf.InverseLerp(rawTimes[j], rawTimes[j + 1], num3);
			array[i] = Vector3.Lerp(raw[j], raw[j + 1], t) + Vector3.Lerp(point - raw[0], point2 - vector, num2);
		}
		if (AddJump(point, point2, array, num, out var reason2, captureHeight))
		{
			CapturedJumps++;
			NavMeshAgent component = Match.grPrefab.GetComponent<NavMeshAgent>();
			string reason3;
			bool flag = Mathf.Abs(point2.y - point.y) <= 2.5f && array.Max((Vector3 p) => p.y) - Mathf.Min(point.y, point2.y) <= 2.8f && ValidatePath(array.Reverse().ToArray(), component.radius, ClearanceHeight(Selected), out reason3);
			Selected.twoWay = flag;
			RefreshLinks();
			SaveProfile();
			Tell("Đã lưu link #" + Data.jumps.Count + (flag ? " hai chiều." : " một chiều từ chỗ bật tới chỗ đáp; đường ngược vượt giới hạn nhảy.") + " F9 → Gọi bot thử link.");
		}
		else
		{
			Tell(reason2);
		}
		CancelCapture();
	}

	public bool AddJump(Vector3 a, Vector3 b, Vector3[] path, float duration, out string reason, float recordedHeight = 0f)
	{
		reason = "";
		if (Busy || !Snap(a, out var start) || !Snap(b, out var end))
		{
			reason = "Hai đầu link phải nằm sát NavMesh đúng loại bot.";
			return false;
		}
		if ((Vector3.ProjectOnPlane(end - start, Vector3.up).magnitude < 0.2f && Mathf.Abs(end.y - start.y) < 0.25f) || Vector3.Distance(start, end) > 12f || Mathf.Abs(end.y - start.y) > 5f)
		{
			reason = "Cú nhảy quá ngắn, quá xa hoặc chênh cao quá lớn.";
			return false;
		}
		if (path == null || path.Length < 3 || duration < 0.15f || duration > 4f)
		{
			reason = "Đường nhảy hoặc thời gian không hợp lệ.";
			return false;
		}
		if (Data.jumps.Any((Jump j) => Vector3.Distance(World(j.start), start) < 0.35f && Vector3.Distance(World(j.end), end) < 0.35f))
		{
			reason = "Đã có link ở vị trí này.";
			return false;
		}
		Vector3[] array = new Vector3[path.Length];
		for (int num = 0; num < path.Length; num++)
		{
			array[num] = path[num] + Vector3.Lerp(start - path[0], end - path[^1], (float)num / (float)(path.Length - 1));
		}
		NavMeshAgent component = Match.grPrefab.GetComponent<NavMeshAgent>();
		float clearanceHeight = 0f;
		if (!ValidatePath(array, component.radius, component.height, out reason))
		{
			if (recordedHeight <= 0f || !ValidatePath(array, component.radius, Mathf.Clamp(recordedHeight, 1.6f, component.height), out reason))
			{
				return false;
			}
			clearanceHeight = Mathf.Clamp(recordedHeight, 1.6f, component.height);
		}
		Jump item = new Jump
		{
			id = Guid.NewGuid().ToString("N"),
			start = Local(start),
			end = Local(end),
			points = array.Select(Local).ToArray(),
			duration = Mathf.Clamp(duration, 0.2f, 3f),
			clearanceHeight = clearanceHeight
		};
		Data.jumps.Add(item);
		SelectedIndex = Data.jumps.Count - 1;
		RefreshLinks();
		SaveProfile();
		return true;
	}

	public float ClearanceHeight(Jump jump)
	{
		if (jump == null || !(jump.clearanceHeight > 0f))
		{
			return Match.grPrefab.GetComponent<NavMeshAgent>().height;
		}
		return jump.clearanceHeight;
	}

	public bool ValidatePath(Vector3[] points, float radius, float height, out string reason)
	{
		reason = "";
		radius = Mathf.Max(0.15f, radius * 0.92f);
		height = Mathf.Max(radius * 2f + 0.1f, height);
		for (int i = 0; i < points.Length; i++)
		{
			if (!float.IsFinite(points[i].x) || !float.IsFinite(points[i].y) || !float.IsFinite(points[i].z))
			{
				reason = "Tọa độ không hợp lệ.";
				return false;
			}
			Vector3 vector = points[i] + Vector3.up * (radius + 0.12f);
			Vector3 vector2 = points[i] + Vector3.up * (height - radius + 0.05f);
			if (Physics.CheckCapsule(vector, vector2, radius, CFNanoBrain.WorldMask, QueryTriggerInteraction.Ignore))
			{
				reason = "Đường nhảy không đủ chỗ cho thân bot (tường / trần / mép).";
				return false;
			}
			if (i != points.Length - 1)
			{
				Vector3 vector3 = points[i + 1] - points[i];
				if (vector3.sqrMagnitude > 1E-05f && Physics.CapsuleCast(vector, vector2, radius, vector3.normalized, vector3.magnitude, CFNanoBrain.WorldMask, QueryTriggerInteraction.Ignore))
				{
					reason = "Đường nhảy cắt vật cản.";
					return false;
				}
			}
		}
		return true;
	}

	public void MarkA()
	{
		if (!Busy)
		{
			BeginEditing();
			if (!movement.Grounded || !Snap(Foot(), out manualA))
			{
				Tell("Đứng trên sàn có NavMesh để đánh A.");
				return;
			}
			hasManualA = true;
			Tell("Đã đánh A. Đi tới chỗ đáp rồi đánh B.");
		}
	}

	public void MarkB()
	{
		if (Busy || !hasManualA)
		{
			Tell("Cần đánh A trước.");
			return;
		}
		if (!movement.Grounded || !Snap(Foot(), out var b))
		{
			Tell("Đứng trên sàn có NavMesh để đánh B.");
			return;
		}
		float num = b.y - manualA.y;
		float magnitude = Vector3.ProjectOnPlane(b - manualA, Vector3.up).magnitude;
		if (num > 2.5f || num < -4f || magnitude > 7f)
		{
			Tell("Link tay vượt giới hạn cao 2,5 / rơi 4 / xa 7. Hãy ghi cú nhảy thật.");
			return;
		}
		float duration = Mathf.Clamp(magnitude / 5f, 0.45f, 1.1f);
		float arc = Mathf.Max(0.7f, Mathf.Abs(num) * 0.65f);
		Vector3[] path = Enumerable.Range(0, 33).Select(delegate(int i)
		{
			float num2 = (float)i / 32f;
			return Vector3.Lerp(manualA, b, num2) + Vector3.up * Mathf.Sin(num2 * MathF.PI) * arc;
		}).ToArray();
		if (AddJump(manualA, b, path, duration, out var reason))
		{
			hasManualA = false;
			Tell("Đã thêm và lưu link A → B. Hãy gọi bot thử.");
		}
		else
		{
			Tell(reason);
		}
	}

	public void CancelA()
	{
		hasManualA = false;
		Tell("Đã bỏ điểm A.");
	}

	public void Select(int delta)
	{
		if (Data.jumps.Count == 0)
		{
			SelectedIndex = -1;
			return;
		}
		SelectedIndex = (SelectedIndex + delta + Data.jumps.Count) % Data.jumps.Count;
		RefreshVisuals();
	}

	public void ToggleDirection()
	{
		if (Selected != null && !Busy)
		{
			if (!Selected.twoWay && Mathf.Abs(World(Selected.end).y - World(Selected.start).y) > 2.5f)
			{
				Tell("Hướng ngược vượt độ cao nhảy 2,5; giữ link một chiều.");
				return;
			}
			Selected.twoWay = !Selected.twoWay;
			RefreshLinks();
			SaveProfile();
		}
	}

	public void ToggleSelected()
	{
		if (Selected != null && !Busy)
		{
			Selected.enabled = !Selected.enabled;
			RefreshLinks();
			SaveProfile();
		}
	}

	public void DeleteSelected()
	{
		if (Selected != null && !Busy)
		{
			StopBotTest();
			Data.jumps.RemoveAt(SelectedIndex);
			SelectedIndex = Mathf.Min(SelectedIndex, Data.jumps.Count - 1);
			RefreshLinks();
			SaveProfile();
		}
	}

	public void SaveProfile()
	{
		try
		{
			Data.scene = base.gameObject.scene.path;
			Data.surface = Surface.name;
			Data.agentType = Surface.agentTypeID;
			Directory.CreateDirectory(Path.GetDirectoryName(ProfilePath));
			string contents = JsonUtility.ToJson(Data, prettyPrint: true);
			File.WriteAllText(ProfilePath + ".tmp", contents);
			File.Copy(ProfilePath + ".tmp", ProfilePath, overwrite: true);
			File.Delete(ProfilePath + ".tmp");
			CFNavigationWorkshop.EditorSaveRequested?.Invoke(this);
		}
		catch (Exception ex)
		{
			Tell("Lưu thất bại: " + ex.Message);
		}
	}

	public bool LoadProfile()
	{
		if (Busy || Walking)
		{
			return false;
		}
		try
		{
			Profile profile = null;
			if (File.Exists(ProfilePath))
			{
				profile = JsonUtility.FromJson<Profile>(File.ReadAllText(ProfilePath));
			}
			if (profile != null && !Matches(profile))
			{
				Tell("Profile không khớp scene / loại bot; không nạp.");
				return false;
			}
			if (!Application.isEditor || profile == null)
			{
				TextAsset textAsset = Resources.Load<TextAsset>("NavigationProfiles/" + Key);
				Profile profile2 = (textAsset ? JsonUtility.FromJson<Profile>(textAsset.text) : null);
				if (Matches(profile2))
				{
					int valueOrDefault = (profile?.jumps?.Count).GetValueOrDefault();
					profile = CFNavigationProfileMerge.Merge(profile2, profile);
					UnityEngine.Debug.Log($"[CF Navigation] Loaded packaged repairs with recordings: {valueOrDefault} -> {profile.jumps.Count} jumps; custom overrides/deletions preserved.");
				}
			}
			Data = profile ?? Empty();
			Profile data = Data;
			if (data.jumps == null)
			{
				data.jumps = new List<Jump>();
			}
			Data.jumps = Data.jumps.Where((Jump j) => j != null && j.points != null && j.points.Length >= 3).ToList();
			SelectedIndex = ((Data.jumps.Count <= 0) ? (-1) : 0);
			data = Data;
			if (data.floorAnchors == null)
			{
				data.floorAnchors = new List<Vector3>();
			}
			data = Data;
			if (data.walkRoutes == null)
			{
				data.walkRoutes = new List<WalkRoute>();
			}
			RebuildRecordedFloors();
			RefreshLinks();
			Tell("Đã nạp " + Data.jumps.Count + " link cho " + CFMapInfo.CurrentTitle);
			return true;
		}
		catch (Exception ex)
		{
			Tell("Nạp profile thất bại: " + ex.Message);
			return false;
		}
		bool Matches(Profile p)
		{
			if (p != null && p.version == 1 && p.scene == base.gameObject.scene.path)
			{
				return p.agentType == Surface.agentTypeID;
			}
			return false;
		}
	}

	public void RefreshLinks()
	{
		if (!linkRoot)
		{
			return;
		}
		foreach (NavMeshLink link in links)
		{
			if ((bool)link)
			{
				link.enabled = false;
				UnityEngine.Object.Destroy(link.gameObject);
			}
		}
		links.Clear();
		registeredJumps.Clear();
		linkOwners.Clear();
		walkConnections.Clear();
		foreach (Jump jump in Data.jumps)
		{
			if (jump.enabled)
			{
				Vector3[] points = jump.points.Select(World).ToArray();
				if (Snap(World(jump.start), out var nav) && Snap(World(jump.end), out var nav2) && ValidatePath(points, Match.grPrefab.GetComponent<NavMeshAgent>().radius, ClearanceHeight(jump), out var _))
				{
					CreateNativeLink(jump, nav, nav2);
				}
			}
		}
		BuildWalkingConnections();
		UpdateAutomaticDestinations();
		RefreshVisuals();
	}

	private void CreateNativeLink(Jump entry, Vector3 a, Vector3 b)
	{
		GameObject gameObject = new GameObject("Recorded " + (entry.walking ? "walk " : "jump ") + entry.id);
		gameObject.transform.SetParent(linkRoot.transform, worldPositionStays: false);
		gameObject.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
		NavMeshLink navMeshLink = gameObject.AddComponent<NavMeshLink>();
		navMeshLink.agentTypeID = Surface.agentTypeID;
		navMeshLink.startPoint = a;
		navMeshLink.endPoint = b;
		navMeshLink.width = 0f;
		string reason;
		bool flag = entry.walking || CFBotJumpEnvelope.Validate(PathFor(entry, reverse: false), CFBotJumpEnvelope.NormalApex(Match), out reason);
		bool flag2 = entry.twoWay && (entry.walking || CFBotJumpEnvelope.Validate(PathFor(entry, reverse: true), CFBotJumpEnvelope.NormalApex(Match), out reason));
		if (CFGameSession.Mode == 2 && !flag && !flag2)
		{
			UnityEngine.Object.Destroy(gameObject);
			return;
		}
		if (CFGameSession.Mode == 2 && !flag && flag2)
		{
			navMeshLink.startPoint = b;
			navMeshLink.endPoint = a;
			navMeshLink.bidirectional = false;
		}
		else
		{
			navMeshLink.bidirectional = entry.twoWay && (CFGameSession.Mode != 2 || flag2);
		}
		navMeshLink.costModifier = (entry.walking ? 1f : 1.5f);
		navMeshLink.area = ((!entry.walking) ? NavMesh.GetAreaFromName("Jump") : 0);
		if (navMeshLink.area < 0)
		{
			navMeshLink.area = 0;
		}
		links.Add(navMeshLink);
		registeredJumps.Add(entry);
		linkOwners[navMeshLink] = entry;
	}

	public bool NativeConnected(Jump entry)
	{
		if (entry == null || !entry.enabled || !Surface)
		{
			return false;
		}
		NavMeshPath navMeshPath = new NavMeshPath();
		Vector3 vector = World(entry.start);
		Vector3 vector2 = World(entry.end);
		if (!NavMesh.CalculatePath(vector, vector2, Filter, navMeshPath) || navMeshPath.status != NavMeshPathStatus.PathComplete)
		{
			return false;
		}
		if (entry.twoWay)
		{
			if (NavMesh.CalculatePath(vector2, vector, Filter, navMeshPath))
			{
				return navMeshPath.status == NavMeshPathStatus.PathComplete;
			}
			return false;
		}
		return true;
	}

	public Jump MatchJump(OffMeshLinkData link, out bool reverse)
	{
		if (link.owner is NavMeshLink key && linkOwners.TryGetValue(key, out var value))
		{
			reverse = Vector3.Distance(World(value.end), link.startPos) < Vector3.Distance(World(value.start), link.startPos);
			return value;
		}
		return MatchJump(link.startPos, link.endPos, out reverse);
	}

	public Jump MatchJump(Vector3 start, Vector3 end, out bool reverse)
	{
		reverse = false;
		Jump result = null;
		float num = float.PositiveInfinity;
		foreach (Jump item in from j in Data.jumps.Concat(walkConnections)
			where j.enabled && registeredJumps.Contains(j)
			select j)
		{
			float num2 = Vector3.Distance(World(item.start), start);
			float num3 = Vector3.Distance(World(item.end), end);
			if (num2 < 0.7f && num3 < 0.7f && num2 + num3 < num && (CFGameSession.Mode != 2 || item.walking || CFBotJumpEnvelope.Validate(PathFor(item, reverse: false), CFBotJumpEnvelope.NormalApex(Match), out var reason)))
			{
				result = item;
				num = num2 + num3;
				reverse = false;
			}
			if (item.twoWay)
			{
				num2 = Vector3.Distance(World(item.start), end);
				num3 = Vector3.Distance(World(item.end), start);
				if (num2 < 0.7f && num3 < 0.7f && num2 + num3 < num && (CFGameSession.Mode != 2 || item.walking || CFBotJumpEnvelope.Validate(PathFor(item, reverse: true), CFBotJumpEnvelope.NormalApex(Match), out reason)))
				{
					result = item;
					num = num2 + num3;
					reverse = true;
				}
			}
		}
		return result;
	}

	public Vector3[] PathFor(Jump jump, bool reverse)
	{
		if (!reverse)
		{
			return jump.points.Select(World).ToArray();
		}
		return jump.points.Reverse().Select(World).ToArray();
	}

	public void Rebuild()
	{
		if (!Busy)
		{
			if (Walking)
			{
				Tell("Dừng ghi bằng F12 trước khi dựng lại NavMesh.");
				return;
			}
			BeginEditing();
			StartCoroutine(RebuildRoutine());
		}
	}

	private IEnumerator RebuildRoutine()
	{
		if (SupportsAutoScan)
		{
			Surface.minRegionArea = 0.05f;
			Surface.overrideVoxelSize = true;
			Surface.voxelSize = Mathf.Min(Surface.voxelSize, 0.075f);
		}
		bool temporary = !Editing;
		bool priorFreeze = Match.FreezeMovement;
		bool priorShooting = Match.DisableShooting;
		SetRecording(value: false);
		Busy = true;
		Match.SetFreezeMovement(value: true);
		Match.SetDisableShooting(value: true);
		StopBotTest();
		Tell("Đang dựng NavMesh…");
		CFBotAgent[] array = Match.Bots.Where((CFBotAgent b) => (bool)b && (bool)b.Agent).ToArray();
		CFBotAgent[] array2 = array;
		for (int num = 0; num < array2.Length; num++)
		{
			CFBotLinkTraversal component = array2[num].GetComponent<CFBotLinkTraversal>();
			if ((bool)component)
			{
				component.CancelTest();
			}
		}
		AgentState[] states = array.Select((CFBotAgent b) => new AgentState
		{
			agent = b.Agent,
			enabled = b.Agent.enabled,
			position = b.transform.position
		}).ToArray();
		AgentState[] array3 = states;
		for (int num = 0; num < array3.Length; num++)
		{
			array3[num].agent.enabled = false;
		}
		yield return null;
		AsyncOperation operation = null;
		try
		{
			if (!runtimeData)
			{
				runtimeData = UnityEngine.Object.Instantiate(Surface.navMeshData);
				runtimeData.name = OriginalData.name + " runtime edit";
				Surface.RemoveData();
				Surface.navMeshData = runtimeData;
				Surface.AddData();
			}
			operation = Surface.UpdateNavMesh(runtimeData);
		}
		catch (Exception ex)
		{
			Tell("Dựng NavMesh thất bại: " + ex.Message);
		}
		if (operation != null)
		{
			yield return operation;
		}
		array3 = states;
		foreach (AgentState agentState in array3)
		{
			if ((bool)agentState.agent && agentState.enabled)
			{
				agentState.agent.enabled = true;
				NavMeshHit hit2;
				if (NavMesh.SamplePosition(agentState.position, out var hit, 3f, Filter))
				{
					agentState.agent.Warp(hit.position);
				}
				else if (NavMesh.SamplePosition(Match.grSpawns.Concat(Match.blSpawns).FirstOrDefault((Vector3 s) => NavMesh.SamplePosition(s, out hit2, 2f, Filter)), out hit, 3f, Filter))
				{
					agentState.agent.Warp(hit.position);
				}
				if (agentState.agent.isOnNavMesh)
				{
					agentState.agent.isStopped = Match.FreezeMovement;
				}
			}
		}
		Busy = false;
		if (temporary)
		{
			Match.SetFreezeMovement(priorFreeze);
			Match.SetDisableShooting(priorShooting);
		}
		if (operation != null)
		{
			Data.bakeOnLoad = !Application.isEditor;
			RefreshLinks();
			if (ShowMesh)
			{
				BuildMeshOverlay();
			}
			SaveProfile();
			Tell(Application.isEditor ? "Đã bake và lưu NavMesh trong project; link/profile đã lưu." : "Đã bake. Profile sẽ dựng lại NavMesh khi tải map lần sau.");
		}
	}

	public bool TestSelected()
	{
		if (Match.AnimationTestActive)
		{
			Tell("Tắt test animation ở F7 trước khi thử link.");
			return false;
		}
		if (Busy || Selected == null || !Selected.enabled)
		{
			Tell("Chọn một link đang bật để thử.");
			return false;
		}
		if (!NativeConnected(Selected))
		{
			Tell("Link chưa nối thông vào NavMesh ở điểm bật/đáp. Hãy nạp lại profile hoặc ghi lại điểm chân.");
			return false;
		}
		BeginEditing();
		StopBotTest();
		CFBotAgent cFBotAgent = (from b in Match.Bots
			where (bool)b && !b.IsDead && (bool)b.Agent && b.Agent.enabled
			orderby Vector3.Distance(b.transform.position, World(Selected.start))
			select b).FirstOrDefault();
		if (!cFBotAgent)
		{
			Tell("Không có bot sống để thử.");
			return false;
		}
		testing = cFBotAgent.GetComponent<CFBotLinkTraversal>() ?? cFBotAgent.gameObject.AddComponent<CFBotLinkTraversal>();
		if (!testing.BeginTest(this, Selected))
		{
			Tell(testing.LastResult);
			testing = null;
			return false;
		}
		LastBotTest = "Đang thử " + cFBotAgent.name;
		SetOpen(open: false);
		Tell(LastBotTest);
		return true;
	}

	public void StopBotTest()
	{
		if ((bool)testing)
		{
			testing.CancelTest();
		}
		testing = null;
	}

	public void BotTestFinished(string result)
	{
		LastBotTest = result;
		if (Editing && !Recording && !Walking && !MenuOpen && !Busy)
		{
			EndEditing();
		}
		Tell(result);
	}

	private void OnDisable()
	{
		if (Busy && (bool)runtimeData)
		{
			NavMeshBuilder.Cancel(runtimeData);
		}
		if (events != null)
		{
			events.OnJump.RemoveListener(Jumped);
			events.OnLand.RemoveListener(Landed);
		}
		if (MenuOpen)
		{
			SetOpen(open: false);
		}
		if (Editing && (bool)Match)
		{
			Match.SetFreezeMovement(oldFreeze);
			Match.SetDisableShooting(oldShooting);
		}
		if ((bool)protectedActor)
		{
			protectedActor.InvulnerableUntil = oldInvulnerability;
		}
		StopBotTest();
		if ((bool)runtimeData && (bool)Surface)
		{
			Surface.RemoveData();
			Surface.navMeshData = OriginalData;
			UnityEngine.Object.Destroy(runtimeData);
		}
		DisposeRecordedFloors();
		DisposeVisuals();
	}
}
