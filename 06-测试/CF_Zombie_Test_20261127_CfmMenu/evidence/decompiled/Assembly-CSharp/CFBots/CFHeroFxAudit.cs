using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace CFBots;

public static class CFHeroFxAudit
{
	[Serializable]
	public class Entry
	{
		public string hero;

		public string hands;

		public int clips;

		public int resolved;

		public int keys;

		public int missingMaterials;

		public string[] timelines;

		public string[] missingAttachments;
	}

	[Serializable]
	public class Result
	{
		public int heroes;

		public int variants;

		public int timelineCount;

		public Entry[] entries;
	}

	[Serializable]
	public class MarkerCheck
	{
		public string hero;

		public string clip;

		public string effect;

		public float markerSeconds;

		public int beforeStarts;

		public int afterStarts;

		public int renderers;

		public int activeKeys;

		public bool pass;
	}

	[Serializable]
	public class MarkerChecks
	{
		public MarkerCheck[] checks;

		public bool pass;
	}

	[Serializable]
	public class ScheduleRow
	{
		public string hero;

		public string hands;

		public string clip;

		public string effect;

		public float markerSeconds;

		public string[] sourceEvents;
	}

	[Serializable]
	public class ScheduleRows
	{
		public int heroes;

		public int variants;

		public ScheduleRow[] rows;
	}

	public static string Report()
	{
		CFNanoHeroCatalog cFNanoHeroCatalog = CFNanoHeroCatalog.Load();
		CFHeroFxLibrary cFHeroFxLibrary = CFHeroFxLibrary.Load();
		List<Entry> list = new List<Entry>();
		if ((bool)cFNanoHeroCatalog && (bool)cFHeroFxLibrary)
		{
			CFNanoHeroProfile[] profiles = cFNanoHeroCatalog.profiles;
			foreach (CFNanoHeroProfile cFNanoHeroProfile in profiles)
			{
				foreach (GameObject item in (from x in new GameObject[3] { cFNanoHeroProfile.hands, cFNanoHeroProfile.skillHands, cFNanoHeroProfile.utilityHands }.Concat(cFNanoHeroProfile.alternateHands ?? Array.Empty<GameObject>())
					where x
					select x).Distinct())
				{
					CFHeroWeaponEffects component = item.GetComponent<CFHeroWeaponEffects>();
					CFNativeWeaponPlayer component2 = item.GetComponent<CFNativeWeaponPlayer>();
					HashSet<string> hashSet = new HashSet<string>();
					HashSet<string> hashSet2 = new HashSet<string>();
					HashSet<string> hashSet3 = new HashSet<string>(from x in item.GetComponentsInChildren<Transform>(includeInactive: true)
						select x.name.Trim(), StringComparer.OrdinalIgnoreCase);
					int num = 0;
					int num2 = 0;
					int num3 = 0;
					if ((bool)component && (bool)component2 && (bool)component2.motion)
					{
						CFSourceAnimation[] animations = component2.motion.animations;
						foreach (CFSourceAnimation cFSourceAnimation in animations)
						{
							string name = component.Resolve(cFSourceAnimation.name);
							CFHeroFxTimeline cFHeroFxTimeline = cFHeroFxLibrary.Find(name);
							if (cFHeroFxTimeline == null)
							{
								continue;
							}
							num++;
							if (!hashSet.Add(cFHeroFxTimeline.name))
							{
								continue;
							}
							CFHeroFxKey[] keys = cFHeroFxTimeline.keys;
							foreach (CFHeroFxKey cFHeroFxKey in keys)
							{
								num2++;
								if (cFHeroFxKey.positionMode >= 3 && !string.IsNullOrWhiteSpace(cFHeroFxKey.attach) && !hashSet3.Contains(cFHeroFxKey.attach.Trim()) && !hashSet3.Contains("Socket_" + cFHeroFxKey.attach.Trim()))
								{
									hashSet2.Add(cFHeroFxKey.attach.Trim());
								}
								if (cFHeroFxKey.kind != "CamJitter" && !cFHeroFxKey.material)
								{
									num3++;
								}
							}
						}
					}
					list.Add(new Entry
					{
						hero = cFNanoHeroProfile.kind.ToString(),
						hands = item.name,
						clips = (((bool)component2 && (bool)component2.motion) ? component2.motion.animations.Length : 0),
						resolved = num,
						keys = num2,
						missingMaterials = num3,
						timelines = hashSet.ToArray(),
						missingAttachments = hashSet2.ToArray()
					});
				}
			}
		}
		return JsonUtility.ToJson(new Result
		{
			heroes = (cFNanoHeroCatalog ? cFNanoHeroCatalog.Count : 0),
			variants = list.Count,
			timelineCount = (cFHeroFxLibrary ? cFHeroFxLibrary.timelines.Length : 0),
			entries = list.ToArray()
		}, prettyPrint: true);
	}

	public static string MarkerTiming()
	{
		if (!Application.isPlaying)
		{
			throw new InvalidOperationException("Run marker playback checks in Play Mode");
		}
		CFNanoHeroCatalog cFNanoHeroCatalog = CFNanoHeroCatalog.Load();
		List<MarkerCheck> list = new List<MarkerCheck>();
		int[] array = new int[3] { 17, 19, 20 };
		string[] array2 = new string[3] { "bigshot", "combo_1", "bigshot" };
		for (int i = 0; i < array.Length; i++)
		{
			CFNanoHeroProfile cFNanoHeroProfile = cFNanoHeroCatalog.Get(array[i]);
			GameObject gameObject = UnityEngine.Object.Instantiate(cFNanoHeroProfile.hands);
			try
			{
				CFNativeWeaponPlayer component = gameObject.GetComponent<CFNativeWeaponPlayer>();
				CFHeroWeaponEffects component2 = gameObject.GetComponent<CFHeroWeaponEffects>();
				float num = component2.FirstMarkerSeconds(array2[i]);
				component.Play(array2[i]);
				int eventEffectsStarted = component2.EventEffectsStarted;
				if (num > 0f)
				{
					component.Advance(Mathf.Max(0f, num - 0.001f));
				}
				int num2 = component2.EventEffectsStarted - eventEffectsStarted;
				if (num >= 0f)
				{
					component.Advance(0.002f);
				}
				int num3 = component2.EventEffectsStarted - eventEffectsStarted;
				CFHeroFxPlayback[] componentsInChildren = gameObject.GetComponentsInChildren<CFHeroFxPlayback>();
				foreach (CFHeroFxPlayback cFHeroFxPlayback in componentsInChildren)
				{
					cFHeroFxPlayback.Advance(Mathf.Min(0.25f, cFHeroFxPlayback.timeline.duration * 0.5f));
				}
				CFHeroFxPlayback[] componentsInChildren2 = gameObject.GetComponentsInChildren<CFHeroFxPlayback>();
				int num4 = componentsInChildren2.Sum((CFHeroFxPlayback p) => p.GetComponentsInChildren<Renderer>().Length);
				int activeKeys = componentsInChildren2.Sum((CFHeroFxPlayback p) => p.ActiveKeys);
				list.Add(new MarkerCheck
				{
					hero = cFNanoHeroProfile.kind.ToString(),
					clip = array2[i],
					effect = component2.LastEventEffect,
					markerSeconds = num,
					beforeStarts = num2,
					afterStarts = num3,
					renderers = num4,
					activeKeys = activeKeys,
					pass = (num > 0f && num2 == 0 && num3 > 0 && num4 > 0)
				});
			}
			finally
			{
				gameObject.SetActive(value: false);
				UnityEngine.Object.Destroy(gameObject);
			}
		}
		return JsonUtility.ToJson(new MarkerChecks
		{
			checks = list.ToArray(),
			pass = list.All((MarkerCheck c) => c.pass)
		}, prettyPrint: true);
	}

	public static string SourceSchedule()
	{
		CFNanoHeroCatalog cFNanoHeroCatalog = CFNanoHeroCatalog.Load();
		CFHeroFxLibrary cFHeroFxLibrary = CFHeroFxLibrary.Load();
		List<ScheduleRow> list = new List<ScheduleRow>();
		int num = 0;
		CFNanoHeroProfile[] profiles = cFNanoHeroCatalog.profiles;
		foreach (CFNanoHeroProfile cFNanoHeroProfile in profiles)
		{
			foreach (GameObject item in (from x in new GameObject[3] { cFNanoHeroProfile.hands, cFNanoHeroProfile.skillHands, cFNanoHeroProfile.utilityHands }.Concat(cFNanoHeroProfile.alternateHands ?? Array.Empty<GameObject>())
				where x
				select x).Distinct())
			{
				num++;
				CFHeroWeaponEffects component = item.GetComponent<CFHeroWeaponEffects>();
				CFNativeWeaponPlayer component2 = item.GetComponent<CFNativeWeaponPlayer>();
				if (!component || !component2 || !component2.motion)
				{
					continue;
				}
				CFSourceAnimation[] animations = component2.motion.animations;
				foreach (CFSourceAnimation clip in animations)
				{
					string text = component.Resolve(clip.name);
					if (cFHeroFxLibrary.Find(text) != null)
					{
						list.Add(new ScheduleRow
						{
							hero = cFNanoHeroProfile.kind.ToString(),
							hands = item.name,
							clip = clip.name,
							effect = text,
							markerSeconds = component.FirstMarkerSeconds(clip.name),
							sourceEvents = (from e in clip.events.Select((string e, int num3) => (!string.IsNullOrWhiteSpace(e)) ? (clip.times[num3] + ":" + e) : null)
								where e != null
								select e).ToArray()
						});
					}
				}
			}
		}
		return JsonUtility.ToJson(new ScheduleRows
		{
			heroes = cFNanoHeroCatalog.Count,
			variants = num,
			rows = list.ToArray()
		}, prettyPrint: true);
	}
}
