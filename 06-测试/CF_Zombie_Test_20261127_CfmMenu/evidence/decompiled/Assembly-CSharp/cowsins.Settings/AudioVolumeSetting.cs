using UnityEngine;
using UnityEngine.Audio;

namespace cowsins.Settings;

public class AudioVolumeSetting : FloatSetting
{
	private AudioMixer mixer;

	private string mixerParameter;

	public AudioVolumeSetting(string key, float defaultValue, AudioMixer mixer, string mixerParameter)
		: base(key, defaultValue)
	{
		this.mixer = mixer;
		this.mixerParameter = mixerParameter;
	}

	public override void Apply()
	{
		if (mixer != null)
		{
			float value = ((base.Value > 0.001f) ? (Mathf.Log10(base.Value) * 20f) : (-144f));
			mixer.SetFloat(mixerParameter, value);
		}
	}
}
