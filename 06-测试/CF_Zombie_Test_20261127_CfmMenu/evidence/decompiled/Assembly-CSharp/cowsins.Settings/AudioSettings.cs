using UnityEngine.Audio;

namespace cowsins.Settings;

public class AudioSettings : SettingsCategory
{
	public override string CategoryName => "Audio";

	public AudioVolumeSetting MasterVolume { get; private set; }

	public AudioSettings(AudioMixer masterMixer)
	{
		MasterVolume = new AudioVolumeSetting("masterVolume", 1f, masterMixer, "Volume");
		RegisterSetting(MasterVolume);
	}
}
