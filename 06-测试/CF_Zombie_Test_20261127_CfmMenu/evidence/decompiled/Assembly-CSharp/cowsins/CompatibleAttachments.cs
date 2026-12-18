using System;
using System.Collections.Generic;
using UnityEngine;

namespace cowsins;

[Serializable]
public class CompatibleAttachments
{
	[Serializable]
	public class CompatibleAttachmentEntry
	{
		public AttachmentType type;

		public Attachment[] attachments;
	}

	[SerializeField]
	private List<CompatibleAttachmentEntry> compatibleAttachmentsList = new List<CompatibleAttachmentEntry>();

	private Dictionary<AttachmentType, Attachment[]> compatibleAttachmentsDict;

	private void EnsureDictInitialized()
	{
		if (compatibleAttachmentsDict != null)
		{
			return;
		}
		compatibleAttachmentsDict = new Dictionary<AttachmentType, Attachment[]>();
		foreach (CompatibleAttachmentEntry compatibleAttachments in compatibleAttachmentsList)
		{
			if (compatibleAttachments != null && !compatibleAttachmentsDict.ContainsKey(compatibleAttachments.type))
			{
				compatibleAttachmentsDict.Add(compatibleAttachments.type, compatibleAttachments.attachments);
			}
		}
	}

	public IReadOnlyList<Attachment> GetCompatible(AttachmentType type)
	{
		EnsureDictInitialized();
		if (compatibleAttachmentsDict.TryGetValue(type, out var value))
		{
			return value;
		}
		return new Attachment[0];
	}
}
