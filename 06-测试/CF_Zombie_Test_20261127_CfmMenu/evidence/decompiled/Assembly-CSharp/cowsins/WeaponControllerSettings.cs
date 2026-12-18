using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace cowsins;

[Serializable]
public class WeaponControllerSettings
{
	public enum HolsterBehaviour
	{
		None,
		OnlyWhenSelectingNull,
		Always
	}

	[Serializable]
	public class Events
	{
		public UnityEvent OnShoot;

		public UnityEvent OnStartAim;

		public UnityEvent OnAiming;

		public UnityEvent OnStopAim;

		public UnityEvent onStartReload;

		public UnityEvent OnFinishReload;

		public UnityEvent OnSecondaryMelee;

		public UnityEvent OnHit;

		public UnityEvent OnCriticalHit;

		public UnityEvent OnAttachAttachment;

		public UnityEvent OnUnholster;

		public UnityEvent OnInventorySlotChanged;

		public UnityEvent OnSelectWeapon;
	}

	[Serializable]
	public class CustomShotMethods
	{
		public Weapon_SO weapon;

		public UnityEvent OnShoot;
	}

	[Serializable]
	public class ImpactEffectEntry
	{
		public string layerName;

		public GameObject impact;

		[HideInInspector]
		public int cachedLayerIndex = -1;
	}

	[Serializable]
	public class ImpactEffects
	{
		public GameObject defaultImpact;

		public List<ImpactEffectEntry> impacts = new List<ImpactEffectEntry>();
	}

	[Tooltip("max amount of weapons you can have")]
	public int inventorySize;

	[Tooltip("An array that includes all your initial weapons.")]
	public Weapon_SO[] initialWeapons;

	public bool allowMouseWheelWeaponSwitch;

	public bool allowNumberKeyWeaponSwitch;

	[Tooltip("Attach your main camera")]
	public Camera mainCamera;

	[Tooltip("Attach your camera pivot object")]
	public Transform cameraPivot;

	[Tooltip("Attach your weapon holder")]
	public Transform weaponHolder;

	public bool canMelee;

	public GameObject meleeObject;

	public Transform meleeHeadBone;

	public float meleeAttackDamage;

	public float meleeRange;

	public float meleeCamShakeAmount;

	public float meleeDelay;

	public float reEnableMeleeAfterAction;

	public AudioClip meleeAudioClip;

	[Tooltip("If true you won\ufffdt have to press the reload button when you run out of bullets")]
	public bool autoReload;

	[Tooltip("Time (in seconds) it takes to reload automatically when Auto Reload is triggered.")]
	[Min(0f)]
	public float autoReloadDelay = 0.1f;

	[Tooltip("If true, the player will reload when pressing the reload key even if it\ufffds currently unholstering a weapon.")]
	public bool allowReloadWhileUnholstering;

	[Tooltip("If false, hold to aim, and release to stop aiming.")]
	public bool alternateAiming;

	[Tooltip("What objects should be hit")]
	public LayerMask hitLayer;

	[Tooltip("Controls when holster animations should be played when switching weapons.")]
	public HolsterBehaviour holsterBehaviour = HolsterBehaviour.OnlyWhenSelectingNull;

	public Events userEvents;

	public ImpactEffects impactEffects;

	[Tooltip("Used for weapons with custom shot method. Here, you can attach your scriptable objects and assign the method you want to call on shoot. Please only assign those scriptable objects that use custom shot methods, Otherwise it won\ufffdt work or you will run into issues.")]
	public CustomShotMethods[] customPrimaryShot;
}
