using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CFBots;

[DefaultExecutionOrder(1950)]
public sealed class CFNanoUnityTransparency : MonoBehaviour
{
	private sealed class Entry
	{
		public Renderer renderer;

		public Material[] original;

		public Material[] copies;

		public ShadowCastingMode shadows;
	}

	public CFNanoActor actor;

	public bool firstPerson;

	private readonly List<Entry> entries = new List<Entry>();

	private float applied = 1f;

	private void Capture()
	{
		Renderer[] componentsInChildren = GetComponentsInChildren<Renderer>(includeInactive: true);
		foreach (Renderer renderer in componentsInChildren)
		{
			if (renderer is ParticleSystemRenderer || renderer is TrailRenderer || (bool)renderer.GetComponentInParent<CFHeroFxPlayback>() || (bool)renderer.GetComponentInParent<CFNanoUnityFxLifetime>() || (bool)renderer.GetComponentInParent<CFNanoUnityEffectTag>())
			{
				continue;
			}
			Material[] sharedMaterials = renderer.sharedMaterials;
			Material[] array = new Material[sharedMaterials.Length];
			for (int j = 0; j < sharedMaterials.Length; j++)
			{
				if ((bool)sharedMaterials[j])
				{
					Material material = (array[j] = new Material(sharedMaterials[j]));
					material.name = sharedMaterials[j].name + " [Unity Nano stealth]";
					if (sharedMaterials[j].shader.name.StartsWith("CF/"))
					{
						Texture value = (sharedMaterials[j].HasProperty("_MainTex") ? sharedMaterials[j].GetTexture("_MainTex") : sharedMaterials[j].mainTexture);
						material.shader = Shader.Find("Universal Render Pipeline/Unlit");
						material.SetTexture("_BaseMap", value);
						material.SetColor("_BaseColor", sharedMaterials[j].HasProperty("_Color") ? sharedMaterials[j].GetColor("_Color") : Color.white);
					}
					if (material.HasProperty("_Surface"))
					{
						material.SetFloat("_Surface", 1f);
					}
					if (material.HasProperty("_SrcBlend"))
					{
						material.SetFloat("_SrcBlend", 5f);
					}
					if (material.HasProperty("_DstBlend"))
					{
						material.SetFloat("_DstBlend", 10f);
					}
					if (material.HasProperty("_ZWrite"))
					{
						material.SetFloat("_ZWrite", 0f);
					}
					if (material.HasProperty("_AlphaToMask"))
					{
						material.SetFloat("_AlphaToMask", 0f);
					}
					material.SetShaderPassEnabled("DepthOnly", enabled: false);
					material.SetShaderPassEnabled("DepthNormalsOnly", enabled: false);
					material.SetShaderPassEnabled("ShadowCaster", enabled: false);
					material.SetOverrideTag("RenderType", "Transparent");
					material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
					material.renderQueue = 3000;
				}
			}
			entries.Add(new Entry
			{
				renderer = renderer,
				original = sharedMaterials,
				copies = array,
				shadows = renderer.shadowCastingMode
			});
			renderer.sharedMaterials = array;
		}
	}

	private void LateUpdate()
	{
		float num = CFNanoUnityRules.ViewAlpha(actor, firstPerson);
		if (Mathf.Approximately(num, applied))
		{
			return;
		}
		if (num >= 1f)
		{
			Restore();
			return;
		}
		if (entries.Count == 0)
		{
			Capture();
		}
		foreach (Entry entry in entries)
		{
			if (!entry.renderer)
			{
				continue;
			}
			for (int i = 0; i < entry.copies.Length; i++)
			{
				if (!entry.copies[i])
				{
					continue;
				}
				Material material = entry.original[i];
				if ((bool)material)
				{
					Color value = (material.HasProperty("_BaseColor") ? material.GetColor("_BaseColor") : (material.HasProperty("_Color") ? material.GetColor("_Color") : Color.white));
					value.a *= num;
					if (entry.copies[i].HasProperty("_BaseColor"))
					{
						entry.copies[i].SetColor("_BaseColor", value);
					}
					if (entry.copies[i].HasProperty("_Cutoff"))
					{
						entry.copies[i].SetFloat("_Cutoff", (material.HasProperty("_Cutoff") ? material.GetFloat("_Cutoff") : 0.5f) * num);
					}
				}
			}
			entry.renderer.shadowCastingMode = (((bool)actor && actor.IsPlayer && !firstPerson && !CFZombieThirdPerson.IsViewing(actor)) ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.Off);
		}
		applied = num;
	}

	private void Restore()
	{
		foreach (Entry entry in entries)
		{
			if ((bool)entry.renderer)
			{
				entry.renderer.sharedMaterials = entry.original;
				entry.renderer.shadowCastingMode = entry.shadows;
			}
			Material[] copies = entry.copies;
			foreach (Material material in copies)
			{
				if ((bool)material)
				{
					Object.Destroy(material);
				}
			}
		}
		entries.Clear();
		applied = 1f;
	}

	private void OnDisable()
	{
		Restore();
	}
}
