using System;
using System.Collections.Generic;

namespace CFBots;

[Serializable]
public sealed class CFCampProfile
{
	public int version = 1;

	public string scene;

	public List<CFCampRecord> points = new List<CFCampRecord>();
}
