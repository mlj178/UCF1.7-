using System;

namespace CFBots;

[Serializable]
public class CFHeroFxTimeline
{
	public bool presentationAdapted;

	public float presentationAnchorScale = 1f;

	public string name;

	public string source;

	public float duration;

	public CFHeroFxKey[] keys;
}
