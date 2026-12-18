using System.Collections;
using CFBots;
using UnityEngine;
using UnityEngine.InputSystem;
using cowsins;

[DefaultExecutionOrder(-1100)]
[RequireComponent(typeof(WeaponController))]
public class CFWeaponSlots : MonoBehaviour
{
	public CFArsenalCatalog catalog;

	private WeaponController controller;

	private PlayerStats player;

	private PlayerControl control;

	private InputActionMap hotkeys;

	private int previousIndex = -1;

	private int queuedSlot = -1;

	private int lastEquipment = 3;

	public int CurrentInventoryIndex
	{
		get
		{
			if (!controller)
			{
				return -1;
			}
			return controller.CurrentWeaponIndex;
		}
	}

	public int CurrentSlot => Group(CurrentInventoryIndex);

	public int PreviousSlot => Group(previousIndex);

	public int ThrowableCount
	{
		get
		{
			int num = 0;
			for (int i = 3; i <= 5; i++)
			{
				if (HasIndex(i))
				{
					num++;
				}
			}
			return num;
		}
	}

	private static int Group(int index)
	{
		if (index >= 0)
		{
			return Mathf.Min(index, 3);
		}
		return -1;
	}

	private void Awake()
	{
		controller = GetComponent<WeaponController>();
		player = GetComponent<PlayerStats>();
		control = GetComponent<PlayerControl>();
		controller.settings.inventorySize = 7;
		controller.settings.allowNumberKeyWeaponSwitch = false;
		controller.settings.allowMouseWheelWeaponSwitch = false;
		hotkeys = new InputActionMap("CF Weapon Slots");
		for (int i = 0; i < 4; i++)
		{
			int slot = i;
			hotkeys.AddAction("Slot " + (i + 1), InputActionType.Button, "<Keyboard>/" + (i + 1)).performed += delegate
			{
				if (CanInput())
				{
					SelectSlot(slot);
				}
			};
		}
		hotkeys.AddAction("Previous weapon", InputActionType.Button, "<Keyboard>/q").performed += delegate
		{
			if (CanInput())
			{
				SelectPrevious();
			}
		};
		hotkeys.AddAction("Scroll weapon", InputActionType.Value, "<Mouse>/scroll/y").performed += delegate(InputAction.CallbackContext ctx)
		{
			float num = ctx.ReadValue<float>();
			if (CanInput() && num != 0f && (Keyboard.current == null || !Keyboard.current.tabKey.isPressed))
			{
				Cycle((!(num > 0f)) ? 1 : (-1));
			}
		};
	}

	private void OnEnable()
	{
		hotkeys?.Enable();
	}

	private void OnDisable()
	{
		hotkeys?.Disable();
	}

	private IEnumerator Start()
	{
		controller.Events.OnReleaseWeapon.AddListener(AfterRelease);
		GetComponent<PlayerDependencies>().PlayerMovementEvents.Events.OnRespawn.AddListener(OnRespawn);
		yield return null;
		RestoreThrowables();
	}

	private void OnDestroy()
	{
		hotkeys?.Dispose();
		if ((bool)controller)
		{
			controller.Events.OnReleaseWeapon.RemoveListener(AfterRelease);
			PlayerMovement component = GetComponent<PlayerMovement>();
			if ((bool)component)
			{
				component.Events.OnRespawn.RemoveListener(OnRespawn);
			}
		}
	}

	private void OnRespawn(Vector3 p, Quaternion r, bool a, bool b)
	{
		RestoreThrowables();
	}

	public void EnsureDefaultKnife()
	{
		if (!catalog || controller.Inventory == null || HasIndex(2))
		{
			return;
		}
		CFArsenalCatalog.Entry[] entries = catalog.entries;
		foreach (CFArsenalCatalog.Entry entry in entries)
		{
			CFSpecialWeapon cFSpecialWeapon = (((bool)entry.weapon && (bool)entry.weapon.weaponObject) ? entry.weapon.weaponObject.GetComponent<CFSpecialWeapon>() : null);
			if ((bool)cFSpecialWeapon && cFSpecialWeapon.kind == CFSpecialKind.Knife)
			{
				controller.InstantiateWeapon(entry.weapon, 2, 1, 0, null);
				break;
			}
		}
	}

	private void RestoreThrowables()
	{
		EnsureDefaultKnife();
		if (!catalog || controller.Inventory == null)
		{
			return;
		}
		CFArsenalCatalog.Entry[] entries = catalog.entries;
		foreach (CFArsenalCatalog.Entry entry in entries)
		{
			CFSpecialWeapon component = entry.weapon.weaponObject.GetComponent<CFSpecialWeapon>();
			if ((bool)component && component.kind >= CFSpecialKind.Grenade && component.kind <= CFSpecialKind.Smoke)
			{
				int num = SlotFor(entry.weapon);
				if (!HasIndex(num))
				{
					controller.InstantiateWeapon(entry.weapon, num, 1, 0, null);
					continue;
				}
				controller.Inventory[num].bulletsLeftInMagazine = 1;
				controller.Inventory[num].totalBullets = 0;
			}
		}
		if (!HasIndex(CurrentInventoryIndex))
		{
			StartCoroutine(SelectAfterRelease());
		}
	}

	public int SlotFor(Weapon_SO weapon)
	{
		if (!weapon)
		{
			return -1;
		}
		CFSpecialWeapon cFSpecialWeapon = (weapon.weaponObject ? weapon.weaponObject.GetComponent<CFSpecialWeapon>() : null);
		if ((bool)cFSpecialWeapon)
		{
			if (!cFSpecialWeapon.IsMelee)
			{
				if (cFSpecialWeapon.kind != CFSpecialKind.Flash)
				{
					if (cFSpecialWeapon.kind != CFSpecialKind.Smoke)
					{
						if (cFSpecialWeapon.kind != CFSpecialKind.C4)
						{
							return 3;
						}
						return 6;
					}
					return 5;
				}
				return 4;
			}
			return 2;
		}
		if ((bool)catalog)
		{
			CFArsenalCatalog.Entry[] entries = catalog.entries;
			foreach (CFArsenalCatalog.Entry entry in entries)
			{
				if (!(entry.weapon == weapon))
				{
					continue;
				}
				if (!(entry.category == "Pistol"))
				{
					if (!(entry.category == "Melee"))
					{
						if (!(entry.category == "Equipment"))
						{
							return 0;
						}
						return 3;
					}
					return 2;
				}
				return 1;
			}
		}
		if (weapon.shootStyle == ShootStyle.Melee)
		{
			return 2;
		}
		string text = weapon.name.ToLowerInvariant();
		if (!text.Contains("pistol") && !text.Contains("revolver"))
		{
			return 0;
		}
		return 1;
	}

	private bool HasIndex(int i)
	{
		if ((bool)controller && controller.Inventory != null && i >= 0 && i < controller.Inventory.Length)
		{
			return controller.Inventory[i];
		}
		return false;
	}

	public bool HasWeapon(int slot)
	{
		if (slot != 3)
		{
			return HasIndex(slot);
		}
		for (int i = 3; i < 7; i++)
		{
			if (HasIndex(i))
			{
				return true;
			}
		}
		return false;
	}

	private bool CanInput()
	{
		CFNanoActor component = GetComponent<CFNanoActor>();
		if (((object)component == null || !component.WeaponsLocked) && (bool)controller && controller.weaponInventoryBehaviour != null && (bool)player && !player.IsDead && (bool)control && control.IsControllable && control.ActionsControllable && !PauseMenu.isPaused && !CFBotMatch.IsAnyMenuOpen)
		{
			return !CFViewmodelTuner.IsAnyOpen;
		}
		return false;
	}

	private void Update()
	{
		if (!CanInput())
		{
			return;
		}
		if (queuedSlot >= 0)
		{
			int num = queuedSlot;
			queuedSlot = -1;
			if (HasIndex(num) && (CurrentInventoryIndex != num || controller.Id != controller.Inventory[num]) && !controller.weaponInventoryBehaviour.TrySelectOccupiedSlot(num))
			{
				queuedSlot = num;
			}
		}
		InputManager inputManager = GetComponent<PlayerDependencies>().InputManager;
		if (inputManager.NextWeapon || inputManager.PreviousWeapon)
		{
			Cycle((!inputManager.PreviousWeapon) ? 1 : (-1));
		}
	}

	private void Cycle(int direction)
	{
		for (int i = 1; i <= 7; i++)
		{
			int num = (CurrentInventoryIndex + direction * i + 14) % 7;
			if (HasIndex(num))
			{
				SelectInventorySlot(num);
				break;
			}
		}
	}

	public bool SelectSlot(int slot)
	{
		if (slot != 3)
		{
			return SelectInventorySlot(slot);
		}
		int num = lastEquipment;
		if (CurrentSlot == 3)
		{
			for (int i = 1; i <= 4; i++)
			{
				int num2 = 3 + (CurrentInventoryIndex - 3 + i) % 4;
				if (HasIndex(num2))
				{
					num = num2;
					break;
				}
			}
		}
		else if (!HasIndex(num))
		{
			for (int j = 1; j <= 4; j++)
			{
				int num3 = 3 + (lastEquipment - 3 + j) % 4;
				if (HasIndex(num3))
				{
					num = num3;
					break;
				}
			}
		}
		return SelectInventorySlot(num);
	}

	public bool SelectInventorySlot(int slot)
	{
		if (!HasIndex(slot) || player.IsDead || (slot == CurrentInventoryIndex && controller.Id == controller.Inventory[slot]))
		{
			return false;
		}
		if (controller.weaponInventoryBehaviour.TrySelectOccupiedSlot(slot))
		{
			queuedSlot = -1;
			return true;
		}
		queuedSlot = slot;
		return true;
	}

	public bool SelectPrevious()
	{
		if (HasIndex(previousIndex))
		{
			return SelectInventorySlot(previousIndex);
		}
		return false;
	}

	public void BeforeSwitch(int next)
	{
		if (Group(CurrentInventoryIndex) != Group(next) && HasIndex(CurrentInventoryIndex))
		{
			previousIndex = CurrentInventoryIndex;
		}
		if (next >= 3)
		{
			lastEquipment = next;
		}
		controller.reloadBehaviour.StopReload();
		controller.aimBehaviour.Exit();
		InputManager inputManager = GetComponent<PlayerDependencies>().InputManager;
		inputManager.Reloading = (inputManager.Aiming = (inputManager.Shooting = false));
	}

	public bool AddDuplicateAmmo(Weapon_SO incoming, int ammo)
	{
		int num = SlotFor(incoming);
		if (!HasIndex(num) || controller.Inventory[num].weapon != incoming || !incoming.limitedMagazines)
		{
			return false;
		}
		controller.Inventory[num].totalBullets += ammo;
		controller.Events.OnWeaponInventoryChanged.Invoke(num, incoming);
		return true;
	}

	private void AfterRelease()
	{
		StartCoroutine(SelectAfterRelease());
	}

	private IEnumerator SelectAfterRelease()
	{
		yield return null;
		if (!player || player.IsDead || HasIndex(CurrentInventoryIndex))
		{
			yield break;
		}
		if (HasIndex(previousIndex))
		{
			SelectInventorySlot(previousIndex);
			yield break;
		}
		for (int i = 0; i < 7; i++)
		{
			if (HasIndex(i))
			{
				SelectInventorySlot(i);
				break;
			}
		}
	}
}
