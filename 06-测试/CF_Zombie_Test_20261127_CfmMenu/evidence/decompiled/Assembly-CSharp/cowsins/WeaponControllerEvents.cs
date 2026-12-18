using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace cowsins;

public class WeaponControllerEvents
{
	public readonly UnityEvent<int> OnInitializeWeaponSystem = new UnityEvent<int>();

	public readonly UnityEvent OnShoot = new UnityEvent();

	public readonly UnityEvent<float> OnShootShake = new UnityEvent<float>();

	public readonly UnityEvent<float> OnShootApplyFOV = new UnityEvent<float>();

	public readonly UnityEvent OnShootSpawnEffects = new UnityEvent();

	public readonly UnityEvent OnShootHitscanProjectile = new UnityEvent();

	public readonly UnityEvent<int, float, RaycastHit, bool> OnHit = new UnityEvent<int, float, RaycastHit, bool>();

	public readonly UnityEvent<int, RaycastHit> OnInstantiateBulletHoleImpact = new UnityEvent<int, RaycastHit>();

	public readonly UnityEvent OnReduceAmmo = new UnityEvent();

	public readonly UnityEvent<bool> OnAmmoChanged = new UnityEvent<bool>();

	public readonly UnityEvent OnStartReload = new UnityEvent();

	public readonly UnityEvent OnCancelReload = new UnityEvent();

	public readonly UnityEvent OnFinishReload = new UnityEvent();

	public readonly UnityEvent<bool, bool> OnReloadUIChanged = new UnityEvent<bool, bool>();

	public readonly UnityEvent OnWeaponCooling = new UnityEvent();

	public readonly UnityEvent<float> OnAimStart = new UnityEvent<float>();

	public readonly UnityEvent OnAiming = new UnityEvent();

	public readonly UnityEvent OnAimStop = new UnityEvent();

	public readonly UnityEvent OnSelectWeapon = new UnityEvent();

	public readonly UnityEvent<WeaponIdentification> OnEquipWeapon = new UnityEvent<WeaponIdentification>();

	public readonly UnityEvent OnSwitchingWeapon = new UnityEvent();

	public readonly UnityEvent<bool, bool> OnUnholster = new UnityEvent<bool, bool>();

	public readonly UnityEvent OnUnselectingWeapon = new UnityEvent();

	public readonly UnityEvent OnReleaseWeapon = new UnityEvent();

	public readonly UnityEvent<int, Weapon_SO> OnWeaponInventoryChanged = new UnityEvent<int, Weapon_SO>();

	public readonly UnityEvent<WeaponIdentification, int, List<AttachmentIdentifier_SO>> OnAssignAttachmentsToWeapon = new UnityEvent<WeaponIdentification, int, List<AttachmentIdentifier_SO>>();

	public readonly UnityEvent<bool> OnEnemySpotted = new UnityEvent<bool>();

	public readonly UnityEvent<Transform> OnSecondaryAttack = new UnityEvent<Transform>();

	public event Func<float> OnGetSpread;

	public float RequestSpread()
	{
		return this.OnGetSpread?.Invoke() ?? 0f;
	}
}
