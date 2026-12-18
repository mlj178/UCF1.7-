using System.Collections.Generic;
using UnityEngine;

namespace CFBots;

public sealed class CFMasterTrailClarity : MonoBehaviour
{
	private readonly Dictionary<Material, Material> materials = new Dictionary<Material, Material>();

	private readonly HashSet<Renderer> touched = new HashSet<Renderer>();

	private void LateUpdate()
	{
		Renderer[] componentsInChildren = GetComponentsInChildren<Renderer>();
		foreach (Renderer renderer in componentsInChildren)
		{
			if (!touched.Add(renderer))
			{
				continue;
			}
			Material[] sharedMaterials = renderer.sharedMaterials;
			for (int j = 0; j < sharedMaterials.Length; j++)
			{
				Material material = sharedMaterials[j];
				if (!material)
				{
					continue;
				}
				if (!materials.TryGetValue(material, out var value))
				{
					value = new Material(material)
					{
						name = material.name + " [Master trail clarity]"
					};
					if (value.HasProperty("_PresentationGain"))
					{
						value.SetFloat("_PresentationGain", 2.8f);
					}
					if (value.HasProperty("_PresentationOpacity"))
					{
						value.SetFloat("_PresentationOpacity", 1.4f);
					}
					materials[material] = value;
				}
				sharedMaterials[j] = value;
			}
			renderer.sharedMaterials = sharedMaterials;
		}
	}

	private void OnDestroy()
	{
		foreach (Material value in materials.Values)
		{
			if ((bool)value)
			{
				Object.Destroy(value, 2f);
			}
		}
	}
}
