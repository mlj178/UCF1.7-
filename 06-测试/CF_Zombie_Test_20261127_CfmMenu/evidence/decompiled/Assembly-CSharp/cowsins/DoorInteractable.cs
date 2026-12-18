using System.Collections;
using UnityEngine;

namespace cowsins;

[RequireComponent(typeof(BoxCollider))]
public class DoorInteractable : Interactable
{
	[SerializeField]
	[Title("DOOR INTERACTABLE", true, 8f)]
	private string openInteractionText;

	[SerializeField]
	private string closeInteractionText;

	[SerializeField]
	private string lockedInteractionText;

	[SerializeField]
	[SaveField]
	private bool isLocked;

	[Tooltip("The pivot point for the door")]
	[SerializeField]
	private Transform doorPivot;

	[Tooltip("The Vector3 to add to the door on opened")]
	[SerializeField]
	private Vector3 offsetPosition;

	[Tooltip("How much you want to rotate the door")]
	[SerializeField]
	private float openedDoorRotation;

	[Tooltip("rotation speed")]
	[SerializeField]
	private float speed;

	[SerializeField]
	private AudioClip openDoorSFX;

	[SerializeField]
	private AudioClip closeDoorSFX;

	[SerializeField]
	private AudioClip lockedDoorSFX;

	private Quaternion closedRot;

	private Vector3 initialLocalPos;

	[SaveField]
	private int side;

	private Coroutine doorCoroutine;

	public bool IsLocked => isLocked;

	public AudioClip OpenDoorSFX => openDoorSFX;

	public AudioClip CloseDoorSFX => closeDoorSFX;

	private void Awake()
	{
		initialLocalPos = doorPivot.localPosition;
		closedRot = doorPivot.localRotation;
	}

	private void Start()
	{
		interactText = (isLocked ? lockedInteractionText : openInteractionText);
	}

	public override void Interact(Transform player)
	{
		if (isLocked)
		{
			SoundManager.Instance.PlaySound(lockedDoorSFX, 0f, 0.1f, randomPitch: true);
			return;
		}
		alreadyInteracted = !alreadyInteracted;
		interactText = (isLocked ? lockedInteractionText : (alreadyInteracted ? closeInteractionText : openInteractionText));
		if (alreadyInteracted)
		{
			SoundManager.Instance.PlaySound(openDoorSFX, 0f, 0.1f, randomPitch: true);
		}
		else
		{
			SoundManager.Instance.PlaySound(closeDoorSFX, 0f, 0.1f, randomPitch: true);
		}
		IPlayerMovementStateProvider component = player.GetComponent<IPlayerMovementStateProvider>();
		side = ((Vector3.Dot(base.transform.right, component.Orientation.Forward) > 0f) ? 1 : (-1));
		if (doorCoroutine != null)
		{
			StopCoroutine(doorCoroutine);
		}
		doorCoroutine = StartCoroutine(HandleDoorMovement());
		interactableEvents.OnInteract?.Invoke();
	}

	public void SetNetworkState(bool open, int playerSide, bool playAudio = true)
	{
		if (alreadyInteracted == open)
		{
			return;
		}
		alreadyInteracted = open;
		side = playerSide;
		interactText = (isLocked ? lockedInteractionText : (alreadyInteracted ? closeInteractionText : openInteractionText));
		if (playAudio)
		{
			if (alreadyInteracted)
			{
				SoundManager.Instance.PlaySound(openDoorSFX, 0f, 0.1f, randomPitch: true);
			}
			else
			{
				SoundManager.Instance.PlaySound(closeDoorSFX, 0f, 0.1f, randomPitch: true);
			}
		}
		if (doorCoroutine != null)
		{
			StopCoroutine(doorCoroutine);
		}
		doorCoroutine = StartCoroutine(HandleDoorMovement());
	}

	protected IEnumerator HandleDoorMovement()
	{
		Vector3 targetLocalPos = (alreadyInteracted ? (initialLocalPos + offsetPosition) : initialLocalPos);
		Quaternion targetRot = (alreadyInteracted ? (closedRot * Quaternion.Euler(0f, openedDoorRotation * (float)side, 0f)) : closedRot);
		while (Vector3.Distance(doorPivot.localPosition, targetLocalPos) > 0.01f || Quaternion.Angle(doorPivot.localRotation, targetRot) > 0.1f)
		{
			doorPivot.localPosition = Vector3.Lerp(doorPivot.localPosition, targetLocalPos, Time.deltaTime * speed);
			doorPivot.localRotation = Quaternion.Lerp(doorPivot.localRotation, targetRot, Time.deltaTime * speed);
			yield return null;
		}
		doorPivot.localPosition = targetLocalPos;
		doorPivot.localRotation = targetRot;
	}

	public void SnapToClosed()
	{
		if (doorCoroutine != null)
		{
			StopCoroutine(doorCoroutine);
			doorCoroutine = null;
		}
		alreadyInteracted = false;
		side = 1;
		interactText = (isLocked ? lockedInteractionText : openInteractionText);
		doorPivot.localPosition = initialLocalPos;
		doorPivot.localRotation = closedRot;
	}

	public void Lock()
	{
		isLocked = true;
		interactText = lockedInteractionText;
	}

	public void UnLock()
	{
		isLocked = false;
		interactText = openInteractionText;
	}

	public void ToggleLock()
	{
		isLocked = !isLocked;
		interactText = (isLocked ? lockedInteractionText : openInteractionText);
	}
}
