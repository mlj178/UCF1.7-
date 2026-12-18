using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace CFBots;

[DefaultExecutionOrder(1510)]
public sealed class CFSourceModelParticleRenderer : MonoBehaviour
{
	private sealed class Instance
	{
		public GameObject root;

		public CFNativeWeaponPlayer[] players;

		public Renderer[] renderers;

		public float[] lengths;
	}

	private CFHeroFxKey key;

	private ParticleSystem system;

	private ParticleSystem.Particle[] particles;

	private readonly Dictionary<uint, Instance> models = new Dictionary<uint, Instance>();

	private readonly HashSet<uint> seen = new HashSet<uint>();

	private readonly List<uint> expired = new List<uint>();

	private MaterialPropertyBlock block;

	public int ActiveModels => models.Count;

	public void Initialize(CFHeroFxKey source, ParticleSystem ps)
	{
		key = source;
		system = ps;
		block = new MaterialPropertyBlock();
		particles = new ParticleSystem.Particle[ps.main.maxParticles];
	}

	private Instance Create()
	{
		GameObject gameObject = Object.Instantiate(key.model, base.transform, worldPositionStays: false);
		gameObject.name = "CF source model particle";
		CFNativeWeaponPlayer[] componentsInChildren = gameObject.GetComponentsInChildren<CFNativeWeaponPlayer>();
		float[] array = new float[componentsInChildren.Length];
		for (int i = 0; i < componentsInChildren.Length; i++)
		{
			CFSourceAnimation cFSourceAnimation = componentsInChildren[i].motion?.animations.FirstOrDefault((CFSourceAnimation a) => a.name == key.modelAnimation) ?? componentsInChildren[i].motion?.animations.FirstOrDefault();
			if (cFSourceAnimation != null)
			{
				componentsInChildren[i].Play(cFSourceAnimation.name);
				array[i] = ((cFSourceAnimation.times.Length != 0) ? ((float)cFSourceAnimation.times.Last() * 0.001f) : 0f);
			}
			componentsInChildren[i].enabled = false;
		}
		Transform[] componentsInChildren2 = gameObject.GetComponentsInChildren<Transform>();
		for (int num = 0; num < componentsInChildren2.Length; num++)
		{
			componentsInChildren2[num].gameObject.layer = base.gameObject.layer;
		}
		Renderer[] componentsInChildren3 = gameObject.GetComponentsInChildren<Renderer>();
		Renderer[] array2 = componentsInChildren3;
		foreach (Renderer renderer in array2)
		{
			if (renderer is SkinnedMeshRenderer skinnedMeshRenderer)
			{
				skinnedMeshRenderer.updateWhenOffscreen = true;
			}
			int valueOrDefault = (renderer.GetComponent<CFAllMeshSource>()?.textureSlots?.FirstOrDefault()).GetValueOrDefault();
			renderer.sharedMaterial = ((valueOrDefault < key.materials.Length && (bool)key.materials[valueOrDefault]) ? key.materials[valueOrDefault] : key.material);
			renderer.shadowCastingMode = ShadowCastingMode.Off;
			renderer.receiveShadows = false;
			CFNezhaFxTarget componentInParent = GetComponentInParent<CFNezhaFxTarget>();
			if ((bool)componentInParent && componentInParent.hideRenderers)
			{
				renderer.forceRenderingOff = true;
			}
		}
		return new Instance
		{
			root = gameObject,
			players = componentsInChildren,
			lengths = array,
			renderers = componentsInChildren3
		};
	}

	private void LateUpdate()
	{
		RefreshModels();
	}

	public void RefreshModels()
	{
		if (!system)
		{
			return;
		}
		int num = system.GetParticles(particles);
		seen.Clear();
		bool flag = system.main.simulationSpace == ParticleSystemSimulationSpace.Local;
		Vector3 forward = ((key.modelNormal.sqrMagnitude > 1E-05f) ? key.modelNormal.normalized : Vector3.forward);
		Quaternion quaternion = Quaternion.LookRotation(upwards: (Mathf.Abs(forward.y) > 0.9999f) ? Vector3.right : Vector3.up, forward: forward);
		Camera camera = GetComponentInParent<Camera>();
		if (!camera)
		{
			camera = Camera.main;
		}
		for (int i = 0; i < num; i++)
		{
			ParticleSystem.Particle particle = particles[i];
			seen.Add(particle.randomSeed);
			if (!models.TryGetValue(particle.randomSeed, out var value))
			{
				value = Create();
				models.Add(particle.randomSeed, value);
			}
			float num2 = particle.startLifetime - particle.remainingLifetime;
			value.root.transform.position = (flag ? base.transform.TransformPoint(particle.position) : particle.position);
			Quaternion quaternion2 = (flag ? base.transform.rotation : Quaternion.identity);
			if (key.facing == 1 && (bool)camera)
			{
				quaternion2 = camera.transform.rotation;
			}
			value.root.transform.rotation = quaternion2 * quaternion * Quaternion.Euler(particle.rotation3D);
			value.root.transform.localScale = Vector3.one * Mathf.Max(1E-05f, particle.GetCurrentSize(system));
			for (int j = 0; j < value.players.Length; j++)
			{
				float num3 = ((value.lengths[j] > 0f) ? (num2 % value.lengths[j]) : 0f);
				value.players[j].sourceTime = num3;
				value.players[j].Sample(num3);
			}
			block.Clear();
			Color value2 = particle.GetCurrentColor(system);
			block.SetColor("_MainColor", value2);
			block.SetColor("_BaseColor", value2);
			if (key.frames.Length != 0)
			{
				block.SetTexture("_BaseMap", key.frames[(int)(num2 * Mathf.Max(1f, key.fps)) % key.frames.Length]);
			}
			Renderer[] renderers = value.renderers;
			for (int k = 0; k < renderers.Length; k++)
			{
				renderers[k].SetPropertyBlock(block);
			}
		}
		expired.Clear();
		foreach (KeyValuePair<uint, Instance> model in models)
		{
			if (!seen.Contains(model.Key))
			{
				model.Value.root.SetActive(value: false);
				Object.Destroy(model.Value.root);
				expired.Add(model.Key);
			}
		}
		foreach (uint item in expired)
		{
			models.Remove(item);
		}
	}
}
