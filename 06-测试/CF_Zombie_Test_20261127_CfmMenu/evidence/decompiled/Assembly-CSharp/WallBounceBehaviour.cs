using UnityEngine;
using cowsins;

public class WallBounceBehaviour
{
	private MovementContext context;

	private Rigidbody rb;

	private InputManager inputManager;

	private IPlayerMovementStateProvider playerMovement;

	private IPlayerMovementEventsProvider playerEvents;

	private IPlayerControlProvider playerControl;

	private PlayerMovementSettings playerSettings;

	private RaycastHit wallOppositeHit;

	public bool wallOpposite { get; private set; }

	private PlayerOrientation orientation => playerMovement.Orientation;

	public WallBounceBehaviour(MovementContext context)
	{
		this.context = context;
		rb = context.Rigidbody;
		inputManager = context.InputManager;
		playerMovement = context.Dependencies.PlayerMovementState;
		playerEvents = context.Dependencies.PlayerMovementEvents;
		playerControl = context.Dependencies.PlayerControl;
		playerSettings = context.Settings;
	}

	public void Enter()
	{
		playerEvents.Events.OnWallBounceStart?.Invoke();
		rb.SetLinearVelocity(Vector3.zero);
		Vector3 vector = Vector3.Reflect(orientation.Forward, wallOppositeHit.normal);
		rb.AddForce(vector * playerSettings.wallBounceForce, ForceMode.VelocityChange);
		rb.AddForce(context.Transform.up * playerSettings.wallBounceUpwardsForce, ForceMode.Impulse);
	}

	public void Tick()
	{
		if (playerSettings.canWallBounce)
		{
			wallOpposite = Physics.Raycast(context.Transform.position, orientation.Forward, out wallOppositeHit, playerSettings.oppositeWallDetectionDistance, context.WhatIsGround);
		}
	}

	public bool CanExecute()
	{
		if (inputManager.Jumping && wallOpposite && playerSettings.canWallBounce && playerControl.IsControllable && playerControl.IsMovementControllable)
		{
			return playerEvents.Events.InvokeCanWallBounce();
		}
		return false;
	}
}
