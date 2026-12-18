using System;
using UnityEngine;
using cowsins;

namespace CFBots;

[Serializable]
public class CFNanoHeroProfile
{
	public CFNanoHeroKind kind;

	public string label;

	public string source;

	public string pose;

	public string attackSuffix;

	public string skillClip;

	public string skillHint;

	public GameObject body;

	public GameObject hands;

	public GameObject held;

	public GameObject sentry;

	public CFArmModelSkin arms;

	public Material armMaterial;

	public Material handMaterial;

	public AudioClip projectileSound;

	public AudioClip impactSound;

	public AudioClip utilitySound;

	public AudioClip[] swings;

	public float normalRate = 1f;

	public float heavyRate = 1f;

	public float damage = 2500f;

	public float heavyDamage = 5000f;

	public float cooldown = 15f;

	public GameObject[] alternateHands;

	public GameObject[] alternateHeld;

	public GameObject skillHands;

	public GameObject utilityHands;

	public GameObject skillHeld;

	public GameObject utilityHeld;

	public GameObject projectileModel;

	public string alternatePose;

	public bool alternateRanged;

	public bool sniper;

	public int capacity = 60;

	public int pellets = 1;

	public float gunDamage = 180f;

	public float fireInterval = 0.1f;

	public float knockback;

	public float meleeReach = 4f;

	public bool female;

	public Weapon_SO weapon;

	public Weapon_SO alternateWeapon;

	public bool ranged;

	public bool magic;
}
