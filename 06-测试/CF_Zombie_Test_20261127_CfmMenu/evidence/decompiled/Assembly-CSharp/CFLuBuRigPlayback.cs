using System;
using System.Linq;
using CFBots;
using CFPorter;
using CFZombiePort;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Rendering;

[DefaultExecutionOrder(1700)]
public sealed class CFLuBuRigPlayback : MonoBehaviour
{
	[Serializable]
	public sealed class Binding
	{
		public string token;

		public string group;
	}

	[Serializable]
	public sealed class ScaleClip
	{
		public string name;

		public AnimationCurve x;

		public AnimationCurve y;

		public AnimationCurve z;
	}

	[Serializable]
	public sealed class ScaleTrack
	{
		public Transform bone;

		public Vector3 rest;

		public ScaleClip[] clips;
	}

	public CFNativeWeaponPlayer hands;

	public CFCharacterPlayer body;

	public CFPorter.CFFxPlayer fx;

	public bool firstPerson;

	public float viewFov = 73.741f;

	public Binding[] bindings = Array.Empty<Binding>();

	public ScaleTrack[] scaleTracks = Array.Empty<ScaleTrack>();

	public Renderer[] primarySurfaces = Array.Empty<Renderer>();

	public AudioClip[] swings = Array.Empty<AudioClip>();

	private string lastClip;

	private CFNanoActor actor;

	private bool stopped;

	private bool appliedView;

	private Renderer[] ancillary = Array.Empty<Renderer>();

	private bool[] originalEnabled = Array.Empty<bool>();

	private ShadowCastingMode[] originalShadows = Array.Empty<ShadowCastingMode>();

	private bool ancillaryConfigured;

	private bool hiddenAncillary;

	private bool firstPersonWorld;

	private static readonly char[] Separators = new char[5] { ' ', '\t', ',', ';', '|' };

	public bool IsPrimarySurface(Renderer renderer)
	{
		return Array.IndexOf(primarySurfaces, renderer) >= 0;
	}

	private void OnEnable()
	{
		if ((bool)hands)
		{
			hands.SourceEvent += Cue;
			hands.AnimationCycleStarted += Cycle;
		}
		if ((bool)body)
		{
			if (body.onSourceEvent == null)
			{
				body.onSourceEvent = new UnityEvent<string>();
			}
			body.onSourceEvent.AddListener(Cue);
		}
		lastClip = null;
		stopped = false;
		appliedView = false;
		actor = null;
		ancillaryConfigured = false;
		if (!firstPerson)
		{
			ancillary = (from r in GetComponentsInChildren<Renderer>(includeInactive: true)
				where !IsPrimarySurface(r)
				select r).ToArray();
			originalEnabled = ancillary.Select((Renderer r) => r.enabled).ToArray();
			originalShadows = ancillary.Select((Renderer r) => r.shadowCastingMode).ToArray();
		}
	}

	private void OnDisable()
	{
		if ((bool)hands)
		{
			hands.SourceEvent -= Cue;
			hands.AnimationCycleStarted -= Cycle;
		}
		if ((bool)body)
		{
			body.onSourceEvent?.RemoveListener(Cue);
		}
		if ((bool)fx)
		{
			foreach (string item in fx.tracks.Select((CFFxRuntimeTrack t) => t.groupName).Distinct())
			{
				fx.StopFxGroup(item);
			}
		}
		for (int num = 0; num < ancillary.Length; num++)
		{
			if ((bool)ancillary[num])
			{
				ancillary[num].enabled = originalEnabled[num];
				ancillary[num].shadowCastingMode = originalShadows[num];
			}
		}
	}

	private void Cycle(string clip)
	{
		lastClip = clip;
		if ((bool)fx)
		{
			Binding[] array = bindings;
			foreach (Binding binding in array)
			{
				fx.StopFxGroup(binding.group);
			}
		}
	}

	private void Cue(string command)
	{
		if (stopped || !fx || string.IsNullOrEmpty(command))
		{
			return;
		}
		if ((bool)body && body.CurrentClip != lastClip)
		{
			Cycle(body.CurrentClip);
		}
		string[] source = command.Split(Separators, StringSplitOptions.RemoveEmptyEntries);
		Binding[] array = bindings;
		foreach (Binding binding in array)
		{
			if (!string.IsNullOrEmpty(binding.token) && source.Any((string t) => t.Equals(binding.token, StringComparison.OrdinalIgnoreCase)))
			{
				fx.PlayFxGroup(binding.group);
			}
		}
	}

	public void Signal(string token)
	{
		Cue(token);
	}

	private void LateUpdate()
	{
		if (!actor)
		{
			actor = (firstPerson ? FindActor() : GetComponentInParent<CFNanoActor>());
		}
		if ((bool)actor && (!actor.Alive || !actor.Zombie || actor.NanoType != 108 || !actor.Mode || !actor.Mode.Fighting))
		{
			if (!stopped && (bool)fx)
			{
				foreach (CFFxRuntimeTrack track in fx.tracks)
				{
					if (track != null)
					{
						fx.StopFxGroup(track.groupName);
					}
				}
			}
			stopped = true;
			return;
		}
		if (stopped)
		{
			if ((bool)fx)
			{
				fx.StartAlwaysTracks();
			}
			stopped = false;
		}
		if (!firstPerson && (bool)actor)
		{
			bool flag = CFNanoUnityRules.ViewAlpha(actor, firstPerson: false) <= 0f;
			bool flag2 = actor.IsPlayer && !CFZombieThirdPerson.IsViewing(actor);
			if (!ancillaryConfigured || flag != hiddenAncillary || flag2 != firstPersonWorld)
			{
				for (int i = 0; i < ancillary.Length; i++)
				{
					if ((bool)ancillary[i])
					{
						bool flag3 = originalShadows[i] != ShadowCastingMode.Off;
						ancillary[i].enabled = !flag && originalEnabled[i] && (!flag2 || flag3);
						ancillary[i].shadowCastingMode = ((flag2 && flag3) ? ShadowCastingMode.ShadowsOnly : originalShadows[i]);
					}
				}
				hiddenAncillary = flag;
				firstPersonWorld = flag2;
				ancillaryConfigured = true;
			}
		}
		string clip = (hands ? hands.currentAnimation : (body ? body.CurrentClip : null));
		float time = (hands ? hands.sourceTime : (body ? body.TimeSeconds : 0f));
		if ((bool)body && clip != lastClip)
		{
			Cycle(clip);
		}
		ScaleTrack[] array = scaleTracks;
		foreach (ScaleTrack scaleTrack in array)
		{
			if ((bool)scaleTrack.bone)
			{
				ScaleClip scaleClip = scaleTrack.clips.FirstOrDefault((ScaleClip c) => c.name == clip);
				scaleTrack.bone.localScale = new Vector3(scaleClip?.x?.Evaluate(time) ?? scaleTrack.rest.x, scaleClip?.y?.Evaluate(time) ?? scaleTrack.rest.y, scaleClip?.z?.Evaluate(time) ?? scaleTrack.rest.z);
			}
		}
		if (firstPerson && !appliedView && (bool)actor && actor.NanoType == 108)
		{
			CFNanoHands component = actor.GetComponent<CFNanoHands>();
			if ((bool)component && component.Native == hands)
			{
				component.SetView(viewFov, component.ViewOrigin);
				appliedView = true;
			}
		}
	}

	private CFNanoActor FindActor()
	{
		return UnityEngine.Object.FindObjectsByType<CFNanoActor>(FindObjectsSortMode.None).FirstOrDefault((CFNanoActor a) => a.IsPlayer && a.NanoType == 108 && a.GetComponent<CFNanoHands>()?.Native == hands);
	}
}
