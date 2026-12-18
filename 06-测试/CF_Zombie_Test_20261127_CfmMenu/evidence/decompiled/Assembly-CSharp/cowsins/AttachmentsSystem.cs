using System;
using System.Collections.Generic;
using UnityEngine;

namespace cowsins;

public class AttachmentsSystem
{
	private WeaponContext context;

	private InputManager inputManager;

	private IWeaponReferenceProvider weaponReference;

	private WeaponControllerSettings settings;

	private Weapon_SO weapon => weaponReference.Weapon;

	private WeaponIdentification id => weaponReference.Id;

	private WeaponIdentification[] inventory => weaponReference.Inventory;

	public AttachmentsSystem(WeaponContext context)
	{
		this.context = context;
		settings = context.Settings;
		inputManager = context.InputManager;
		weaponReference = context.Dependencies.WeaponReference;
		UIEvents.onAttachmentUIElementClickedNewAttachment = (Action<Attachment>)Delegate.Combine(UIEvents.onAttachmentUIElementClickedNewAttachment, new Action<Attachment>(AssignNewAttachment));
		context.Dependencies.WeaponEvents.Events.OnAssignAttachmentsToWeapon.AddListener(AssignAttachmentsToWeapon);
		context.Dependencies.InteractEvents.Events.OnAttachmentPickedUp.AddListener(AssignNewAttachment);
	}

	public void AssignNewAttachment(AttachmentIdentifier_SO attachmentIdentifier_SO)
	{
		AssignNewAttachmentToWeapon(attachmentIdentifier_SO, weaponReference.CurrentWeaponIndex);
	}

	public void AssignNewAttachmentToWeapon(AttachmentIdentifier_SO attachmentIdentifier_SO, int inventoryIndex)
	{
		var (flag, attachment, _) = CowsinsUtilities.CompatibleAttachment(inventory[inventoryIndex], attachmentIdentifier_SO);
		if (flag)
		{
			AssignAttachmentToWeapon(attachment, inventoryIndex);
		}
	}

	public void AssignNewAttachment(Attachment attachment)
	{
		AssignAttachmentToWeapon(attachment, weaponReference.CurrentWeaponIndex);
	}

	public void AssignAttachmentToWeapon(Attachment attachment, int inventoryIndex)
	{
		if (attachment == null)
		{
			return;
		}
		if (attachment.attachmentIdentifier == null)
		{
			Debug.LogError("<color=red>[COWSINS]</color> Attachment Identifier not configured in " + attachment.name);
			return;
		}
		WeaponIdentification weaponIdentification = inventory[inventoryIndex];
		var (flag, attachment2, _) = CowsinsUtilities.CompatibleAttachment(weaponIdentification, attachment.attachmentIdentifier);
		if (!flag)
		{
			return;
		}
		AttachmentType attachmentType = attachment.attachmentIdentifier.attachmentType;
		AttachmentStateManager attachmentState = weaponIdentification.AttachmentState;
		Attachment current = attachmentState.GetCurrent(attachmentType);
		bool flag2 = attachmentState.IsCurrentDefault(attachmentType);
		if (current == attachment2)
		{
			return;
		}
		if (current != null)
		{
			current.gameObject.SetActive(value: false);
			if (!flag2)
			{
				context.Transform.GetComponent<InteractManager>().DropAttachment(current, enableDefault: false);
			}
		}
		attachment2.gameObject.SetActive(value: true);
		attachment2.Attach(weaponIdentification);
		settings.userEvents.OnAttachAttachment?.Invoke();
	}

	public void ToggleFlashLight()
	{
		Attachment attachment = inventory[weaponReference.CurrentWeaponIndex]?.AttachmentState.GetCurrent(AttachmentType.Flashlight);
		if (!(attachment == null))
		{
			attachment.AttachmentAction();
		}
	}

	private void AssignAttachmentsToWeapon(WeaponIdentification weaponPicked, int inventoryIndex, List<AttachmentIdentifier_SO> attachmentsToAssign)
	{
		foreach (AttachmentIdentifier_SO item in (attachmentsToAssign == null || attachmentsToAssign.Count <= 0) ? weaponPicked.AttachmentState.GetDefaultIdentifiers() : attachmentsToAssign)
		{
			AssignNewAttachmentToWeapon(item, inventoryIndex);
		}
	}
}
