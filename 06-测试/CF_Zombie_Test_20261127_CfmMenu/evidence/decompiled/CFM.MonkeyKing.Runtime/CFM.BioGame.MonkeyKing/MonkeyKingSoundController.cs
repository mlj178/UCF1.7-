using System;
using System.Collections.Generic;
using UnityEngine;

namespace CFM.BioGame.MonkeyKing;

public class MonkeyKingSoundController : MonoBehaviour
{
	public const float Gain1P = 0.692f;

	public const float Gain3P = 0.415f;

	private MonkeyKingHeroPawn _pawn;

	private MonkeyKingConfigSO _config;

	private AudioSource _source1P;

	private AudioSource _source3P;

	private readonly List<int> _sceneAudioList = new List<int>();

	private readonly List<string> _recentSoundLog = new List<string>(8);

	private static readonly Dictionary<MonkeyKingSoundID, AudioClip> _synthCache = new Dictionary<MonkeyKingSoundID, AudioClip>();

	public IReadOnlyList<string> RecentSoundLog => _recentSoundLog;

	public event Action<MonkeyKingSoundID, string, bool> OnWwiseEvent;

	public void Initialize(MonkeyKingHeroPawn pawn, MonkeyKingConfigSO config)
	{
		_pawn = pawn;
		_config = config;
		GameObject gameObject = new GameObject("AudioSource_1P_2D");
		gameObject.transform.SetParent(base.transform, worldPositionStays: false);
		_source1P = gameObject.AddComponent<AudioSource>();
		_source1P.playOnAwake = false;
		_source1P.spatialBlend = 0f;
		_source1P.volume = 0.692f;
		GameObject gameObject2 = new GameObject("AudioSource_3P_3D");
		gameObject2.transform.SetParent(base.transform, worldPositionStays: false);
		gameObject2.transform.localPosition = new Vector3(0f, 1.2f, 0f);
		_source3P = gameObject2.AddComponent<AudioSource>();
		_source3P.playOnAwake = false;
		_source3P.spatialBlend = 1f;
		_source3P.minDistance = 2f;
		_source3P.maxDistance = 28f;
		_source3P.rolloffMode = AudioRolloffMode.Logarithmic;
		_source3P.volume = 0.415f;
	}

	public void PlayHeroBornAudio(bool is1P)
	{
		DispatchSound(MonkeyKingSoundID.AppearMusic, is1P: true);
		DispatchSound(is1P ? MonkeyKingSoundID.BornVox_1P : MonkeyKingSoundID.BornVox_3P, is1P);
	}

	public void PlayAttackAudio(int comboStep, bool isHeavy, bool is1P)
	{
		MonkeyKingSoundID id = (isHeavy ? (is1P ? MonkeyKingSoundID.HeavyStab_1P : MonkeyKingSoundID.HeavyStab_3P) : ((comboStep > 1) ? (is1P ? MonkeyKingSoundID.Attack2_1P : MonkeyKingSoundID.Attack2_3P) : (is1P ? MonkeyKingSoundID.Attack1_1P : MonkeyKingSoundID.Attack1_3P)));
		DispatchSound(id, is1P);
	}

	public void PlaySkillAudio(bool is1P)
	{
		DispatchSound(is1P ? MonkeyKingSoundID.Skill_1P : MonkeyKingSoundID.Skill_3P, is1P);
	}

	public void PlayHurtAudio(bool is1P)
	{
		DispatchSound(is1P ? MonkeyKingSoundID.HurtVox_1P : MonkeyKingSoundID.HurtVox_3P, is1P);
	}

	public void PlayDeathAudio(bool killedByBaiGuJing)
	{
		DispatchSound(MonkeyKingSoundID.DeathVox, is1P: false);
		DispatchSound(killedByBaiGuJing ? MonkeyKingSoundID.KilledBy_BaiGuJing : MonkeyKingSoundID.Killed_General, is1P: true);
	}

	public void PlayKillNemesisAudio(bool targetWasBaiGuJing)
	{
		if (targetWasBaiGuJing)
		{
			DispatchSound(MonkeyKingSoundID.Kill_BaiGuJing, is1P: true);
		}
	}

	public bool TryPlayLandmarkAudio(MonkeyKingSoundID landmarkId)
	{
		if (_sceneAudioList.Contains((int)landmarkId))
		{
			return false;
		}
		_sceneAudioList.Add((int)landmarkId);
		bool is1P = _pawn == null || _pawn.IsFirstPersonLikeView;
		DispatchSound(landmarkId, is1P);
		return true;
	}

	public void ResetSceneAudioList()
	{
		_sceneAudioList.Clear();
	}

	private void DispatchSound(MonkeyKingSoundID id, bool is1P)
	{
		string exactWwiseEventName = GetExactWwiseEventName(id);
		this.OnWwiseEvent?.Invoke(id, exactWwiseEventName, is1P);
		string text = (is1P ? "1P/2D" : "3P/3D");
		_recentSoundLog.Insert(0, $"[{Time.time:F1}s] {(int)id} ({text}) {exactWwiseEventName}");
		if (_recentSoundLog.Count > 6)
		{
			_recentSoundLog.RemoveAt(_recentSoundLog.Count - 1);
		}
		AudioClip audioClip = ((_config != null) ? _config.GetRandomAudioClip(id) : null);
		if (audioClip == null)
		{
			audioClip = GetOrSynthesizeFallbackClip(id);
		}
		AudioSource audioSource = (is1P ? _source1P : _source3P);
		if (audioSource != null && audioClip != null)
		{
			audioSource.pitch = UnityEngine.Random.Range(0.96f, 1.04f);
			audioSource.PlayOneShot(audioClip, is1P ? 0.692f : 0.415f);
		}
	}

	public static string GetExactWwiseEventName(MonkeyKingSoundID id)
	{
		switch (id)
		{
		case MonkeyKingSoundID.Attack1_1P:
		case MonkeyKingSoundID.Attack1_3P:
			return "Bio_SunWukong_Attack1";
		case MonkeyKingSoundID.Attack2_1P:
		case MonkeyKingSoundID.Attack2_3P:
			return "Bio_SunWukong_Attack2";
		case MonkeyKingSoundID.HeavyStab_1P:
		case MonkeyKingSoundID.HeavyStab_3P:
			return "Bio_SunWukong_Stab";
		case MonkeyKingSoundID.Skill_1P:
		case MonkeyKingSoundID.Skill_3P:
			return "Bio_SunWukong_Skill";
		case MonkeyKingSoundID.BornVox_1P:
		case MonkeyKingSoundID.BornVox_3P:
			return "VOX_Bio_SunWukong_Bron";
		case MonkeyKingSoundID.AppearMusic:
			return "Mode_Bio_Hunter_SunWuKong_Appear";
		case MonkeyKingSoundID.HurtVox_1P:
		case MonkeyKingSoundID.HurtVox_3P:
			return "VOX_Role_SunWuKong_GR_Hurt";
		case MonkeyKingSoundID.DeathVox:
			return "VOX_Role_SunWuKong_GR_Death";
		case MonkeyKingSoundID.Interact_LianHuaTai:
			return "VOX_Bio_SunWukong_Interact_LianHuaTai";
		case MonkeyKingSoundID.Interact_Throne:
			return "VOX_Bio_SunWukong_Interact_Throne";
		case MonkeyKingSoundID.Interact_YuSeShi:
			return "VOX_Bio_SunWukong_Interact_YuSeShi";
		case MonkeyKingSoundID.Interact_JiuZhuo:
			return "VOX_Bio_SunWukong_Interact_JiuZhuo";
		case MonkeyKingSoundID.Interact_QiuQian:
			return "VOX_Bio_SunWukong_Interact_QiuQian";
		case MonkeyKingSoundID.Kill_BaiGuJing:
			return "VOX_Bio_SunWukong_Kill_BaiGuJing";
		case MonkeyKingSoundID.Killed_General:
			return "VOX_Bio_SunWukong_Killed";
		case MonkeyKingSoundID.KilledBy_BaiGuJing:
			return "VOX_Bio_SunWukong_Killed_BaiGuJing";
		default:
			return id.ToString();
		}
	}

	private static AudioClip GetOrSynthesizeFallbackClip(MonkeyKingSoundID id)
	{
		if (_synthCache.TryGetValue(id, out var value) && value != null)
		{
			return value;
		}
		uint rng = (uint)id * 2654435761u;
		float duration;
		Func<float, int, float> func;
		switch (id)
		{
		case MonkeyKingSoundID.Attack1_1P:
		case MonkeyKingSoundID.Attack2_1P:
		case MonkeyKingSoundID.Attack1_3P:
		case MonkeyKingSoundID.Attack2_3P:
		{
			bool second = id == MonkeyKingSoundID.Attack2_1P || id == MonkeyKingSoundID.Attack2_3P;
			duration = 0.24f;
			func = delegate(float t, int _)
			{
				float num3 = Mathf.Sin(Mathf.Clamp01(t / duration) * MathF.PI) * Mathf.Exp((0f - t) * 8f);
				float num4 = Mathf.Lerp(second ? 340f : 270f, second ? 115f : 95f, t / duration);
				float num5 = Mathf.Sin(MathF.PI * 2360f * t) * Mathf.Exp((0f - t) * 22f) * 0.22f;
				return (NextNoise() * 0.45f + Mathf.Sin(MathF.PI * 2f * num4 * t) * 0.55f + num5) * num3;
			};
			break;
		}
		case MonkeyKingSoundID.HeavyStab_1P:
		case MonkeyKingSoundID.HeavyStab_3P:
			duration = 0.62f;
			func = delegate(float t, int _)
			{
				if (t < 0.34f)
				{
					float num3 = Mathf.Sin(t / 0.34f * MathF.PI) * 0.55f;
					float num4 = Mathf.Lerp(180f, 520f, t / 0.34f);
					return (Mathf.Sin(MathF.PI * 2f * num4 * t) * 0.6f + NextNoise() * 0.4f) * num3;
				}
				float num5 = t - 0.34f;
				float num6 = Mathf.Exp((0f - num5) * 10f);
				float num7 = Mathf.Sin(MathF.PI * 144f * num5) * 0.7f;
				float num8 = Mathf.Sin(MathF.PI * 1760f * num5) * 0.28f;
				return Mathf.Clamp((num7 + num8 + NextNoise() * 0.35f) * num6, -1f, 1f);
			};
			break;
		case MonkeyKingSoundID.Skill_1P:
		case MonkeyKingSoundID.Skill_3P:
			duration = 0.68f;
			func = delegate(float t, int _)
			{
				float num3 = Mathf.Exp((0f - t) * 3.8f);
				float num4 = Mathf.Lerp(260f, 780f, Mathf.Clamp01(t / 0.45f));
				float num5 = Mathf.Sin(MathF.PI * 2f * num4 * t) * 0.45f;
				float num6 = Mathf.Sin(MathF.PI * 2f * (num4 * 1.5f) * t) * 0.3f;
				return (num5 + num6 + NextNoise() * 0.15f) * num3;
			};
			break;
		case MonkeyKingSoundID.AppearMusic:
			duration = 0.85f;
			func = delegate(float t, int _)
			{
				float num3 = Mathf.Min(1f, t * 18f) * Mathf.Exp((0f - t) * 2.6f);
				float num4 = Mathf.Sin(1845.1202f * t);
				float num5 = Mathf.Sin(MathF.PI * 880f * t) * 0.7f;
				float num6 = Mathf.Sin(3690.3035f * t) * 0.55f;
				return (num4 + num5 + num6) * 0.38f * num3;
			};
			break;
		default:
		{
			duration = 0.42f;
			float baseTone = 220f + (float)((int)id % 7) * 45f;
			func = delegate(float t, int _)
			{
				float num3 = Mathf.Sin(Mathf.Clamp01(t / duration) * MathF.PI) * Mathf.Exp((0f - t) * 4.5f);
				return (Mathf.Sin(MathF.PI * 2f * baseTone * t) * 0.5f + Mathf.Sin(MathF.PI * 2f * baseTone * 1.25f * t) * 0.35f) * num3;
			};
			break;
		}
		}
		int num = Mathf.Max(256, Mathf.RoundToInt(22050f * duration));
		float[] array = new float[num];
		for (int num2 = 0; num2 < num; num2++)
		{
			array[num2] = Mathf.Clamp(func((float)num2 / 22050f, num2), -1f, 1f);
		}
		AudioClip audioClip = AudioClip.Create($"Synth_{id}", num, 1, 22050, stream: false);
		audioClip.SetData(array, 0);
		_synthCache[id] = audioClip;
		return audioClip;
		float NextNoise()
		{
			rng ^= rng << 13;
			rng ^= rng >> 17;
			rng ^= rng << 5;
			return (float)(rng & 0xFFFF) / 32768f - 1f;
		}
	}
}
