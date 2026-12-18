using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

namespace cowsins.Settings;

public class GameSettingsManager : MonoBehaviour
{
	[SerializeField]
	private AudioMixer masterMixer;

	private Dictionary<Type, SettingsCategory> categories = new Dictionary<Type, SettingsCategory>();

	public static GameSettingsManager Instance { get; private set; }

	public GraphicsSettings Graphics { get; private set; }

	public AudioSettings Audio { get; private set; }

	public ControlSettings Controls { get; private set; }

	public event Action OnSettingsLoaded;

	public event Action OnSettingsReset;

	public event Action OnSettingsApplied;

	private void Awake()
	{
		if (Instance != null && Instance != this)
		{
			UnityEngine.Object.Destroy(Instance.gameObject);
		}
		Instance = this;
		UnityEngine.Object.DontDestroyOnLoad(base.gameObject);
		InitializeCategories();
		LoadAllSettings();
	}

	private void Start()
	{
		ApplyAllSettings();
	}

	private void InitializeCategories()
	{
		Graphics = new GraphicsSettings();
		Audio = new AudioSettings(masterMixer);
		Controls = new ControlSettings();
		RegisterCategory(Graphics);
		RegisterCategory(Audio);
		RegisterCategory(Controls);
	}

	private void RegisterCategory(SettingsCategory category)
	{
		categories[category.GetType()] = category;
	}

	public T GetCategory<T>() where T : SettingsCategory
	{
		if (!categories.TryGetValue(typeof(T), out var value))
		{
			return null;
		}
		return value as T;
	}

	public void SaveAllSettings()
	{
		foreach (SettingsCategory value in categories.Values)
		{
			value.SaveAll();
		}
	}

	public void LoadAllSettings()
	{
		foreach (SettingsCategory value in categories.Values)
		{
			value.LoadAll();
			value.ApplyAll();
		}
		this.OnSettingsLoaded?.Invoke();
	}

	public void ResetAllSettings()
	{
		foreach (SettingsCategory value in categories.Values)
		{
			value.ResetAll();
			value.ApplyAll();
		}
		SaveAllSettings();
		this.OnSettingsReset?.Invoke();
	}

	public void ApplyAllSettings()
	{
		foreach (SettingsCategory value in categories.Values)
		{
			value.ApplyAll();
		}
		this.OnSettingsApplied?.Invoke();
	}

	private void OnApplicationQuit()
	{
		SaveAllSettings();
	}
}
