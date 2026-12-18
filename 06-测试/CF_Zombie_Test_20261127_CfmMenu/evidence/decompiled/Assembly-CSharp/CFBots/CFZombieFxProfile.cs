using System;

namespace CFBots;

[Serializable]
public sealed class CFZombieFxProfile
{
	public int nanoType;

	public int weaponIndex;

	public string source;

	public bool clawRibbon;

	public CFZombieFxBinding[] bindings = Array.Empty<CFZombieFxBinding>();
}
