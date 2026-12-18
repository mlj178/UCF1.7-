namespace cowsins;

public class WeaponWeightSystem
{
	private WeaponContext context;

	private IWeaponReferenceProvider weaponReference;

	private IWeaponEventsProvider weaponEvents;

	private IPlayerMultipliers playerMultipliers;

	private bool isAddonAvailable;

	private Weapon_SO weapon => weaponReference.Weapon;

	public WeaponWeightSystem(WeaponContext context)
	{
		this.context = context;
		weaponReference = context.Dependencies.WeaponReference;
		weaponEvents = context.Dependencies.WeaponEvents;
		playerMultipliers = context.Dependencies.PlayerMultipliers;
		weaponEvents.Events.OnUnholster.AddListener(GetWeaponWeightModifierOnUnholster);
		weaponEvents.Events.OnReleaseWeapon.AddListener(GetWeaponWeightModifier);
		weaponEvents.Events.OnUnselectingWeapon.AddListener(GetWeaponWeightModifier);
		GetWeaponWeightModifier();
	}

	private void GetWeaponWeightModifierOnUnholster(bool prop, bool prop2)
	{
		GetWeaponWeightModifier();
	}

	public void GetWeaponWeightModifier()
	{
		if (!isAddonAvailable)
		{
			playerMultipliers.WeightMultiplier.BaseValue = ((weapon != null) ? weapon.weightMultiplier : 1f);
		}
	}
}
