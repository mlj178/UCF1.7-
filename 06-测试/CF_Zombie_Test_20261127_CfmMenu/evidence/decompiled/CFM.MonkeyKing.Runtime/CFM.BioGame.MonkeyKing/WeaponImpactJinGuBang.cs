using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CFM.BioGame.MonkeyKing;

public class WeaponImpactJinGuBang : MonoBehaviour
{
	private MonkeyKingConfigSO _config;

	private readonly Queue<GameObject> _proceduralDecalPool = new Queue<GameObject>();

	private Transform _worldPoolRoot;

	public void Initialize(MonkeyKingConfigSO config)
	{
		_config = config;
		if (_worldPoolRoot == null)
		{
			GameObject gameObject = new GameObject("[Pool] JinGuBang_SurfaceImpacts");
			_worldPoolRoot = gameObject.transform;
		}
	}

	private void OnDestroy()
	{
		if (_worldPoolRoot != null)
		{
			Object.Destroy(_worldPoolRoot.gameObject);
		}
	}

	public static MonkeyKingAssetID ResolveDecalAssetID(MonkeyKingSurfaceType surface)
	{
		switch (surface)
		{
		case MonkeyKingSurfaceType.Metal:
			return MonkeyKingAssetID.Effect_JinGuBang_Decal_Metal;
		case MonkeyKingSurfaceType.Wood:
			return MonkeyKingAssetID.Effect_JinGuBang_Decal_Wood;
		case MonkeyKingSurfaceType.Flesh:
		case MonkeyKingSurfaceType.WaterOrEnergy:
			return MonkeyKingAssetID.None;
		default:
			return MonkeyKingAssetID.Effect_JinGuBang_Decal_Stone;
		}
	}

	public MonkeyKingSurfaceType DetectSurface(Collider col, IMonkeyKingDamageable damageable)
	{
		if (damageable != null)
		{
			return damageable.SurfaceType;
		}
		if (col == null)
		{
			return MonkeyKingSurfaceType.Stone;
		}
		MonkeyKingSurfaceTag componentInParent = col.GetComponentInParent<MonkeyKingSurfaceTag>();
		if (componentInParent != null)
		{
			return componentInParent.SurfaceType;
		}
		string text = col.name.ToLowerInvariant();
		if (col.sharedMaterial != null)
		{
			text = text + "_" + col.sharedMaterial.name.ToLowerInvariant();
		}
		if (text.Contains("metal") || text.Contains("iron") || text.Contains("steel"))
		{
			return MonkeyKingSurfaceType.Metal;
		}
		if (text.Contains("wood") || text.Contains("crate") || text.Contains("tree"))
		{
			return MonkeyKingSurfaceType.Wood;
		}
		if (text.Contains("flesh") || text.Contains("zombie") || text.Contains("body"))
		{
			return MonkeyKingSurfaceType.Flesh;
		}
		if (text.Contains("water") || text.Contains("energy"))
		{
			return MonkeyKingSurfaceType.WaterOrEnergy;
		}
		return MonkeyKingSurfaceType.Stone;
	}

	public void SpawnSurfaceImpact(Vector3 point, Vector3 normal, Collider hitCollider, IMonkeyKingDamageable damageable, bool isHeavy)
	{
		MonkeyKingSurfaceType surface = DetectSurface(hitCollider, damageable);
		MonkeyKingAssetID monkeyKingAssetID = ResolveDecalAssetID(surface);
		Vector3 vector = ((normal.sqrMagnitude > 0.001f) ? normal.normalized : Vector3.up);
		if (monkeyKingAssetID != MonkeyKingAssetID.None)
		{
			GameObject gameObject = ((_config != null) ? _config.GetVfxPrefab(monkeyKingAssetID) : null);
			if (gameObject != null)
			{
				Object.Destroy(Object.Instantiate(gameObject, point + vector * 0.015f, Quaternion.LookRotation(-vector)), 8f);
			}
			else
			{
				SpawnProceduralCraterDecal(point, vector, surface, isHeavy);
			}
		}
		SpawnProceduralHitBurst(point, vector, surface, isHeavy);
	}

	private void SpawnProceduralCraterDecal(Vector3 point, Vector3 normal, MonkeyKingSurfaceType surface, bool isHeavy)
	{
		GameObject gameObject = ((_proceduralDecalPool.Count > 0) ? _proceduralDecalPool.Dequeue() : CreateCraterQuad());
		if (gameObject == null)
		{
			gameObject = CreateCraterQuad();
		}
		gameObject.transform.SetParent(_worldPoolRoot, worldPositionStays: false);
		gameObject.transform.position = point + normal * 0.012f;
		gameObject.transform.rotation = Quaternion.LookRotation(-normal) * Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
		float num = (isHeavy ? 0.85f : 0.48f);
		gameObject.transform.localScale = new Vector3(num, num, 1f);
		Color color = surface switch
		{
			MonkeyKingSurfaceType.Metal => new Color(1f, 0.65f, 0.18f, 0.9f), 
			MonkeyKingSurfaceType.Wood => new Color(0.28f, 0.16f, 0.06f, 0.9f), 
			_ => new Color(0.18f, 0.16f, 0.15f, 0.9f), 
		};
		Renderer component = gameObject.GetComponent<Renderer>();
		if (component != null)
		{
			Material material = component.material;
			if (material.HasProperty("_BaseColor"))
			{
				material.SetColor("_BaseColor", color);
			}
			if (material.HasProperty("_Color"))
			{
				material.color = color;
			}
		}
		gameObject.SetActive(value: true);
		StartCoroutine(RecycleDecalAfter(gameObject, 6f));
	}

	private GameObject CreateCraterQuad()
	{
		GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Quad);
		obj.name = "JinGuBang_CraterDecal";
		Collider component = obj.GetComponent<Collider>();
		if (component != null)
		{
			Object.Destroy(component);
		}
		Renderer component2 = obj.GetComponent<Renderer>();
		if (component2 != null)
		{
			component2.sharedMaterial = MonkeyKingRigFactory.CreateCompatibleMaterial("Mat_JinGuBang_Decal", new Color(0.2f, 0.18f, 0.15f, 0.9f), 0.1f, 0.2f, new Color(0.35f, 0.14f, 0.02f));
			component2.shadowCastingMode = ShadowCastingMode.Off;
		}
		return obj;
	}

	private IEnumerator RecycleDecalAfter(GameObject obj, float seconds)
	{
		yield return new WaitForSeconds(seconds);
		if (obj != null)
		{
			obj.SetActive(value: false);
			_proceduralDecalPool.Enqueue(obj);
		}
	}

	private void SpawnProceduralHitBurst(Vector3 point, Vector3 normal, MonkeyKingSurfaceType surface, bool isHeavy)
	{
		GameObject gameObject = new GameObject("JinGuBang_ImpactBurst");
		if (_worldPoolRoot != null)
		{
			gameObject.transform.SetParent(_worldPoolRoot, worldPositionStays: false);
		}
		gameObject.transform.position = point;
		gameObject.transform.rotation = Quaternion.LookRotation(normal);
		ParticleSystem particleSystem = gameObject.AddComponent<ParticleSystem>();
		ParticleSystem.MainModule main = particleSystem.main;
		main.loop = false;
		main.playOnAwake = false;
		main.duration = 0.45f;
		main.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.42f);
		main.startSpeed = new ParticleSystem.MinMaxCurve(isHeavy ? 4f : 2.2f, isHeavy ? 8.5f : 5f);
		main.startSize = new ParticleSystem.MinMaxCurve(0.05f, isHeavy ? 0.16f : 0.1f);
		main.gravityModifier = 0.8f;
		switch (surface)
		{
		case MonkeyKingSurfaceType.Flesh:
			main.startColor = new Color(0.85f, 0.08f, 0.08f, 1f);
			break;
		case MonkeyKingSurfaceType.Metal:
			main.startColor = new Color(1f, 0.82f, 0.25f, 1f);
			break;
		case MonkeyKingSurfaceType.Wood:
			main.startColor = new Color(0.72f, 0.48f, 0.22f, 1f);
			break;
		default:
			main.startColor = new Color(1f, 0.68f, 0.22f, 1f);
			break;
		}
		ParticleSystem.EmissionModule emission = particleSystem.emission;
		emission.rateOverTime = 0f;
		emission.SetBursts(new ParticleSystem.Burst[1]
		{
			new ParticleSystem.Burst(0f, (short)(isHeavy ? 24 : 12))
		});
		ParticleSystem.ShapeModule shape = particleSystem.shape;
		shape.shapeType = ParticleSystemShapeType.Cone;
		shape.angle = 38f;
		shape.radius = 0.06f;
		gameObject.GetComponent<ParticleSystemRenderer>().sharedMaterial = MonkeyKingRigFactory.GetParticleMaterial();
		particleSystem.Play();
		Object.Destroy(gameObject, 0.75f);
	}
}
