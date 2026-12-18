using UnityEngine;

namespace cowsins;

public interface IWeaponReferenceProvider
{
	Camera MainCamera { get; }

	Weapon_SO Weapon { get; set; }

	WeaponIdentification Id { get; set; }

	int CurrentWeaponIndex { get; set; }

	WeaponIdentification[] Inventory { get; set; }

	Transform WeaponHolder { get; }
}
