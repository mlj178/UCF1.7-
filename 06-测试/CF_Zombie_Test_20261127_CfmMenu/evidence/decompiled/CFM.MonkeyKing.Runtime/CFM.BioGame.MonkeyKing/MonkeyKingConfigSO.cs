using System;
using System.Collections.Generic;
using UnityEngine;

namespace CFM.BioGame.MonkeyKing;

[CreateAssetMenu(fileName = "MonkeyKingConfig", menuName = "CFM Port/Monkey King Config", order = 1)]
public class MonkeyKingConfigSO : ScriptableObject
{
	[Serializable]
	public struct VfxAssetEntry
	{
		public MonkeyKingAssetID AssetID;

		public GameObject Prefab;
	}

	[Serializable]
	public struct SoundAssetEntry
	{
		public MonkeyKingSoundID SoundID;

		public string WwiseEventName;

		public AudioClip[] Variations;
	}

	[Header("1. Movement & Custom MonkeyJump Physics (ARM64 Exact)")]
	public float MoveSpeed = 7.2f;

	public float SprintMultiplier = 1.28f;

	[Tooltip("m_Old_InitialVerticalSpeed (+0x18cc) = 4.6858 m/s")]
	public float NormalJumpSpeed = 4.6858f;

	public float NormalGravity = -13.5f;

	[Tooltip("m_MonkeyJumpInitSpeed (+0x18c4) = 7.3 m/s")]
	public float MonkeyJumpInitSpeed = 7.3f;

	[Tooltip("m_MonkeyJumpGravity (+0x18c8) = -18.7 m/s^2")]
	public float MonkeyJumpGravity = -18.7f;

	[Header("2. Skill JinguBang (ID = 10022 / 0x2726)")]
	public float SkillActiveDuration = 3.5f;

	public float SkillCooldown = 15f;

	[Tooltip("m_MonkeyJumpRepulseRadius (+0x04) = 5.2m")]
	public float SlamRepulseRadius = 5.2f;

	[Tooltip("m_MonkeyJumpRepulseDuration (+0x08) = 1.2s")]
	public float SlamRepulseDuration = 1.2f;

	public float SlamRepulsePeakSpeed = 16f;

	public float SlamMaxDamage = 2800f;

	public float SlamMinDamageRatio = 0.45f;

	[Tooltip("StartProtectSkill_WeakNet_Timer = 0.7s")]
	public float WeakNetProtectTimeout = 0.7f;

	[Header("3. JinGuBang Melee Combat (MeleeWeapon_422_SunWuKong)")]
	public float LightAttackRange = 3.6f;

	public float LightAttackRadius = 0.65f;

	public float LightAttack1Damage = 950f;

	public float LightAttack2Damage = 1150f;

	public float LightAttackInterval = 0.52f;

	public float ComboResetWindow = 1.1f;

	public float HeavyAttackRange = 4.3f;

	public float HeavyAttackRadius = 0.95f;

	public float HeavyAttackDamage = 2400f;

	public float HeavyAttackWindup = 0.36f;

	public float HeavyAttackInterval = 1.15f;

	[Header("4. Camera FOV & 3P Spine Aiming")]
	public float DefaultWorldFov = 65f;

	public float AccelBuffFovFrom = 80f;

	public float AccelBuffFovChangeRate = 100f;

	public float Spine1PitchFactor = 0.25f;

	public float Spine2PitchFactor = 0.25f;

	public float TorsoPitchFactor = 0.75f;

	[Header("5. Quality & Lifetimes")]
	public bool SimulateLowQualitySetting;

	public float HeavyAttackFxLifetime = 1.45f;

	public float DeathFxLifetime = 3f;

	public float CorpseHideDelay = 1.8f;

	public float RepulseHudBadgeDuration = 1.5f;

	[Header("6. Optional Real CFM Prefab Overrides (Drop-in Ready)")]
	[Tooltip("100001085 Bio_MonkeyKing_1P")]
	public GameObject Avatar1PPrefab;

	[Tooltip("100001086 Bio_MonkeyKing_3P")]
	public GameObject Avatar3PPrefab;

	[Tooltip("200201583 CF_SunWuKong_W_1P_Go.prefab")]
	public GameObject Weapon1PPrefab;

	[Tooltip("200201584 CF_SunWuKong_W_3P_Go.prefab")]
	public GameObject Weapon3PPrefab;

	[Header("7. Optional Real CFM VFX & Decal Prefabs (Auto-Procedural if Empty)")]
	public List<VfxAssetEntry> VfxOverrides = new List<VfxAssetEntry>();

	[Header("8. Optional Real CFM Wwise / AudioClip Overrides (Auto-Synth if Empty)")]
	public List<SoundAssetEntry> SoundOverrides = new List<SoundAssetEntry>();

	public GameObject GetVfxPrefab(MonkeyKingAssetID id)
	{
		for (int i = 0; i < VfxOverrides.Count; i++)
		{
			if (VfxOverrides[i].AssetID == id && VfxOverrides[i].Prefab != null)
			{
				return VfxOverrides[i].Prefab;
			}
		}
		return null;
	}

	public AudioClip GetRandomAudioClip(MonkeyKingSoundID id)
	{
		for (int i = 0; i < SoundOverrides.Count; i++)
		{
			if (SoundOverrides[i].SoundID == id && SoundOverrides[i].Variations != null && SoundOverrides[i].Variations.Length != 0)
			{
				AudioClip[] variations = SoundOverrides[i].Variations;
				return variations[UnityEngine.Random.Range(0, variations.Length)];
			}
		}
		return null;
	}
}
