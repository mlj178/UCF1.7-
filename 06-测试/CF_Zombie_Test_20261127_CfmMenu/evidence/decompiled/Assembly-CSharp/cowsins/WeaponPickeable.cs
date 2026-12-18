using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace cowsins;

public class WeaponPickeable : Pickeable
{
	[Tooltip("Which weapon are we grabbing")]
	[SaveField]
	public Weapon_SO weapon;

	[SaveField]
	private int currentBullets;

	[SaveField]
	private int totalBullets;

	public Dictionary<AttachmentType, AttachmentIdentifier_SO> currentAttachments = new Dictionary<AttachmentType, AttachmentIdentifier_SO>();

	public int CurrentBullets => currentBullets;

	public int TotalBullets => totalBullets;

	public override void Awake()
	{
		base.Awake();
		foreach (AttachmentType value in Enum.GetValues(typeof(AttachmentType)))
		{
			currentAttachments.TryAdd(value, null);
		}
		if (!dropped)
		{
			Initialize();
		}
	}

	public override void Interact(Transform player)
	{
		if (weapon == null)
		{
			CowsinsUtilities.LogError("<b><color=yellow>Weapon_SO</color></b> not found! Skipping Interaction.", this);
			return;
		}
		base.Interact(player);
		PlayerDependencies component = player.GetComponent<PlayerDependencies>();
		IWeaponBehaviourProvider weaponBehaviour = component.WeaponBehaviour;
		IInteractManagerProvider interactManager = component.InteractManager;
		CFWeaponSlots component2 = player.GetComponent<CFWeaponSlots>();
		if (interactManager.DuplicateWeaponAddsBullets && (component2 ? component2.AddDuplicateAmmo(weapon, 10) : weaponBehaviour.AddDuplicateWeaponAmmo(10)))
		{
			DestroyAndSave();
			return;
		}
		if (weaponBehaviour.TryToAddWeapons(weapon, currentBullets, totalBullets, currentAttachments.Values.ToList()))
		{
			DestroyAndSave();
			return;
		}
		(Weapon_SO, int, int) tuple = weaponBehaviour.SwapWeapons(weapon, currentBullets, totalBullets, currentAttachments.Values.ToList());
		Weapon_SO item = tuple.Item1;
		int item2 = tuple.Item2;
		int item3 = tuple.Item3;
		weapon = item;
		currentBullets = item2;
		totalBullets = item3;
		DestroyGraphics();
		GetVisuals();
		alreadyInteracted = false;
	}

	private void DestroyAndSave()
	{
		SpawnService.Despawn(base.gameObject);
	}

	public override void Drop(PlayerDependencies playerDependencies, PlayerOrientation orientation)
	{
		base.Drop(playerDependencies, orientation);
		IWeaponReferenceProvider weaponReference = playerDependencies.WeaponReference;
		WeaponIdentification weaponIdentification = ((weaponReference.Id != null) ? weaponReference.Id : weaponReference.Inventory[weaponReference.CurrentWeaponIndex]);
		if (weaponIdentification != null)
		{
			currentBullets = weaponIdentification.bulletsLeftInMagazine;
			totalBullets = weaponIdentification.totalBullets;
			weapon = weaponIdentification.weapon;
		}
		GetVisuals();
	}

	public void DropOverrideParameters(Weapon_SO weapon, int currentBullets, int totalBullets, Dictionary<AttachmentType, AttachmentIdentifier_SO> tempAttachments)
	{
		pickeable = true;
		this.weapon = weapon;
		this.currentBullets = currentBullets;
		this.totalBullets = totalBullets;
		foreach (AttachmentType value in Enum.GetValues(typeof(AttachmentType)))
		{
			currentAttachments[value] = tempAttachments[value];
		}
		GetVisuals();
	}

	public void SetPickeableAttachments(WeaponIdentification wId)
	{
		foreach (AttachmentType value in Enum.GetValues(typeof(AttachmentType)))
		{
			currentAttachments[value] = wId.AttachmentState.GetCurrent(value)?.attachmentIdentifier;
		}
	}

	private void Initialize()
	{
		if (!(weapon == null))
		{
			GetVisuals();
			WeaponIdentification weaponObject = weapon.weaponObject;
			SetDefaultAttachments(weaponObject);
			int num = 0;
			if (weaponObject != null && weaponObject.AttachmentState != null && weaponObject.AttachmentState.GetDefault(AttachmentType.Magazine) is Magazine magazine)
			{
				num = magazine.magazineCapacityAdded;
			}
			currentBullets = weapon.magazineSize + num;
			totalBullets = weapon.totalMagazines * currentBullets;
		}
	}

	public void GetVisuals()
	{
		interactText = weapon._name;
		image.sprite = weapon.icon;
		if ((bool)weapon.weaponObject && (bool)weapon.weaponObject.GetComponent<CFArsenalItem>())
		{
			Canvas[] componentsInChildren = GetComponentsInChildren<Canvas>(includeInactive: true);
			foreach (Canvas canvas in componentsInChildren)
			{
				if (canvas.renderMode == RenderMode.WorldSpace)
				{
					canvas.enabled = false;
				}
			}
		}
		foreach (Transform item in graphics.transform)
		{
			UnityEngine.Object.Destroy(item.gameObject);
		}
		UnityEngine.Object.Instantiate(weapon.pickUpGraphics, graphics);
	}

	public AttachmentIdentifier_SO GetAttachmentByType(AttachmentType type)
	{
		currentAttachments.TryAdd(type, null);
		return currentAttachments[type];
	}

	private void SetDefaultAttachments(WeaponIdentification weaponId)
	{
		if (weaponId == null || weaponId.AttachmentState == null)
		{
			return;
		}
		foreach (AttachmentType value in Enum.GetValues(typeof(AttachmentType)))
		{
			Attachment attachment = weaponId.AttachmentState.GetDefault(value);
			currentAttachments[value] = attachment?.attachmentIdentifier;
		}
	}
}
