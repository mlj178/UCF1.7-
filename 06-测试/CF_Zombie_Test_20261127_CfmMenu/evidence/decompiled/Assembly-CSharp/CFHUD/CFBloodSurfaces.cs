using System.Collections.Generic;
using CFBots;
using UnityEngine;
using UnityEngine.Rendering;

namespace CFHUD;

public class CFBloodSurfaces : MonoBehaviour
{
	private sealed class Spray
	{
		public ParticleSystem particles;

		public Transform follow;

		public Vector3 point;

		public Vector3 direction;

		public Vector3 spatterDirection;

		public float until;

		public float nextStamp;

		public float nextWall;

		public Splat puddle;

		public int puddleVersion;
	}

	private sealed class Splat
	{
		public Transform root;

		public MeshRenderer renderer;

		public float born;

		public float size;

		public float reservedUntil;

		public int version;

		public float alpha = 1f;

		public Collider surface;

		public Mesh mesh;

		public Vector3[] vertices = new Vector3[25];

		public Vector2[] uv = new Vector2[25];

		public bool[] valid = new bool[25];

		public List<int> triangles = new List<int>(96);
	}

	public ParticleSystem sprayPrefab;

	public Material splatMaterial;

	public int sprayPoolSize = 24;

	public int decalPoolSize = 320;

	public float decalLifetime = 55f;

	public float woundFlowMultiplier = 2.2f;

	public float woundRate = 72f;

	public float maxPuddleSize = 2.4f;

	private static CFBloodSurfaces active;

	private Spray[] sprays;

	private Splat[] splats;

	private int nextSpray;

	private int nextSplat;

	private GameObject poolRoot;

	private MaterialPropertyBlock colorBlock;

	private static readonly int ColorID = Shader.PropertyToID("_Color");

	public int TotalSurfaceStamps { get; private set; }

	public static int WorldMask => -197;

	private void Start()
	{
		active = this;
		colorBlock = new MaterialPropertyBlock();
		poolRoot = new GameObject("CF Blood World Pool");
		sprays = new Spray[Mathf.Clamp(sprayPoolSize, 4, 32)];
		splats = new Splat[Mathf.Clamp(decalPoolSize, 16, 384)];
		for (int i = 0; i < sprays.Length; i++)
		{
			ParticleSystem particleSystem = Object.Instantiate(sprayPrefab, poolRoot.transform);
			particleSystem.Stop(withChildren: true, ParticleSystemStopBehavior.StopEmittingAndClear);
			particleSystem.gameObject.AddComponent<CFBloodCollision>().owner = this;
			sprays[i] = new Spray
			{
				particles = particleSystem
			};
		}
		for (int j = 0; j < splats.Length; j++)
		{
			GameObject gameObject = GameObject.CreatePrimitive(PrimitiveType.Quad);
			gameObject.name = "CF pooled blood splat";
			Object.Destroy(gameObject.GetComponent<Collider>());
			gameObject.layer = 2;
			gameObject.transform.SetParent(poolRoot.transform);
			MeshRenderer component = gameObject.GetComponent<MeshRenderer>();
			component.sharedMaterial = splatMaterial;
			component.shadowCastingMode = ShadowCastingMode.Off;
			component.receiveShadows = false;
			gameObject.SetActive(value: false);
			Mesh mesh = new Mesh
			{
				name = "CF surface fitted blood"
			};
			mesh.MarkDynamic();
			gameObject.GetComponent<MeshFilter>().sharedMesh = mesh;
			splats[j] = new Splat
			{
				root = gameObject.transform,
				renderer = component,
				mesh = mesh
			};
		}
	}

	private void OnDestroy()
	{
		if (active == this)
		{
			active = null;
		}
		if (splats != null)
		{
			Splat[] array = splats;
			foreach (Splat splat in array)
			{
				if ((bool)splat.mesh)
				{
					Object.Destroy(splat.mesh);
				}
			}
		}
		if ((bool)poolRoot)
		{
			Object.Destroy(poolRoot);
		}
	}

	private void Update()
	{
		float time = Time.time;
		if (sprays == null)
		{
			return;
		}
		Spray[] array = sprays;
		foreach (Spray spray in array)
		{
			if (spray.until <= 0f)
			{
				continue;
			}
			if (time >= spray.until || !spray.follow)
			{
				spray.particles.Stop(withChildren: true, ParticleSystemStopBehavior.StopEmitting);
				spray.until = 0f;
				spray.follow = null;
				continue;
			}
			Vector3 vector = spray.follow.TransformPoint(spray.point);
			Vector3 forward = spray.follow.TransformDirection(spray.direction);
			spray.particles.transform.SetPositionAndRotation(vector, Quaternion.LookRotation(forward));
			if (time >= spray.nextStamp)
			{
				spray.nextStamp = time + 0.09f;
				FeedFloor(spray, vector);
			}
			if (time >= spray.nextWall)
			{
				spray.nextWall = time + 0.3f;
				ProjectWall(vector, spray.follow.TransformDirection(spray.spatterDirection), 4.5f);
			}
		}
		Splat[] array2 = splats;
		foreach (Splat splat in array2)
		{
			if (!splat.root.gameObject.activeSelf)
			{
				continue;
			}
			if (!splat.surface || !splat.surface.enabled || !splat.surface.gameObject.activeInHierarchy)
			{
				splat.root.gameObject.SetActive(value: false);
				continue;
			}
			float num = time - splat.born;
			if (num >= decalLifetime)
			{
				splat.root.gameObject.SetActive(value: false);
				continue;
			}
			float num2 = 1f - Mathf.Clamp01((num - (decalLifetime - 5f)) / 5f);
			if (Mathf.Abs(num2 - splat.alpha) > 0.02f)
			{
				splat.alpha = num2;
				Color color = splatMaterial.color;
				color.a *= num2;
				colorBlock.SetColor(ColorID, color);
				splat.renderer.SetPropertyBlock(colorBlock);
			}
		}
	}

	private Spray Next()
	{
		Spray obj = sprays[nextSpray++ % sprays.Length];
		obj.follow = null;
		obj.until = 0f;
		obj.puddle = null;
		obj.particles.Stop(withChildren: true, ParticleSystemStopBehavior.StopEmittingAndClear);
		return obj;
	}

	private static void Configure(ParticleSystem ps, bool wound)
	{
		ParticleSystem.MainModule main = ps.main;
		main.maxParticles = (wound ? 128 : 72);
		main.startSpeed = (wound ? new ParticleSystem.MinMaxCurve(1.2f, 2.3f) : new ParticleSystem.MinMaxCurve(2f, 4.2f));
		main.startLifetime = (wound ? new ParticleSystem.MinMaxCurve(0.45f, 0.85f) : new ParticleSystem.MinMaxCurve(0.35f, 0.65f));
		main.startSize = (wound ? new ParticleSystem.MinMaxCurve(0.055f, 0.11f) : new ParticleSystem.MinMaxCurve(0.045f, 0.1f));
		main.gravityModifier = (wound ? 1.6f : 1.1f);
		ParticleSystem.ShapeModule shape = ps.shape;
		shape.angle = (wound ? 14 : 18);
	}

	public static void Impact(Vector3 point, Vector3 normal, Vector3 travelDirection = default(Vector3), float intensity = 1f)
	{
		if ((bool)active && active.sprays != null)
		{
			Spray spray = active.Next();
			Configure(spray.particles, wound: false);
			spray.particles.transform.SetPositionAndRotation(point + normal * 0.025f, Quaternion.LookRotation((normal.sqrMagnitude > 0.001f) ? normal : Vector3.up));
			ParticleSystem.MainModule main = spray.particles.main;
			main.loop = false;
			ParticleSystem.EmissionModule emission = spray.particles.emission;
			emission.rateOverTime = 0f;
			emission.burstCount = 1;
			emission.SetBurst(0, new ParticleSystem.Burst(0f, (short)Mathf.Clamp(Mathf.RoundToInt(20f * intensity), 20, 40)));
			spray.particles.transform.localScale = Vector3.one * Mathf.Sqrt(intensity);
			spray.particles.Play();
			active.ProjectSurfaces(point, (travelDirection.sqrMagnitude > 0.001f) ? travelDirection : (-normal), 4.5f);
		}
	}

	public static void BeginWound(Transform anchor, Vector3 worldPoint, Vector3 worldDirection, float duration, Vector3 spatterDirection = default(Vector3))
	{
		if ((bool)active && active.sprays != null && (bool)anchor)
		{
			Spray spray = active.Next();
			Configure(spray.particles, wound: true);
			spray.particles.transform.localScale = Vector3.one;
			spray.follow = anchor;
			spray.point = anchor.InverseTransformPoint(worldPoint);
			spray.direction = anchor.InverseTransformDirection(worldDirection.normalized);
			if (spatterDirection.sqrMagnitude < 0.001f)
			{
				spatterDirection = worldDirection;
			}
			spray.spatterDirection = anchor.InverseTransformDirection(spatterDirection.normalized);
			spray.until = Time.time + duration * active.woundFlowMultiplier;
			spray.nextStamp = Time.time + 0.12f;
			spray.nextWall = Time.time + 0.65f;
			ParticleSystem.MainModule main = spray.particles.main;
			main.loop = true;
			ParticleSystem.EmissionModule emission = spray.particles.emission;
			emission.rateOverTime = active.woundRate;
			emission.SetBursts(new ParticleSystem.Burst[1]
			{
				new ParticleSystem.Burst(0f, 36)
			});
			spray.particles.transform.SetPositionAndRotation(worldPoint, Quaternion.LookRotation(worldDirection));
			spray.particles.Play();
			active.FeedFloor(spray, worldPoint);
			active.ProjectWall(worldPoint, spatterDirection, 4.5f);
		}
	}

	private void FeedFloor(Spray spray, Vector3 point)
	{
		if (!Physics.Raycast(point + Vector3.up * 0.25f, Vector3.down, out var hitInfo, 6f, WorldMask, QueryTriggerInteraction.Ignore) || hitInfo.normal.y < 0.6f)
		{
			return;
		}
		Splat splat = spray.puddle;
		if (splat == null || splat.version != spray.puddleVersion || Vector3.Distance(splat.root.position, hitInfo.point) > 0.35f)
		{
			splat = (spray.puddle = PlaceSplat(hitInfo.point, hitInfo.normal, 0.6f));
			if (splat == null)
			{
				return;
			}
			spray.puddleVersion = splat.version;
		}
		splat.size = Mathf.Min(maxPuddleSize, splat.size + 0.14f);
		FitToSurface(splat, splat.size);
		splat.born = Time.time;
		splat.reservedUntil = Time.time + 0.3f;
	}

	private void ProjectWall(Vector3 point, Vector3 direction, float distance)
	{
		if (direction.sqrMagnitude < 0.001f)
		{
			return;
		}
		Quaternion quaternion = Quaternion.LookRotation(direction.normalized, (Mathf.Abs(Vector3.Dot(direction.normalized, Vector3.up)) > 0.95f) ? Vector3.forward : Vector3.up);
		for (int i = 0; i < 9; i++)
		{
			float y = ((i == 0) ? 0f : (Mathf.Sin((float)i * 2.399963f) * 22f));
			float x = ((i == 0) ? 0f : (Mathf.Cos((float)i * 2.399963f) * 18f));
			Vector3 direction2 = quaternion * (Quaternion.Euler(x, y, 0f) * Vector3.forward);
			if (Physics.Raycast(point, direction2, out var hitInfo, distance, WorldMask, QueryTriggerInteraction.Ignore) && Mathf.Abs(hitInfo.normal.y) < 0.6f)
			{
				Splat splat = PlaceSplat(hitInfo.point, hitInfo.normal, (i == 0) ? Random.Range(0.85f, 1.3f) : Random.Range(0.4f, 0.8f));
				if (splat != null)
				{
					splat.reservedUntil = Time.time + 6f;
				}
			}
		}
	}

	private void ProjectSurfaces(Vector3 point, Vector3 direction, float distance)
	{
		for (int i = 0; i < 5; i++)
		{
			float f = (float)i * 2.399963f;
			Vector3 vector = ((i == 0) ? Vector3.zero : (new Vector3(Mathf.Cos(f), 0f, Mathf.Sin(f)) * Random.Range(0.22f, 0.6f)));
			if (Physics.Raycast(point + vector + Vector3.up * 0.08f, Vector3.down, out var hitInfo, 6f, WorldMask, QueryTriggerInteraction.Ignore) && hitInfo.normal.y > 0.6f)
			{
				Stamp(hitInfo.point, hitInfo.normal, (i == 0) ? Random.Range(0.65f, 0.95f) : Random.Range(0.35f, 0.65f));
			}
		}
		ProjectWall(point, direction, 6.5f);
	}

	public void Stamp(Vector3 point, Vector3 normal, float size)
	{
		if (splats != null && !(normal.sqrMagnitude < 0.1f))
		{
			PlaceSplat(point, normal, size);
		}
	}

	private static bool StaticSurface(Collider c)
	{
		if ((bool)c && !c.isTrigger && !c.attachedRigidbody && !c.GetComponentInParent<CFTeamMember>())
		{
			return (WorldMask & (1 << c.gameObject.layer)) != 0;
		}
		return false;
	}

	private Splat PlaceSplat(Vector3 point, Vector3 normal, float size)
	{
		if (normal.sqrMagnitude < 0.5f)
		{
			return null;
		}
		normal.Normalize();
		if (!Physics.Raycast(point + normal * 0.12f, -normal, out var hitInfo, 0.3f, WorldMask, QueryTriggerInteraction.Ignore) || !StaticSurface(hitInfo.collider) || Vector3.Dot(hitInfo.normal, normal) < 0.8f)
		{
			return null;
		}
		Splat splat = null;
		for (int i = 0; i < splats.Length; i++)
		{
			Splat splat2 = splats[nextSplat++ % splats.Length];
			if (splat2.reservedUntil <= Time.time)
			{
				splat = splat2;
				break;
			}
		}
		if (splat == null)
		{
			splat = splats[nextSplat++ % splats.Length];
		}
		splat.version++;
		splat.reservedUntil = 0f;
		splat.size = size;
		splat.surface = hitInfo.collider;
		splat.root.SetPositionAndRotation(hitInfo.point + hitInfo.normal * 0.004f, Quaternion.LookRotation(hitInfo.normal) * Quaternion.Euler(0f, 0f, Random.Range(0, 360)));
		bool flag = FitToSurface(splat, size);
		splat.root.gameObject.SetActive(flag);
		if (flag)
		{
			TotalSurfaceStamps++;
		}
		splat.born = Time.time;
		splat.alpha = 1f;
		colorBlock.SetColor(ColorID, splatMaterial.color);
		splat.renderer.SetPropertyBlock(colorBlock);
		if (!flag)
		{
			return null;
		}
		return splat;
	}

	private bool FitToSurface(Splat s, float size)
	{
		s.root.localScale = new Vector3(size, size, 1f);
		Vector3 forward = s.root.forward;
		s.triangles.Clear();
		for (int i = 0; i <= 4; i++)
		{
			for (int j = 0; j <= 4; j++)
			{
				int num = i * 5 + j;
				Vector2 vector = new Vector2((float)j / 4f, (float)i / 4f);
				s.uv[num] = vector;
				Vector3 vector2 = s.root.TransformPoint(new Vector3(vector.x - 0.5f, vector.y - 0.5f, 0f));
				s.valid[num] = Physics.Raycast(vector2 + forward * 0.1f, -forward, out var hitInfo, 0.2f, WorldMask, QueryTriggerInteraction.Ignore) && hitInfo.collider == s.surface && Vector3.Dot(hitInfo.normal, forward) > 0.9f;
				s.vertices[num] = (s.valid[num] ? s.root.InverseTransformPoint(hitInfo.point + hitInfo.normal * 0.004f) : Vector3.zero);
			}
		}
		for (int k = 0; k < 4; k++)
		{
			for (int l = 0; l < 4; l++)
			{
				int num2 = k * 5 + l;
				Triangle(num2, num2 + 5, num2 + 1);
				Triangle(num2 + 1, num2 + 5, num2 + 6);
			}
		}
		s.mesh.Clear();
		s.mesh.vertices = s.vertices;
		s.mesh.uv = s.uv;
		s.mesh.SetTriangles(s.triangles, 0);
		s.mesh.RecalculateBounds();
		return s.triangles.Count > 0;
		void Triangle(int a, int b, int c)
		{
			if (s.valid[a] && s.valid[b] && s.valid[c])
			{
				s.triangles.Add(a);
				s.triangles.Add(b);
				s.triangles.Add(c);
			}
		}
	}
}
