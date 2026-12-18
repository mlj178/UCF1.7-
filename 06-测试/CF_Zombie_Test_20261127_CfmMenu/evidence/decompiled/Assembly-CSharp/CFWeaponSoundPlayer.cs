using System;
using UnityEngine;

[RequireComponent(typeof(AudioSource), typeof(CFNativeWeaponPlayer))]
public class CFWeaponSoundPlayer : MonoBehaviour
{
	public CFWeaponSoundSet soundSet;

	[Range(0f, 1f)]
	public float volume = 1f;

	private CFNativeWeaponPlayer player;

	private AudioSource speaker;

	public event Action<string, AudioClip> SoundTriggered;

	public event Action<string> UnmappedSourceCue;

	private static string Token(string s)
	{
		return s.Trim().Split(new char[4] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)[0];
	}

	private void OnEnable()
	{
		player = GetComponent<CFNativeWeaponPlayer>();
		speaker = GetComponent<AudioSource>();
		speaker.playOnAwake = false;
		player.SourceEvent += OnCue;
		player.AnimationCycleStarted += OnCycle;
	}

	private void OnDisable()
	{
		if ((bool)player)
		{
			player.SourceEvent -= OnCue;
			player.AnimationCycleStarted -= OnCycle;
		}
		if ((bool)speaker)
		{
			speaker.Stop();
		}
	}

	private static bool IsShotCue(string key)
	{
		if (!key.Equals("Shoot", StringComparison.OrdinalIgnoreCase) && !key.Equals("ShotSoundStart", StringComparison.OrdinalIgnoreCase))
		{
			return key.Equals("bullet", StringComparison.OrdinalIgnoreCase);
		}
		return true;
	}

	private bool HasCue(Func<string, bool> predicate)
	{
		CFSourceAnimation cFSourceAnimation = Array.Find(player.motion.animations, (CFSourceAnimation x) => x.name == player.currentAnimation);
		if (cFSourceAnimation != null)
		{
			return Array.Exists(cFSourceAnimation.events, (string x) => !string.IsNullOrWhiteSpace(x) && predicate(Token(x)));
		}
		return false;
	}

	private void OnCycle(string name)
	{
		if (!Application.isPlaying || !soundSet)
		{
			return;
		}
		if ((name.Equals("prefire", StringComparison.OrdinalIgnoreCase) || name.Equals("fire", StringComparison.OrdinalIgnoreCase) || name.StartsWith("fire_", StringComparison.OrdinalIgnoreCase) || name.StartsWith("fire-", StringComparison.OrdinalIgnoreCase)) && !HasCue(IsShotCue))
		{
			if ((bool)soundSet.Find("Fire"))
			{
				PlayRole("Fire");
			}
			else if (name.Equals("fire", StringComparison.OrdinalIgnoreCase) && !soundSet.Find("C4Click") && !HasCue((string k) => k.Equals("ReleaseBullet", StringComparison.OrdinalIgnoreCase) || k.Equals("Throw", StringComparison.OrdinalIgnoreCase)))
			{
				PlayRole("Throw");
			}
		}
		if (name.StartsWith("select", StringComparison.OrdinalIgnoreCase) && !HasCue((string k) => k.StartsWith("Weapon", StringComparison.OrdinalIgnoreCase) || k.StartsWith("Extra", StringComparison.OrdinalIgnoreCase)))
		{
			PlayRole("Select");
		}
	}

	private void OnCue(string cue)
	{
		if (!Application.isPlaying || string.IsNullOrWhiteSpace(cue) || !soundSet)
		{
			return;
		}
		string text = Token(cue);
		string text2 = text;
		if (IsShotCue(text))
		{
			text2 = "Fire";
		}
		else if (text.Equals("ReleaseBullet", StringComparison.OrdinalIgnoreCase) && (bool)soundSet.Find("Throw") && !soundSet.Find("Fire"))
		{
			text2 = "Throw";
		}
		else
		{
			if (player.currentAnimation.StartsWith("select", StringComparison.OrdinalIgnoreCase) && (bool)soundSet.Find("Select") && !soundSet.Find(text))
			{
				switch (text)
				{
				case "WeaponReload":
				case "WeaponBlowBack":
				case "WeaponDelBlowBack":
					goto IL_00fb;
				}
				if (text.StartsWith("Extra", StringComparison.OrdinalIgnoreCase))
				{
					goto IL_00fb;
				}
			}
			if (text.Equals("GunKnifeAttack", StringComparison.OrdinalIgnoreCase) || text.Equals("GunKnifeSound", StringComparison.OrdinalIgnoreCase))
			{
				text2 = "KnifeAttack";
			}
			else if (text.Equals("KnifeAttack2", StringComparison.OrdinalIgnoreCase))
			{
				if (PlayRole("KnifeAttack", 1))
				{
					return;
				}
			}
			else if (text.Equals("Extra01SoundName", StringComparison.OrdinalIgnoreCase) && player.currentAnimation.StartsWith("select", StringComparison.OrdinalIgnoreCase) && !soundSet.Find(text))
			{
				text2 = "Select";
			}
		}
		goto IL_0187;
		IL_00fb:
		text2 = "Select";
		goto IL_0187;
		IL_0187:
		if (!PlayRole(text2) && (!(text2 == "Fire") || !PlayRole("Throw")) && !text.Equals("WeaponFinish", StringComparison.OrdinalIgnoreCase) && !text.Equals("ReleaseBullet", StringComparison.OrdinalIgnoreCase) && !text.Equals("smoke", StringComparison.OrdinalIgnoreCase) && !text.Equals("Ejection", StringComparison.OrdinalIgnoreCase))
		{
			this.UnmappedSourceCue?.Invoke(cue);
		}
	}

	public bool PlayRole(string role, int variant = 0)
	{
		if (!soundSet)
		{
			return false;
		}
		AudioClip audioClip = soundSet.Find(role, variant);
		if (!audioClip)
		{
			return false;
		}
		if (!speaker)
		{
			speaker = GetComponent<AudioSource>();
		}
		if (role.Equals("Fire", StringComparison.OrdinalIgnoreCase))
		{
			CFShotAudio.Play(audioClip, speaker, volume, string.Equals(soundSet.family, "UZI", StringComparison.OrdinalIgnoreCase) || string.Equals(soundSet.family, "EVO3A1", StringComparison.OrdinalIgnoreCase));
		}
		else
		{
			speaker.PlayOneShot(audioClip, volume);
		}
		this.SoundTriggered?.Invoke(role, audioClip);
		return true;
	}

	public bool PlaySource(string sourcePath)
	{
		if (!soundSet || soundSet.sourceClips == null)
		{
			return false;
		}
		CFWeaponSoundEntry cFWeaponSoundEntry = Array.Find(soundSet.sourceClips, (CFWeaponSoundEntry x) => string.Equals(x.sourcePath, sourcePath, StringComparison.OrdinalIgnoreCase));
		if (cFWeaponSoundEntry == null || !cFWeaponSoundEntry.clip)
		{
			return false;
		}
		if (!speaker)
		{
			speaker = GetComponent<AudioSource>();
		}
		speaker.PlayOneShot(cFWeaponSoundEntry.clip, volume);
		this.SoundTriggered?.Invoke(sourcePath, cFWeaponSoundEntry.clip);
		return true;
	}
}
