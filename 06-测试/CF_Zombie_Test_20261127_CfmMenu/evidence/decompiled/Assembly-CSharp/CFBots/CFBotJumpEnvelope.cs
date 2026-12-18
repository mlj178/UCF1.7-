using System.Linq;
using Unity.AI.Navigation;
using UnityEngine;

namespace CFBots;

public static class CFBotJumpEnvelope
{
	public const float ControllerExtraGravity = 30.19f;

	public const float AuthoringApexLimit = 2.8f;

	public static float NormalApex(CFBotMatch match)
	{
		Rigidbody rigidbody = (match?.PlayerMember?.player ? match.PlayerMember.player.GetComponent<Rigidbody>() : null);
		float b = (rigidbody ? rigidbody.mass : 1.5f);
		float num = 22f / Mathf.Max(0.1f, b);
		return Mathf.Min(2.8f, num * num / (2f * (Mathf.Abs(Physics.gravity.y) + 30.19f)) + 0.12f);
	}

	public static bool Validate(Vector3[] path, float maximum, out string reason)
	{
		reason = "";
		if (path == null || path.Length < 2 || path.Any((Vector3 p) => !float.IsFinite(p.x) || !float.IsFinite(p.y) || !float.IsFinite(p.z)))
		{
			reason = "Invalid jump trajectory";
			return false;
		}
		float num = path.Max((Vector3 p) => p.y) - path[0].y;
		if (num > maximum + 0.05f)
		{
			reason = $"Jump apex {num:0.00}m exceeds controller limit {maximum:0.00}m";
			return false;
		}
		return true;
	}

	public static int SanitizeSceneLinks(CFBotMatch match)
	{
		float num = NormalApex(match);
		int num2 = 0;
		NavMeshLink[] array = Object.FindObjectsByType<NavMeshLink>(FindObjectsSortMode.None);
		foreach (NavMeshLink navMeshLink in array)
		{
			if (!navMeshLink.enabled || navMeshLink.name.StartsWith("Recorded "))
			{
				continue;
			}
			Vector3 position = (navMeshLink.startTransform ? navMeshLink.startTransform.position : navMeshLink.transform.TransformPoint(navMeshLink.startPoint));
			Vector3 position2 = (navMeshLink.endTransform ? navMeshLink.endTransform.position : navMeshLink.transform.TransformPoint(navMeshLink.endPoint));
			float num3 = position2.y - position.y;
			if (Mathf.Abs(num3) <= num)
			{
				continue;
			}
			if (navMeshLink.bidirectional)
			{
				navMeshLink.bidirectional = false;
				if (num3 > 0f)
				{
					navMeshLink.startTransform = null;
					navMeshLink.endTransform = null;
					navMeshLink.startPoint = navMeshLink.transform.InverseTransformPoint(position2);
					navMeshLink.endPoint = navMeshLink.transform.InverseTransformPoint(position);
				}
				navMeshLink.UpdateLink();
			}
			else
			{
				if (!(num3 > num))
				{
					continue;
				}
				navMeshLink.enabled = false;
			}
			num2++;
			Debug.Log($"[CF Jump Audit] Restricted {navMeshLink.name}: rise={num3:0.00}m limit={num:0.00}m");
		}
		return num2;
	}
}
