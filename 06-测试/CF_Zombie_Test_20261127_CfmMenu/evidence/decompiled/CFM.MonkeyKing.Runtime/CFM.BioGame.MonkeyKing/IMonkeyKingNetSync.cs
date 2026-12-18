using UnityEngine;

namespace CFM.BioGame.MonkeyKing;

public interface IMonkeyKingNetSync
{
	void SendRequestCastSkill(int skillId, Vector3 currentPos);

	bool IsSkillActiveInServer(int expectedSkillId);
}
