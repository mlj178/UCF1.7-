using System;
using UnityEngine;

namespace cowsins;

[Serializable]
public class BulletHoleImpactEntry
{
	public string layerName;

	public GameObject bulletHoleImpact;

	[HideInInspector]
	public int cachedLayerIndex = -1;
}
