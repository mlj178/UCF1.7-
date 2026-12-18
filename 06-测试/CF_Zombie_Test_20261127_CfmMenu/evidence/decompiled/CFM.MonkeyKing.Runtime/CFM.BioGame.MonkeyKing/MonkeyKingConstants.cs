using UnityEngine;

namespace CFM.BioGame.MonkeyKing;

public static class MonkeyKingConstants
{
	public const long RoleID_MonkeyKing = 20220001000L;

	public const int SkillID_JinguBang = 10022;

	public const int WeaponType_Melee = 3;

	public const int WeaponSubID_SunWuKong = 373;

	public const int RepulseFeedbackItemID = 10701053;

	public const int HudSkillEventID = 40094;

	public const float DefaultJumpInitSpeed = 7.3f;

	public const float DefaultNormalJumpSpeed = 4.6858f;

	public const float DefaultMonkeyGravity = -18.7f;

	public const float AntiFraudMonkeyGravity = -18.74f;

	public const float DefaultRepulseRadius = 5.2f;

	public const float DefaultRepulseDuration = 1.2f;

	public const float WeakNetProtectDelay = 0.7f;

	public const float HeavyAttackFxLifetime = 1.45f;

	public const float DeathFxLifetime = 3f;

	public const float CorpseHideDelay = 1.8f;

	public const float RepulseHudBadgeDuration = 1.5f;

	public static readonly Vector3 HeavyGround1POffset = new Vector3(0f, -0.34f, 0f);

	public static readonly Vector3 HeavyGround1PEuler = new Vector3(270f, 4.168f, 0f);

	public const float Weapon1PFov = 56f;

	public const float Weapon1PPitch = 3.5f;

	public const float BuffFovStart = 80f;

	public const float BuffFovTargetOrSpeed = 100f;

	public const float Spine1PitchWeight = 0.25f;

	public const float Spine2PitchWeight = 0.25f;

	public const float TorsoPitchWeight = 0.75f;
}
