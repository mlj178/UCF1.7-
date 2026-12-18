using UnityEngine;

namespace cowsins;

public abstract class Attachment : MonoBehaviour
{
	[Title("Basic", true, 0f)]
	[Tooltip("Identifier of the attachment. You can have the same attachment within different weapons as long as they share this attachment identifierscriptable object.")]
	public AttachmentIdentifier_SO attachmentIdentifier;

	public virtual void Attach(WeaponIdentification Id)
	{
		base.gameObject.SetActive(value: true);
		if (attachmentIdentifier == null)
		{
			Debug.LogError("<color=red>[COWSINS]</color> Attachment Identifier not configured in " + base.name);
			return;
		}
		ModifyStats(Id, 1);
		Id.AttachmentState.SetCurrent(attachmentIdentifier.attachmentType, this);
	}

	public virtual void Dettach(WeaponIdentification Id)
	{
		base.gameObject.SetActive(value: false);
		if (attachmentIdentifier == null)
		{
			Debug.LogError("<color=red>[COWSINS]</color> Attachment Identifier not configured in " + base.name);
			return;
		}
		ModifyStats(Id, -1);
		Id.AttachmentState.RemoveCurrent(attachmentIdentifier.attachmentType);
	}

	public virtual void AttachmentAction()
	{
	}

	private void ModifyStats(WeaponIdentification Id, int direction)
	{
		Weapon_SO weapon = Id.weapon;
		Id.damage += (float)direction * (weapon.damagePerBullet * attachmentIdentifier.damageIncrease);
		Id.fireRate -= (float)direction * (weapon.fireRate * attachmentIdentifier.fireRateDecrease);
		Id.baseSpread -= (float)direction * (weapon.spreadAmount * attachmentIdentifier.spreadDecrease);
		Id.baseAimSpread -= (float)direction * (weapon.aimSpreadAmount * attachmentIdentifier.spreadDecrease);
		Id.aimSpeed += (float)direction * (weapon.aimingSpeed * attachmentIdentifier.aimSpeedIncrease);
		Id.reloadTime += (float)direction * (weapon.reloadTime * attachmentIdentifier.reloadSpeedIncrease);
		Id.emptyReloadTime += (float)direction * (weapon.emptyReloadTime * attachmentIdentifier.reloadSpeedIncrease);
		Id.weightMultiplier += (float)direction * (weapon.weightMultiplier * attachmentIdentifier.weightAdded);
		Id.camShakeAmount += (float)direction * (weapon.camShakeAmount * attachmentIdentifier.cameraShakeMultiplier);
		Id.penetrationAmount += (float)direction * (weapon.penetrationAmount * attachmentIdentifier.penetrationIncrease);
	}
}
