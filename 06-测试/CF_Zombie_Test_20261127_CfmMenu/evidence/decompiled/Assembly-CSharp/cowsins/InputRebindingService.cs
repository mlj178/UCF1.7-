using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace cowsins;

public static class InputRebindingService
{
	public static event Action OnRebindComplete;

	public static event Action OnRebindCanceled;

	public static event Action<InputAction, int> OnRebindStarted;

	public static void LoadAllBindings()
	{
		if (InputManager.inputActions == null)
		{
			return;
		}
		foreach (InputActionMap actionMap in InputManager.inputActions.asset.actionMaps)
		{
			foreach (InputAction action in actionMap.actions)
			{
				for (int i = 0; i < action.bindings.Count; i++)
				{
					LoadBindingOverride(action, i);
				}
			}
		}
	}

	private static void LoadBindingOverride(InputAction action, int bindingIndex)
	{
		string text = PlayerPrefs.GetString(action.actionMap?.ToString() + action.name + bindingIndex);
		if (!string.IsNullOrEmpty(text))
		{
			action.ApplyBindingOverride(bindingIndex, text);
		}
	}

	public static void StartRebind(string actionName, int bindingIndex, TextMeshProUGUI statusTxt, bool excludeMouse, GameObject rebindOverlay, TextMeshProUGUI rebindOverlayTitle)
	{
		if (InputManager.inputActions == null)
		{
			return;
		}
		InputAction inputAction = InputManager.inputActions.asset.FindAction(actionName);
		if (inputAction == null || inputAction.bindings.Count <= bindingIndex)
		{
			Debug.LogError("Action or Binding not Found");
		}
		else if (inputAction.bindings[bindingIndex].isComposite)
		{
			int num = bindingIndex + 1;
			if (num < inputAction.bindings.Count && inputAction.bindings[num].isComposite)
			{
				PerformRebind(inputAction, bindingIndex, statusTxt, allCompositeParts: true, excludeMouse, rebindOverlay, rebindOverlayTitle);
			}
		}
		else
		{
			PerformRebind(inputAction, bindingIndex, statusTxt, allCompositeParts: false, excludeMouse, rebindOverlay, rebindOverlayTitle);
		}
	}

	private static void PerformRebind(InputAction actionToRebind, int bindingIndex, TextMeshProUGUI statusTxt, bool allCompositeParts, bool excludeMouse, GameObject rebindOverlay, TextMeshProUGUI rebindOverlayTitle)
	{
		if (actionToRebind == null || bindingIndex < 0)
		{
			return;
		}
		statusTxt.text = "Press a " + actionToRebind.expectedControlType;
		rebindOverlay.SetActive(value: true);
		rebindOverlayTitle.text = "Rebinding " + actionToRebind.name;
		actionToRebind.Disable();
		InputActionRebindingExtensions.RebindingOperation rebindingOperation = actionToRebind.PerformInteractiveRebinding(bindingIndex);
		rebindingOperation.OnComplete(delegate(InputActionRebindingExtensions.RebindingOperation operation)
		{
			rebindOverlay.SetActive(value: false);
			actionToRebind.Enable();
			operation.Dispose();
			if (allCompositeParts)
			{
				int num = bindingIndex + 1;
				if (num < actionToRebind.bindings.Count && actionToRebind.bindings[num].isComposite)
				{
					PerformRebind(actionToRebind, num, statusTxt, allCompositeParts, excludeMouse, rebindOverlay, rebindOverlayTitle);
				}
			}
			SaveBindingOverride(actionToRebind);
			InputRebindingService.OnRebindComplete?.Invoke();
		});
		rebindingOperation.OnCancel(delegate(InputActionRebindingExtensions.RebindingOperation operation)
		{
			rebindOverlay.SetActive(value: false);
			actionToRebind.Enable();
			operation.Dispose();
			InputRebindingService.OnRebindCanceled?.Invoke();
		});
		rebindingOperation.WithCancelingThrough("<Keyboard>/escape");
		if (excludeMouse)
		{
			rebindingOperation.WithControlsExcluding("<Mouse>/escape");
		}
		InputRebindingService.OnRebindStarted?.Invoke(actionToRebind, bindingIndex);
		rebindingOperation.Start();
	}

	public static string GetBindingName(string actionName, int bindingIndex)
	{
		if (InputManager.inputActions == null)
		{
			InputManager.inputActions = new PlayerActions();
		}
		return InputManager.inputActions.asset.FindAction(actionName).GetBindingDisplayString(bindingIndex);
	}

	private static void SaveBindingOverride(InputAction action)
	{
		for (int i = 0; i < action.bindings.Count; i++)
		{
			PlayerPrefs.SetString(action.actionMap?.ToString() + action.name + i, action.bindings[i].overridePath);
		}
	}

	public static void LoadBindingOverride(string actionName)
	{
		if (InputManager.inputActions == null)
		{
			InputManager.inputActions = new PlayerActions();
		}
		InputAction inputAction = InputManager.inputActions.asset.FindAction(actionName);
		for (int i = 0; i < inputAction.bindings.Count; i++)
		{
			if (!string.IsNullOrEmpty(PlayerPrefs.GetString(inputAction.actionMap?.ToString() + inputAction.name + i)))
			{
				inputAction.ApplyBindingOverride(i, PlayerPrefs.GetString(inputAction.actionMap?.ToString() + inputAction.name + i));
			}
		}
	}

	public static void ResetBinding(string actionName, int bindingIndex)
	{
		if (InputManager.inputActions == null)
		{
			return;
		}
		InputAction inputAction = InputManager.inputActions.asset.FindAction(actionName);
		if (inputAction == null || inputAction.bindings.Count <= bindingIndex)
		{
			Debug.LogError("Action or Binding not found");
			return;
		}
		if (inputAction.bindings[bindingIndex].isComposite)
		{
			for (int i = bindingIndex; i < inputAction.bindings.Count && inputAction.bindings[i].isComposite; i++)
			{
				inputAction.RemoveBindingOverride(i);
			}
		}
		else
		{
			inputAction.RemoveBindingOverride(bindingIndex);
		}
		SaveBindingOverride(inputAction);
	}

	public static void ResetAllBindings()
	{
		if (InputManager.inputActions == null)
		{
			return;
		}
		foreach (InputActionMap actionMap in InputManager.inputActions.asset.actionMaps)
		{
			foreach (InputAction action in actionMap.actions)
			{
				action.RemoveAllBindingOverrides();
				SaveBindingOverride(action);
			}
		}
		InputRebindingService.OnRebindComplete?.Invoke();
	}
}
