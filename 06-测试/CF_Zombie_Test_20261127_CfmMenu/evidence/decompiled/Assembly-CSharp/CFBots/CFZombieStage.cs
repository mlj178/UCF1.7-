using System;
using UnityEngine;

namespace CFBots;

[Serializable]
public sealed class CFZombieStage
{
	public int nanoType;

	public int nextType;

	public int skillId;

	public int ability;

	public int weaponIndex;

	public int addHP;

	public int skillCost;

	public int normalDamage;

	public int heavyDamage;

	public string resource;

	public string label;

	public string pose;

	public string source;

	public bool female;

	public GameObject body;

	public GameObject hands;

	public GameObject[] held = Array.Empty<GameObject>();

	public Texture2D passiveIcon;

	public Texture2D hpBackground;

	public Texture2D hpLine;

	public Sprite hpEffect;

	public Texture2D[] icons;

	public Texture2D[] keyIcons;

	public string[] keys;

	public float normalRate = 1f;

	public float heavyRate = 1f;

	public float normalReach = 3f;

	public float heavyReach = 3f;

	public int BehaviorSkill
	{
		get
		{
			switch (skillId)
			{
			case 110:
			case 111:
			case 112:
			case 113:
				return 1;
			case 114:
				return 3;
			case 116:
				return 56;
			case 117:
				return 89;
			case 118:
				return 10;
			case 119:
				return 77;
			default:
				return skillId;
			}
		}
	}

	public bool CanEvolve => nextType > 0;
}
