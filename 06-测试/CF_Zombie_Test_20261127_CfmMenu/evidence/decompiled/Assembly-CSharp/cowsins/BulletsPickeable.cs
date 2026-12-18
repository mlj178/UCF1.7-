using UnityEngine;

namespace cowsins;

public class BulletsPickeable : Pickeable
{
	[Tooltip("How many bullets you will get")]
	[SerializeField]
	[SaveField]
	private int amountOfBullets;

	[SerializeField]
	private BulletTypeIdentifier_SO bulletTypeIdentifier;

	public int AmountOfBullets => amountOfBullets;

	public BulletTypeIdentifier_SO BulletTypeIdentifier => bulletTypeIdentifier;

	public override void Awake()
	{
		base.Awake();
		if (bulletTypeIdentifier == null)
		{
			CowsinsUtilities.LogError("<b><color=yellow>Bullet_SO</color></b> not found!", this);
		}
		GetVisuals();
	}

	public void GetVisuals()
	{
		if (bulletTypeIdentifier == null)
		{
			return;
		}
		if (image != null)
		{
			image.sprite = bulletTypeIdentifier.icon;
		}
		if (!(graphics != null) || !(bulletTypeIdentifier.pickUpGraphics != null))
		{
			return;
		}
		foreach (Transform item in graphics.transform)
		{
			Object.Destroy(item.gameObject);
		}
		Object.Instantiate(bulletTypeIdentifier.pickUpGraphics, graphics);
	}

	public override void Interact(Transform player)
	{
		if (bulletTypeIdentifier == null)
		{
			CowsinsUtilities.LogError("<b><color=yellow>Bullet_SO</color></b> not found! Skipping Interaction.", this);
			return;
		}
		PlayerDependencies playerDependencies = player.GetComponent<PlayerDependencies>() ?? player.GetComponentInParent<PlayerDependencies>() ?? player.GetComponentInChildren<PlayerDependencies>();
		IWeaponReferenceProvider weaponReferenceProvider = ((playerDependencies != null) ? playerDependencies.WeaponReference : (player.GetComponentInChildren<IWeaponReferenceProvider>() ?? player.GetComponentInParent<IWeaponReferenceProvider>()));
		if (weaponReferenceProvider == null || weaponReferenceProvider.Weapon == null)
		{
			alreadyInteracted = false;
			return;
		}
		alreadyInteracted = true;
		base.Interact(player);
		if (weaponReferenceProvider != null && weaponReferenceProvider.Id != null)
		{
			weaponReferenceProvider.Id.totalBullets += amountOfBullets;
		}
		if (playerDependencies != null && playerDependencies.WeaponEvents != null)
		{
			playerDependencies.WeaponEvents.Events.OnAmmoChanged?.Invoke(arg0: false);
		}
		SpawnService.Despawn(base.gameObject);
	}

	public void SetBullets(BulletTypeIdentifier_SO bulletsSO, int amountOfBullets)
	{
		this.amountOfBullets = amountOfBullets;
		bulletTypeIdentifier = bulletsSO;
		GetVisuals();
	}

	public override bool IsForbiddenInteraction(IWeaponReferenceProvider weaponController)
	{
		Weapon_SO weapon = weaponController.Weapon;
		if (!AddonManager.instance.isInventoryAddonAvailable)
		{
			if ((!(weapon != null) || weapon.limitedMagazines) && (!(weapon != null) || !weapon.limitedMagazines || BulletTypeIdentifier_SO.IsCompatibleWith(bulletTypeIdentifier, weapon.bulletTypeIdentifier)))
			{
				return weaponController.Weapon == null;
			}
			return true;
		}
		return false;
	}
}
