using UnityEngine;

namespace cowsins;

public class WeaponIdentification : MonoBehaviour
{
	private delegate void ReduceAmmoStyle();

	public Weapon_SO weapon;

	[Tooltip("Every weapon, excluding melee, must have a firePoint, which is the point where the bullet comes from.Just make an empty object, call it firePoint for organization purposes and attach it here. ")]
	public Transform[] FirePoint;

	[Tooltip("Optional. Reference to the point where bullet shells will be ejected. If left empty, the FirePoint will be used instead.")]
	public Transform shellEjectPoint;

	public Transform aimPoint;

	[HideInInspector]
	public int totalMagazines;

	[HideInInspector]
	public int magazineSize;

	[HideInInspector]
	public int bulletsLeftInMagazine;

	[HideInInspector]
	public int totalBullets;

	[SerializeField]
	private Transform headBone;

	[Tooltip("Defines the default attachments for your weapon. The first time you pick it up, these attachments will be equipped.")]
	[SerializeField]
	private DefaultAttachment defaultAttachments;

	[Tooltip("Defines all the attachments that can be equipped on your weapon.")]
	public CompatibleAttachments compatibleAttachments;

	private AttachmentStateManager attachmentStateManager;

	[HideInInspector]
	public Vector3 originalAimPointPos;

	[HideInInspector]
	public Vector3 originalAimPointRot;

	[HideInInspector]
	public float heatRatio;

	[HideInInspector]
	public bool isOverheated;

	private ReduceAmmoStyle reduceAmmo;

	private IShootStyle shootBehaviour;

	private Animator animator;

	public float damage;

	public float fireRate;

	public float baseSpread;

	public float baseAimSpread;

	public float aimSpeed;

	public float reloadTime;

	public float emptyReloadTime;

	public float weightMultiplier;

	public float camShakeAmount;

	public float penetrationAmount;

	public Vector3 aimingRotation;

	public Vector3 aimingOffset;

	public GameObject muzzleVFX;

	public AudioClip[] fireSFXs;

	private int[] cachedShotHashes;

	public Transform HeadBone => headBone;

	public Animator Animator => animator;

	public int CurrentShotIndex { get; private set; }

	public AttachmentStateManager AttachmentState => attachmentStateManager;

	private void OnEnable()
	{
		originalAimPointPos = aimPoint.localPosition;
		originalAimPointRot = aimPoint.localRotation.eulerAngles;
	}

	private void Awake()
	{
		animator = GetComponentInChildren<Animator>(includeInactive: true);
		if ((bool)animator)
		{
			animator.keepAnimatorStateOnDisable = true;
		}
		totalMagazines = weapon.totalMagazines;
		attachmentStateManager = new AttachmentStateManager(this, defaultAttachments, compatibleAttachments);
		if (weapon.reloadStyle == ReloadingStyle.defaultReload)
		{
			reduceAmmo = ReduceDefaultAmmo;
		}
		else
		{
			reduceAmmo = ReduceOverheatAmmo;
		}
		damage = weapon.damagePerBullet;
		fireRate = weapon.fireRate;
		baseSpread = (weapon.applyBulletSpread ? weapon.spreadAmount : 0f);
		baseAimSpread = (weapon.applyBulletSpread ? weapon.aimSpreadAmount : 0f);
		aimSpeed = weapon.aimingSpeed;
		reloadTime = weapon.reloadTime;
		emptyReloadTime = weapon.emptyReloadTime;
		weightMultiplier = weapon.weightMultiplier;
		camShakeAmount = weapon.camShakeAmount;
		penetrationAmount = weapon.penetrationAmount;
		aimingOffset = Vector3.zero;
		aimingRotation = weapon.aimingRotation;
		muzzleVFX = weapon.muzzleVFX;
		fireSFXs = weapon.audioSFX.shooting;
		magazineSize = weapon.magazineSize;
	}

	public void SetShootStyle(IShootStyle shootBehaviour)
	{
		this.shootBehaviour = shootBehaviour;
	}

	public void Shoot(float spread, float damageMultiplier, float shakeMultiplier)
	{
		PickNextShot();
		shootBehaviour?.Shoot(spread, damageMultiplier, shakeMultiplier);
	}

	public void ReduceAmmo()
	{
		reduceAmmo?.Invoke();
	}

	public void ReduceOverheatAmmo()
	{
		heatRatio += 1f / (float)magazineSize;
		if (heatRatio >= 1f)
		{
			isOverheated = true;
		}
	}

	public void ReduceDefaultAmmo()
	{
		if (!weapon.infiniteBullets)
		{
			bulletsLeftInMagazine -= weapon.ammoCostPerFire;
			if (bulletsLeftInMagazine < 0)
			{
				bulletsLeftInMagazine = 0;
			}
		}
	}

	public void PickNextShot()
	{
		CurrentShotIndex = Random.Range(0, weapon.amountOfShootAnimations);
	}

	public int GetCurrentShotAnimation()
	{
		if (cachedShotHashes == null || cachedShotHashes.Length != Mathf.Max(1, weapon.amountOfShootAnimations))
		{
			cachedShotHashes = new int[Mathf.Max(1, weapon.amountOfShootAnimations)];
			cachedShotHashes[0] = Animator.StringToHash("shooting");
			for (int i = 1; i < cachedShotHashes.Length; i++)
			{
				cachedShotHashes[i] = Animator.StringToHash("shooting" + (i + 1));
			}
		}
		if (weapon.amountOfShootAnimations <= 1)
		{
			return cachedShotHashes[0];
		}
		return cachedShotHashes[CurrentShotIndex];
	}

	public AudioClip GetFireSFX()
	{
		if (fireSFXs == null || fireSFXs.Length == 0)
		{
			return null;
		}
		if (fireSFXs.Length == weapon.amountOfShootAnimations && weapon.amountOfShootAnimations > 1)
		{
			return fireSFXs[CurrentShotIndex];
		}
		return fireSFXs[Random.Range(0, fireSFXs.Length)];
	}
}
