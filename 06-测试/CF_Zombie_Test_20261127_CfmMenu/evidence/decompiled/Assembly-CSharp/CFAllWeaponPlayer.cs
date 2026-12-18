using System;
using System.Globalization;
using UnityEngine;

public class CFAllWeaponPlayer : MonoBehaviour
{
	public CFAllWeaponDefinition definition;

	public CFNativeWeaponPlayer animationPlayer;

	public AudioSource audioSource;

	public bool playIdleEffects = true;

	public bool applyNativeViewmodelFov = true;

	private void OnEnable()
	{
		if (!animationPlayer)
		{
			animationPlayer = GetComponent<CFNativeWeaponPlayer>();
		}
		if ((bool)animationPlayer)
		{
			animationPlayer.SourceEvent += OnSourceEvent;
			animationPlayer.AnimationCycleStarted += OnAnimationCycle;
		}
	}

	private void OnDisable()
	{
		if ((bool)animationPlayer)
		{
			animationPlayer.SourceEvent -= OnSourceEvent;
			animationPlayer.AnimationCycleStarted -= OnAnimationCycle;
		}
	}

	private void Start()
	{
		if (definition == null)
		{
			return;
		}
		if (applyNativeViewmodelFov)
		{
			CFNativeViewmodelFov component = GetComponent<CFNativeViewmodelFov>();
			if ((bool)component)
			{
				string[] array = definition.Field("PVPosAndRotAndFovDefault");
				if (array.Length >= 7 && float.TryParse(array[6], NumberStyles.Float, CultureInfo.InvariantCulture, out var result))
				{
					component.SetNativeFov(result);
				}
				else
				{
					component.ApplyWeapon(definition.weaponIndex);
				}
			}
		}
		if (playIdleEffects)
		{
			PlayEffectField("PVEffectName", loop: true);
		}
	}

	public bool PlayAnimation(string name, bool loop = false)
	{
		if ((bool)animationPlayer)
		{
			return animationPlayer.Play(name, loop);
		}
		return false;
	}

	public bool PlaySoundField(string field)
	{
		CFWeaponSound cFWeaponSound = ((definition == null) ? null : Array.Find(definition.sounds, (CFWeaponSound x) => x.field == field));
		if (cFWeaponSound == null)
		{
			return false;
		}
		AudioClip[] array = cFWeaponSound.clips ?? Array.Empty<AudioClip>();
		if (array.Length == 0 && cFWeaponSound.fmodClips != null && cFWeaponSound.fmodClips.Length == 1)
		{
			array = cFWeaponSound.fmodClips;
		}
		if (array.Length == 0)
		{
			return false;
		}
		if (!audioSource)
		{
			audioSource = base.gameObject.AddComponent<AudioSource>();
		}
		audioSource.spatialBlend = 0f;
		audioSource.PlayOneShot(array[0], cFWeaponSound.myVolume);
		return true;
	}

	public void PlayEffectField(string field, bool loop = false)
	{
		if (definition == null)
		{
			return;
		}
		CFWeaponEffect[] effects = definition.effects;
		foreach (CFWeaponEffect cFWeaponEffect in effects)
		{
			if (!(cFWeaponEffect.field == field))
			{
				continue;
			}
			CFFxDefinition[] effects2 = cFWeaponEffect.effects;
			foreach (CFFxDefinition cFFxDefinition in effects2)
			{
				if ((bool)cFFxDefinition)
				{
					CFFxPlayer.Spawn(cFFxDefinition, base.transform, loop);
				}
			}
		}
	}

	private static bool IsShot(string token)
	{
		if (!token.Equals("Shoot", StringComparison.OrdinalIgnoreCase) && !token.Equals("ShotSoundStart", StringComparison.OrdinalIgnoreCase))
		{
			return token.Equals("bullet", StringComparison.OrdinalIgnoreCase);
		}
		return true;
	}

	private void OnAnimationCycle(string name)
	{
		if (Application.isPlaying && !(definition == null) && (bool)animationPlayer && (bool)animationPlayer.motion)
		{
			CFSourceAnimation cFSourceAnimation = Array.Find(animationPlayer.motion.animations, (CFSourceAnimation x) => x.name == name);
			if (name.StartsWith("fire", StringComparison.OrdinalIgnoreCase) && cFSourceAnimation != null && !Array.Exists(cFSourceAnimation.events, (string e) => !string.IsNullOrWhiteSpace(e) && IsShot(e.Split(' ')[0])))
			{
				PlaySoundField("ShotSoundName");
				PlayEffectField("EffectPVGunFire");
			}
		}
	}

	private void OnSourceEvent(string key)
	{
		if (definition == null)
		{
			return;
		}
		string[] array = key.Split(new char[5] { ' ', '\t', ';', ',', '"' }, StringSplitOptions.RemoveEmptyEntries);
		if (array.Length == 0)
		{
			return;
		}
		string text = array[0];
		if (IsShot(text))
		{
			PlaySoundField("ShotSoundName");
			PlayEffectField("EffectPVGunFire");
		}
		else
		{
			if (PlaySoundField(text switch
			{
				"WeaponClipOut" => "MagazineClipOutSoundName", 
				"WeaponClipIn" => "MagazineClipInSoundName", 
				"WeaponReload" => "ReloadSoundName", 
				"WeaponReload2" => "ReloadSoundName2", 
				"WeaponBlowBack" => "BlowBackSoundName", 
				"WeaponDelBlowBack" => "DelBlowBackSoundName", 
				"GunKnifeSound" => "KnifeAttackSoundName", 
				_ => text, 
			}))
			{
				return;
			}
			string[] array2 = array;
			foreach (string a in array2)
			{
				CFWeaponSound[] sounds = definition.sounds;
				foreach (CFWeaponSound cFWeaponSound in sounds)
				{
					if (string.Equals(a, cFWeaponSound.symbol, StringComparison.OrdinalIgnoreCase))
					{
						PlaySoundField(cFWeaponSound.field);
					}
				}
				CFWeaponEffect[] effects = definition.effects;
				for (int j = 0; j < effects.Length; j++)
				{
					CFFxDefinition[] effects2 = effects[j].effects;
					foreach (CFFxDefinition cFFxDefinition in effects2)
					{
						if ((bool)cFFxDefinition && string.Equals(a, cFFxDefinition.sourceName, StringComparison.OrdinalIgnoreCase))
						{
							CFFxPlayer.Spawn(cFFxDefinition, base.transform);
						}
					}
				}
			}
		}
	}
}
