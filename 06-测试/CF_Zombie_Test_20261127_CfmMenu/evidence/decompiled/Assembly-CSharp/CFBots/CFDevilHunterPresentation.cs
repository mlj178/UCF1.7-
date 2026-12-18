using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using cowsins;

namespace CFBots;

public sealed class CFDevilHunterPresentation : MonoBehaviour
{
	private struct Stroke
	{
		public float time;

		public int index;
	}

	private CFNativeWeaponPlayer native;

	private readonly List<Stroke> strokes = new List<Stroke>();

	private readonly List<CFHeroFxPlayback> active = new List<CFHeroFxPlayback>();

	private int next;

	public int StrokesEmitted { get; private set; }

	public string LastEffect { get; private set; }

	public static List<(float time, int index)> Schedule(CFSourceAnimation clip)
	{
		List<(float, int)> list = new List<(float, int)>();
		if (clip == null || (!clip.name.StartsWith("combo") && clip.name != "bigshot"))
		{
			return list;
		}
		int num = ((!(clip.name == "combo_2")) ? 1 : 3);
		for (int i = 0; i < clip.events.Length; i++)
		{
			if (clip.events[i].IndexOf("KnifeAttack", StringComparison.OrdinalIgnoreCase) >= 0)
			{
				list.Add((Mathf.Max(0f, (float)clip.times[i] * 0.001f - 0.2f), num++));
			}
		}
		return list;
	}

	private void OnEnable()
	{
		native = GetComponent<CFNativeWeaponPlayer>();
		if ((bool)native)
		{
			native.AnimationCycleStarted += Cycle;
		}
	}

	private void Cycle(string name)
	{
		strokes.Clear();
		next = 0;
		foreach (var item2 in Schedule(native.motion.animations.FirstOrDefault((CFSourceAnimation a) => a.name == name)))
		{
			List<Stroke> list = strokes;
			Stroke item = default(Stroke);
			(item.time, item.index) = item2;
			list.Add(item);
		}
		EmitDue();
	}

	private void EmitDue()
	{
		if (!native)
		{
			return;
		}
		while (next < strokes.Count && native.sourceTime >= strokes[next].time)
		{
			string lastEffect = "pv_n_devilhunter_combo_" + strokes[next++].index.ToString("D2");
			CFHeroFxPlayback cFHeroFxPlayback = CFBladeHeroFx.Play(lastEffect, base.transform);
			if ((bool)cFHeroFxPlayback)
			{
				active.RemoveAll((CFHeroFxPlayback x) => !x);
				active.Add(cFHeroFxPlayback);
				StrokesEmitted++;
				LastEffect = lastEffect;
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

	public static void World(CFNanoActor owner, string action, int combo)
	{
		if ((bool)owner && !owner.IsPlayer && (bool)owner.Visual && (!(action != "attack") || !(action != "heavy")))
		{
			(owner.Visual.GetComponent<CFDevilHunterWorldFx>() ?? owner.Visual.gameObject.AddComponent<CFDevilHunterWorldFx>()).Begin(owner, action == "heavy", combo);
		}
	}

	private void OnDisable()
	{
		if ((bool)native)
		{
			native.AnimationCycleStarted -= Cycle;
		}
		foreach (CFHeroFxPlayback item in active)
		{
			if ((bool)item)
			{
				item.gameObject.SetActive(value: false);
				UnityEngine.Object.Destroy(item.gameObject);
			}
		}
		active.Clear();
		strokes.Clear();
	}
}
