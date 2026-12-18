using System.Collections;
using UnityEngine;

namespace cowsins;

public class InventoryHUDModule : MonoBehaviour, IHUDModule
{
	[Tooltip("Attach the CanvasGroup that contains the inventory")]
	[SerializeField]
	private CanvasGroup inventoryContainer;

	[SerializeField]
	private WeaponsInventoryUISlot inventoryUISlot;

	[SerializeField]
	private Crosshair crosshair;

	private Coroutine inventoryFadeCoroutine;

	private IWeaponReferenceProvider weaponController;

	private IWeaponEventsProvider weaponEvents;

	private IInteractEventsProvider interactEvents;

	public WeaponsInventoryUISlot[] weaponsInventoryUISlots { get; private set; }

	public Crosshair Crosshair => crosshair;

	public CrosshairShape crosshairShape { get; private set; }

	public void Initialize(PlayerDependencies dependencies)
	{
		weaponController = dependencies.WeaponReference;
		weaponEvents = dependencies.WeaponEvents;
		interactEvents = dependencies.InteractEvents;
		crosshairShape = crosshair?.GetComponent<CrosshairShape>();
		if (weaponEvents != null)
		{
			weaponEvents.Events.OnSwitchingWeapon.AddListener(StartFadingInventory);
			weaponEvents.Events.OnSelectWeapon.AddListener(SelectInventoryUISlot);
			weaponEvents.Events.OnWeaponInventoryChanged.AddListener(SetInventoryUISlotWeapon);
			weaponEvents.Events.OnInitializeWeaponSystem.AddListener(CreateInventoryUI);
		}
		if (interactEvents != null)
		{
			interactEvents.Events.OnDrop.AddListener(ResetCrosshairToDefault);
		}
		StartFadingInventory();
	}

	private void OnDestroy()
	{
		if (weaponEvents != null)
		{
			weaponEvents.Events.OnSwitchingWeapon.RemoveListener(StartFadingInventory);
			weaponEvents.Events.OnSelectWeapon.RemoveListener(SelectInventoryUISlot);
			weaponEvents.Events.OnWeaponInventoryChanged.RemoveListener(SetInventoryUISlotWeapon);
			weaponEvents.Events.OnInitializeWeaponSystem.RemoveListener(CreateInventoryUI);
		}
		if (interactEvents != null)
		{
			interactEvents.Events.OnDrop.RemoveListener(ResetCrosshairToDefault);
		}
	}

	private void StartFadingInventory()
	{
		if (inventoryContainer != null)
		{
			inventoryContainer.alpha = 1f;
		}
		if (base.gameObject.activeInHierarchy)
		{
			if (inventoryFadeCoroutine != null)
			{
				StopCoroutine(inventoryFadeCoroutine);
			}
			inventoryFadeCoroutine = StartCoroutine(FadeInventory());
		}
	}

	private IEnumerator FadeInventory()
	{
		if (!(inventoryContainer == null))
		{
			while (inventoryContainer.alpha > 0f)
			{
				inventoryContainer.alpha -= Time.deltaTime;
				yield return null;
			}
		}
	}

	private void CreateInventoryUI(int inventorySize)
	{
		weaponsInventoryUISlots = new WeaponsInventoryUISlot[inventorySize];
		if (inventoryContainer == null || inventoryUISlot == null)
		{
			return;
		}
		foreach (Transform item in inventoryContainer.transform)
		{
			Object.Destroy(item.gameObject);
		}
		for (int i = 0; i < inventorySize; i++)
		{
			WeaponsInventoryUISlot weaponsInventoryUISlot = Object.Instantiate(inventoryUISlot, Vector3.zero, Quaternion.identity, inventoryContainer.transform);
			weaponsInventoryUISlot.Initialize(i);
			weaponsInventoryUISlots[i] = weaponsInventoryUISlot;
		}
	}

	public void SelectInventoryUISlot()
	{
		if (weaponController == null)
		{
			return;
		}
		int currentWeaponIndex = weaponController.CurrentWeaponIndex;
		if (weaponsInventoryUISlots != null && currentWeaponIndex < weaponsInventoryUISlots.Length)
		{
			WeaponsInventoryUISlot[] array = weaponsInventoryUISlots;
			for (int i = 0; i < array.Length; i++)
			{
				array[i]?.Deselect();
			}
			weaponsInventoryUISlots[currentWeaponIndex]?.Select();
		}
	}

	public void SetInventoryUISlotWeapon(int selectedIndex, Weapon_SO newWeapon)
	{
		if (weaponsInventoryUISlots != null && selectedIndex < weaponsInventoryUISlots.Length)
		{
			weaponsInventoryUISlots[selectedIndex]?.SetWeapon(newWeapon);
			if (weaponController != null && weaponController.CurrentWeaponIndex == selectedIndex)
			{
				crosshairShape?.SetCrosshair(newWeapon?.crosshairParts);
			}
		}
	}

	private void ResetCrosshairToDefault()
	{
		crosshairShape?.ResetCrosshairToDefault();
	}
}
