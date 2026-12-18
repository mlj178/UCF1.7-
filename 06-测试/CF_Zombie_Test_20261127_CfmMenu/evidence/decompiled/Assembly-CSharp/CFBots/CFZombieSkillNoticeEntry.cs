using System;

namespace CFBots;

[Serializable]
public sealed class CFZombieSkillNoticeEntry
{
	public int nanoType;

	public int slot;

	public int skillId;

	public int nameMsgId;

	public int descriptionMsgId;

	public string resource;

	public string nativeName;

	public string title;

	public string description;

	public string source;
}
