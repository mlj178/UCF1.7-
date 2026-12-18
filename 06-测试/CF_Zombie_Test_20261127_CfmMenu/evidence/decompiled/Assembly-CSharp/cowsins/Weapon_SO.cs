using UnityEngine;

namespace cowsins;

[CreateAssetMenu(fileName = "NewWeapon", menuName = "COWSINS/FPS ENGINE/New Weapon", order = 1)]
public class Weapon_SO : Item_SO
{
	[Tooltip("Attach your weapon prefab here. This weapon prefab will be instantiated on your screen when you equip this weapon.")]
	public WeaponIdentification weaponObject;

	[Tooltip("Type of shooting. Hitscan = Instant hit on shooting.Projectile = spawn a bullet that travels through the world.Melee: Close range weapons such as swords or knives.")]
	public ShootStyle shootStyle;

	[Tooltip("Defines how Input is processed to shoot.")]
	public ShootingMethod shootMethod;

	[Tooltip("In order to shoot, you need to have a 100% progress value. Define how fast you want to reach 100% here (in percentage points per second).")]
	public float holdProgressSpeed;

	[Tooltip("The way the weapon reloads.")]
	public ReloadingStyle reloadStyle;

	[Tooltip("If true, any action (shoot, switch, drop) will cancel the reload process")]
	public bool allowCancelReload;

	[Tooltip("Type of ammo weapon will use.")]
	public BulletTypeIdentifier_SO bulletTypeIdentifier;

	[Tooltip("Your bullet objects")]
	public GameObject projectile;

	[Tooltip(" While true, the bullet will draw a parabola. ")]
	public bool projectileUsesGravity;

	[Tooltip("time to instantiate the projectile sicne you press shoot. Keep 0 if you want shooting to be instantly")]
	[Min(0f)]
	public float shootDelay;

	[Tooltip("Lifetime of the bullet")]
	public float bulletDuration;

	[Tooltip("Bullet velocity")]
	public float speed;

	[Tooltip("Does it explode when hits a target? If so, damage will depend on the distance between the target and the hit point")]
	public bool explosionOnHit;

	[Tooltip("Toggles the capacity of hurting youtself")]
	public bool hurtsPlayer;

	[Tooltip("Max reach of the explosion")]
	public float explosionRadius;

	[Min(0f)]
	[Tooltip("Force applied to rigidbodies on explosion")]
	public float explosionForce;

	[Tooltip("VFX on explosion")]
	public GameObject explosionVFX;

	public bool continuousFire;

	[Tooltip("Time between each shot")]
	[Min(0.01f)]
	public float fireRate;

	[Tooltip("Time you will have to wait for the weapon to reload")]
	public float reloadTime;

	[Tooltip("Time you will have to wait for the weapon to reload when the magazine is empty")]
	public float emptyReloadTime = 1f;

	[Tooltip("If true, you can define a custom unholster time. If false, it will use the animation length")]
	public bool overrideUnholsterTime;

	[Tooltip("Time it takes to unholster the weapon")]
	public float unholsterTime;

	public float coolSpeed;

	[Range(0.01f, 0.99f)]
	public float cooledPercentageAfterOverheat;

	[Tooltip("Turn it off to set a magazine size")]
	public bool infiniteBullets;

	[Tooltip("How many bullets you can have per magazine")]
	[Min(1f)]
	public int magazineSize = 1;

	[Tooltip("Bullets instantiated per each shot. Grants the possibility of making shotguns, burstguns etc. Amount of bullets spawned every shot.")]
	[Range(1f, 8f)]
	public int bulletsPerFire;

	[Tooltip("How much ammo you lose per each fire ( & per each fire point )")]
	[Min(0f)]
	public int ammoCostPerFire;

	[Tooltip("How far the bullet is able to travel")]
	public int bulletRange;

	[Tooltip("Time elapsed until the next bullet spawns. Keep this at 0in order to make shotguns.Change its value in order to make burst weapons.")]
	public float timeBetweenShots;

	[Tooltip("How much the bullet is able to penetrate an object")]
	[Range(0f, 10f)]
	public float penetrationAmount;

	[Tooltip("Damage reduction multiplier. From 0 to 1 ( 0% to 100% )")]
	[Range(0f, 1f)]
	public float penetrationDamageReduction;

	[Tooltip("While true it grants the possibility of aiming the weapon")]
	public bool allowAim;

	[Tooltip("If true, the camera won\u00b4t be placed at the center of the aim point when aiming")]
	public bool ignoreAimPoint;

	[Tooltip("Distance from the camera when aiming")]
	public float aimDistance;

	[Tooltip("Final Rotation aiming")]
	public Vector3 aimingRotation;

	[Tooltip("Velocity to change between not aiming and aiming states")]
	[Range(1f, 50f)]
	public float aimingSpeed;

	[Tooltip("Camera field of view on aiming")]
	[Range(1f, 179f)]
	public float aimingFOV;

	[Tooltip("If true, you will be able to reload while aiming.")]
	public bool allowAimingIfReloading;

	[Tooltip("Player Movement Speed while Aiming")]
	[Min(0f)]
	public float movementSpeedWhileAiming;

	[Tooltip("Sets a specific speed while aiming if true")]
	public bool setMovementSpeedWhileAiming;

	[Tooltip("Resize crosshair on shooting")]
	public float crosshairResize;

	public CrosshairParts crosshairParts = new CrosshairParts();

	[Tooltip("Apply spread per shot")]
	public bool applyBulletSpread;

	[Tooltip("How much spread is applied.")]
	[Range(0f, 0.2f)]
	public float spreadAmount;

	[Tooltip("How much spread is applied while aiming.")]
	[Range(0f, 0.2f)]
	public float aimSpreadAmount;

	[Tooltip("Apply recoil on shooting")]
	public bool applyRecoil;

	public AnimationCurve recoilX;

	public AnimationCurve recoilY;

	public float xRecoilAmount;

	public float yRecoilAmount;

	public float recoilRelaxSpeed;

	[Tooltip("If true the camera returns to its pre-recoil aim once you stop shooting. Aim you compensate manually is not recovered.")]
	public bool recoverRecoil = true;

	public bool applyDifferentRecoilOnAiming;

	public float xRecoilAmountOnAiming;

	public float yRecoilAmountOnAiming;

	[Tooltip("Damage dealt per bullet")]
	public float damagePerBullet;

	[Tooltip("Damage will decrease or increase depending on how far you are from the target")]
	public bool applyDamageReductionBasedOnDistance;

	[Tooltip("Damage reduction will be applied for distances larger than this")]
	[Min(0f)]
	public float minimumDistanceToApplyDamageReduction;

	[Tooltip("Adjust the damage reduction amount")]
	[Range(0.1f, 1f)]
	public float damageReductionMultiplier;

	[Range(1f, 3f)]
	[Tooltip("Damage will get multiplied by this number when hitting a critical shot")]
	public float criticalDamageMultiplier;

	[Tooltip("Turn this true for a more realistic approach. It will stop using infinite magazines, so you will have to pick new magazines to add more bullets.")]
	public bool limitedMagazines;

	[Tooltip("Amount of initial magazines. (Full magazines, meaning that 2 magazines of 10 bullets each will result in having 20 initial bullets you can dispose o f)")]
	[Range(1f, 100f)]
	public int totalMagazines;

	[Tooltip("Spawn bullet shells to add realism")]
	public bool showBulletShells;

	[Tooltip("Graphics")]
	public BulletHoleImpact bulletHoleImpact;

	public GameObject muzzleVFX;

	public Rigidbody bulletGraphics;

	public bool useProceduralShot;

	public ProceduralShot_SO proceduralShotPattern;

	public AudioClips audioSFX;

	[Tooltip("Per each shot, pitch will be modified by a number between -pitchVariationFiringSFX and +pitchVariationFiringSFX")]
	[Range(0f, 0.2f)]
	public float pitchVariationFiringSFX;

	[Tooltip("If the player can grapple, and this is true, the grapple will be drawin from the first firePoint of the weapon")]
	public bool grapplesFromTip;

	[Tooltip("Cam Shake Amount on shoot")]
	[Min(0f)]
	public float camShakeAmount;

	[Tooltip("Cam Shake multiplier when aiming")]
	[Range(0f, 1f)]
	public float camShakeAimMultiplier;

	[Tooltip("Cam Shake multiplier when crouching")]
	[Range(0f, 1f)]
	public float camShakeCrouchMultiplier;

	[Tooltip(" If true it will apply a different FOV value when shooting to add an extra layer of detail. FOV will automatically lerp until it reaches its default value.")]
	public bool applyFOVEffectOnShooting;

	[Tooltip("FOV amount subtracted from the current fov on shooting")]
	[Range(0f, 180f)]
	public float FOVValueToSubtract;

	[Tooltip("FOV amount subtracted from the current fov on shooting")]
	[Range(0f, 180f)]
	public float AimingFOVValueToSubtract;

	[Tooltip("Amount of animations available to be played. A random shoot animation will be picked up each time")]
	[Min(1f)]
	public int amountOfShootAnimations;

	public TrailRenderer bulletTrail;

	[Tooltip("Damage the melee weapon deals per hit")]
	[Range(0f, 1000f)]
	public float damagePerHit;

	[Range(0f, 6f)]
	[Tooltip("Attacking pace. The lower, the faster.")]
	public float attackRate;

	[Range(0f, 2f)]
	[Tooltip("Time to delay the melee hit")]
	public float hitDelay;

	[Tooltip("Per animation melee hit delays (index 0 -> shooting, 1 -> shooting2, ...)")]
	public float[] hitDelays;

	[Range(0f, 5f)]
	[Tooltip("How far you are able to land a hit")]
	public float attackRange;

	[HideInInspector]
	public bool dontShowMagazine;

	public LocomotionTransitionOverrides locomotionTransitions = new LocomotionTransitionOverrides();

	public string presetName;
}
