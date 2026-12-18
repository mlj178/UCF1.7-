using System;

namespace CFBots;

[Serializable]
public sealed class CFLocalizationEntry
{
	public string id;

	public string source;

	public string vi;

	public string en;

	public string zh;

	public string[] placeholders;

	public string[] sites;
}
