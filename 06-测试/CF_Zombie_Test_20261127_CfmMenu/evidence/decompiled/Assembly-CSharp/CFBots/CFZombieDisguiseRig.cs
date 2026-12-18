using System.Collections.Generic;
using System.Linq;
using CFPort;
using CFZombiePort;
using UnityEngine;

namespace CFBots;

public static class CFZombieDisguiseRig
{
	private static readonly Dictionary<(CFPort.CFMotionLibrary, string), CFZombiePort.CFMotionLibrary> libraries = new Dictionary<(CFPort.CFMotionLibrary, string), CFZombiePort.CFMotionLibrary>();

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void Reset()
	{
		foreach (CFZombiePort.CFMotionLibrary value in libraries.Values)
		{
			if ((bool)value)
			{
				Object.Destroy(value);
			}
		}
		libraries.Clear();
	}

	public static void Prepare(GameObject root)
	{
		CFPort.CFCharacterPlayer human = root.GetComponent<CFPort.CFCharacterPlayer>();
		if (!human || (bool)root.GetComponent<CFZombiePort.CFCharacterPlayer>())
		{
			return;
		}
		human.enabled = false;
		human.playAutomatically = false;
		CFZombiePort.CFCharacterPlayer cFCharacterPlayer = root.AddComponent<CFZombiePort.CFCharacterPlayer>();
		cFCharacterPlayer.bones = human.bones;
		cFCharacterPlayer.flags = human.flags;
		cFCharacterPlayer.bindPositions = human.bindPositions;
		cFCharacterPlayer.bindRotations = human.bindRotations;
		string rig = string.Join("|", human.bones.Select((Transform b) => b.name));
		cFCharacterPlayer.libraries = human.libraries.Select(delegate(CFPort.CFMotionLibrary source)
		{
			(CFPort.CFMotionLibrary, string) key = (source, rig);
			if (!libraries.TryGetValue(key, out var value))
			{
				value = ScriptableObject.CreateInstance<CFZombiePort.CFMotionLibrary>();
				value.hideFlags = HideFlags.DontSave;
				value.source = source.source;
				value.clipNames = source.clipNames;
				value.clips = source.clips;
				value.boneNames = human.bones.Select((Transform b) => b.name).ToArray();
				libraries[key] = value;
			}
			return value;
		}).ToArray();
		Renderer[] componentsInChildren = root.GetComponentsInChildren<Renderer>(includeInactive: true);
		foreach (Renderer obj in componentsInChildren)
		{
			obj.enabled = true;
			obj.gameObject.SetActive(value: true);
		}
		root.SetActive(value: true);
	}
}
