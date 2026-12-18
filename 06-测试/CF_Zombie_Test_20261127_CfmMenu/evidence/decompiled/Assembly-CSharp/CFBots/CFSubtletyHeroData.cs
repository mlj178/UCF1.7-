using UnityEngine;
using cowsins;

namespace CFBots;

public sealed class CFSubtletyHeroData : ScriptableObject
{
	public GameObject[] projectiles = new GameObject[3];

	public Weapon_SO[] weapons = new Weapon_SO[3];

	public AudioClip throwSound;

	public AudioClip hitSound;

	public AudioClip revengeCharge;

	public AudioClip revengeThrow;

	public AudioClip revengeReturn;

	public AudioClip revengeLoop;

	public AudioClip heroSelect;

	public AudioClip[] throwSounds = new AudioClip[3];

	public AudioClip[] hitSounds = new AudioClip[3];

	public AudioClip[] selectSounds = new AudioClip[3];

	public int[] capacities = new int[3] { 150, 10, 6 };

	public float normalDamage = 1500f;

	public float fireDamage = 1500f;

	public float iceDamage = 100f;

	public float fireRadius = 3f;

	public float iceRadius = 3f;

	public float throwSpeed = 160f;

	public float[] throwSpeeds = new float[3] { 160f, 170f, 170f };

	public float[] lifetimes = new float[3] { 3f, 1.8f, 1.8f };

	public float normalAnimRate = 1.3f;

	public float viewFov = 50f;

	public Vector3 viewOffset = new Vector3(0.00559998f, -0.02469998f, 0.00919996f);

	public Vector3 viewEuler = new Vector3(-10.71431f, -4.010705f, 0f);

	public float freezeSeconds = 5f;

	public int freezeReleaseHits = 10;

	public float revengeCooldown = 10f;

	public float chargeMin = 1f;

	public float chargeMax = 5f;

	public float chargeMoveScale = 0.5f;

	public float revengeDamage = 210f;

	public float chargeDamageRate = 1.3f;

	public float revengeSpeed = 35f;

	public float revengeRadius = 1.1f;

	public float outboundMin = 3f;

	public float outboundMax = 6f;

	public float returnCooldown = 3f;

	public static CFSubtletyHeroData Load()
	{
		return Resources.Load<CFSubtletyHeroData>("CFSubtletyHeroData");
	}
}
