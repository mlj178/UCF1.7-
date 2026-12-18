using System;
using System.Collections.Generic;
using UnityEngine;

namespace CFBots;

public static class CFNezhaFxPresentation
{
	private static readonly Dictionary<CFHeroFxTimeline, CFHeroFxTimeline> cache = new Dictionary<CFHeroFxTimeline, CFHeroFxTimeline>();

	private static readonly List<Material> materials = new List<Material>();

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void Reset()
	{
		foreach (Material material in materials)
		{
			if ((bool)material)
			{
				UnityEngine.Object.Destroy(material);
			}
		}
		materials.Clear();
		cache.Clear();
	}

	public static CFHeroFxTimeline Adapt(CFHeroFxTimeline source)
	{
		if (source == null || source.presentationAdapted)
		{
			return source;
		}
		string text = source.name ?? "";
		bool charge = text.StartsWith("pv_n_hero_nezha_spear_skill_", StringComparison.OrdinalIgnoreCase);
		bool charging = charge && (text.EndsWith("_1") || text.EndsWith("_2"));
		bool wave = text == "3rd_n_hero_nezha_blazewave_projectile" || text == "3rd_n_hero_nezha_blazewave_hit";
		bool flag = text == "3rd_n_hero_nezha_combustion_start" || text == "3rd_n_hero_nezha_combustion_loop" || text == "3rd_n_hero_nezha_combustion_debuff";
		if (text.IndexOf("hero_nezha", StringComparison.OrdinalIgnoreCase) < 0)
		{
			return source;
		}
		if (cache.TryGetValue(source, out var value))
		{
			return value;
		}
		float num = (flag ? 2f : (wave ? 2f : (charge ? 1.8f : 1f)));
		float gain = (wave ? 2f : (charge ? 1.8f : 1f));
		CFHeroFxTimeline cFHeroFxTimeline = new CFHeroFxTimeline
		{
			name = source.name,
			source = source.source,
			duration = source.duration,
			keys = new CFHeroFxKey[source.keys.Length],
			presentationAdapted = true,
			presentationAnchorScale = ((!flag) ? 1 : 2)
		};
		Dictionary<(Material, float), Material> copies = new Dictionary<(Material, float), Material>();
		for (int i = 0; i < source.keys.Length; i++)
		{
			CFHeroFxKey key = source.keys[i].PresentationCopy();
			cFHeroFxTimeline.keys[i] = key;
			if (key.kind != "CamJitter")
			{
				float num2 = ((charge && key.kind == "ParticleSystem") ? (((bool)key.material && key.material.name.IndexOf("FIRE", StringComparison.OrdinalIgnoreCase) >= 0) ? 6f : 2.5f) : num);
				Keyframe[] keys = key.sizes.keys;
				for (int j = 0; j < keys.Length; j++)
				{
					Keyframe keyframe = keys[j];
					keyframe.value *= num2;
					keyframe.inTangent *= num2;
					keyframe.outTangent *= num2;
					keys[j] = keyframe;
				}
				key.sizes = new AnimationCurve(keys)
				{
					preWrapMode = key.sizes.preWrapMode,
					postWrapMode = key.sizes.postWrapMode
				};
				if (flag)
				{
					key.offset *= 2f;
					key.radius *= 2f;
					key.innerRadius *= 2f;
					key.velocityMin *= 2f;
					key.velocityMax *= 2f;
					key.gravity *= 2f;
					key.additionalAcceleration *= 2f;
				}
				key.projectGroundFire = text == "3rd_n_hero_nezha_blazewave_projectile" && key.kind == "ParticleSystem" && !key.particlesMoveWithSystem;
				key.material = Copy(key.material, key);
				key.materials = Array.ConvertAll(key.materials, (Material m) => Copy(m, key));
			}
		}
		cache[source] = cFHeroFxTimeline;
		return cFHeroFxTimeline;
		Material Copy(Material original, CFHeroFxKey cFHeroFxKey)
		{
			if (!original)
			{
				return null;
			}
			Texture texture = original.GetTexture("_BaseMap");
			bool flag2 = (bool)texture && texture.name.IndexOf("fire", StringComparison.OrdinalIgnoreCase) >= 0;
			float num3 = 0f;
			GradientColorKey[] colorKeys = cFHeroFxKey.colors.colorKeys;
			for (int k = 0; k < colorKeys.Length; k++)
			{
				GradientColorKey gradientColorKey = colorKeys[k];
				num3 = Mathf.Max(num3, Mathf.Max(gradientColorKey.color.r, Mathf.Max(gradientColorKey.color.g, gradientColorKey.color.b)));
			}
			float num4 = (flag2 ? (1f / Mathf.Max(0.001f, num3)) : 1f);
			(Material, float) key2 = (original, num4);
			if (copies.TryGetValue(key2, out var value2))
			{
				return value2;
			}
			value2 = new Material(original)
			{
				name = original.name + " [Nezha URP presentation]",
				hideFlags = HideFlags.DontSave
			};
			if (value2.HasProperty("_PresentationGain"))
			{
				value2.SetFloat("_PresentationGain", gain);
			}
			if (value2.HasProperty("_PresentationOpacity"))
			{
				value2.SetFloat("_PresentationOpacity", wave ? 1.5f : (charge ? 1.25f : 1f));
			}
			if (flag2 && value2.HasProperty("_DenseFire") && !charging)
			{
				value2.SetFloat("_DenseFire", 1f);
				value2.SetFloat("_FireFadeNormalization", num4);
				value2.SetFloat("_PresentationGain", 1.15f);
				value2.SetFloat("_SrcBlend", 1f);
				value2.SetFloat("_DstBlend", 10f);
			}
			materials.Add(value2);
			copies[key2] = value2;
			return value2;
		}
	}
}
