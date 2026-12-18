using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace CFBots;

public sealed class CFZombieCatalog : ScriptableObject
{
	public CFZombieStage[] stages = Array.Empty<CFZombieStage>();

	public int[] choices = Array.Empty<int>();

	private static CFZombieCatalog cached;

	private Dictionary<int, CFZombieStage> byType;

	public int[] SelectableChoices => choices.Where(IsSelectable).ToArray();

	public int[] NormalChoices => SelectableChoices.Where((int t) => !Get(t).resource.Contains("Terminator")).ToArray();

	public int[] InitialTerminatorChoices => new int[3] { 16, 28, 31 };

	public int[] MasterChoices => SelectableChoices.Where((int t) => Get(t).resource.Contains("Terminator") && !InitialTerminatorChoices.Contains(t)).ToArray();

	public static CFZombieCatalog Load()
	{
		if (!cached)
		{
			return cached = Resources.Load<CFZombieCatalog>("CFZombieCatalog");
		}
		return cached;
	}

	public CFZombieStage Get(int type)
	{
		if (byType == null)
		{
			byType = new Dictionary<int, CFZombieStage>();
			CFZombieStage[] array = stages;
			foreach (CFZombieStage cFZombieStage in array)
			{
				if (cFZombieStage != null)
				{
					byType[cFZombieStage.nanoType] = cFZombieStage;
				}
			}
		}
		if (!byType.TryGetValue(type, out var value))
		{
			return null;
		}
		return value;
	}

	private void OnValidate()
	{
		byType = null;
	}

	public int EvolutionRank(int type)
	{
		HashSet<int> hashSet = new HashSet<int>();
		int num = 1;
		CFZombieStage stage = Get(type);
		while (stage != null && hashSet.Add(stage.nanoType))
		{
			CFZombieStage cFZombieStage = stages.FirstOrDefault((CFZombieStage s) => s.nextType == stage.nanoType && s.resource == stage.resource && s.nanoType != stage.nanoType);
			if (cFZombieStage == null)
			{
				break;
			}
			num++;
			stage = cFZombieStage;
		}
		return num;
	}

	public int Legacy(int species)
	{
		return species switch
		{
			2 => 7, 
			1 => 4, 
			_ => 2, 
		};
	}

	public string ChoiceName(int type)
	{
		object obj;
		if (type != -2)
		{
			obj = Get(type)?.label;
			if (obj == null)
			{
				return "Ngẫu nhiên";
			}
		}
		else
		{
			obj = "Đỏ / Hulk / Nurse";
		}
		return (string)obj;
	}

	public bool IsSelectable(int type)
	{
		bool flag = Get(type) != null;
		if (flag)
		{
			bool flag2;
			switch (type)
			{
			case 22:
			case 23:
			case 24:
			case 34:
			case 35:
			case 36:
			case 71:
			case 75:
			case 95:
			case 96:
			case 97:
			case 98:
				flag2 = true;
				break;
			default:
				flag2 = false;
				break;
			}
			flag = !flag2;
		}
		return flag;
	}

	public int NextChoice(int current, int delta)
	{
		int[] normalChoices = NormalChoices;
		int num = Array.IndexOf(normalChoices, current);
		num = (num + delta + normalChoices.Length + 1) % (normalChoices.Length + 1);
		if (num != normalChoices.Length)
		{
			return normalChoices[num];
		}
		return -1;
	}

	public CFZombieStage Pick(int configured, int species, bool terminator)
	{
		if (configured > 0 && IsSelectable(configured) && Get(configured).resource.Contains("Terminator") == terminator)
		{
			return Get(configured);
		}
		if (configured == -1)
		{
			int[] array = (terminator ? InitialTerminatorChoices : NormalChoices);
			return Get(array[UnityEngine.Random.Range(0, array.Length)]);
		}
		return Get(terminator ? 16 : Legacy(species));
	}
}
