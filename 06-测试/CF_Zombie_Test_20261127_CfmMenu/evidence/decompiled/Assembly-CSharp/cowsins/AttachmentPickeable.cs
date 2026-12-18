using UnityEngine;

namespace cowsins;

public class AttachmentPickeable : Pickeable
{
	[Tooltip("Attachment to be picked up. Notice that attachment identifiers can be shared among attachments in different weapons.")]
	[SaveField]
	public AttachmentIdentifier_SO attachmentIdentifier;

	private int attachmentID;

	private Attachment atc;

	public Attachment Atc => atc;

	private void Start()
	{
		if (!dropped)
		{
			GetVisuals();
		}
	}

	public override void Interact(Transform player)
	{
		if (attachmentIdentifier == null)
		{
			CowsinsUtilities.LogError("<b><color=yellow>AttachmentIdentifier_SO</color></b> not found! Skipping Interaction.", this);
			return;
		}
		PlayerDependencies component = player.GetComponent<PlayerDependencies>();
		IWeaponReferenceProvider weaponReference = component.WeaponReference;
		IInteractEventsProvider interactEvents = component.InteractEvents;
		if (weaponReference.Weapon == null || !CheckCompatibleAttachment(weaponReference))
		{
			alreadyInteracted = false;
			return;
		}
		interactEvents.Events.OnAttachmentPickedUp?.Invoke(atc);
		alreadyInteracted = true;
		base.Interact(player);
		SpawnService.Despawn(base.gameObject);
	}

	public override void Drop(PlayerDependencies playerDependencies, PlayerOrientation orientation)
	{
		base.Drop(playerDependencies, orientation);
		GetVisuals();
	}

	public void GetVisuals()
	{
		if (attachmentIdentifier == null)
		{
			Debug.LogError("Attachment Identifier not set-up! Please assign a proper attachment identifier to your existing attachments, otherwise the system won\ufffdt work properly.");
			return;
		}
		interactText = attachmentIdentifier._name;
		image.sprite = attachmentIdentifier.icon;
		if (attachmentIdentifier.pickUpGraphics == null)
		{
			return;
		}
		foreach (Transform graphic in graphics)
		{
			Object.Destroy(graphic.gameObject);
		}
		Object.Instantiate(attachmentIdentifier.pickUpGraphics, base.transform.position, Quaternion.identity, graphics);
	}

	public override bool IsForbiddenInteraction(IWeaponReferenceProvider weaponController)
	{
		if (!AddonManager.instance.isInventoryAddonAvailable)
		{
			if (!(weaponController.Weapon != null) || CheckCompatibleAttachment(weaponController))
			{
				return weaponController.Weapon == null;
			}
			return true;
		}
		return false;
	}

	public bool CheckCompatibleAttachment(IWeaponReferenceProvider weaponController)
	{
		var (flag, attachment, num) = CowsinsUtilities.CompatibleAttachment(weaponController.Id, attachmentIdentifier);
		if (flag)
		{
			atc = attachment;
			attachmentID = num;
		}
		return flag;
	}
}
