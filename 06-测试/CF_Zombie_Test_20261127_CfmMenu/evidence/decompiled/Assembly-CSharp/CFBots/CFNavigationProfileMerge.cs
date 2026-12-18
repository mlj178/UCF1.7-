using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace CFBots;

public static class CFNavigationProfileMerge
{
	public static CFNavigationWorkshop.Profile Merge(CFNavigationWorkshop.Profile packaged, CFNavigationWorkshop.Profile saved)
	{
		if (packaged == null)
		{
			return saved;
		}
		if (saved == null)
		{
			saved = JsonUtility.FromJson<CFNavigationWorkshop.Profile>(JsonUtility.ToJson(packaged));
		}
		CFNavigationWorkshop.Profile profile = JsonUtility.FromJson<CFNavigationWorkshop.Profile>(JsonUtility.ToJson(saved));
		CFNavigationWorkshop.Profile profile2 = profile;
		if (profile2.jumps == null)
		{
			profile2.jumps = new List<CFNavigationWorkshop.Jump>();
		}
		profile2 = profile;
		if (profile2.walkRoutes == null)
		{
			profile2.walkRoutes = new List<CFNavigationWorkshop.WalkRoute>();
		}
		profile2 = profile;
		if (profile2.floorAnchors == null)
		{
			profile2.floorAnchors = new List<Vector3>();
		}
		HashSet<string> hashSet = new HashSet<string>(from j in profile.jumps
			where j != null
			select j.id);
		HashSet<string> hashSet2 = Removed(saved.packagedJumpIds, saved.removedPackagedJumpIds, hashSet);
		foreach (CFNavigationWorkshop.Jump item in packaged.jumps ?? new List<CFNavigationWorkshop.Jump>())
		{
			if (item != null && !hashSet2.Contains(item.id) && hashSet.Add(item.id))
			{
				profile.jumps.Add(item);
			}
		}
		HashSet<string> hashSet3 = new HashSet<string>(from r in profile.walkRoutes
			where r != null
			select r.id);
		HashSet<string> hashSet4 = Removed(saved.packagedWalkIds, saved.removedPackagedWalkIds, hashSet3);
		foreach (CFNavigationWorkshop.WalkRoute item2 in packaged.walkRoutes ?? new List<CFNavigationWorkshop.WalkRoute>())
		{
			if (item2 != null && !hashSet4.Contains(item2.id) && hashSet3.Add(item2.id))
			{
				profile.walkRoutes.Add(item2);
			}
		}
		foreach (Vector3 anchor in packaged.floorAnchors ?? new List<Vector3>())
		{
			if (!profile.floorAnchors.Any((Vector3 p) => (p - anchor).sqrMagnitude < 0.0001f))
			{
				profile.floorAnchors.Add(anchor);
			}
		}
		profile.packagedJumpIds = (from j in packaged.jumps ?? new List<CFNavigationWorkshop.Jump>()
			where j != null
			select j.id).Distinct().ToList();
		profile.packagedWalkIds = (from r in packaged.walkRoutes ?? new List<CFNavigationWorkshop.WalkRoute>()
			where r != null
			select r.id).Distinct().ToList();
		profile.removedPackagedJumpIds = hashSet2.ToList();
		profile.removedPackagedWalkIds = hashSet4.ToList();
		return profile;
	}

	private static HashSet<string> Removed(List<string> previous, List<string> removed, HashSet<string> present)
	{
		HashSet<string> hashSet = new HashSet<string>(removed ?? new List<string>());
		foreach (string item in previous ?? new List<string>())
		{
			if (!present.Contains(item))
			{
				hashSet.Add(item);
			}
		}
		hashSet.ExceptWith(present);
		return hashSet;
	}
}
