using System.Collections.Generic;

namespace cowsins;

public interface IWeaponBehaviourProvider
{
	bool IsAiming { get; set; }

	bool IsReloading { get; set; }

	bool IsShooting { get; set; }

	bool AlternateAiming { get; }

	bool IsMeleeAvailable { get; set; }

	float AimingCamShakeMultiplier { get; }

	float CrouchingCamShakeMultiplier { get; set; }

	bool AddDuplicateWeaponAmmo(int amount);

	bool TryToAddWeapons(Weapon_SO weapon, int currentBullets, int totalBullets, List<AttachmentIdentifier_SO> attachments);

	(Weapon_SO, int, int) SwapWeapons(Weapon_SO weapon, int currentBullets, int totalBullets, List<AttachmentIdentifier_SO> attachments);
}
