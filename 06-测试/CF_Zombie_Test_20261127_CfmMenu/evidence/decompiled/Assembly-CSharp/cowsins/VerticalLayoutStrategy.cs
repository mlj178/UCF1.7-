using UnityEngine;

namespace cowsins;

public class VerticalLayoutStrategy : IAttachmentLayoutStrategy
{
	private readonly float spacing;

	private readonly Vector2 startPosition;

	private readonly bool spacingDown;

	public bool RequiresTarget => false;

	public VerticalLayoutStrategy(float spacing = 150f, Vector2? startPosition = null, bool spacingDown = true)
	{
		this.spacing = spacing;
		this.startPosition = startPosition ?? Vector2.zero;
		this.spacingDown = spacingDown;
	}

	public Vector3 CalculatePosition(Transform target, RectTransform rectTransform, int groupIndex)
	{
		float y = (spacingDown ? (startPosition.y - (float)groupIndex * spacing) : (startPosition.y + (float)groupIndex * spacing));
		return new Vector2(startPosition.x, y);
	}
}
