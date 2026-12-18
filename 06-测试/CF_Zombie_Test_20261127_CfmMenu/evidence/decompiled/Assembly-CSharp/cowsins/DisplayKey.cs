using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace cowsins;

public class DisplayKey : MonoBehaviour
{
	public static PlayerActions inputActions;

	private static int enabledDisplays;

	private bool ownsInput;

	private TextMeshProUGUI txt;

	private string displayString;

	private string currentDeviceGroup;

	private void Awake()
	{
		if (inputActions == null)
		{
			inputActions = new PlayerActions();
		}
		txt = GetComponent<TextMeshProUGUI>();
		if (DeviceDetection.Instance != null)
		{
			Repaint(DeviceDetection.Instance.mode);
		}
	}

	private void OnEnable()
	{
		if (inputActions == null)
		{
			inputActions = new PlayerActions();
		}
		enabledDisplays++;
		ownsInput = true;
		inputActions.Enable();
		if (DeviceDetection.Instance != null)
		{
			DeviceDetection.Instance.OnInputModeChanged += Repaint;
		}
	}

	private void OnDisable()
	{
		if (DeviceDetection.Instance != null)
		{
			DeviceDetection.Instance.OnInputModeChanged -= Repaint;
		}
		if (ownsInput)
		{
			ownsInput = false;
			enabledDisplays = Mathf.Max(0, enabledDisplays - 1);
			ReleaseUnusedInput();
		}
	}

	private void OnDestroy()
	{
		ReleaseUnusedInput();
	}

	private static void ReleaseUnusedInput()
	{
		if (enabledDisplays == 0 && inputActions != null)
		{
			inputActions.Disable();
			inputActions.Dispose();
			inputActions = null;
		}
	}

	public void Repaint(DeviceDetection.InputMode inputMode)
	{
		currentDeviceGroup = ((inputMode == DeviceDetection.InputMode.Keyboard) ? "Keyboard" : "Gamepad");
		displayString = inputActions.GameControls.Interacting.GetBindingDisplayString(InputBinding.MaskByGroup(currentDeviceGroup));
		txt.SetText(displayString);
	}
}
