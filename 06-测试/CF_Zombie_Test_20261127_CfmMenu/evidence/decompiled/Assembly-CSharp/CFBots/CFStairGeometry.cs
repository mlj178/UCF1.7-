using System;
using UnityEngine;

namespace CFBots;

public static class CFStairGeometry
{
	public const float StepHeight = 0.62f;

	public static bool NearbyFloor(Vector3 point, out Vector3 floor)
	{
		floor = point;
		if (!Physics.Raycast(point + Vector3.up * 0.74f, Vector3.down, out var hitInfo, 1.48f, CFNanoBrain.WorldMask, QueryTriggerInteraction.Ignore) || hitInfo.normal.y < 0.7f || Mathf.Abs(hitInfo.point.y - point.y) > 0.66f)
		{
			return false;
		}
		floor = hitInfo.point;
		return true;
	}

	public static bool Supported(Vector3 a, Vector3 b)
	{
		int num = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(a, b) / 0.06f));
		for (int i = 0; i <= num; i++)
		{
			Vector3 vector = Vector3.Lerp(a, b, (float)i / (float)num);
			if (!Physics.Raycast(vector + Vector3.up * 0.1f, Vector3.down, out var hitInfo, 0.84000003f, CFNanoBrain.WorldMask, QueryTriggerInteraction.Ignore) || hitInfo.normal.y < 0.7f || hitInfo.point.y > vector.y + 0.08f || vector.y - hitInfo.point.y > 0.7f)
			{
				return false;
			}
		}
		return true;
	}

	public static bool StandingOrStepClear(Vector3 foot, float radius, float height)
	{
		if (CapsuleClear(foot, radius, height))
		{
			return true;
		}
		float y = foot.y;
		for (int i = 0; i < 8; i++)
		{
			float f = (float)i * MathF.PI / 4f;
			if (NearbyFloor(foot + new Vector3(Mathf.Cos(f), 0f, Mathf.Sin(f)) * radius * 0.8f, out var floor) && floor.y - foot.y <= 0.62f && floor.y > y)
			{
				y = floor.y;
			}
		}
		if (y - foot.y > 0.02f)
		{
			return CapsuleClear(new Vector3(foot.x, y + 0.025f, foot.z), radius, height);
		}
		return false;
	}

	public static bool CapsuleClear(Vector3 foot, float radius, float height)
	{
		radius = Mathf.Max(0.1f, radius - 0.015f);
		return !Physics.CheckCapsule(foot + Vector3.up * (radius + 0.02f), foot + Vector3.up * Mathf.Max(radius + 0.02f, height - radius), radius, CFNanoBrain.WorldMask, QueryTriggerInteraction.Ignore);
	}
}
