using System;
using System.Collections.Generic;

namespace cowsins;

public class AttachmentStateManager
{
	private readonly WeaponIdentification weaponIdentification;

	private readonly Dictionary<AttachmentType, Attachment> currentAttachments;

	private readonly DefaultAttachment defaultAttachments;

	private readonly CompatibleAttachments compatibleAttachments;

	public AttachmentStateManager(WeaponIdentification weaponId, DefaultAttachment defaults, CompatibleAttachments compatible)
	{
		weaponIdentification = weaponId;
		defaultAttachments = defaults;
		compatibleAttachments = compatible;
		currentAttachments = new Dictionary<AttachmentType, Attachment>();
		foreach (AttachmentType value in Enum.GetValues(typeof(AttachmentType)))
		{
			currentAttachments[value] = null;
		}
	}

	public Attachment GetCurrent(AttachmentType type)
	{
		currentAttachments.TryGetValue(type, out var value);
		return value;
	}

	public void SetCurrent(AttachmentType type, Attachment attachment)
	{
		currentAttachments[type] = attachment;
	}

	public IReadOnlyDictionary<AttachmentType, Attachment> GetAllCurrent()
	{
		return currentAttachments;
	}

	public bool HasCurrent(AttachmentType type)
	{
		if (currentAttachments.ContainsKey(type))
		{
			return currentAttachments[type] != null;
		}
		return false;
	}

	public void RemoveCurrent(AttachmentType type)
	{
		if (currentAttachments.ContainsKey(type))
		{
			currentAttachments[type] = null;
		}
	}

	public void DeactivateCurrent(AttachmentType type)
	{
		if (currentAttachments.TryGetValue(type, out var value) && value != null)
		{
			value.gameObject.SetActive(value: false);
		}
	}

	public Attachment GetDefault(AttachmentType type)
	{
		if (defaultAttachments != null && defaultAttachments.DefaultAttachments.TryGetValue(type, out var value))
		{
			return value;
		}
		return null;
	}

	public List<AttachmentIdentifier_SO> GetDefaultIdentifiers()
	{
		List<AttachmentIdentifier_SO> list = new List<AttachmentIdentifier_SO>();
		if (defaultAttachments == null)
		{
			return list;
		}
		foreach (KeyValuePair<AttachmentType, Attachment> defaultAttachment in defaultAttachments.DefaultAttachments)
		{
			Attachment value = defaultAttachment.Value;
			if (value != null && value.attachmentIdentifier != null)
			{
				list.Add(value.attachmentIdentifier);
			}
		}
		return list;
	}

	public bool HasDefault(AttachmentType type)
	{
		DefaultAttachment defaultAttachment = defaultAttachments;
		if (defaultAttachment != null && defaultAttachment.DefaultAttachments.ContainsKey(type))
		{
			return defaultAttachments.DefaultAttachments[type] != null;
		}
		return false;
	}

	public IReadOnlyList<Attachment> GetCompatible(AttachmentType type)
	{
		return compatibleAttachments?.GetCompatible(type) ?? new List<Attachment>();
	}

	public bool IsCompatible(AttachmentIdentifier_SO attachmentIdentifier)
	{
		if (attachmentIdentifier == null || compatibleAttachments == null)
		{
			return false;
		}
		foreach (Attachment item in compatibleAttachments.GetCompatible(attachmentIdentifier.attachmentType))
		{
			if (item != null && item.attachmentIdentifier == attachmentIdentifier)
			{
				return true;
			}
		}
		return false;
	}

	public Attachment FindCompatibleAttachment(AttachmentIdentifier_SO attachmentIdentifier)
	{
		if (attachmentIdentifier == null || compatibleAttachments == null)
		{
			return null;
		}
		foreach (Attachment item in compatibleAttachments.GetCompatible(attachmentIdentifier.attachmentType))
		{
			if (item != null && item.attachmentIdentifier == attachmentIdentifier)
			{
				return item;
			}
		}
		return null;
	}

	public int GetCompatibleCount(AttachmentType type)
	{
		return (compatibleAttachments?.GetCompatible(type)?.Count).GetValueOrDefault();
	}

	public bool IsCurrentDefault(AttachmentType type)
	{
		Attachment current = GetCurrent(type);
		Attachment attachment = GetDefault(type);
		if (current == attachment)
		{
			return current != null;
		}
		return false;
	}

	public AttachmentState GetState(AttachmentType type)
	{
		Attachment current = GetCurrent(type);
		if (current == null)
		{
			return AttachmentState.None;
		}
		Attachment attachment = GetDefault(type);
		if (!(current == attachment))
		{
			return AttachmentState.Custom;
		}
		return AttachmentState.Default;
	}

	public bool HasAnyAttachment()
	{
		foreach (KeyValuePair<AttachmentType, Attachment> currentAttachment in currentAttachments)
		{
			if (currentAttachment.Value != null)
			{
				return true;
			}
		}
		return false;
	}

	public int GetCurrentCount()
	{
		int num = 0;
		foreach (KeyValuePair<AttachmentType, Attachment> currentAttachment in currentAttachments)
		{
			if (currentAttachment.Value != null)
			{
				num++;
			}
		}
		return num;
	}
}
