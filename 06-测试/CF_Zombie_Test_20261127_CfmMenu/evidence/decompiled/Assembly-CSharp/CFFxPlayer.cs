using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class CFFxPlayer : MonoBehaviour
{
	private class Active
	{
		public CFFxKey key;

		public GameObject go;

		public Renderer[] renderers;

		public Material[] materials;

		public ParticleSystem particles;

		public Vector3 baseScale;

		public Quaternion baseRotation;

		public Quaternion spin = Quaternion.identity;
	}

	public CFFxDefinition definition;

	public Transform attachmentRoot;

	public bool loop;

	private float time;

	private readonly Dictionary<int, Active> active = new Dictionary<int, Active>();

	public static CFFxPlayer Spawn(CFFxDefinition fx, Transform root, bool repeat = false)
	{
		GameObject obj = new GameObject("FX_" + fx.sourceName);
		obj.transform.SetParent(root, worldPositionStays: false);
		CFFxPlayer cFFxPlayer = obj.AddComponent<CFFxPlayer>();
		cFFxPlayer.definition = fx;
		cFFxPlayer.attachmentRoot = root;
		cFFxPlayer.loop = repeat;
		return cFFxPlayer;
	}

	private static Color ColorOf(uint rgba)
	{
		return new Color((float)(rgba & 0xFF) / 255f, (float)((rgba >> 8) & 0xFF) / 255f, (float)((rgba >> 16) & 0xFF) / 255f, 1f - (float)((rgba >> 24) & 0xFF) / 255f);
	}

	private static float Scale(CFFxKey k, float t)
	{
		CFFxProperty[] array = (from p in k.properties
			where p.name == "Sk" && p.numbers.Length >= 2
			orderby p.numbers[0]
			select p).ToArray();
		if (array.Length == 0)
		{
			return 1f;
		}
		CFFxProperty cFFxProperty = array[0];
		CFFxProperty[] array2 = array;
		foreach (CFFxProperty cFFxProperty2 in array2)
		{
			if (t <= cFFxProperty2.numbers[0])
			{
				return Mathf.LerpUnclamped(cFFxProperty.numbers[1], cFFxProperty2.numbers[1], Mathf.InverseLerp(cFFxProperty.numbers[0], cFFxProperty2.numbers[0], t));
			}
			cFFxProperty = cFFxProperty2;
		}
		return cFFxProperty.numbers[1];
	}

	private static Color Tint(CFFxKey k, float t)
	{
		CFFxProperty[] array = (from p in k.properties
			where p.name == "Ck" && p.numbers.Length != 0
			orderby p.numbers[0]
			select p).ToArray();
		if (array.Length == 0)
		{
			return Color.white;
		}
		CFFxProperty cFFxProperty = array[0];
		CFFxProperty[] array2 = array;
		foreach (CFFxProperty cFFxProperty2 in array2)
		{
			if (t <= cFFxProperty2.numbers[0])
			{
				return Color.LerpUnclamped(ColorOf(cFFxProperty.rgba), ColorOf(cFFxProperty2.rgba), Mathf.InverseLerp(cFFxProperty.numbers[0], cFFxProperty2.numbers[0], t));
			}
			cFFxProperty = cFFxProperty2;
		}
		return ColorOf(cFFxProperty.rgba);
	}

	private Transform Find(string name)
	{
		if (!attachmentRoot)
		{
			return null;
		}
		return attachmentRoot.GetComponentsInChildren<Transform>(includeInactive: true).FirstOrDefault((Transform t) => string.Equals(t.name, name, StringComparison.OrdinalIgnoreCase) || string.Equals(t.name, "Socket_" + name, StringComparison.OrdinalIgnoreCase));
	}

	private static Material MakeMaterial(Texture texture, int blend, bool disableZ)
	{
		Material material = new Material(Shader.Find("CF/NativeEffect"));
		material.mainTexture = (texture ? texture : Texture2D.whiteTexture);
		material.SetFloat("_SrcBlend", blend switch
		{
			1 => 5f, 
			2 => 2f, 
			_ => 5f, 
		});
		material.SetFloat("_DstBlend", blend switch
		{
			1 => 1f, 
			2 => 0f, 
			_ => 10f, 
		});
		material.SetFloat("_ZTest", disableZ ? 8f : 4f);
		return material;
	}

	private Active Create(CFFxKey k)
	{
		Transform parent = Find(k.Text("AttachName")) ?? attachmentRoot ?? base.transform;
		if (k.linked && this.active.TryGetValue(k.linkID, out var value))
		{
			parent = (string.IsNullOrEmpty(k.linkNode) ? value.go.transform : (value.go.GetComponentsInChildren<Transform>(includeInactive: true).FirstOrDefault((Transform t) => t.name == k.linkNode) ?? value.go.transform));
		}
		CFFxProperty cFFxProperty = k.Property("Model");
		CFFxProperty cFFxProperty2 = k.Property("Sprite");
		CFFxProperty cFFxProperty3 = k.Property("Texture");
		GameObject gameObject;
		if (k.kind == "LTBModel" && (bool)cFFxProperty?.model)
		{
			gameObject = UnityEngine.Object.Instantiate(cFFxProperty.model, parent, worldPositionStays: false);
		}
		else if (k.kind == "Sprite" || k.kind == "FlareSpriteFX")
		{
			gameObject = GameObject.CreatePrimitive(PrimitiveType.Quad);
			UnityEngine.Object.Destroy(gameObject.GetComponent<Collider>());
			gameObject.transform.SetParent(parent, worldPositionStays: false);
		}
		else
		{
			if (!(k.kind == "ParticleSystem"))
			{
				return null;
			}
			gameObject = new GameObject(k.kind);
			gameObject.transform.SetParent(parent, worldPositionStays: false);
		}
		gameObject.name = "FXKey_" + k.id + "_" + k.kind;
		gameObject.transform.localPosition = k.Vector("Offset", Vector3.zero) * 0.01f;
		gameObject.transform.localRotation = Quaternion.identity;
		if (k.Combo("Facing", 2) == 1)
		{
			Vector3 forward = k.Vector("Normal", Vector3.forward);
			if (forward.sqrMagnitude > 1E-10f)
			{
				gameObject.transform.localRotation = Quaternion.LookRotation(forward, (Mathf.Abs(Vector3.Dot(forward.normalized, Vector3.up)) > 0.999f) ? Vector3.right : Vector3.up);
			}
		}
		if (k.Combo("UpdatePos") == 0)
		{
			gameObject.transform.SetParent(null, worldPositionStays: true);
		}
		Active active = new Active
		{
			key = k,
			go = gameObject,
			baseScale = gameObject.transform.localScale,
			baseRotation = gameObject.transform.localRotation
		};
		if (k.kind == "Sprite" || k.kind == "FlareSpriteFX")
		{
			Texture2D texture2D = cFFxProperty2?.frames?.FirstOrDefault((Texture2D t) => t) ?? cFFxProperty3?.texture;
			gameObject.GetComponent<Renderer>().sharedMaterial = MakeMaterial(texture2D, k.Combo("BlendMode"), k.Combo("DisableZ") == 1);
			if ((bool)texture2D)
			{
				active.baseScale = new Vector3((float)texture2D.width * 0.01f, (float)texture2D.height * 0.01f, 1f);
			}
		}
		if (k.kind == "LTBModel")
		{
			CFAllMeshSource[] componentsInChildren = gameObject.GetComponentsInChildren<CFAllMeshSource>(includeInactive: true);
			foreach (CFAllMeshSource cFAllMeshSource in componentsInChildren)
			{
				int num2 = ((cFAllMeshSource.textureSlots.Length != 0) ? cFAllMeshSource.textureSlots[0] : 0);
				CFFxProperty cFFxProperty4 = k.Property("Skin" + num2);
				CFFxProperty cFFxProperty5 = k.Property("SpriteSkin" + num2);
				Texture2D texture = cFFxProperty4?.texture ?? cFFxProperty5?.frames?.FirstOrDefault((Texture2D t) => t);
				string text = k.Text("RenderStyle" + cFAllMeshSource.renderStyle).ToLowerInvariant();
				int blend = (text.Contains("additive") ? 1 : (text.Contains("multiply") ? 2 : 0));
				cFAllMeshSource.GetComponent<Renderer>().sharedMaterial = MakeMaterial(texture, blend, disableZ: false);
			}
			CFNativeWeaponPlayer component = gameObject.GetComponent<CFNativeWeaponPlayer>();
			if ((bool)component)
			{
				string value2 = k.Text("AniName");
				if (!string.IsNullOrEmpty(value2))
				{
					component.Play(value2, repeat: true);
				}
			}
		}
		if (k.kind == "ParticleSystem")
		{
			ParticleSystem particleSystem = gameObject.AddComponent<ParticleSystem>();
			particleSystem.Stop(withChildren: true, ParticleSystemStopBehavior.StopEmittingAndClear);
			active.particles = particleSystem;
			ParticleSystem.MainModule main = particleSystem.main;
			main.duration = Mathf.Max(0.01f, k.end - k.start);
			main.loop = false;
			main.playOnAwake = false;
			main.simulationSpace = ((k.Combo("MoveParticlesWithSystem") != 1) ? ParticleSystemSimulationSpace.World : ParticleSystemSimulationSpace.Local);
			main.startLifetime = new ParticleSystem.MinMaxCurve(k.Number("MinParticleLifeSpan", 1f), k.Number("MaxParticleLifeSpan", 1f));
			main.startSpeed = 0f;
			main.maxParticles = 20000;
			main.startSize = new ParticleSystem.MinMaxCurve(Mathf.Abs(k.Number("MinRadius", 1f)) * 0.02f, Mathf.Abs(k.Number("MaxRadius", 1f)) * 0.02f);
			main.gravityModifier = (0f - k.Number("GravityAcceleration")) * 0.01f / 9.81f;
			ParticleSystem.ShapeModule shape = particleSystem.shape;
			shape.enabled = k.Combo("Type") != 1;
			shape.shapeType = ((k.Combo("Type") == 2) ? ParticleSystemShapeType.Circle : ((k.Combo("Type") == 3) ? ParticleSystemShapeType.Cone : ParticleSystemShapeType.Sphere));
			shape.radius = Mathf.Abs(k.Number("MaxRadius", 1f)) * 0.01f;
			ParticleSystem.EmissionModule emission = particleSystem.emission;
			emission.rateOverTime = k.Number("ParticlesPerEmission", 1f) / Mathf.Max(0.001f, k.Number("EmissionInterval", 0.1f));
			ParticleSystem.VelocityOverLifetimeModule velocityOverLifetime = particleSystem.velocityOverLifetime;
			velocityOverLifetime.enabled = true;
			Vector3 vector = k.Vector("MinParticleVelocity", Vector3.zero) * 0.01f;
			Vector3 vector2 = k.Vector("MaxParticleVelocity", Vector3.zero) * 0.01f;
			velocityOverLifetime.x = new ParticleSystem.MinMaxCurve(vector.x, vector2.x);
			velocityOverLifetime.y = new ParticleSystem.MinMaxCurve(vector.y, vector2.y);
			velocityOverLifetime.z = new ParticleSystem.MinMaxCurve(vector.z, vector2.z);
			velocityOverLifetime.space = ParticleSystemSimulationSpace.Local;
			ParticleSystem.ForceOverLifetimeModule forceOverLifetime = particleSystem.forceOverLifetime;
			forceOverLifetime.enabled = true;
			Vector3 vector3 = k.Vector("AdditionalAcceleration", Vector3.zero) * 0.01f;
			forceOverLifetime.x = vector3.x;
			forceOverLifetime.y = vector3.y;
			forceOverLifetime.z = vector3.z;
			particleSystem.GetComponent<ParticleSystemRenderer>().sharedMaterial = MakeMaterial(cFFxProperty3?.texture ?? cFFxProperty2?.frames?.FirstOrDefault((Texture2D t) => t), k.Combo("BlendMode"), disableZ: false);
			particleSystem.Play();
		}
		active.renderers = gameObject.GetComponentsInChildren<Renderer>(includeInactive: true);
		active.materials = active.renderers.SelectMany((Renderer r) => r.materials).ToArray();
		return active;
	}

	private void Update()
	{
		if (!definition)
		{
			return;
		}
		time += Time.deltaTime;
		CFFxKey[] keys = definition.keys;
		foreach (CFFxKey cFFxKey in keys)
		{
			bool flag = time >= cFFxKey.start && time < cFFxKey.end;
			if (flag && !this.active.ContainsKey(cFFxKey.id))
			{
				Active active = Create(cFFxKey);
				if (active != null)
				{
					this.active.Add(cFFxKey.id, active);
				}
			}
			if (!this.active.TryGetValue(cFFxKey.id, out var value))
			{
				continue;
			}
			value.go.SetActive(flag);
			if (!flag)
			{
				continue;
			}
			float num = Mathf.Max(0.001f, cFFxKey.end - cFFxKey.start);
			float num2 = time - cFFxKey.start;
			float t = Mathf.Repeat(num2 / num * (float)Mathf.Max(1, cFFxKey.repeats), 1f);
			Color color = Tint(cFFxKey, t);
			float num3 = Scale(cFFxKey, t);
			value.go.transform.localScale = value.baseScale * num3;
			Vector3 vector = cFFxKey.Vector("RotateAdd", Vector3.zero) * Time.deltaTime;
			value.spin = value.spin * Quaternion.AngleAxis(vector.z, Vector3.forward) * Quaternion.AngleAxis(vector.y, Vector3.up) * Quaternion.AngleAxis(vector.x, Vector3.right);
			if (cFFxKey.Combo("Facing", 2) == 0 && (bool)Camera.main)
			{
				value.go.transform.rotation = Camera.main.transform.rotation * value.spin;
			}
			else
			{
				value.go.transform.localRotation = value.baseRotation * value.spin;
			}
			CFFxProperty cFFxProperty = cFFxKey.Property("Sprite");
			Material[] materials = value.materials;
			foreach (Material material in materials)
			{
				material.color = color;
				if (cFFxProperty?.frames != null && cFFxProperty.frames.Length != 0)
				{
					material.mainTexture = cFFxProperty.frames[(int)(num2 * cFFxProperty.frameRate) % cFFxProperty.frames.Length];
				}
			}
		}
		if (time >= definition.duration)
		{
			if (loop)
			{
				Clear();
				time = 0f;
			}
			else
			{
				UnityEngine.Object.Destroy(base.gameObject);
			}
		}
	}

	private void Clear()
	{
		foreach (Active value in active.Values)
		{
			Material[] materials = value.materials;
			foreach (Material material in materials)
			{
				if ((bool)material)
				{
					UnityEngine.Object.Destroy(material);
				}
			}
			if ((bool)value.go)
			{
				UnityEngine.Object.Destroy(value.go);
			}
		}
		active.Clear();
	}

	private void OnDestroy()
	{
		Clear();
	}
}
