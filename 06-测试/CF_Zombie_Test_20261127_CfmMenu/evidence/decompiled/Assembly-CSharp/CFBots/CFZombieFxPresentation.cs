using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace CFBots;

public static class CFZombieFxPresentation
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

	public static bool LegacyElectric(string name)
	{
		return name.StartsWith("pv_n_termi_", StringComparison.OrdinalIgnoreCase);
	}

	public static bool LegacyArmor(string name)
	{
		return name.StartsWith("pv_n_armornano_", StringComparison.OrdinalIgnoreCase);
	}

	public static bool LegacyGrand(string name)
	{
		return name.StartsWith("pv_n_grand_terminator_", StringComparison.OrdinalIgnoreCase);
	}

	public static CFHeroFxTimeline Adapt(CFHeroFxTimeline source)
	{
		if (source == null || (!LegacyElectric(source.name) && !LegacyArmor(source.name) && !LegacyGrand(source.name)))
		{
			return source;
		}
		bool electric = LegacyElectric(source.name);
		if (cache.TryGetValue(source, out var value))
		{
			return value;
		}
		value = new CFHeroFxTimeline
		{
			name = source.name,
			source = source.source,
			duration = source.duration,
			keys = source.keys.Select((CFHeroFxKey k) => k.PresentationCopy()).ToArray(),
			presentationAdapted = true
		};
		Dictionary<Material, Material> copies = new Dictionary<Material, Material>();
		CFHeroFxKey[] keys = value.keys;
		foreach (CFHeroFxKey cFHeroFxKey in keys)
		{
			if ((bool)cFHeroFxKey.model)
			{
				cFHeroFxKey.sourceSocketOrientation = true;
				cFHeroFxKey.follow = true;
			}
			cFHeroFxKey.material = Copy(cFHeroFxKey.material);
			cFHeroFxKey.materials = Array.ConvertAll(cFHeroFxKey.materials, Copy);
			if (electric && !(cFHeroFxKey.kind == "CamJitter"))
			{
				Keyframe[] keys2 = cFHeroFxKey.sizes.keys;
				for (int num2 = 0; num2 < keys2.Length; num2++)
				{
					Keyframe keyframe = keys2[num2];
					keyframe.value *= 2.5f;
					keyframe.inTangent *= 2.5f;
					keyframe.outTangent *= 2.5f;
					keys2[num2] = keyframe;
				}
				cFHeroFxKey.sizes = new AnimationCurve(keys2);
			}
		}
		cache[source] = value;
		return value;
		Material Copy(Material original)
		{
			if (!original)
			{
				return null;
			}
			if (copies.TryGetValue(original, out var value2))
			{
				return value2;
			}
			value2 = new Material(original)
			{
				name = original.name + " [Termi URP view]",
				hideFlags = HideFlags.DontSave
			};
			value2.SetFloat("_PresentationGain", electric ? 4f : 2.5f);
			copies[original] = value2;
			materials.Add(value2);
			return value2;
		}
	}
}
