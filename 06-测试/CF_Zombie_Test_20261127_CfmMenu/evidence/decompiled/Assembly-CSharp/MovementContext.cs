using UnityEngine;
using cowsins;

public class MovementContext
{
	public bool IsPlayerOnSlope;

	public RaycastHit SlopeHit;

	public bool HasJumped;

	public float CoyoteTimer;

	public float CoyoteJumpTime;

	public bool WallLeft;

	public bool EnoughStaminaToRun = true;

	public bool EnoughStaminaToJump = true;

	public Transform Transform { get; set; }

	public Rigidbody Rigidbody { get; set; }

	public CapsuleCollider Capsule { get; set; }

	public Transform Camera { get; set; }

	public LayerMask WhatIsGround { get; set; }

	public InputManager InputManager { get; set; }

	public PlayerMovementSettings Settings { get; set; }

	public PlayerDependencies Dependencies { get; set; }
}
