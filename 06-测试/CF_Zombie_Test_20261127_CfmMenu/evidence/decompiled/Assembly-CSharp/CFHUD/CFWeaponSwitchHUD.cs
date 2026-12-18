using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using cowsins;

namespace CFHUD;

[DefaultExecutionOrder(1110)]
public class CFWeaponSwitchHUD : MonoBehaviour
{
	[Serializable]
	public class Slot
	{
		public RectTransform root;

		public Image background;

		public Image weapon;
	}

	public Sprite slotBackground;

	public CFArsenalCatalog catalog;

	public Slot[] slots;

	private CFClassicHUD hud;

	private WeaponController controller;

	private WeaponIdentification previous;

	private readonly Dictionary<Weapon_SO, int> categories = new Dictionary<Weapon_SO, int>();

	private readonly Dictionary<Weapon_SO, Sprite> icons = new Dictionary<Weapon_SO, Sprite>();

	private float switchedAt = -100f;

	private int selected;

	public bool IsVisible => Time.unscaledTime - switchedAt < 1.5f;

	public int SelectedSlot => selected;

	public void BuildVisuals()
	{
		RectTransform component = new GameObject("CFWeaponSwitch", typeof(RectTransform)).GetComponent<RectTransform>();
		component.SetParent(base.transform, worldPositionStays: false);
		Vector2 anchorMin = (component.anchorMax = new Vector2(1f, 0.5f));
		component.anchorMin = anchorMin;
		component.pivot = new Vector2(0.5f, 0.5f);
		component.anchoredPosition = new Vector2(-213f, 0f);
		component.sizeDelta = Vector2.zero;
		slots = new Slot[4];
		string[] array = new string[4] { "Main", "Secondary", "Knife", "Throw" };
		for (int i = 0; i < slots.Length; i++)
		{
			RectTransform component2 = new GameObject(array[i], typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
			component2.SetParent(component, worldPositionStays: false);
			anchorMin = (component2.anchorMax = new Vector2(0.5f, 0.5f));
			component2.anchorMin = anchorMin;
			component2.pivot = new Vector2(0f, 1f);
			component2.anchoredPosition = new Vector2(0f, -59 * i);
			component2.sizeDelta = new Vector2(256f, 64f);
			Image component3 = component2.GetComponent<Image>();
			component3.sprite = slotBackground;
			component3.raycastTarget = false;
			component3.color = new Color(1f, 1f, 1f, 0f);
			Image component4 = new GameObject("Weapon", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
			component4.rectTransform.SetParent(component2, worldPositionStays: false);
			component4.raycastTarget = false;
			component4.color = new Color(1f, 1f, 1f, 0f);
			slots[i] = new Slot
			{
				root = component2,
				background = component3,
				weapon = component4
			};
		}
		AlignIcons();
	}

	public void AlignIcons()
	{
		if (slots != null)
		{
			Slot[] array = slots;
			foreach (Slot obj in array)
			{
				RectTransform rectTransform = obj.weapon.rectTransform;
				Vector2 anchorMin = (rectTransform.anchorMax = new Vector2(0f, 1f));
				rectTransform.anchorMin = anchorMin;
				rectTransform.pivot = new Vector2(0.5f, 0.5f);
				rectTransform.anchoredPosition = new Vector2(97f, -29f);
				rectTransform.sizeDelta = new Vector2(186f, 50f);
				obj.weapon.preserveAspect = true;
			}
		}
	}

	private void Start()
	{
		AlignIcons();
		hud = GetComponent<CFClassicHUD>();
		controller = hud.weapons;
		CFClassicHUD.WeaponArt[] weaponArt = hud.weaponArt;
		foreach (CFClassicHUD.WeaponArt weaponArt2 in weaponArt)
		{
			if ((bool)weaponArt2.weapon)
			{
				icons[weaponArt2.weapon] = (weaponArt2.line ? weaponArt2.line : weaponArt2.weapon.icon);
			}
		}
		if ((bool)catalog)
		{
			CFArsenalCatalog.Entry[] entries = catalog.entries;
			foreach (CFArsenalCatalog.Entry entry in entries)
			{
				categories[entry.weapon] = ((entry.category == "Pistol") ? 1 : ((entry.category == "Melee") ? 2 : ((entry.category == "Throwable" || entry.category == "Equipment") ? 3 : 0)));
			}
		}
		RefreshInventory();
	}

	private int Category(WeaponIdentification id)
	{
		if (!id)
		{
			return 0;
		}
		CFSpecialWeapon component = id.GetComponent<CFSpecialWeapon>();
		if ((bool)component)
		{
			if (!component.IsMelee)
			{
				return 3;
			}
			return 2;
		}
		if (categories.TryGetValue(id.weapon, out var value))
		{
			return value;
		}
		if (id.weapon.shootStyle == ShootStyle.Melee)
		{
			return 2;
		}
		if (controller.Inventory == null || controller.Inventory.Length <= 1 || !(controller.Inventory[1] == id))
		{
			return 0;
		}
		return 1;
	}

	public void RefreshInventory()
	{
		if (!controller)
		{
			return;
		}
		Slot[] array = slots;
		foreach (Slot obj in array)
		{
			obj.weapon.sprite = null;
			obj.weapon.gameObject.SetActive(value: false);
		}
		if (controller.Inventory != null)
		{
			WeaponIdentification[] inventory = controller.Inventory;
			foreach (WeaponIdentification weaponIdentification in inventory)
			{
				if ((bool)weaponIdentification && (bool)weaponIdentification.weapon)
				{
					int num = Category(weaponIdentification);
					Slot slot = slots[num];
					slot.weapon.sprite = (icons.TryGetValue(weaponIdentification.weapon, out var value) ? value : weaponIdentification.weapon.icon);
					slot.weapon.gameObject.SetActive(slot.weapon.sprite);
				}
			}
		}
		if ((bool)controller.Id && (bool)controller.Weapon)
		{
			Slot slot2 = slots[Category(controller.Id)];
			slot2.weapon.sprite = (icons.TryGetValue(controller.Weapon, out var value2) ? value2 : controller.Weapon.icon);
			slot2.weapon.gameObject.SetActive(slot2.weapon.sprite);
		}
	}

	public void ShowSelection()
	{
		if ((bool)controller && (bool)controller.Id)
		{
			RefreshInventory();
			selected = Category(controller.Id);
			switchedAt = Time.unscaledTime;
		}
	}

	private void LateUpdate()
	{
		if (!controller)
		{
			return;
		}
		if (previous != controller.Id)
		{
			previous = controller.Id;
			RefreshInventory();
			if ((bool)previous)
			{
				ShowSelection();
			}
		}
		float num = Time.unscaledTime - switchedAt;
		for (int i = 0; i < slots.Length; i++)
		{
			bool flag = i == selected;
			float a = ((num < 0.3f) ? Mathf.Lerp(flag ? 0.5f : 0f, flag ? 1f : 0.5f, Mathf.Clamp01(num / 0.3f)) : Mathf.Lerp(flag ? 1f : 0.5f, 0f, Mathf.Clamp01((num - 0.3f) / (flag ? 1.2f : 0.5f))));
			float x = ((num < 0.3f) ? Mathf.Lerp(0f, flag ? (-20) : 20, Mathf.Clamp01(num / 0.3f)) : Mathf.Lerp(flag ? (-20) : 20, 0f, Mathf.Clamp01((num - 0.3f) / 0.5f)));
			slots[i].root.anchoredPosition = new Vector2(x, -59 * i);
			Color color = new Color(1f, 1f, 1f, a);
			slots[i].background.color = color;
			slots[i].weapon.color = color;
		}
	}

	private void OnDisable()
	{
		if (slots != null)
		{
			Slot[] array = slots;
			foreach (Slot slot in array)
			{
				Image background = slot.background;
				Color color = (slot.weapon.color = new Color(1f, 1f, 1f, 0f));
				background.color = color;
			}
		}
	}
}
