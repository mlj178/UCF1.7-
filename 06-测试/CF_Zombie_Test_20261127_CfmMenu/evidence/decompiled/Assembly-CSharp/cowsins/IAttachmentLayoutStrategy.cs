using UnityEngine;

namespace cowsins;

public interface IAttachmentLayoutStrategy
{
	bool RequiresTarget { get; }

	Vector3 CalculatePosition(Transform target, RectTransform rectTransform, int groupIndex);
}
