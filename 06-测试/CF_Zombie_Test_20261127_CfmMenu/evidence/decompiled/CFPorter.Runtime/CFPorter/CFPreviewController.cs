using System.Collections.Generic;
using UnityEngine;

namespace CFPorter;

public class CFPreviewController : MonoBehaviour
{
	public string assetDisplayName;

	public string viewMode = "1P";

	public Animator targetAnimator;

	public CFFxPlayer fxPlayer;

	public Camera previewCamera1P;

	public List<string> animationNames = new List<string>();

	public bool showOnScreenControls = true;

	private Vector2 _scroll;

	private int _currentAnimIndex;

	private void Start()
	{
		if (targetAnimator == null)
		{
			targetAnimator = GetComponentInChildren<Animator>();
		}
		if (fxPlayer == null)
		{
			fxPlayer = GetComponentInChildren<CFFxPlayer>();
		}
		if (animationNames.Count != 0 || !(targetAnimator != null) || !(targetAnimator.runtimeAnimatorController != null))
		{
			return;
		}
		AnimationClip[] animationClips = targetAnimator.runtimeAnimatorController.animationClips;
		foreach (AnimationClip animationClip in animationClips)
		{
			if (animationClip != null && !animationNames.Contains(animationClip.name))
			{
				animationNames.Add(animationClip.name);
			}
		}
	}

	public void PlayAnimationByName(string stateName)
	{
		if (!(targetAnimator == null) && !string.IsNullOrEmpty(stateName))
		{
			targetAnimator.Play(stateName, 0, 0f);
			if (fxPlayer != null)
			{
				fxPlayer.OnAnimationClipChanged(stateName);
			}
		}
	}

	private void OnGUI()
	{
		if (!showOnScreenControls)
		{
			return;
		}
		GUILayout.BeginArea(new Rect(14f, 14f, 305f, Screen.height - 28), GUI.skin.box);
		GUILayout.Label("<b>" + assetDisplayName + " [" + viewMode + "]</b>");
		if (previewCamera1P != null)
		{
			bool activeSelf = previewCamera1P.gameObject.activeSelf;
			if (GUILayout.Button(activeSelf ? "Disable 1P Preview Camera" : "Enable 1P Preview Camera"))
			{
				previewCamera1P.gameObject.SetActive(!activeSelf);
			}
		}
		if (fxPlayer != null)
		{
			GUILayout.BeginHorizontal();
			if (GUILayout.Button("Muzzle Flash"))
			{
				fxPlayer.TriggerMuzzleFlash();
			}
			if (GUILayout.Button("Full FX Demo"))
			{
				fxPlayer.TriggerAllDemoFx();
			}
			if (GUILayout.Button("Reset Loop"))
			{
				fxPlayer.StartAlwaysTracks();
			}
			GUILayout.EndHorizontal();
		}
		GUILayout.Space(6f);
		GUILayout.Label($"Animations ({animationNames.Count}):");
		_scroll = GUILayout.BeginScrollView(_scroll);
		for (int i = 0; i < animationNames.Count; i++)
		{
			string text = animationNames[i];
			if (GUILayout.Button(text))
			{
				_currentAnimIndex = i;
				PlayAnimationByName(text);
			}
		}
		GUILayout.EndScrollView();
		GUILayout.EndArea();
	}
}
