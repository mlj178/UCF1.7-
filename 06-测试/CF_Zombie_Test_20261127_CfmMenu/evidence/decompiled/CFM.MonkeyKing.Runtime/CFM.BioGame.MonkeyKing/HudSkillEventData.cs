using System;

namespace CFM.BioGame.MonkeyKing;

[Serializable]
public struct HudSkillEventData
{
	public ulong PlayerID;

	public int SkillID;

	public bool IsActive;

	public float StartRealtime;

	public float Duration;

	public float Cooldown;
}
