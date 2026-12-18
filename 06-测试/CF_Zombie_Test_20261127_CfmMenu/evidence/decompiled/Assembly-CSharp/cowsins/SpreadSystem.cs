namespace cowsins;

public class SpreadSystem
{
	private float spread;

	private WeaponContext context;

	private IWeaponReferenceProvider weaponReference;

	private IWeaponBehaviourProvider weaponBehaviour;

	public float Spread => spread;

	public SpreadSystem(WeaponContext context)
	{
		this.context = context;
		weaponReference = context.Dependencies.WeaponReference;
		weaponBehaviour = context.Dependencies.WeaponBehaviour;
		IWeaponEventsProvider weaponEvents = context.Dependencies.WeaponEvents;
		weaponEvents.Events.OnUnholster.AddListener(UpdateSpreadOnUnholster);
		weaponEvents.Events.OnAiming.AddListener(UpdateSpreadOnAiming);
		weaponEvents.Events.OnAimStop.AddListener(UpdateSpreadOnAimStop);
		weaponEvents.Events.OnGetSpread += GetCurrentSpread;
	}

	public void UpdateSpreadOnUnholster(bool autoReloadProp, bool prop2)
	{
		UpdateSpread(weaponBehaviour.IsAiming);
	}

	public void UpdateSpreadOnAiming()
	{
		UpdateSpread(isAiming: true);
	}

	public void UpdateSpreadOnAimStop()
	{
		UpdateSpread(isAiming: false);
	}

	public void UpdateSpread(bool isAiming)
	{
		float num = (isAiming ? weaponReference.Id.baseAimSpread : weaponReference.Id.baseSpread);
		UpdateSpread(num);
	}

	public void UpdateSpread(float spread)
	{
		if (weaponReference.Weapon != null && weaponReference.Weapon.applyBulletSpread)
		{
			this.spread = spread;
		}
	}

	public float GetCurrentSpread()
	{
		return spread;
	}
}
