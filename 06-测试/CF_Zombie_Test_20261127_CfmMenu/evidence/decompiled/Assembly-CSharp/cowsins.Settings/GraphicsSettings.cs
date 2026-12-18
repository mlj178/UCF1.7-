using UnityEngine;

namespace cowsins.Settings;

public class GraphicsSettings : SettingsCategory
{
	public override string CategoryName => "Graphics";

	public BoolSetting Fullscreen { get; private set; }

	public ResolutionSetting Resolution { get; private set; }

	public FrameRateSetting FrameRate { get; private set; }

	public VSyncSetting VSync { get; private set; }

	public GraphicsQualitySetting Quality { get; private set; }

	public GraphicsSettings()
	{
		Fullscreen = new BoolSetting("fullScreen", defaultValue: true);
		Resolution = new ResolutionSetting("resolution", Screen.resolutions.Length - 1, Fullscreen);
		FrameRate = new FrameRateSetting("maxFrameRate", 3);
		VSync = new VSyncSetting("vsync", defaultValue: false);
		Quality = new GraphicsQualitySetting("graphicsQuality", QualitySettings.names.Length - 1);
		RegisterSetting(Fullscreen);
		RegisterSetting(Resolution);
		RegisterSetting(FrameRate);
		RegisterSetting(VSync);
		RegisterSetting(Quality);
	}
}
