using System;
using UnityEngine;
using UnityEngine.Events;

namespace cowsins;

public class Trigger : Identifiable
{
	[Serializable]
	public class Events
	{
		public UnityEvent onEnter;

		public UnityEvent onStay;

		public UnityEvent onExit;
	}

	[SerializeField]
	private Events events;

	[SerializeField]
	private bool rememberTriggerState;

	[SerializeField]
	private bool onlyTriggerPlayer = true;

	[SaveField]
	protected bool triggered;

	private void OnTriggerEnter(Collider other)
	{
		if (CanTrigger(other) && !triggered)
		{
			events.onEnter?.Invoke();
			triggered = true;
			TriggerEnter(other);
		}
	}

	private void OnTriggerStay(Collider other)
	{
		if (CanTrigger(other))
		{
			events.onStay?.Invoke();
			TriggerStay(other);
		}
	}

	private void OnTriggerExit(Collider other)
	{
		if (CanTrigger(other))
		{
			events.onExit?.Invoke();
			TriggerExit(other);
			if (!rememberTriggerState)
			{
				triggered = false;
			}
		}
	}

	public virtual void TriggerEnter(Collider other)
	{
	}

	public virtual void TriggerStay(Collider other)
	{
	}

	public virtual void TriggerExit(Collider other)
	{
	}

	protected bool CanTrigger(Collider other)
	{
		if (!onlyTriggerPlayer)
		{
			return true;
		}
		if (other.CompareTag("Player"))
		{
			return true;
		}
		if (other.CompareTag("Enemy") && other.GetComponentInParent<PlayerStats>() != null)
		{
			return true;
		}
		return false;
	}

	public void ResetTriggered()
	{
		triggered = false;
	}
}
