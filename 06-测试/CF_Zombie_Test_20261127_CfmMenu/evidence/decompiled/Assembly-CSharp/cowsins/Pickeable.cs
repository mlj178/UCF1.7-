using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace cowsins;

public abstract class Pickeable : Interactable
{
	[Serializable]
	public class Events
	{
		public UnityEvent OnPickUp;
	}

	[SerializeField]
	private Events events;

	[Tooltip("Apply the selected effect")]
	public bool rotates;

	[Tooltip("Apply the selected effect")]
	public bool translates;

	[Tooltip("Change the speed of the selected effect")]
	[SerializeField]
	private float rotationSpeed;

	[Tooltip("Change the speed of the selected effect")]
	[SerializeField]
	private float translationSpeed;

	[SerializeField]
	protected Image image;

	[Tooltip("Transform under which the graphics will be stored at when instantiated")]
	[SerializeField]
	protected Transform graphics;

	[HideInInspector]
	public bool dropped;

	[HideInInspector]
	protected bool pickeable;

	private float timer;

	private Rigidbody rb;

	public virtual void Awake()
	{
		pickeable = false;
		rb = GetComponent<Rigidbody>();
	}

	public virtual void FixedUpdate()
	{
		if (rotates || translates)
		{
			Movement();
		}
	}

	public override void Interact(Transform player)
	{
		base.Interact(player);
		events.OnPickUp?.Invoke();
	}

	private void Movement()
	{
		rb?.AddForce(Vector3.down * 15f, ForceMode.Force);
		if (!(graphics == null))
		{
			if (rotates)
			{
				graphics.Rotate(Vector3.up * rotationSpeed * Time.fixedDeltaTime);
			}
			if (translates)
			{
				timer += Time.deltaTime * translationSpeed;
				float num = Mathf.Sin(timer) / 500f;
				Vector3 localPosition = graphics.localPosition;
				localPosition.y += num;
				graphics.localPosition = localPosition;
			}
		}
	}

	public virtual void Drop(PlayerDependencies playerDependencies, PlayerOrientation orientation)
	{
		dropped = true;
		Vector3 force = orientation.Forward * 4f;
		if (rb == null)
		{
			CowsinsUtilities.LogError("<b><color=yellow>Rigidbody component not found!</color></b> Please assign a <b><color=cyan>Rigidbody Component</color></b> to your Pickeable Object to fix this error.", this);
		}
		else
		{
			rb.AddForce(force, ForceMode.VelocityChange);
		}
	}

	public virtual void DestroyGraphics()
	{
		foreach (Transform graphic in graphics)
		{
			UnityEngine.Object.Destroy(graphic.gameObject);
		}
	}
}
