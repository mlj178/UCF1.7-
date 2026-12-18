using System;
using CFBots;
using UnityEngine;
using UnityEngine.UI;
using cowsins;

namespace CFHUD;

[DefaultExecutionOrder(1130)]
public class CFKillMarkHUD : MonoBehaviour
{
	[Serializable]
	public class VoiceSet
	{
		public AudioClip headshot;

		public AudioClip knife;

		public AudioClip grenade;

		public AudioClip[] multiKill;
	}

	private sealed class Mark
	{
		private readonly RawImage image;

		private readonly Vector2 start;

		private readonly bool effect;

		private Vector2[] path;

		private float[] durations;

		private float began = -100f;

		public Mark(RawImage image, bool effect)
		{
			this.image = image;
			this.effect = effect;
			start = image.rectTransform.anchoredPosition;
			Stop();
		}

		public void Stop()
		{
			image.color = Color.clear;
			began = -100f;
			image.rectTransform.anchoredPosition = start;
		}

		public void Play(Texture2D texture)
		{
			if ((bool)texture)
			{
				image.texture = texture;
				image.uvRect = new Rect(0f, 0f, 1f, 1f);
				image.SetNativeSize();
			}
			began = Time.time;
			image.color = Color.white;
			image.rectTransform.localScale = new Vector3(0f, 0f, 1f);
			image.rectTransform.anchoredPosition = start;
			ShakePath(effect ? 0.25f : 0.53f);
		}

		private void ShakePath(float duration)
		{
			int num = Mathf.Max(2, (int)(150f * duration));
			path = new Vector2[num];
			durations = new float[num];
			float num2 = UnityEngine.Random.Range(0f, 360f);
			float num3 = (float)(num * (num + 1)) * 0.5f;
			for (int i = 0; i < num; i++)
			{
				durations[i] = duration * (float)(i + 1) / num3;
				if (i == num - 1)
				{
					path[i] = Vector2.zero;
					continue;
				}
				if (i > 0)
				{
					num2 += UnityEngine.Random.Range(-90f, 90f) - 180f;
				}
				float num4 = 15f * (1f - (float)i / (float)num);
				path[i] = new Vector2(Mathf.Cos(num2 * (MathF.PI / 180f)), Mathf.Sin(num2 * (MathF.PI / 180f))) * num4;
			}
		}

		private Vector2 Shake(float time)
		{
			Vector2 a = Vector2.zero;
			for (int i = 0; i < path.Length; i++)
			{
				if (time <= durations[i])
				{
					float num = Mathf.Clamp01(time / durations[i]);
					return Vector2.LerpUnclamped(a, path[i], 1f - (1f - num) * (1f - num));
				}
				time -= durations[i];
				a = path[i];
			}
			return Vector2.zero;
		}

		private static float InElastic(float t)
		{
			if (t <= 0f || t >= 1f)
			{
				return t;
			}
			return (0f - Mathf.Pow(2f, 10f * (t - 1f))) * Mathf.Sin((t - 1f - 0.075f) * 2f * MathF.PI / 0.3f);
		}

		public void Update()
		{
			float num = Time.time - began;
			if (num < 0f || num >= (effect ? 0.65f : 1.6f))
			{
				image.color = Color.clear;
				return;
			}
			float num2 = (effect ? 1.5f : 1.3f);
			float num3 = (effect ? 0.2f : 0.02f);
			float num4 = (effect ? 0.25f : 0.53f);
			float num5 = ((num < 0.05f) ? Mathf.Lerp(0f, num2, num / 0.05f) : ((num < 0.05f + num3) ? Mathf.LerpUnclamped(num2, 1f, effect ? InElastic((num - 0.05f) / num3) : ((num - 0.05f) / num3)) : 1f));
			image.rectTransform.localScale = new Vector3(num5, num5, 1f);
			float num6 = num - 0.05f - num3;
			image.rectTransform.anchoredPosition = start + ((num6 >= 0f && num6 < num4) ? Shake(num6) : Vector2.zero);
			float t = Mathf.Clamp01((num6 - num4) / (effect ? 0.15f : 1f));
			image.color = Color.Lerp(Color.white, Color.clear, t);
		}
	}

	public Texture2D[] kills;

	public Texture2D[] headshots;

	public Texture2D[] multiEffects;

	public Texture2D firstKill;

	public Texture2D knife;

	public Texture2D grenade;

	public Texture2D wallshot;

	public Texture2D headwallshot;

	public Texture2D headwallshotGold;

	public AudioClip markSound;

	public VoiceSet grVoice;

	public VoiceSet blVoice;

	[SerializeField]
	private RawImage mainImage;

	[SerializeField]
	private RawImage effectImage;

	[SerializeField]
	private RawImage specialImage;

	private CFClassicHUD hud;

	private AudioSource announcer;

	private AudioSource markAudio;

	private Mark main;

	private Mark effect;

	private Mark special;

	private static CFKillMarkHUD active;

	private float lastKill = -100f;

	public CFKillDetails LastKillDetails { get; private set; }

	public int CurrentChain { get; private set; }

	public string LastAnnouncement { get; private set; } = "";

	public bool LastHeadshot { get; private set; }

	public bool Visible
	{
		get
		{
			if ((bool)mainImage)
			{
				return mainImage.color.a > 0f;
			}
			return false;
		}
	}

	public string DisplayedMark
	{
		get
		{
			if (!mainImage || !mainImage.texture)
			{
				return "";
			}
			return mainImage.texture.name;
		}
	}

	public void BuildVisuals()
	{
		RectTransform root = new GameObject("CFKillMark", typeof(RectTransform)).GetComponent<RectTransform>();
		root.SetParent(base.transform, worldPositionStays: false);
		RectTransform rectTransform = root;
		Vector2 anchorMin = (root.anchorMax = new Vector2(0.5f, 0.2f));
		rectTransform.anchorMin = anchorMin;
		root.pivot = new Vector2(0.5f, 0.5f);
		root.sizeDelta = Vector2.zero;
		root.anchoredPosition = Vector2.zero;
		mainImage = Image("Base", Vector2.zero, new Vector2(158f, 158f));
		specialImage = Image("Special", new Vector2(0f, 100f), new Vector2(241f, 33f));
		effectImage = Image("MultiKillEffect", Vector2.zero, new Vector2(96f, 96f));
		RawImage Image(string name, Vector2 position, Vector2 size)
		{
			RawImage component = new GameObject(name, typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
			component.rectTransform.SetParent(root, worldPositionStays: false);
			RectTransform rectTransform2 = component.rectTransform;
			Vector2 anchorMin2 = (component.rectTransform.anchorMax = new Vector2(0.5f, 0.5f));
			rectTransform2.anchorMin = anchorMin2;
			component.rectTransform.pivot = new Vector2(0.5f, 0.5f);
			component.rectTransform.anchoredPosition = position;
			component.rectTransform.sizeDelta = size;
			component.raycastTarget = false;
			component.color = Color.clear;
			return component;
		}
	}

	private void Start()
	{
		hud = GetComponent<CFClassicHUD>();
		main = new Mark(mainImage, effect: false);
		effect = new Mark(effectImage, effect: true);
		special = new Mark(specialImage, effect: false);
		announcer = Audio("CF kill announcer", 8, 0.7f);
		markAudio = Audio("CF kill mark sound", 24, 0.3f);
		active = this;
		CFBotAgent.PlayerKilledEnemy += OnKill;
		hud.player.AddOnDieListener(Clear);
	}

	private AudioSource Audio(string name, int priority, float volume)
	{
		GameObject obj = new GameObject(name);
		obj.transform.SetParent(base.transform, worldPositionStays: false);
		AudioSource audioSource = obj.AddComponent<AudioSource>();
		audioSource.playOnAwake = false;
		audioSource.spatialBlend = 0f;
		audioSource.priority = priority;
		audioSource.volume = volume;
		AudioSource audioSource2 = (SoundManager.Instance ? SoundManager.Instance.GetComponent<AudioSource>() : null);
		if ((bool)audioSource2)
		{
			audioSource.outputAudioMixerGroup = audioSource2.outputAudioMixerGroup;
		}
		return audioSource;
	}

	private void OnDestroy()
	{
		CFBotAgent.PlayerKilledEnemy -= OnKill;
		if ((bool)hud && (bool)hud.player)
		{
			hud.player.RemoveOnDieListener(Clear);
		}
		if (active == this)
		{
			active = null;
		}
	}

	private void OnKill(CFBotAgent victim, CFTeamMember attacker, bool headshot, Weapon_SO weapon)
	{
		if (base.isActiveAndEnabled && (bool)attacker && !(attacker.player != hud.player) && (bool)victim && attacker.team != victim.member.team)
		{
			Present(victim.LastKill, attacker.team, (bool)victim.match && victim.match.GRScore + victim.match.BLScore == 0);
		}
	}

	public static bool SoldierZombieKill(CFNanoActor killer, CFKillDetails details)
	{
		if (!active || !active.isActiveAndEnabled || !killer || !killer.IsPlayer || killer.Role != CFNanoRole.Soldier || active.hud.player != killer.Player)
		{
			return false;
		}
		active.Present(details, killer.AppearanceTeam, first: false);
		return true;
	}

	public static bool ZombieInfection(CFNanoActor killer, int count)
	{
		if (!active || !active.isActiveAndEnabled || !killer || !killer.IsPlayer || !killer.Zombie || active.hud.player != killer.Player || active.main == null)
		{
			return false;
		}
		Sprite sprite = CFZombieHudResources.Sprite("NANO_multi" + Mathf.Clamp(count, 1, 4));
		if (!sprite)
		{
			return false;
		}
		active.CurrentChain = 0;
		active.lastKill = -100f;
		active.effect.Stop();
		active.special.Stop();
		active.main.Play(sprite.texture);
		if ((bool)active.markSound && (bool)active.markAudio && !active.markAudio.isPlaying)
		{
			active.markAudio.PlayOneShot(active.markSound);
		}
		return true;
	}

	private void Present(CFKillDetails details, CFTeam team, bool first)
	{
		CurrentChain = ((Time.time > lastKill + 4f) ? 1 : (CurrentChain + 1));
		lastKill = Time.time;
		LastKillDetails = details;
		LastHeadshot = details.headshot;
		VoiceSet voiceSet = ((team == CFTeam.GR) ? grVoice : blVoice);
		AudioClip audioClip = null;
		Texture2D texture2D;
		if (CurrentChain > 1)
		{
			texture2D = kills[Mathf.Min(CurrentChain, 6) - 1];
		}
		else if (details.kind == CFKillKind.Knife)
		{
			texture2D = knife;
			audioClip = voiceSet.knife;
		}
		else if (details.kind == CFKillKind.Grenade || details.kind == CFKillKind.C4)
		{
			texture2D = grenade;
			audioClip = voiceSet.grenade;
		}
		else if (!details.headshot)
		{
			texture2D = ((!details.wallThrough) ? kills[Mathf.Min(CurrentChain, 6) - 1] : wallshot);
		}
		else
		{
			texture2D = ((!details.wallThrough) ? headshots[Mathf.Min(details.goldHeadshot ? 1 : 0, headshots.Length - 1)] : (details.goldHeadshot ? headwallshotGold : headwallshot));
			audioClip = voiceSet.headshot;
		}
		effect.Stop();
		special.Stop();
		if (CurrentChain > 1)
		{
			effect.Play(multiEffects[Mathf.Min(CurrentChain, 6) - 2]);
			if (CurrentChain <= 8 && voiceSet.multiKill != null && CurrentChain - 2 < voiceSet.multiKill.Length)
			{
				audioClip = voiceSet.multiKill[CurrentChain - 2];
			}
		}
		if (!texture2D)
		{
			texture2D = kills[0];
		}
		main.Play(texture2D);
		LastAnnouncement = (audioClip ? audioClip.name : "");
		if ((bool)audioClip)
		{
			announcer.clip = audioClip;
			announcer.Play();
		}
		if ((bool)markSound && !markAudio.isPlaying)
		{
			markAudio.clip = markSound;
			markAudio.Play();
		}
		if (first && (bool)firstKill)
		{
			special.Play(firstKill);
		}
	}

	public static void ResetSession()
	{
		if ((bool)active)
		{
			active.Clear();
		}
	}

	private void Clear()
	{
		CurrentChain = 0;
		lastKill = -100f;
		LastHeadshot = false;
		LastAnnouncement = "";
		main?.Stop();
		effect?.Stop();
		special?.Stop();
		if ((bool)announcer)
		{
			announcer.Stop();
		}
		if ((bool)markAudio)
		{
			markAudio.Stop();
		}
	}

	private void Update()
	{
		if ((bool)CFNanoMode.Active && (bool)CFNanoMode.Active.PlayerActor && CFNanoMode.Active.PlayerActor.Role != CFNanoRole.Soldier && CurrentChain > 0)
		{
			Clear();
		}
		if (CurrentChain > 0 && Time.time > lastKill + 4f)
		{
			CurrentChain = 0;
		}
		main?.Update();
		effect?.Update();
		special?.Update();
	}
}
