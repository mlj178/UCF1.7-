using System.Collections.Generic;
using UnityEngine;
using cowsins;

namespace CFBots;

public sealed class CFDevilHunterWorldFx : MonoBehaviour
{
	private CFNanoActor actor;

	private List<(float time, int index)> strokes;

	private int next;

	private float start;

	private float rate;

	public int Emitted { get; private set; }

	public void Begin(CFNanoActor owner, bool heavy, int combo)
	{
		actor = owner;
		CFSourceAnimation clip = CFNanoMelee.Clip(owner, heavy, combo);
		strokes = CFDevilHunterPresentation.Schedule(clip);
		next = 0;
		start = Time.time;
		rate = CFNanoMelee.Rate(owner, heavy);
		EmitDue();
	}

	private void EmitDue()
	{
		if ((bool)actor && actor.Alive && strokes != null)
		{
			float num = (Time.time - start) * rate;
			while (next < strokes.Count && num >= strokes[next].time)
			{
				CFBladeHeroFx.Play("3rd_n_devilhunter_combo_" + strokes[next++].index.ToString("D2"), base.transform, actor);
				Emitted++;
			}
		}
	}

	private void LateUpdate()
	{
		if (!PauseMenu.isPaused)
		{
			EmitDue();
		}
	}
}
