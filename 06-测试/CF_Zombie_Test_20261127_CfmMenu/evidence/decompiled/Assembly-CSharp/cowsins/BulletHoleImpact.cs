using System;
using System.Collections.Generic;
using UnityEngine;

namespace cowsins;

[Serializable]
public class BulletHoleImpact
{
	public GameObject defaultImpact;

	public List<BulletHoleImpactEntry> bulletHoleImpact = new List<BulletHoleImpactEntry>();
}
