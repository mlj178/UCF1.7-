using UnityEngine;

namespace cowsins;

public class TitleAttribute : PropertyAttribute
{
	public string title;

	public bool divider;

	public float upMargin;

	public TitleAttribute(string title, bool divider = true, float upMargin = 0f)
	{
		this.title = title;
		this.divider = divider;
		this.upMargin = upMargin;
	}
}
