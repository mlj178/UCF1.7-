using UnityEngine;

namespace cowsins;

public class PlayerStateFactory
{
	private readonly PlayerStates _context;

	private readonly PlayerDefaultState _defaultState;

	private readonly PlayerJumpState _jumpState;

	private readonly PlayerCrouchState _crouchState;

	private readonly PlayerDeadState _deadState;

	private readonly PlayerClimbState _climbState;

	public PlayerStateFactory(PlayerStates currentContext)
	{
		_context = currentContext;
		_defaultState = new PlayerDefaultState(_context, this);
		_jumpState = new PlayerJumpState(_context, this);
		_crouchState = new PlayerCrouchState(_context, this);
		_deadState = new PlayerDeadState(_context, this);
		_climbState = new PlayerClimbState(_context, this);
	}

	public PlayerBaseState Default()
	{
		return _defaultState;
	}

	public PlayerBaseState Jump()
	{
		return _jumpState;
	}

	public PlayerBaseState Crouch()
	{
		return _crouchState;
	}

	public PlayerBaseState Die()
	{
		return _deadState;
	}

	public PlayerBaseState Climb()
	{
		return _climbState;
	}

	public PlayerBaseState Dash()
	{
		return new PlayerDashState(_context, this, new Vector2(_context.InputManager.X, _context.InputManager.Y));
	}
}
