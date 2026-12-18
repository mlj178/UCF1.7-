using System;
using CFZombiePort;
using UnityEngine;

namespace CFBots;

public sealed class CFSunWuKongScaleTrack : MonoBehaviour
{
	[Serializable]
	public sealed class Track
	{
		public string clip;

		public AnimationCurve x;

		public AnimationCurve y;

		public AnimationCurve z;
	}

	public CFNativeWeaponPlayer hands;

	public CFCharacterPlayer body;

	public Track[] tracks;

	public Vector3 rest;

	private void LateUpdate()
	{
		string text = (hands ? hands.currentAnimation : (body ? body.CurrentClip : null));
		float time = (hands ? hands.sourceTime : (body ? body.TimeSeconds : 0f));
		Track[] array = tracks;
		foreach (Track track in array)
		{
			if (!(track.clip != text))
			{
				base.transform.localScale = new Vector3(track.x?.Evaluate(time) ?? rest.x, track.y?.Evaluate(time) ?? rest.y, track.z?.Evaluate(time) ?? rest.z);
				return;
			}
		}
		base.transform.localScale = rest;
	}
}
