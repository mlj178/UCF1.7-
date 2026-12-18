using UnityEngine;

namespace cowsins;

[CreateAssetMenu(fileName = "NewAttachmentIdentifier", menuName = "COWSINS/FPS ENGINE/New Attachment Identifier", order = 2)]
public class AttachmentIdentifier_SO : Item_SO
{
	public AttachmentType attachmentType;

	[Range(-1f, 1f)]
	[Tooltip("Percentage added to the base reload speed")]
	public float reloadSpeedIncrease;

	[Range(-1f, 1f)]
	[Tooltip("Percentage added to the base aim speed")]
	public float aimSpeedIncrease;

	[Range(-0.2f, 0.2f)]
	[Tooltip("Spread amount to reduce the base spread")]
	public float spreadDecrease;

	[Range(-1f, 1f)]
	[Tooltip("Percentage added to the base fire rate")]
	public float fireRateDecrease;

	[Range(-0.99f, 5f)]
	[Tooltip("Percentage added to the base damage")]
	public float damageIncrease;

	[Tooltip("Weight to add to the weapon. If it weighs less, set a negative value.")]
	public float weightAdded;

	[Range(-1f, 1f)]
	public float cameraShakeMultiplier;

	[Range(-1f, 1f)]
	[Tooltip("Percentage added to the base penetration")]
	public float penetrationIncrease;
}
