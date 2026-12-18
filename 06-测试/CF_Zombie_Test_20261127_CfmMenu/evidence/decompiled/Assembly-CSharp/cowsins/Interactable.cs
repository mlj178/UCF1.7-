using System;
using UnityEngine;
using UnityEngine.Events;

namespace cowsins;

public class Interactable : Identifiable
{
	[Serializable]
	public class InteractableEvents
	{
		public UnityEvent OnInteract;
	}

	[HideInInspector]
	public bool interactable;

	[Tooltip("Text that will be displayed on the Interaction UI")]
	[Title("INTERACTABLE", true, 0f)]
	public string interactText;

	[SerializeField]
	private bool instantInteraction;

	public InteractableEvents interactableEvents;

	[SaveField]
	public bool alreadyInteracted;

	public bool InstantInteraction => instantInteraction;

	public virtual void Interact(Transform player)
	{
		interactableEvents.OnInteract?.Invoke();
		alreadyInteracted = true;
	}

	public virtual void Highlight(Transform player)
	{
	}

	public virtual void Unhighlight()
	{
	}

	public virtual bool IsForbiddenInteraction(IWeaponReferenceProvider weaponController)
	{
		return false;
	}
}
