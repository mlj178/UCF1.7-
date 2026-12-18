using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using cowsins;

namespace CFBots;

public class CFHeroFxPlayback : MonoBehaviour
{
	private sealed class Live
	{
		public CFHeroFxKey key;

		public GameObject go;

		public Transform anchor;

		public Renderer[] renderers;

		public ParticleSystem ps;

		public CFSourceParticleEmitter emitter;

		public CFSourceModelFx modelFx;

		public CFSourceCameraJitter jitter;

		public int spawnedFrame;

		public float sampledClock;
	}

	public CFHeroFxTimeline timeline;

	public Transform attachmentRoot;

	public float playbackRate = 1f;

	public bool repeat;

	private float clock;

	private readonly Dictionary<int, Live> live = new Dictionary<int, Live>();

	private static MaterialPropertyBlock block;

	private static Mesh billboardMesh;

	private readonly Dictionary<string, Transform> anchors = new Dictionary<string, Transform>(StringComparer.OrdinalIgnoreCase);

	public int ActiveKeys => live.Count;

	public int MissingAttachments { get; private set; }

	private Vector3 AnchorPoint(Transform anchor, CFHeroFxKey key)
	{
		return attachmentRoot.position + (anchor.position - attachmentRoot.position) * timeline.presentationAnchorScale + anchor.TransformVector(key.offset * 0.01f);
	}

	private void Update()
	{
		if (!PauseMenu.isPaused)
		{
			Advance(Time.deltaTime);
		}
	}

	public void Advance(float seconds)
	{
		if (timeline == null)
		{
			UnityEngine.Object.Destroy(base.gameObject);
			return;
		}
		float previous = clock;
		clock += Mathf.Max(0f, seconds) * Mathf.Max(0.01f, playbackRate);
		Evaluate(previous);
		if ((clock > timeline.duration && live.Values.Any((Live i) => i != null && i.spawnedFrame == Time.frameCount)) || !(clock > timeline.duration))
		{
			return;
		}
		if (repeat)
		{
			foreach (Live value in live.Values)
			{
				Release(value);
			}
			live.Clear();
			clock = 0f;
			Evaluate(0f);
		}
		else
		{
			UnityEngine.Object.Destroy(base.gameObject);
		}
	}

	private void Evaluate(float previous)
	{
		if (timeline?.keys == null)
		{
			return;
		}
		for (int i = 0; i < timeline.keys.Length; i++)
		{
			CFHeroFxKey cFHeroFxKey = timeline.keys[i];
			if (cFHeroFxKey == null)
			{
				continue;
			}
			bool num = clock >= cFHeroFxKey.start && clock <= cFHeroFxKey.end;
			bool flag = previous <= cFHeroFxKey.start && clock >= cFHeroFxKey.start;
			if (num || flag)
			{
				if (!live.TryGetValue(i, out var value))
				{
					value = Spawn(cFHeroFxKey);
					live[i] = value;
				}
				if (value != null)
				{
					Sample(value, (clock > cFHeroFxKey.end && value.spawnedFrame == Time.frameCount) ? 0.5f : Mathf.Clamp01((clock - cFHeroFxKey.start) / Mathf.Max(0.001f, cFHeroFxKey.end - cFHeroFxKey.start)));
				}
			}
			if (clock > cFHeroFxKey.end && live.TryGetValue(i, out var value2) && (value2 == null || value2.spawnedFrame != Time.frameCount))
			{
				Release(value2);
				live.Remove(i);
			}
		}
	}

	private void Release(Live item)
	{
		if (!(item?.go == null))
		{
			if ((bool)item.emitter)
			{
				item.emitter.Retire();
			}
			else if ((bool)item.ps)
			{
				item.ps.Stop(withChildren: true, ParticleSystemStopBehavior.StopEmitting);
				item.go.transform.SetParent(null, worldPositionStays: true);
				UnityEngine.Object.Destroy(item.go, Mathf.Max(0.01f, item.key.lifeMax));
			}
			else
			{
				UnityEngine.Object.Destroy(item.go);
			}
		}
	}

	public void Finish()
	{
		foreach (Live value in live.Values)
		{
			Release(value);
		}
		live.Clear();
		base.enabled = false;
		UnityEngine.Object.Destroy(base.gameObject);
	}

	private Live Spawn(CFHeroFxKey k)
	{
		if (k.kind == "CamJitter" && !k.sourceCameraJitter)
		{
			return null;
		}
		Transform value = attachmentRoot;
		if (!attachmentRoot)
		{
			return null;
		}
		if (k.positionMode >= 3 && !string.IsNullOrWhiteSpace(k.attach))
		{
			string attach = k.attach.Trim();
			if (!anchors.TryGetValue(attach, out value))
			{
				value = attachmentRoot.GetComponentsInChildren<Transform>(includeInactive: true).FirstOrDefault((Transform t) => string.Equals(t.name.Trim(), attach, StringComparison.OrdinalIgnoreCase) || string.Equals(t.name.Trim(), "Socket_" + attach, StringComparison.OrdinalIgnoreCase));
				anchors[attach] = value;
			}
			if (!value)
			{
				MissingAttachments++;
				if (!k.sourceAttachmentFallback)
				{
					return null;
				}
				value = attachmentRoot;
			}
		}
		GameObject gameObject = new GameObject("CF source " + k.kind);
		gameObject.layer = attachmentRoot.gameObject.layer;
		gameObject.transform.SetParent(base.transform, worldPositionStays: false);
		if ((bool)value)
		{
			gameObject.transform.position = AnchorPoint(value, k);
			gameObject.transform.rotation = value.rotation * Quaternion.Euler(k.rotation);
		}
		Live live = new Live
		{
			key = k,
			go = gameObject,
			anchor = value,
			spawnedFrame = Time.frameCount,
			sampledClock = clock
		};
		Renderer[] componentsInChildren2;
		if (k.kind == "ParticleSystem" || k.kind == "ModelParticleSystem")
		{
			ParticleSystem particleSystem = gameObject.AddComponent<ParticleSystem>();
			particleSystem.Stop(withChildren: true, ParticleSystemStopBehavior.StopEmittingAndClear);
			ParticleSystem.MainModule main = particleSystem.main;
			main.loop = true;
			main.playOnAwake = false;
			main.duration = Mathf.Max(0.05f, k.end - k.start);
			main.startLifetime = new ParticleSystem.MinMaxCurve(Mathf.Max(0.01f, k.lifeMin), Mathf.Max(0.01f, k.lifeMax));
			main.startSize = (k.sourceParticleGeometry ? 0.04f : 0.01f);
			main.startSpeed = 0f;
			main.simulationSpeed = Mathf.Max(0.01f, playbackRate);
			main.maxParticles = 96;
			main.simulationSpace = ((!k.follow) ? ParticleSystemSimulationSpace.World : ParticleSystemSimulationSpace.Local);
			main.gravityModifier = (k.sourceParticleGeometry ? 0f : (k.gravity / 981f));
			ParticleSystem.EmissionModule emission = particleSystem.emission;
			emission.rateOverTime = Mathf.Clamp((float)k.count / Mathf.Max(0.005f, k.interval), 1f, 1500f);
			ParticleSystem.ShapeModule shape = particleSystem.shape;
			shape.shapeType = ParticleSystemShapeType.Sphere;
			shape.radius = Mathf.Max(0.0001f, k.radius * 0.01f);
			ParticleSystem.VelocityOverLifetimeModule velocityOverLifetime = particleSystem.velocityOverLifetime;
			velocityOverLifetime.enabled = true;
			velocityOverLifetime.x = new ParticleSystem.MinMaxCurve(k.velocityMin.x * 0.01f, k.velocityMax.x * 0.01f);
			velocityOverLifetime.y = new ParticleSystem.MinMaxCurve(k.velocityMin.y * 0.01f, k.velocityMax.y * 0.01f);
			velocityOverLifetime.z = new ParticleSystem.MinMaxCurve(k.velocityMin.z * 0.01f, k.velocityMax.z * 0.01f);
			ParticleSystem.ColorOverLifetimeModule colorOverLifetime = particleSystem.colorOverLifetime;
			colorOverLifetime.enabled = true;
			colorOverLifetime.color = k.colors;
			ParticleSystem.SizeOverLifetimeModule sizeOverLifetime = particleSystem.sizeOverLifetime;
			sizeOverLifetime.enabled = true;
			sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, k.sizes);
			ParticleSystemRenderer component = particleSystem.GetComponent<ParticleSystemRenderer>();
			component.sharedMaterial = k.material;
			component.shadowCastingMode = ShadowCastingMode.Off;
			component.receiveShadows = false;
			if (k.kind == "ModelParticleSystem" && (bool)k.model && !k.sourceParticleGeometry)
			{
				Mesh mesh = k.model.GetComponentInChildren<SkinnedMeshRenderer>()?.sharedMesh ?? k.model.GetComponentInChildren<MeshFilter>()?.sharedMesh;
				if ((bool)mesh)
				{
					component.renderMode = ParticleSystemRenderMode.Mesh;
					component.mesh = mesh;
					main.startSize = 1f;
				}
			}
			live.ps = particleSystem;
			if (k.nativeParticles)
			{
				main.simulationSpace = ((!k.particlesMoveWithSystem) ? ParticleSystemSimulationSpace.World : ParticleSystemSimulationSpace.Local);
				main.maxParticles = Mathf.Clamp(Mathf.CeilToInt((float)k.count * Mathf.Max(0.01f, k.lifeMax) / Mathf.Max(0.001f, k.interval)) + k.count * 2, 96, 4096);
				emission.enabled = false;
				shape.enabled = false;
				velocityOverLifetime.enabled = false;
				if (k.rotateParticles)
				{
					main.startRotation = new ParticleSystem.MinMaxCurve(0f, MathF.PI * 2f);
					ParticleSystem.RotationOverLifetimeModule rotationOverLifetime = particleSystem.rotationOverLifetime;
					rotationOverLifetime.enabled = true;
					rotationOverLifetime.z = new ParticleSystem.MinMaxCurve(Mathf.Min(k.minAngularVelocity, k.maxAngularVelocity), Mathf.Max(k.minAngularVelocity, k.maxAngularVelocity));
				}
				if (k.additionalAcceleration.sqrMagnitude > 0f || (k.sourceParticleGeometry && Mathf.Abs(k.gravity) > 1E-05f))
				{
					ParticleSystem.ForceOverLifetimeModule forceOverLifetime = particleSystem.forceOverLifetime;
					forceOverLifetime.enabled = true;
					forceOverLifetime.space = ParticleSystemSimulationSpace.World;
					forceOverLifetime.x = k.additionalAcceleration.x * 0.01f;
					forceOverLifetime.y = (k.additionalAcceleration.y + (k.sourceParticleGeometry ? k.gravity : 0f)) * 0.01f;
					forceOverLifetime.z = k.additionalAcceleration.z * 0.01f;
				}
			}
			if (k.sourceParticleGeometry && k.kind == "ModelParticleSystem" && (bool)k.model)
			{
				main.startSize = 1f;
				component.enabled = false;
				gameObject.AddComponent<CFSourceModelParticleRenderer>().Initialize(k, particleSystem);
			}
			particleSystem.Play();
			if (k.nativeParticles)
			{
				live.emitter = gameObject.AddComponent<CFSourceParticleEmitter>();
				live.emitter.Initialize(k, particleSystem);
			}
		}
		else if (k.kind == "CamJitter")
		{
			live.jitter = gameObject.AddComponent<CFSourceCameraJitter>();
			live.jitter.Initialize(k, gameObject.transform.position);
		}
		else if (k.kind == "PolyTrail")
		{
			TrailRenderer trailRenderer = gameObject.AddComponent<TrailRenderer>();
			trailRenderer.sharedMaterial = k.material;
			trailRenderer.time = 0.18f;
			trailRenderer.widthMultiplier = 0.008f;
			trailRenderer.emitting = true;
			trailRenderer.colorGradient = k.colors;
			trailRenderer.shadowCastingMode = ShadowCastingMode.Off;
		}
		else if ((bool)k.model)
		{
			GameObject gameObject2 = UnityEngine.Object.Instantiate(k.model, gameObject.transform, worldPositionStays: false);
			CFNativeWeaponPlayer[] componentsInChildren = gameObject2.GetComponentsInChildren<CFNativeWeaponPlayer>();
			foreach (CFNativeWeaponPlayer obj in componentsInChildren)
			{
				obj.Play(obj.motion.animations.FirstOrDefault()?.name ?? "", repeat: true);
			}
			componentsInChildren2 = gameObject2.GetComponentsInChildren<Renderer>();
			foreach (Renderer obj2 in componentsInChildren2)
			{
				int valueOrDefault = (obj2.GetComponent<CFAllMeshSource>()?.textureSlots?.FirstOrDefault()).GetValueOrDefault();
				obj2.sharedMaterial = ((k.materials != null && valueOrDefault < k.materials.Length && (bool)k.materials[valueOrDefault]) ? k.materials[valueOrDefault] : k.material);
			}
			if (k.sourceModelTransform)
			{
				live.modelFx = gameObject.AddComponent<CFSourceModelFx>();
				live.modelFx.Initialize(k, (k.sourceSocketOrientation && (bool)value) ? value : attachmentRoot);
			}
		}
		else if ((bool)k.material)
		{
			if (!billboardMesh)
			{
				billboardMesh = new Mesh
				{
					name = "CF effect visual quad"
				};
				billboardMesh.vertices = new Vector3[4]
				{
					new Vector3(-0.5f, -0.5f, 0f),
					new Vector3(0.5f, -0.5f, 0f),
					new Vector3(-0.5f, 0.5f, 0f),
					new Vector3(0.5f, 0.5f, 0f)
				};
				billboardMesh.uv = new Vector2[4]
				{
					Vector2.zero,
					Vector2.right,
					Vector2.up,
					Vector2.one
				};
				billboardMesh.triangles = new int[6] { 0, 2, 1, 2, 3, 1 };
				billboardMesh.colors = Enumerable.Repeat(Color.white, 4).ToArray();
				billboardMesh.RecalculateNormals();
				billboardMesh.RecalculateBounds();
			}
			GameObject obj3 = new GameObject("Quad", typeof(MeshFilter), typeof(MeshRenderer));
			obj3.transform.SetParent(gameObject.transform, worldPositionStays: false);
			obj3.GetComponent<MeshFilter>().sharedMesh = billboardMesh;
			obj3.GetComponent<MeshRenderer>().sharedMaterial = k.material;
		}
		Transform[] componentsInChildren3 = gameObject.GetComponentsInChildren<Transform>();
		for (int num = 0; num < componentsInChildren3.Length; num++)
		{
			componentsInChildren3[num].gameObject.layer = gameObject.layer;
		}
		live.renderers = gameObject.GetComponentsInChildren<Renderer>();
		componentsInChildren2 = live.renderers;
		foreach (Renderer renderer in componentsInChildren2)
		{
			if (timeline.presentationAdapted && renderer is SkinnedMeshRenderer skinnedMeshRenderer)
			{
				skinnedMeshRenderer.updateWhenOffscreen = true;
			}
			renderer.shadowCastingMode = ShadowCastingMode.Off;
			renderer.receiveShadows = false;
		}
		return live;
	}

	private void Sample(Live item, float t)
	{
		CFHeroFxKey key = item.key;
		Transform transform = item.go.transform;
		if ((bool)item.jitter)
		{
			item.jitter.SetStrength(key.sizes.Evaluate(t));
		}
		if ((bool)item.modelFx)
		{
			t = item.modelFx.Sample(Mathf.Max(0f, clock - key.start), t);
		}
		if (key.follow && (bool)item.anchor)
		{
			transform.position = AnchorPoint(item.anchor, key);
			if (!item.modelFx)
			{
				transform.rotation = item.anchor.rotation * Quaternion.Euler(key.rotation);
			}
		}
		if ((bool)item.emitter)
		{
			item.emitter.Advance(Mathf.Max(0f, clock - item.sampledClock));
			item.sampledClock = clock;
		}
		if ((key.kind == "Sprite" || key.kind == "FlareSpriteFX") && key.facing == 0 && (bool)Camera.main)
		{
			transform.rotation = Camera.main.transform.rotation * Quaternion.Euler(key.rotation);
		}
		float num = Mathf.Max(1E-05f, key.sizes.Evaluate(t));
		if (!item.ps)
		{
			if (key.sourceSpriteDimensions && key.kind == "Sprite")
			{
				Texture2D texture2D = key.frames.FirstOrDefault() ?? (key.material ? (key.material.GetTexture("_BaseMap") as Texture2D) : null);
				transform.localScale = (texture2D ? new Vector3(num * 0.01f * (float)texture2D.width, num * 0.01f * (float)texture2D.height, 1f) : (Vector3.one * num * 0.01f));
			}
			else
			{
				transform.localScale = Vector3.one * (key.model ? num : (num * 0.01f));
			}
		}
		if (block == null)
		{
			block = new MaterialPropertyBlock();
		}
		block.Clear();
		block.SetColor("_BaseColor", key.colors.Evaluate(t));
		block.SetColor("_MainColor", key.colors.Evaluate(t));
		if (key.frames != null && key.frames.Length != 0)
		{
			block.SetTexture("_BaseMap", key.frames[Mathf.Min(key.frames.Length - 1, (int)((clock - key.start) * Mathf.Max(1f, key.fps)) % key.frames.Length)]);
		}
		if ((bool)item.ps)
		{
			block.SetColor("_BaseColor", Color.white);
			block.SetColor("_MainColor", Color.white);
		}
		Renderer[] renderers = item.renderers;
		for (int i = 0; i < renderers.Length; i++)
		{
			renderers[i].SetPropertyBlock(block);
		}
	}

	public static CFHeroFxPlayback Play(CFHeroFxTimeline timeline, Transform root, bool loop = false, float rate = 1f)
	{
		if (timeline == null || !root)
		{
			return null;
		}
		GameObject obj = new GameObject("CF FX " + timeline.name);
		obj.transform.SetParent(root, worldPositionStays: false);
		CFHeroFxPlayback cFHeroFxPlayback = obj.AddComponent<CFHeroFxPlayback>();
		cFHeroFxPlayback.timeline = CFNezhaFxPresentation.Adapt(timeline);
		cFHeroFxPlayback.attachmentRoot = root;
		cFHeroFxPlayback.repeat = loop;
		cFHeroFxPlayback.playbackRate = rate;
		cFHeroFxPlayback.Evaluate(0f);
		return cFHeroFxPlayback;
	}
}
