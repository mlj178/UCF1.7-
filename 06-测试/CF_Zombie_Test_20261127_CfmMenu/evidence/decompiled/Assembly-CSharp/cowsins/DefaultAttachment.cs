using System;
using System.Collections.Generic;
using UnityEngine;

namespace cowsins;

[Serializable]
public class DefaultAttachment
{
	[Serializable]
	public class AttachmentEntry
	{
		public AttachmentType type;

		public Attachment attachment;
	}

	[SerializeField]
	private List<AttachmentEntry> defaultAttachmentsList = new List<AttachmentEntry>();

	[NonSerialized]
	private Dictionary<AttachmentType, Attachment> defaultAttachments;

	public Dictionary<AttachmentType, Attachment> DefaultAttachments
	{
		get
		{
			if (defaultAttachments == null)
			{
				defaultAttachments = new Dictionary<AttachmentType, Attachment>();
				foreach (AttachmentEntry defaultAttachments in defaultAttachmentsList)
				{
					if (defaultAttachments != null && !this.defaultAttachments.ContainsKey(defaultAttachments.type))
					{
						this.defaultAttachments.Add(defaultAttachments.type, defaultAttachments.attachment);
					}
				}
			}
			return this.defaultAttachments;
		}
	}
}
