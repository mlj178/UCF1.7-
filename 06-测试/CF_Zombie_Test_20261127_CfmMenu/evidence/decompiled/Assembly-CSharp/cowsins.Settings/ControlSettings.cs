namespace cowsins.Settings;

public class ControlSettings : SettingsCategory
{
	public override string CategoryName => "Controls";

	public FloatSetting MouseSensitivityX { get; private set; }

	public FloatSetting MouseSensitivityY { get; private set; }

	public FloatSetting ControllerSensitivityX { get; private set; }

	public FloatSetting ControllerSensitivityY { get; private set; }

	public BoolSetting InvertY { get; private set; }

	public BoolSetting InvertYController { get; private set; }

	public ControlSettings()
	{
		MouseSensitivityX = new FloatSetting("playerSensX", 4f);
		MouseSensitivityY = new FloatSetting("playerSensY", 4f);
		ControllerSensitivityX = new FloatSetting("playerControllerSensX", 35f);
		ControllerSensitivityY = new FloatSetting("playerControllerSensY", 35f);
		InvertY = new BoolSetting("invertY", defaultValue: false);
		InvertYController = new BoolSetting("invertYController", defaultValue: false);
		RegisterSetting(MouseSensitivityX);
		RegisterSetting(MouseSensitivityY);
		RegisterSetting(ControllerSensitivityX);
		RegisterSetting(ControllerSensitivityY);
		RegisterSetting(InvertY);
		RegisterSetting(InvertYController);
	}
}
