using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CFBots;

public static class CFCampStorage
{
	public static event Action<string> EditorSaved;

	public static string Key(string scene)
	{
		return Path.GetFileNameWithoutExtension(scene);
	}

	public static string PathFor(string scene)
	{
		if (!Application.isEditor)
		{
			return Path.Combine(Application.persistentDataPath, "CampProfiles", Key(scene) + ".json");
		}
		return Path.Combine(Application.dataPath, "CFGame/Resources/CampProfiles", Key(scene) + ".json");
	}

	public static Transform Anchor(Scene scene)
	{
		return scene.GetRootGameObjects().SelectMany((GameObject g) => g.GetComponentsInChildren<NavMeshSurface>(includeInactive: true)).FirstOrDefault()?.transform;
	}

	public static CFCampPoint[] Points(Scene scene)
	{
		return (from p in scene.GetRootGameObjects().SelectMany((GameObject g) => g.GetComponentsInChildren<CFCampPoint>(includeInactive: true))
			where (bool)p && !p.deleted
			select p).ToArray();
	}

	public static CFCampProfile Load(string scene)
	{
		string path = PathFor(scene);
		string text = (File.Exists(path) ? File.ReadAllText(path) : null);
		if (text == null)
		{
			TextAsset textAsset = Resources.Load<TextAsset>("CampProfiles/" + Key(scene));
			if ((bool)textAsset)
			{
				text = textAsset.text;
			}
		}
		CFCampProfile cFCampProfile = ((text == null) ? new CFCampProfile
		{
			scene = scene
		} : JsonUtility.FromJson<CFCampProfile>(text));
		if (cFCampProfile == null || cFCampProfile.version != 1 || cFCampProfile.scene != scene)
		{
			throw new InvalidDataException("Camp profile không khớp map hoặc phiên bản.");
		}
		CFCampProfile cFCampProfile2 = cFCampProfile;
		if (cFCampProfile2.points == null)
		{
			cFCampProfile2.points = new List<CFCampRecord>();
		}
		return cFCampProfile;
	}

	public static CFCampRecord Capture(CFCampPoint p, Transform anchor)
	{
		return new CFCampRecord
		{
			id = p.id,
			label = p.label,
			position = (anchor ? anchor.InverseTransformPoint(p.transform.position) : p.transform.position),
			forward = (anchor ? anchor.InverseTransformDirection(p.Forward) : p.Forward),
			radius = p.radius,
			maxBots = p.maxBots,
			available = p.available
		};
	}

	public static void Apply(CFCampPoint p, CFCampRecord record, Transform anchor)
	{
		p.id = record.id;
		p.label = record.label;
		p.radius = Mathf.Max(0.25f, record.radius);
		p.maxBots = Mathf.Clamp(record.maxBots, 1, 64);
		p.available = record.available && !record.deleted;
		p.deleted = record.deleted;
		Vector3 forward = Vector3.ProjectOnPlane(anchor ? anchor.TransformDirection(record.forward) : record.forward, Vector3.up);
		p.transform.SetPositionAndRotation(anchor ? anchor.TransformPoint(record.position) : record.position, (forward.sqrMagnitude > 0.001f) ? Quaternion.LookRotation(forward) : Quaternion.identity);
		CFCampPoint.Revision++;
	}

	public static void Write(CFCampProfile profile)
	{
		string text = PathFor(profile.scene);
		Directory.CreateDirectory(Path.GetDirectoryName(text));
		File.WriteAllText(text + ".tmp", JsonUtility.ToJson(profile, prettyPrint: true));
		File.Copy(text + ".tmp", text, overwrite: true);
		File.Delete(text + ".tmp");
		if (Application.isEditor)
		{
			CFCampStorage.EditorSaved?.Invoke(profile.scene);
		}
	}
}
