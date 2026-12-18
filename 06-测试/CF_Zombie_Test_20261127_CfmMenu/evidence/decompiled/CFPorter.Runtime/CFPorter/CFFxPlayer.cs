using System;
using System.Collections.Generic;
using UnityEngine;

namespace CFPorter;

[DisallowMultipleComponent]
public class CFFxPlayer : MonoBehaviour
{
	public List<CFFxRuntimeTrack> tracks = new List<CFFxRuntimeTrack>();

	public bool autoPlayLoopingOnEnable = true;

	public bool externalAnimationDriver;

	private MaterialPropertyBlock _mpb;

	private Animator _mainAnimator;

	private int _lastStateHash;

	private int _lastLoopCycle;

	private string _activeClipName = "";

	private static readonly int PropTintColor = Shader.PropertyToID("_TintColor");

	private static readonly int PropColor = Shader.PropertyToID("_Color");

	private static readonly int PropBaseColor = Shader.PropertyToID("_BaseColor");

	private static readonly int PropMainTexST = Shader.PropertyToID("_MainTex_ST");

	private static readonly int PropBaseMapST = Shader.PropertyToID("_BaseMap_ST");

	private static readonly char[] TokenSeparators = new char[5] { ' ', '\t', ',', ';', '|' };

	private void Awake()
	{
		_mpb = new MaterialPropertyBlock();
		ResolveMainAnimator();
	}

	private void OnEnable()
	{
		if (_mpb == null)
		{
			_mpb = new MaterialPropertyBlock();
		}
		ResolveMainAnimator();
		_lastStateHash = 0;
		_lastLoopCycle = 0;
		if (autoPlayLoopingOnEnable)
		{
			StartAlwaysTracks();
		}
	}

	private void ResolveMainAnimator()
	{
		if (_mainAnimator != null)
		{
			return;
		}
		Animator[] componentsInChildren = GetComponentsInChildren<Animator>(includeInactive: true);
		for (int i = 0; i < componentsInChildren.Length; i++)
		{
			if (componentsInChildren[i] != null && !componentsInChildren[i].gameObject.name.StartsWith("FX_", StringComparison.OrdinalIgnoreCase))
			{
				_mainAnimator = componentsInChildren[i];
				break;
			}
		}
	}

	public void StartAlwaysTracks()
	{
		for (int i = 0; i < tracks.Count; i++)
		{
			CFFxRuntimeTrack cFFxRuntimeTrack = tracks[i];
			if (cFFxRuntimeTrack != null && !(cFFxRuntimeTrack.targetObject == null))
			{
				if (string.Equals(cFFxRuntimeTrack.trigger, "always", StringComparison.OrdinalIgnoreCase))
				{
					ActivateTrack(cFFxRuntimeTrack, restart: true);
				}
				else
				{
					DeactivateTrack(cFFxRuntimeTrack, immediateClear: true);
				}
			}
		}
	}

	public void OnAnimationClipChanged(string clipName)
	{
		_activeClipName = clipName ?? "";
		for (int i = 0; i < tracks.Count; i++)
		{
			CFFxRuntimeTrack cFFxRuntimeTrack = tracks[i];
			if (cFFxRuntimeTrack != null && !(cFFxRuntimeTrack.targetObject == null))
			{
				if (!string.Equals(cFFxRuntimeTrack.trigger, "always", StringComparison.OrdinalIgnoreCase))
				{
					DeactivateTrack(cFFxRuntimeTrack, immediateClear: false);
				}
				else if (!cFFxRuntimeTrack.isPlaying)
				{
					ActivateTrack(cFFxRuntimeTrack, restart: true);
				}
			}
		}
		TriggerClipDefaultFx(_activeClipName);
	}

	private void TriggerClipDefaultFx(string clipName)
	{
		if (string.IsNullOrEmpty(clipName))
		{
			return;
		}
		string text = clipName.ToLowerInvariant();
		if (text.StartsWith("fire") || text.StartsWith("shoot") || text.StartsWith("prefire"))
		{
			TriggerMuzzleFlash();
			DispatchIndicatorToken("fire", "fire");
			if (text.Contains("prefire"))
			{
				DispatchIndicatorToken("prefire", "prefire");
			}
		}
		else if (text.Contains("combo1") || text.Contains("combo_1") || text.Contains("combo01") || text.Contains("attack1"))
		{
			DispatchIndicatorToken("combo1", "combo1");
			DispatchIndicatorToken("combo_1", "combo_1");
			DispatchIndicatorToken("trail_01", "trail_01");
		}
		else if (text.Contains("combo2") || text.Contains("combo_2") || text.Contains("combo02") || text.Contains("attack2"))
		{
			DispatchIndicatorToken("combo2", "combo2");
			DispatchIndicatorToken("combo_2", "combo_2");
			DispatchIndicatorToken("trail_02", "trail_02");
		}
		else if (text.Contains("combo3") || text.Contains("combo_3") || text.Contains("combo03"))
		{
			DispatchIndicatorToken("combo3", "combo3");
		}
		else if (text.Contains("combo4") || text.Contains("combo_4") || text.Contains("combo04"))
		{
			DispatchIndicatorToken("combo4", "combo4");
		}
		else if (text.Contains("bigidle") || text.Contains("charge"))
		{
			DispatchIndicatorToken("bigidle", "bigidle");
		}
		else if (text.Contains("bigshot_2") || text.Contains("bigshot2") || text.Contains("bigshot02"))
		{
			DispatchIndicatorToken("bigshot2", "bigshot2");
			DispatchIndicatorToken("bigshot", "bigshot");
		}
		else if (text.Contains("bigshot"))
		{
			DispatchIndicatorToken("bigshot", "bigshot");
			DispatchIndicatorToken("bigshot1", "bigshot1");
		}
		else if (text.Contains("select"))
		{
			DispatchIndicatorToken("select", "select");
		}
		else if (text.Contains("jump"))
		{
			DispatchIndicatorToken("jump", "jump");
		}
		else if (text.Contains("crying") || text.Contains("howl") || text.Contains("roar"))
		{
			DispatchIndicatorToken("crying", "crying");
		}
		else if (text.Contains("skill2_3"))
		{
			DispatchIndicatorToken("skill2_3", "skill2_3");
		}
		else if (text.Contains("skill2_1") || text.Contains("skill2_2") || text.StartsWith("skill2"))
		{
			DispatchIndicatorToken("skill2_1", "skill2_1");
		}
		else if (text.Contains("skill1_5") || text.Contains("skill_5") || text.Contains("skill05"))
		{
			DispatchIndicatorToken("skill1_5", "skill1_5");
		}
		else if (text.Contains("skill1_4") || text.Contains("skill_4") || text.Contains("skill04"))
		{
			DispatchIndicatorToken("skill1_4", "skill1_4");
		}
		else if (text.Contains("skill1_3") || text.Contains("skill_3") || text.Contains("skill03"))
		{
			DispatchIndicatorToken("skill1_3", "skill1_3");
			DispatchIndicatorToken("throwshatter", "throwshatter");
		}
		else if (text.Contains("skill1_2") || text.Contains("skill_2"))
		{
			DispatchIndicatorToken("skill1_2", "skill1_2");
			DispatchIndicatorToken("swing", "swing");
		}
		else if (text.Contains("skill02") || text.Contains("dash"))
		{
			DispatchIndicatorToken("skill02", "skill02");
		}
		else if (text.Contains("skill"))
		{
			DispatchIndicatorToken("skill1_1", "skill1_1");
			DispatchIndicatorToken("swing", "swing");
			DispatchIndicatorToken("skill", "skill");
		}
	}

	public void PlayFxGroup(string groupName)
	{
		if (string.IsNullOrEmpty(groupName))
		{
			return;
		}
		for (int i = 0; i < tracks.Count; i++)
		{
			CFFxRuntimeTrack cFFxRuntimeTrack = tracks[i];
			if (cFFxRuntimeTrack != null && string.Equals(cFFxRuntimeTrack.groupName, groupName, StringComparison.OrdinalIgnoreCase))
			{
				ActivateTrack(cFFxRuntimeTrack, restart: true);
			}
		}
	}

	public void StopFxGroup(string groupName)
	{
		if (string.IsNullOrEmpty(groupName))
		{
			return;
		}
		for (int i = 0; i < tracks.Count; i++)
		{
			CFFxRuntimeTrack cFFxRuntimeTrack = tracks[i];
			if (cFFxRuntimeTrack != null && string.Equals(cFFxRuntimeTrack.groupName, groupName, StringComparison.OrdinalIgnoreCase))
			{
				DeactivateTrack(cFFxRuntimeTrack, immediateClear: false);
			}
		}
	}

	public void TriggerMuzzleFlash()
	{
		for (int i = 0; i < tracks.Count; i++)
		{
			CFFxRuntimeTrack cFFxRuntimeTrack = tracks[i];
			if (cFFxRuntimeTrack != null && (cFFxRuntimeTrack.trigger == "muzzle_1p" || cFFxRuntimeTrack.trigger == "muzzle_3p"))
			{
				ActivateTrack(cFFxRuntimeTrack, restart: true);
			}
		}
	}

	public void TriggerAllDemoFx()
	{
		for (int i = 0; i < tracks.Count; i++)
		{
			CFFxRuntimeTrack cFFxRuntimeTrack = tracks[i];
			if (cFFxRuntimeTrack != null && cFFxRuntimeTrack.targetObject != null)
			{
				ActivateTrack(cFFxRuntimeTrack, restart: true);
			}
		}
	}

	public void OnCFAnimEvent(string eventPayload)
	{
		if (string.IsNullOrEmpty(eventPayload))
		{
			return;
		}
		string[] array = eventPayload.Split('|');
		string obj = ((array.Length != 0) ? array[0] : "");
		string text = ((array.Length > 1) ? array[1] : "");
		string text2 = ((array.Length > 2) ? array[2] : eventPayload).ToLowerInvariant();
		string[] array2 = text2.Split(TokenSeparators, StringSplitOptions.RemoveEmptyEntries);
		if (obj == "muzzle" || ContainsToken(array2, "fire"))
		{
			TriggerMuzzleFlash();
		}
		if (obj == "fx" && !string.IsNullOrEmpty(text))
		{
			PlayFxGroup(text);
		}
		string text3 = (_activeClipName ?? "").ToLowerInvariant();
		foreach (string text4 in array2)
		{
			if (text4.Length > 2 && text4.StartsWith("e_", StringComparison.OrdinalIgnoreCase))
			{
				PlayFxGroup(text4.Substring(2));
			}
			DispatchIndicatorToken(text4, text2);
			switch (text4)
			{
			case "knifeattack":
				if (text3.Contains("combo1") || text3.Contains("combo_1") || text3.Contains("combo01") || text3.Contains("attack1"))
				{
					DispatchIndicatorToken("combo1", text2);
					DispatchIndicatorToken("combo_1", text2);
					DispatchIndicatorToken("trail_01", text2);
				}
				else if (text3.Contains("combo2") || text3.Contains("combo_2") || text3.Contains("combo02") || text3.Contains("attack2"))
				{
					DispatchIndicatorToken("combo2", text2);
					DispatchIndicatorToken("combo_2", text2);
					DispatchIndicatorToken("trail_02", text2);
				}
				else if (text3.Contains("bigshot_2") || text3.Contains("bigshot2") || text3.Contains("bigshot02"))
				{
					DispatchIndicatorToken("bigshot2", text2);
					DispatchIndicatorToken("bigshot", text2);
				}
				else if (text3.Contains("bigshot"))
				{
					DispatchIndicatorToken("bigshot", text2);
					DispatchIndicatorToken("bigshot1", text2);
				}
				continue;
			case "combo1":
			case "combo_1":
			case "combo01":
			case "combo_01":
			case "trail_01":
				DispatchIndicatorToken("combo1", text2);
				DispatchIndicatorToken("combo_1", text2);
				DispatchIndicatorToken("trail_01", text2);
				continue;
			case "combo2":
			case "combo_2":
			case "combo02":
			case "combo_02":
			case "trail_02":
				DispatchIndicatorToken("combo2", text2);
				DispatchIndicatorToken("combo_2", text2);
				DispatchIndicatorToken("trail_02", text2);
				continue;
			case "throwshatter":
			case "throw":
			case "skill_fire":
				DispatchIndicatorToken("throwshatter", text2);
				DispatchIndicatorToken("skill1_3", text2);
				DispatchIndicatorToken("swing", text2);
				continue;
			case "cast":
			case "skill_cast":
				DispatchIndicatorToken("skill1_1", text2);
				continue;
			case "weaponblowback":
				if (text3.Contains("crying") || text3.Contains("howl"))
				{
					DispatchIndicatorToken("crying", text2);
					continue;
				}
				break;
			}
			if (text4 == "weaponreload" && text3.Contains("select"))
			{
				DispatchIndicatorToken("select", text2);
			}
		}
	}

	private void DispatchIndicatorToken(string tokenLower, string fullCmdLower)
	{
		for (int i = 0; i < tracks.Count; i++)
		{
			CFFxRuntimeTrack cFFxRuntimeTrack = tracks[i];
			if (cFFxRuntimeTrack == null || string.IsNullOrEmpty(cFFxRuntimeTrack.indicator))
			{
				continue;
			}
			string text = cFFxRuntimeTrack.indicator.ToLowerInvariant();
			if (text.Contains("/"))
			{
				string[] array = text.Split('/');
				string text2 = ((array.Length >= 1) ? array[0].Trim() : "");
				string text3 = ((array.Length >= 2) ? array[1].Trim() : "");
				if (!string.IsNullOrEmpty(text2) && (tokenLower == text2 || fullCmdLower == text2))
				{
					ActivateTrack(cFFxRuntimeTrack, restart: true);
				}
				else if (!string.IsNullOrEmpty(text3) && (tokenLower == text3 || fullCmdLower == text3))
				{
					DeactivateTrack(cFFxRuntimeTrack, immediateClear: false);
				}
			}
			else if (tokenLower == text || fullCmdLower == text)
			{
				ActivateTrack(cFFxRuntimeTrack, restart: true);
			}
		}
	}

	private static bool ContainsToken(string[] tokens, string target)
	{
		for (int i = 0; i < tokens.Length; i++)
		{
			if (tokens[i] == target)
			{
				return true;
			}
		}
		return false;
	}

	private void ActivateTrack(CFFxRuntimeTrack tr, bool restart)
	{
		tr.isPlaying = true;
		if (restart)
		{
			tr.elapsed = 0f;
		}
		if (!(tr.hasEnteredWindow = tr.continualLoop || tr.startTime <= 0.005f))
		{
			if (tr.particleSys != null)
			{
				tr.particleSys.Stop(withChildren: true, ParticleSystemStopBehavior.StopEmittingAndClear);
			}
			if (tr.trailRenderer != null)
			{
				tr.trailRenderer.emitting = false;
				tr.trailRenderer.Clear();
			}
			if (tr.pointLight != null)
			{
				tr.pointLight.enabled = false;
			}
			if (tr.modelRenderers != null && tr.modelRenderers.Length != 0 && tr.targetObject != null)
			{
				tr.targetObject.SetActive(value: false);
			}
		}
		else
		{
			StartTrackWindowNow(tr, restart);
		}
	}

	private void StartTrackWindowNow(CFFxRuntimeTrack tr, bool clearFirst)
	{
		tr.hasEnteredWindow = true;
		if (tr.targetObject != null && !tr.targetObject.activeSelf)
		{
			tr.targetObject.SetActive(value: true);
		}
		if (tr.particleSys != null)
		{
			if (clearFirst)
			{
				tr.particleSys.Clear(withChildren: true);
			}
			tr.particleSys.Play(withChildren: true);
		}
		if (tr.trailRenderer != null)
		{
			if (clearFirst)
			{
				tr.trailRenderer.Clear();
			}
			tr.trailRenderer.emitting = true;
		}
		if (tr.modelAnimator != null && !string.IsNullOrEmpty(tr.modelAnimState))
		{
			tr.modelAnimator.Play(tr.modelAnimState, 0, 0f);
		}
		ApplyAnimatedProps(tr, 0f);
	}

	private void DeactivateTrack(CFFxRuntimeTrack tr, bool immediateClear)
	{
		tr.isPlaying = false;
		if (tr.particleSys != null)
		{
			tr.particleSys.Stop(withChildren: true, (!immediateClear) ? ParticleSystemStopBehavior.StopEmitting : ParticleSystemStopBehavior.StopEmittingAndClear);
		}
		if (tr.trailRenderer != null)
		{
			tr.trailRenderer.emitting = false;
			if (immediateClear)
			{
				tr.trailRenderer.Clear();
			}
		}
		if (tr.pointLight != null)
		{
			tr.pointLight.enabled = false;
		}
		if (tr.targetObject != null && (immediateClear || (tr.modelRenderers != null && tr.modelRenderers.Length != 0)))
		{
			tr.targetObject.SetActive(value: false);
		}
	}

	private void Update()
	{
		StepSimulation(Time.deltaTime);
	}

	public void StepSimulation(float dt)
	{
		if (_mpb == null)
		{
			_mpb = new MaterialPropertyBlock();
		}
		if (!externalAnimationDriver)
		{
			PollAnimatorStateChanges();
		}
		for (int i = 0; i < tracks.Count; i++)
		{
			CFFxRuntimeTrack cFFxRuntimeTrack = tracks[i];
			if (cFFxRuntimeTrack == null || !cFFxRuntimeTrack.isPlaying || cFFxRuntimeTrack.targetObject == null)
			{
				continue;
			}
			cFFxRuntimeTrack.elapsed += dt;
			if (!cFFxRuntimeTrack.continualLoop && cFFxRuntimeTrack.elapsed < cFFxRuntimeTrack.startTime)
			{
				continue;
			}
			if (!cFFxRuntimeTrack.hasEnteredWindow)
			{
				StartTrackWindowNow(cFFxRuntimeTrack, clearFirst: true);
			}
			float num = Mathf.Max(0.06f, (cFFxRuntimeTrack.endTime > cFFxRuntimeTrack.startTime) ? (cFFxRuntimeTrack.endTime - cFFxRuntimeTrack.startTime) : cFFxRuntimeTrack.phaseLengthSec);
			float num2 = (cFFxRuntimeTrack.continualLoop ? num : Mathf.Max(cFFxRuntimeTrack.startTime + 0.06f, (cFFxRuntimeTrack.endTime > cFFxRuntimeTrack.startTime) ? cFFxRuntimeTrack.endTime : (cFFxRuntimeTrack.startTime + num)));
			if (!cFFxRuntimeTrack.continualLoop && cFFxRuntimeTrack.elapsed > num2)
			{
				DeactivateTrack(cFFxRuntimeTrack, immediateClear: false);
				continue;
			}
			float normT = (cFFxRuntimeTrack.continualLoop ? (Mathf.Repeat(cFFxRuntimeTrack.elapsed, num) / num) : Mathf.Clamp01((cFFxRuntimeTrack.elapsed - cFFxRuntimeTrack.startTime) / num));
			ApplyAnimatedProps(cFFxRuntimeTrack, normT);
			if (cFFxRuntimeTrack.rotateVelDegPerSec.sqrMagnitude > 0.001f)
			{
				cFFxRuntimeTrack.targetObject.transform.Rotate(cFFxRuntimeTrack.rotateVelDegPerSec * dt, Space.Self);
			}
		}
	}

	private void PollAnimatorStateChanges()
	{
		if (_mainAnimator == null || !_mainAnimator.isActiveAndEnabled || _mainAnimator.runtimeAnimatorController == null)
		{
			return;
		}
		AnimatorStateInfo currentAnimatorStateInfo = _mainAnimator.GetCurrentAnimatorStateInfo(0);
		if (currentAnimatorStateInfo.shortNameHash != _lastStateHash)
		{
			_lastStateHash = currentAnimatorStateInfo.shortNameHash;
			_lastLoopCycle = Mathf.FloorToInt(currentAnimatorStateInfo.normalizedTime);
			AnimatorClipInfo[] currentAnimatorClipInfo = _mainAnimator.GetCurrentAnimatorClipInfo(0);
			if (currentAnimatorClipInfo != null && currentAnimatorClipInfo.Length != 0 && currentAnimatorClipInfo[0].clip != null)
			{
				string text = currentAnimatorClipInfo[0].clip.name;
				if (text.Contains("|"))
				{
					text = text.Substring(text.LastIndexOf('|') + 1);
				}
				OnAnimationClipChanged(text);
			}
			return;
		}
		int num = Mathf.FloorToInt(currentAnimatorStateInfo.normalizedTime);
		if (num <= _lastLoopCycle)
		{
			return;
		}
		_lastLoopCycle = num;
		AnimatorClipInfo[] currentAnimatorClipInfo2 = _mainAnimator.GetCurrentAnimatorClipInfo(0);
		if (currentAnimatorClipInfo2 != null && currentAnimatorClipInfo2.Length != 0 && currentAnimatorClipInfo2[0].clip != null)
		{
			AnimationEvent[] events = currentAnimatorClipInfo2[0].clip.events;
			if (events == null || events.Length == 0)
			{
				TriggerClipDefaultFx(_activeClipName);
			}
		}
	}

	private void ApplyAnimatedProps(CFFxRuntimeTrack tr, float normT)
	{
		if (tr.scaleKeys != null && tr.scaleKeys.Length != 0 && tr.targetObject != null && tr.particleSys == null)
		{
			float num = EvalScale(tr.scaleKeys, normT);
			tr.targetObject.transform.localScale = tr.baseScale * num;
		}
		bool flag = tr.colorKeys != null && tr.colorKeys.Length != 0;
		bool flag2 = tr.spriteFrames > 1 && tr.spriteCols >= 1 && tr.spriteRows >= 1;
		if (!(flag || flag2))
		{
			return;
		}
		Color value = (flag ? EvalColor(tr.colorKeys, normT) : Color.white);
		if (tr.isAdditive)
		{
			value.a = 1f;
		}
		if (flag && tr.pointLight != null)
		{
			tr.pointLight.enabled = value.r + value.g + value.b > 0.005f;
			tr.pointLight.color = new Color(value.r, value.g, value.b, 1f);
		}
		if (tr.modelRenderers == null || tr.modelRenderers.Length == 0)
		{
			return;
		}
		if (_mpb == null)
		{
			_mpb = new MaterialPropertyBlock();
		}
		Vector4 value2 = Vector4.zero;
		if (flag2)
		{
			int num2 = Mathf.FloorToInt(tr.elapsed * Mathf.Max(1f, tr.spriteFps)) % tr.spriteFrames;
			int num3 = num2 % tr.spriteCols;
			int num4 = num2 / tr.spriteCols;
			float num5 = 1f / (float)tr.spriteCols;
			float num6 = 1f / (float)tr.spriteRows;
			value2 = new Vector4(num5, num6, (float)num3 * num5, 1f - (float)(num4 + 1) * num6);
		}
		for (int i = 0; i < tr.modelRenderers.Length; i++)
		{
			Renderer renderer = tr.modelRenderers[i];
			if (!(renderer == null))
			{
				renderer.GetPropertyBlock(_mpb);
				if (flag)
				{
					_mpb.SetColor(PropTintColor, value);
					_mpb.SetColor(PropColor, value);
					_mpb.SetColor(PropBaseColor, value);
				}
				if (flag2)
				{
					_mpb.SetVector(PropMainTexST, value2);
					_mpb.SetVector(PropBaseMapST, value2);
				}
				renderer.SetPropertyBlock(_mpb);
			}
		}
	}

	public static Color EvalColor(CFColorKeySpec[] keys, float t)
	{
		if (keys == null || keys.Length == 0)
		{
			return Color.white;
		}
		if (keys.Length == 1 || t <= keys[0].t)
		{
			return ToColor(keys[0].rgba);
		}
		for (int i = 0; i < keys.Length - 1; i++)
		{
			if (t >= keys[i].t && t <= keys[i + 1].t)
			{
				float num = Mathf.Max(0.0001f, keys[i + 1].t - keys[i].t);
				float t2 = (t - keys[i].t) / num;
				return Color.Lerp(ToColor(keys[i].rgba), ToColor(keys[i + 1].rgba), t2);
			}
		}
		return ToColor(keys[^1].rgba);
	}

	public static float EvalScale(CFScaleKeySpec[] keys, float t)
	{
		if (keys == null || keys.Length == 0)
		{
			return 1f;
		}
		if (keys.Length == 1 || t <= keys[0].t)
		{
			return keys[0].scale;
		}
		for (int i = 0; i < keys.Length - 1; i++)
		{
			if (t >= keys[i].t && t <= keys[i + 1].t)
			{
				float num = Mathf.Max(0.0001f, keys[i + 1].t - keys[i].t);
				float t2 = (t - keys[i].t) / num;
				return Mathf.Lerp(keys[i].scale, keys[i + 1].scale, t2);
			}
		}
		return keys[^1].scale;
	}

	public static Color ToColor(float[] rgba)
	{
		if (rgba == null || rgba.Length < 3)
		{
			return Color.white;
		}
		float a = ((rgba.Length >= 4) ? rgba[3] : 1f);
		return new Color(rgba[0], rgba[1], rgba[2], a);
	}
}
