using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace cowsins;

public class WeaponInventorySystem
{
	private WeaponContext context;

	private InputManager inputManager;

	private IWeaponBehaviourProvider weaponBehaviour;

	private IWeaponReferenceProvider weaponReference;

	private IWeaponEventsProvider weaponEvents;

	private WeaponControllerSettings settings;

	private bool isHolstering;

	private bool isSwitching;

	private Coroutine switchingCoroutine;

	private readonly CFWeaponSlots cfSlots;

	private static readonly int HolsterHash = Animator.StringToHash("holster");

	private Weapon_SO weapon => weaponReference.Weapon;

	private WeaponIdentification id => weaponReference.Id;

	private Camera mainCamera => weaponReference.MainCamera;

	private Transform weaponHolder => context.WeaponHolder;

	public WeaponInventorySystem(WeaponContext context, WeaponControllerSettings settings)
	{
		this.context = context;
		inputManager = context.InputManager;
		weaponBehaviour = context.Dependencies.WeaponBehaviour;
		weaponReference = context.Dependencies.WeaponReference;
		weaponEvents = context.Dependencies.WeaponEvents;
		this.settings = settings;
		cfSlots = context.Transform.GetComponent<CFWeaponSlots>();
		weaponReference.Inventory = new WeaponIdentification[settings.inventorySize];
		context.Dependencies.InteractEvents.Events.OnAttachmentPickedUp.AddListener(delegate
		{
			GameObject gameObject = weaponReference.Inventory[weaponReference.CurrentWeaponIndex].gameObject;
			UnHolster(gameObject, playAnim: true);
		});
	}

	public void UnHolster(GameObject weaponObj, bool playAnim)
	{
		if (!(weapon == null))
		{
			context.CanShoot = true;
			weaponObj.SetActive(value: true);
			weaponReference.Id = weaponObj.GetComponent<WeaponIdentification>();
			weaponEvents.Events.OnEquipWeapon?.Invoke(weaponReference.Id);
			weaponObj.GetComponentInChildren<WeaponSpecificEffects>().Initialize(context.Dependencies);
			SoundManager.Instance.PlaySound(weapon.audioSFX.unholster, 0.1f, 0f, randomPitch: true);
			context.firePoint = weaponReference.Inventory[weaponReference.CurrentWeaponIndex].FirePoint;
			if (weapon.shootStyle == ShootStyle.Melee)
			{
				weaponEvents.Events.OnReloadUIChanged?.Invoke(arg0: false, arg1: false);
			}
			settings.userEvents.OnUnholster.Invoke();
			weaponEvents.Events.OnUnholster?.Invoke(settings.autoReload, playAnim);
		}
	}

	private IEnumerator HolsterCoroutine(WeaponIdentification id, bool playAnim)
	{
		if (id == null)
		{
			yield break;
		}
		isHolstering = true;
		context.CanShoot = false;
		Animator animator = id.Animator;
		if (id.weapon != null && playAnim)
		{
			SoundManager.Instance.PlaySound(id.weapon.audioSFX.holster, 0.1f, 0f, randomPitch: true);
		}
		if (animator != null && playAnim)
		{
			CowsinsUtilities.PlayAnim(HolsterHash, animator);
			float timeout = 0.5f;
			int maxFrames = 5;
			int frames = 0;
			while (!animator.GetCurrentAnimatorStateInfo(0).IsName("holster") && frames < maxFrames)
			{
				animator.Update(0f);
				frames++;
				yield return null;
			}
			if (animator.GetCurrentAnimatorStateInfo(0).IsName("holster"))
			{
				float length = animator.GetCurrentAnimatorStateInfo(0).length;
				yield return new WaitForSeconds(length);
			}
			else
			{
				yield return new WaitForSeconds(timeout);
			}
		}
		if (animator != null)
		{
			animator.enabled = false;
		}
		id.gameObject.SetActive(value: false);
		weaponReference.Id = null;
		weaponEvents.Events.OnUnselectingWeapon?.Invoke();
		isHolstering = false;
	}

	private IEnumerator HolsterThenSwitchCoroutine(WeaponIdentification current, WeaponIdentification desired, bool playAnim)
	{
		isSwitching = true;
		try
		{
			WeaponIdentification[] inventory = weaponReference.Inventory;
			foreach (WeaponIdentification weaponIdentification in inventory)
			{
				if (weaponIdentification != null && weaponIdentification != current)
				{
					weaponIdentification.gameObject.SetActive(value: false);
					if (weaponIdentification.Animator != null)
					{
						weaponIdentification.Animator.enabled = false;
					}
				}
			}
			if (current == null)
			{
				if (desired != null)
				{
					desired.gameObject.SetActive(value: true);
					desired.Animator.enabled = true;
					weaponReference.Weapon = desired.weapon;
					UnHolster(desired.gameObject, playAnim: true);
				}
				else
				{
					weaponEvents.Events.OnUnselectingWeapon?.Invoke();
				}
				weaponEvents.Events.OnSelectWeapon?.Invoke();
				settings.userEvents.OnSelectWeapon.Invoke();
				yield break;
			}
			Animator animator = current.Animator;
			if (animator != null)
			{
				animator.enabled = true;
			}
			yield return context.CoroutineRunner.StartCoroutine(HolsterCoroutine(current, playAnim));
			if (desired != null && desired == weaponReference.Inventory[weaponReference.CurrentWeaponIndex])
			{
				desired.gameObject.SetActive(value: true);
				desired.Animator.enabled = true;
				weaponReference.Weapon = desired.weapon;
				UnHolster(desired.gameObject, playAnim: true);
			}
			else
			{
				weaponEvents.Events.OnUnselectingWeapon?.Invoke();
			}
			weaponEvents.Events.OnSelectWeapon?.Invoke();
			settings.userEvents.OnSelectWeapon.Invoke();
		}
		finally
		{
			WeaponInventorySystem weaponInventorySystem = this;
			weaponInventorySystem.isSwitching = false;
			weaponInventorySystem.switchingCoroutine = null;
		}
	}

	public void SelectWeapon()
	{
		context.CanShoot = false;
		weaponReference.Weapon = null;
		settings.userEvents.OnInventorySlotChanged.Invoke();
		WeaponIdentification weaponIdentification = weaponReference.Inventory[weaponReference.CurrentWeaponIndex];
		WeaponIdentification weaponIdentification2 = weaponReference.Id;
		if (weaponIdentification2 != null && weaponIdentification != null && weaponIdentification2 == weaponIdentification)
		{
			if (weaponIdentification2.Animator != null)
			{
				weaponIdentification2.Animator.enabled = true;
			}
			context.CanShoot = true;
			return;
		}
		if (weaponIdentification2 != null)
		{
			bool playAnim = false;
			switch (settings.holsterBehaviour)
			{
			case WeaponControllerSettings.HolsterBehaviour.None:
				playAnim = false;
				break;
			case WeaponControllerSettings.HolsterBehaviour.OnlyWhenSelectingNull:
				playAnim = weaponIdentification == null;
				break;
			case WeaponControllerSettings.HolsterBehaviour.Always:
				playAnim = true;
				break;
			}
			switchingCoroutine = context.CoroutineRunner?.StartCoroutine(HolsterThenSwitchCoroutine(weaponIdentification2, weaponIdentification, playAnim));
			return;
		}
		bool flag = false;
		WeaponIdentification[] inventory = weaponReference.Inventory;
		foreach (WeaponIdentification weaponIdentification3 in inventory)
		{
			if (weaponIdentification3 != null)
			{
				weaponIdentification3.gameObject.SetActive(value: false);
				if (weaponIdentification3 == weaponIdentification)
				{
					weaponReference.Weapon = weaponIdentification.weapon;
					weaponIdentification3.gameObject.SetActive(value: true);
					weaponIdentification3.Animator.enabled = true;
					UnHolster(weaponIdentification3.gameObject, playAnim: true);
					flag = true;
				}
			}
		}
		if (!flag)
		{
			weaponEvents.Events.OnUnselectingWeapon?.Invoke();
		}
		weaponEvents.Events.OnSelectWeapon?.Invoke();
		settings.userEvents.OnSelectWeapon.Invoke();
	}

	public void InstantiateWeapon(Weapon_SO newWeapon, int inventoryIndex, int? _bulletsLeftInMagazine, int? _totalBullets, List<AttachmentIdentifier_SO> attachmentsToAssign)
	{
		if (newWeapon == null)
		{
			CowsinsUtilities.LogError("<b><color=yellow>The weapon to instantiate is null!</color></b> Please ensure the proper <b><color=cyan>Weapon_SO</color></b> is assigned.");
			return;
		}
		WeaponIdentification weaponIdentification = Object.Instantiate(newWeapon.weaponObject, weaponHolder);
		weaponIdentification.transform.localPosition = newWeapon.weaponObject.transform.localPosition;
		if (weaponReference.Inventory[inventoryIndex] != null)
		{
			Object.Destroy(weaponReference.Inventory[inventoryIndex].gameObject);
		}
		weaponReference.Inventory[inventoryIndex] = weaponIdentification;
		if (inventoryIndex == weaponReference.CurrentWeaponIndex)
		{
			weaponReference.Weapon = newWeapon;
		}
		else
		{
			weaponIdentification.gameObject.SetActive(value: false);
		}
		weaponReference.Inventory[inventoryIndex].bulletsLeftInMagazine = _bulletsLeftInMagazine ?? newWeapon.magazineSize;
		weaponReference.Inventory[inventoryIndex].totalBullets = _totalBullets ?? (newWeapon.limitedMagazines ? (newWeapon.magazineSize * newWeapon.totalMagazines) : newWeapon.magazineSize);
		weaponEvents.Events.OnWeaponInventoryChanged?.Invoke(inventoryIndex, newWeapon);
		weaponEvents.Events.OnAssignAttachmentsToWeapon?.Invoke(weaponIdentification, inventoryIndex, attachmentsToAssign);
		if (inventoryIndex == weaponReference.CurrentWeaponIndex)
		{
			SelectWeapon();
		}
	}

	public void ReleaseCurrentWeapon()
	{
		ReleaseWeapon(weaponReference.CurrentWeaponIndex);
	}

	public void ReleaseWeapon(int index)
	{
		if (weaponBehaviour.IsAiming)
		{
			weaponBehaviour.IsAiming = false;
			weaponEvents.Events.OnAimStop?.Invoke();
		}
		if (weaponReference.Inventory != null && index >= 0 && index < weaponReference.Inventory.Length && weaponReference.Inventory[index] != null)
		{
			if (weaponReference.Id == weaponReference.Inventory[index] || weaponReference.CurrentWeaponIndex == index)
			{
				weaponReference.Id = null;
			}
			Object.Destroy(weaponReference.Inventory[index].gameObject);
			weaponReference.Inventory[index] = null;
		}
		if (weaponReference.CurrentWeaponIndex == index)
		{
			weaponReference.Id = null;
			weaponReference.Weapon = null;
		}
		weaponEvents.Events.OnWeaponInventoryChanged?.Invoke(index, null);
		weaponEvents.Events.OnReleaseWeapon?.Invoke();
	}

	public void GetInitialWeapons()
	{
		Weapon_SO[] initialWeapons = settings.initialWeapons;
		if (initialWeapons.Length != 0)
		{
			for (int i = 0; i < initialWeapons.Length; i++)
			{
				InstantiateWeapon(initialWeapons[i], i, null, null, null);
			}
			weaponReference.Weapon = initialWeapons[0];
		}
	}

	public void HandleInventory()
	{
		if (!inputManager.Reloading && !isHolstering)
		{
			MouseWheelWeaponSwitch();
			NumKeyWeaponSwitch();
		}
	}

	private void NumKeyWeaponSwitch()
	{
		if (!settings.allowNumberKeyWeaponSwitch)
		{
			return;
		}
		for (int i = 0; i < 9; i++)
		{
			if (i != weaponReference.CurrentWeaponIndex && Keyboard.current[(Key)(41 + i)].wasPressedThisFrame && i < settings.inventorySize)
			{
				ChangeWeaponIndex(i);
				break;
			}
		}
	}

	private void MouseWheelWeaponSwitch()
	{
		if (!settings.allowMouseWheelWeaponSwitch)
		{
			return;
		}
		int num = 0;
		if (inputManager.Scrolling > 0f || inputManager.PreviousWeapon)
		{
			num = 1;
		}
		else if (inputManager.Scrolling < 0f || inputManager.NextWeapon)
		{
			num = -1;
		}
		if (num != 0)
		{
			int num2 = weaponReference.CurrentWeaponIndex + num;
			if (num2 >= 0 && num2 < settings.inventorySize)
			{
				ChangeWeaponIndex(num2);
			}
		}
	}

	public (Weapon_SO, int, int) SwapWeapons(Weapon_SO newWeapon, int newWeaponBullets, int newWeaponTotalBullets, List<AttachmentIdentifier_SO> newWeaponAttachmentKeys)
	{
		if ((bool)cfSlots && newWeapon != null)
		{
			return SwapCFWeapon(newWeapon, newWeaponBullets, newWeaponTotalBullets, newWeaponAttachmentKeys);
		}
		WeaponIdentification weaponIdentification = ((weaponReference.Id != null) ? weaponReference.Id : weaponReference.Inventory[weaponReference.CurrentWeaponIndex]);
		Weapon_SO item = ((weaponReference.Weapon != null) ? weaponReference.Weapon : ((weaponIdentification != null) ? weaponIdentification.weapon : null));
		int item2 = ((weaponIdentification != null) ? weaponIdentification.bulletsLeftInMagazine : 0);
		int item3 = ((weaponIdentification != null) ? weaponIdentification.totalBullets : 0);
		ReleaseCurrentWeapon();
		InstantiateWeapon(newWeapon, weaponReference.CurrentWeaponIndex, newWeaponBullets, newWeaponTotalBullets, newWeaponAttachmentKeys);
		return (item, item2, item3);
	}

	public bool TryToAddWeapons(Weapon_SO weapon, int currentBullets, int totalBullets, List<AttachmentIdentifier_SO> attachmentKeys)
	{
		if ((bool)cfSlots && weapon != null)
		{
			int num = cfSlots.SlotFor(weapon);
			if (weaponReference.Inventory[num] != null)
			{
				return false;
			}
			InstantiateWeapon(weapon, num, currentBullets, totalBullets, attachmentKeys);
			cfSlots.SelectInventorySlot(num);
			return true;
		}
		var (flag, inventoryIndex) = CheckIfInventoryIsFull();
		if (flag)
		{
			return false;
		}
		InstantiateWeapon(weapon, inventoryIndex, currentBullets, totalBullets, attachmentKeys);
		return true;
	}

	public (bool, int) CheckIfInventoryIsFull()
	{
		if (weaponReference.CurrentWeaponIndex >= 0 && weaponReference.CurrentWeaponIndex < settings.inventorySize && weaponReference.Inventory[weaponReference.CurrentWeaponIndex] == null)
		{
			return (false, weaponReference.CurrentWeaponIndex);
		}
		for (int i = 0; i < settings.inventorySize; i++)
		{
			if (weaponReference.Inventory[i] == null)
			{
				return (false, i);
			}
		}
		return (true, 0);
	}

	public bool AddDuplicateWeaponAmmo(int ammo)
	{
		for (int i = 0; i < weaponReference.Inventory.Length; i++)
		{
			if ((bool)weaponReference.Inventory[i] && weaponReference.Inventory[i].weapon == weapon && weapon.limitedMagazines)
			{
				weaponReference.Inventory[i].totalBullets += ammo;
				return true;
			}
		}
		return false;
	}

	public bool TrySelectOccupiedSlot(int slot)
	{
		if (isHolstering || isSwitching || slot < 0 || slot >= weaponReference.Inventory.Length || !weaponReference.Inventory[slot])
		{
			return false;
		}
		if (slot == weaponReference.CurrentWeaponIndex && weaponReference.Id == weaponReference.Inventory[slot])
		{
			return false;
		}
		if ((bool)cfSlots)
		{
			cfSlots.BeforeSwitch(slot);
		}
		ChangeWeaponIndex(slot);
		return true;
	}

	private (Weapon_SO, int, int) SwapCFWeapon(Weapon_SO next, int clip, int reserve, List<AttachmentIdentifier_SO> attachments)
	{
		if (switchingCoroutine != null)
		{
			context.CoroutineRunner.StopCoroutine(switchingCoroutine);
			switchingCoroutine = null;
			isSwitching = (isHolstering = false);
		}
		int num = cfSlots.SlotFor(next);
		WeaponIdentification weaponIdentification = weaponReference.Inventory[num];
		(Weapon_SO, int, int) result = (weaponIdentification ? weaponIdentification.weapon : null, weaponIdentification ? weaponIdentification.bulletsLeftInMagazine : 0, weaponIdentification ? weaponIdentification.totalBullets : 0);
		if (num == weaponReference.CurrentWeaponIndex)
		{
			cfSlots.BeforeSwitch(num);
			weaponEvents.Events.OnSwitchingWeapon?.Invoke();
			ReleaseCurrentWeapon();
			InstantiateWeapon(next, num, clip, reserve, attachments);
			return result;
		}
		InstantiateWeapon(next, num, clip, reserve, attachments);
		cfSlots.SelectInventorySlot(num);
		return result;
	}

	private void ChangeWeaponIndex(int newIndex)
	{
		if (!isHolstering)
		{
			weaponEvents.Events.OnSwitchingWeapon?.Invoke();
			weaponReference.CurrentWeaponIndex = newIndex;
			SelectWeapon();
		}
	}
}
