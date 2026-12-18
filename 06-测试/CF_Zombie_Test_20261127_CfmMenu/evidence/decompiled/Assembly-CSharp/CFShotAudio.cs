using System;
using System.Linq;
using UnityEngine;

public class CFShotAudio : MonoBehaviour
{
	private static CFShotAudio instance;

	private AudioSource[] voices;

	private AudioSource[] owners;

	private int cursor;

	public static AudioSource LastVoice { get; private set; }

	public static void Play(AudioClip clip, AudioSource source, float volume, bool replacePrevious = false)
	{
		if (!clip)
		{
			return;
		}
		if (!instance)
		{
			instance = new GameObject("CF shot audio tails").AddComponent<CFShotAudio>();
			instance.voices = new AudioSource[32];
			instance.owners = new AudioSource[32];
			for (int i = 0; i < 32; i++)
			{
				GameObject gameObject = new GameObject("Voice " + i);
				gameObject.transform.SetParent(instance.transform, worldPositionStays: false);
				instance.voices[i] = gameObject.AddComponent<AudioSource>();
			}
		}
		if (replacePrevious)
		{
			for (int j = 0; j < instance.voices.Length; j++)
			{
				if (instance.owners[j] == source && instance.voices[j].isPlaying)
				{
					instance.voices[j].Stop();
				}
			}
		}
		AudioSource audioSource = instance.voices.FirstOrDefault((AudioSource v) => !v.isPlaying) ?? instance.voices[instance.cursor++ % 32];
		instance.owners[Array.IndexOf(instance.voices, audioSource)] = source;
		audioSource.transform.position = source.transform.position;
		audioSource.playOnAwake = false;
		audioSource.loop = false;
		audioSource.spatialBlend = source.spatialBlend;
		audioSource.outputAudioMixerGroup = source.outputAudioMixerGroup;
		audioSource.minDistance = source.minDistance;
		audioSource.maxDistance = source.maxDistance;
		audioSource.rolloffMode = source.rolloffMode;
		audioSource.pitch = source.pitch;
		audioSource.volume = source.volume * volume;
		audioSource.clip = clip;
		audioSource.Play();
		LastVoice = audioSource;
	}
}
