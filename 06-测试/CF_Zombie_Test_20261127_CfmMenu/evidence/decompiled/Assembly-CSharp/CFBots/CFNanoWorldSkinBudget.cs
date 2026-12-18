using System.Collections.Generic;
using UnityEngine;

namespace CFBots;

public static class CFNanoWorldSkinBudget
{
	public struct State
	{
		public SkinnedMeshRenderer skin;

		public bool offscreen;

		public Bounds bounds;
	}

	public static State[] Configure(Renderer[] renderers, bool capture = false)
	{
		List<State> list = (capture ? new List<State>() : null);
		for (int i = 0; i < renderers.Length; i++)
		{
			if (renderers[i] is SkinnedMeshRenderer skinnedMeshRenderer)
			{
				list?.Add(new State
				{
					skin = skinnedMeshRenderer,
					offscreen = skinnedMeshRenderer.updateWhenOffscreen,
					bounds = skinnedMeshRenderer.localBounds
				});
				skinnedMeshRenderer.updateWhenOffscreen = false;
				Bounds localBounds = skinnedMeshRenderer.localBounds;
				localBounds.Expand(3f / Mathf.Max(0.01f, Mathf.Abs(skinnedMeshRenderer.transform.lossyScale.y)));
				skinnedMeshRenderer.localBounds = localBounds;
			}
		}
		return list?.ToArray();
	}

	public static void Restore(State[] states)
	{
		if (states == null)
		{
			return;
		}
		for (int i = 0; i < states.Length; i++)
		{
			State state = states[i];
			if ((bool)state.skin)
			{
				state.skin.updateWhenOffscreen = state.offscreen;
				state.skin.localBounds = state.bounds;
			}
		}
	}
}
