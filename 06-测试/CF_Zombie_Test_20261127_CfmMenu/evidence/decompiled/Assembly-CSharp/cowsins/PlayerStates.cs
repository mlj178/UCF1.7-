using UnityEngine;

namespace cowsins;

public class PlayerStates : MonoBehaviour
{
	private PlayerBaseState _currentState;

	private PlayerStateFactory _states;

	public PlayerBaseState CurrentState
	{
		get
		{
			return _currentState;
		}
		set
		{
			_currentState = value;
		}
	}

	public PlayerStateFactory _States
	{
		get
		{
			return _states;
		}
		set
		{
			_states = value;
		}
	}

	public IPlayerControlProvider PlayerControlProvider { get; private set; }

	public IPlayerStatsProvider PlayerStatsProvider { get; private set; }

	public Rigidbody Rigidbody { get; private set; }

	public PlayerMovement PlayerMovement { get; private set; }

	public InputManager InputManager { get; private set; }

	private void Start()
	{
		GetContextReferences();
		_states = new PlayerStateFactory(this);
		_currentState = _states.Default();
		_currentState.EnterState();
	}

	private void Update()
	{
		if (_currentState != null)
		{
			_currentState.UpdateState();
		}
	}

	private void FixedUpdate()
	{
		if (_currentState != null)
		{
			_currentState.FixedUpdateState();
		}
	}

	public void ForceChangeState(PlayerBaseState newState)
	{
		_currentState.ExitState();
		_currentState = newState;
		_currentState.EnterState();
	}

	public bool IsInState<T>() where T : PlayerBaseState
	{
		return _currentState is T;
	}

	private void GetContextReferences()
	{
		PlayerControlProvider = GetComponent<IPlayerControlProvider>();
		Rigidbody = GetComponent<Rigidbody>();
		PlayerMovement = GetComponent<PlayerMovement>();
		PlayerStatsProvider = GetComponent<IPlayerStatsProvider>();
		InputManager = GetComponent<PlayerDependencies>().InputManager;
	}
}
