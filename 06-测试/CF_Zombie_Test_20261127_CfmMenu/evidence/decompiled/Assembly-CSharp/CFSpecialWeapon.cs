using System.Collections;
using System.Linq;
using CFBots;
using UnityEngine;
using cowsins;

public class CFSpecialWeapon : MonoBehaviour
{
	public CFSpecialKind kind;

	public GameObject worldModel;

	public float damage = 75f;

	public float range = 2f;

	public float throwSpeed = 12f;

	public float fuse = 3f;

	private WeaponController controller;

	private PlayerStats player;

	private CFNativeWeaponPlayer native;

	private CFArsenalItem item;

	private bool pending;

	private bool alternateHeld;

	private bool busy;

	private bool throwStage;

	private float multiplier = 1f;

	private float nextAttack;

	private float heldSince = -1f;

	public bool OwnsAnimation
	{
		get
		{
			if (!busy)
			{
				if (kind == CFSpecialKind.C4)
				{
					return heldSince >= 0f;
				}
				return false;
			}
			return true;
		}
	}

	public bool IsMelee
	{
		get
		{
			if (kind != CFSpecialKind.Knife && kind != CFSpecialKind.Axe)
			{
				return kind == CFSpecialKind.Shovel;
			}
			return true;
		}
	}

	private bool Equipped
	{
		get
		{
			if ((bool)controller && (bool)controller.Id)
			{
				return controller.Id.gameObject == base.gameObject;
			}
			return false;
		}
	}

	private void Start()
	{
		controller = CFArsenalUtility.Owner(base.transform);
		player = controller.GetComponent<PlayerStats>();
		player.AddOnDieListener(CancelAction);
		native = GetComponentInChildren<CFNativeWeaponPlayer>();
		item = GetComponent<CFArsenalItem>();
		if ((bool)native)
		{
			native.SourceEvent += Cue;
		}
	}

	private void OnDestroy()
	{
		if ((bool)player)
		{
			player.RemoveOnDieListener(CancelAction);
		}
		if ((bool)native)
		{
			native.SourceEvent -= Cue;
		}
	}

	private void CancelAction()
	{
		pending = (busy = (throwStage = false));
		CancelInvoke();
		StopAllCoroutines();
		heldSince = -1f;
	}

	private void OnDisable()
	{
		CancelAction();
	}

	private void OnEnable()
	{
		if ((bool)controller)
		{
			StartCoroutine(CleanupConsumed());
		}
	}

	private IEnumerator CleanupConsumed()
	{
		yield return null;
		if (Equipped && !IsMelee && kind != CFSpecialKind.C4 && !busy)
		{
			FinishThrow();
		}
	}

	private void Update()
	{
		if (!Equipped)
		{
			return;
		}
		InputManager inputManager = controller.GetComponent<PlayerDependencies>().InputManager;
		if (IsMelee)
		{
			if (inputManager.Aiming && !alternateHeld && Time.time >= nextAttack)
			{
				multiplier = 1.7f;
				pending = true;
				nextAttack = Time.time + 0.8f;
				native.Play("bigshot");
				Invoke("Resolve", 0.45f);
			}
			alternateHeld = inputManager.Aiming;
		}
		if (kind != CFSpecialKind.C4)
		{
			return;
		}
		if (inputManager.Shooting && controller.Id.bulletsLeftInMagazine > 0)
		{
			if (heldSince < 0f)
			{
				heldSince = Time.time;
				native.Play("prefire");
			}
			CFArsenalMenu.Status("Đặt C4: " + Mathf.RoundToInt(Mathf.Clamp01((Time.time - heldSince) / 5f) * 100f) + "%", 0.1f);
		}
		else if (heldSince >= 0f)
		{
			heldSince = -1f;
			native.Play("idle_0", repeat: true);
		}
	}

	public bool TryFire(float damageMultiplier)
	{
		if (!Equipped || Time.time < nextAttack || busy || pending)
		{
			return false;
		}
		if (kind == CFSpecialKind.C4)
		{
			return Plant();
		}
		multiplier = damageMultiplier;
		pending = true;
		nextAttack = Time.time + controller.Id.fireRate;
		if (IsMelee)
		{
			Invoke("Resolve", 0.18f);
		}
		else
		{
			StartCoroutine(ThrowSequence());
		}
		return true;
	}

	private IEnumerator ThrowSequence()
	{
		busy = true;
		throwStage = false;
		native.Play("prefire");
		float seconds = 0.7f;
		CFSourceAnimation[] animations = native.motion.animations;
		foreach (CFSourceAnimation cFSourceAnimation in animations)
		{
			if (cFSourceAnimation.name == "prefire")
			{
				seconds = (float)cFSourceAnimation.times[cFSourceAnimation.times.Length - 1] * 0.001f;
			}
		}
		yield return new WaitForSeconds(seconds);
		if (!Equipped)
		{
			busy = false;
			yield break;
		}
		throwStage = true;
		native.Play("fire");
		Invoke("Resolve", 0.15f);
		yield return new WaitForSeconds(0.55f);
		busy = false;
		throwStage = false;
		if (!pending)
		{
			FinishThrow();
		}
	}

	private void FinishThrow()
	{
		if (Equipped && controller.Id.bulletsLeftInMagazine <= 0)
		{
			if (controller.Id.totalBullets > 0)
			{
				controller.Id.totalBullets--;
				controller.Id.bulletsLeftInMagazine = 1;
				controller.weaponInventoryBehaviour.UnHolster(base.gameObject, playAnim: true);
			}
			else
			{
				controller.weaponInventoryBehaviour.ReleaseCurrentWeapon();
			}
		}
	}

	private void Cue(string cue)
	{
		if (pending)
		{
			string text = cue.ToLowerInvariant();
			if (IsMelee && (text.Contains("knifeattack") || text.Contains("gunknife")))
			{
				Resolve();
			}
			else if (!IsMelee && throwStage && (text.Contains("releasebullet") || text == "throw"))
			{
				Resolve();
			}
		}
	}

	private void Resolve()
	{
		if (!pending || !Equipped)
		{
			return;
		}
		pending = false;
		CancelInvoke("Resolve");
		if (IsMelee)
		{
			Transform transform = controller.MainCamera.transform;
			{
				foreach (RaycastHit item in from h in Physics.SphereCastAll(transform.position, 0.18f, transform.forward, range, controller.settings.hitLayer)
					orderby h.distance
					select h)
				{
					if (item.collider.GetComponentInParent<PlayerDependencies>() == controller.GetComponent<PlayerDependencies>())
					{
						continue;
					}
					CFBotAgent componentInParent = item.collider.GetComponentInParent<CFBotAgent>();
					if ((bool)componentInParent)
					{
						CFTeamMember component = controller.GetComponent<CFTeamMember>();
						componentInParent.ReceiveWeaponHit(damage * multiplier, controller.Weapon, item.collider.GetComponent<CFBotHitbox>(), component, item.distance, transform.forward);
					}
					else
					{
						IDamageable damageable = CowsinsUtilities.GatherDamageableParent(item.transform) ?? item.collider.GetComponent<IDamageable>();
						if (damageable != null)
						{
							DamageService.RequestDamage(damageable, damage * multiplier, isHeadshot: false);
						}
					}
					native.GetComponent<CFWeaponSoundPlayer>()?.PlayRole("Impact");
					break;
				}
				return;
			}
		}
		controller.Events.OnReduceAmmo.Invoke();
		Transform transform2 = controller.MainCamera.transform;
		GameObject gameObject = new GameObject("CF " + kind.ToString() + " thrown");
		gameObject.transform.position = transform2.position + transform2.forward * 0.4f;
		SphereCollider sphereCollider = gameObject.AddComponent<SphereCollider>();
		sphereCollider.radius = 0.04f;
		Rigidbody rigidbody = gameObject.AddComponent<Rigidbody>();
		rigidbody.mass = 0.4f;
		rigidbody.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
		rigidbody.interpolation = RigidbodyInterpolation.Interpolate;
		if ((bool)worldModel)
		{
			GameObject obj = Object.Instantiate(worldModel, gameObject.transform);
			obj.transform.localPosition = Vector3.zero;
			obj.transform.localRotation = Quaternion.identity;
		}
		Collider[] componentsInChildren = controller.GetComponentsInChildren<Collider>();
		foreach (Collider collider in componentsInChildren)
		{
			Physics.IgnoreCollision(sphereCollider, collider);
		}
		rigidbody.linearVelocity = transform2.forward * throwSpeed + Vector3.up * 3f;
		rigidbody.angularVelocity = new Vector3(5f, 8f, 3f);
		CFThrownDevice cFThrownDevice = gameObject.AddComponent<CFThrownDevice>();
		cFThrownDevice.damageWeapon = controller.Weapon;
		cFThrownDevice.kind = kind;
		cFThrownDevice.fuse = fuse;
		cFThrownDevice.owner = controller.transform;
		cFThrownDevice.damage = damage * multiplier;
		CFWeaponSoundPlayer component2 = native.GetComponent<CFWeaponSoundPlayer>();
		if ((bool)component2 && (bool)component2.soundSet)
		{
			cFThrownDevice.explosionSound = component2.soundSet.Find("Explosion");
		}
	}

	private bool Plant()
	{
		if (!CFBombsite.Contains(controller.transform.position))
		{
			CFArsenalMenu.Status("Đặt C4 trong khu Bombsite A.", 2f);
			return false;
		}
		Transform transform = controller.MainCamera.transform;
		Vector3 vector = controller.transform.position + transform.forward * 0.65f;
		if (Physics.Raycast(vector + Vector3.up * 2f, Vector3.down, out var hitInfo, 5f, controller.settings.hitLayer))
		{
			vector = hitInfo.point + Vector3.up * 0.035f;
		}
		GameObject gameObject = new GameObject("CF C4 planted");
		gameObject.transform.position = vector;
		gameObject.transform.rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
		gameObject.AddComponent<BoxCollider>().size = new Vector3(0.25f, 0.1f, 0.25f);
		if ((bool)worldModel)
		{
			GameObject obj = Object.Instantiate(worldModel, gameObject.transform);
			obj.transform.localPosition = Vector3.zero;
			obj.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
		}
		CFPlantedC4 cFPlantedC = gameObject.AddComponent<CFPlantedC4>();
		cFPlantedC.owner = controller.transform;
		cFPlantedC.damageWeapon = controller.Weapon;
		CFWeaponSoundPlayer component = native.GetComponent<CFWeaponSoundPlayer>();
		if ((bool)component && (bool)component.soundSet)
		{
			cFPlantedC.beep = component.soundSet.Find("Beep");
			cFPlantedC.disarm = component.soundSet.Find("Disarm");
			cFPlantedC.explosion = component.soundSet.Find("Explosion");
		}
		CFArsenalMenu.Status("C4 đã đặt — giữ E gần bom để gỡ.", 4f);
		heldSince = -1f;
		native.Play("fire");
		nextAttack = Time.time + 5f;
		return true;
	}
}
