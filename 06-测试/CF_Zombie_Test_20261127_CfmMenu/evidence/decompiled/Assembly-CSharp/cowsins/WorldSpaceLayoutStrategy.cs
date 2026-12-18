using UnityEngine;

namespace cowsins;

public class WorldSpaceLayoutStrategy : IAttachmentLayoutStrategy
{
	private readonly Camera mainCamera;

	public bool RequiresTarget => true;

	public WorldSpaceLayoutStrategy(Camera mainCamera)
	{
		this.mainCamera = mainCamera;
	}

	public Vector3 CalculatePosition(Transform target, RectTransform rectTransform, int groupIndex)
	{
		if (target == null || mainCamera == null)
		{
			return rectTransform.position;
		}
		Vector3 position = target.position;
		return mainCamera.WorldToScreenPoint(position);
	}
}
