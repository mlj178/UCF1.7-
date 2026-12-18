using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace cowsins;

public class DeviceDetection : MonoBehaviour
{
	public enum InputMode
	{
		Keyboard,
		Controller
	}

	public static DeviceDetection Instance;

	private InputDevice lastDevice;

	public InputMode mode { get; private set; }

	public event Action<InputMode> OnInputModeChanged;

	private void Awake()
	{
		if (Instance == null)
		{
			Instance = this;
		}
	}

	private void OnEnable()
	{
		InputSystem.onEvent += new Action<InputEventPtr, InputDevice>(OnInputEvent);
	}

	private void OnDisable()
	{
		InputSystem.onEvent -= new Action<InputEventPtr, InputDevice>(OnInputEvent);
	}

	private void OnInputEvent(InputEventPtr eventPtr, InputDevice device)
	{
		if (device == lastDevice || (!eventPtr.IsA<StateEvent>() && !eventPtr.IsA<DeltaStateEvent>()))
		{
			return;
		}
		lastDevice = device;
		InputMode inputMode;
		if (IsKeyboard(device))
		{
			inputMode = InputMode.Keyboard;
		}
		else
		{
			if (!IsController(device))
			{
				return;
			}
			inputMode = InputMode.Controller;
		}
		if (inputMode != mode)
		{
			mode = inputMode;
			this.OnInputModeChanged?.Invoke(mode);
		}
	}

	private bool IsController(InputDevice device)
	{
		return device is Gamepad;
	}

	private bool IsKeyboard(InputDevice device)
	{
		if (!(device is Keyboard))
		{
			return device is Mouse;
		}
		return true;
	}
}
