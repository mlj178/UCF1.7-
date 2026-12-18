using System;
using UnityEngine;

namespace cowsins;

public class UIEvents
{
	public static Action<GameObject> onEnableAttachmentUI;

	public static Action<Attachment, bool> onAttachmentUIElementClicked;

	public static Action<Attachment> onAttachmentUIElementClickedNewAttachment;

	public static Action<string> onEnemyKilled;

	public static Action<bool, bool, Vector3, float, bool> onEnemyHit;

	public static Action<Vector3> onHitDirectionIndicated;
}
