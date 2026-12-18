using System;

namespace cowsins;

public class ProgressionEvents
{
	public Action<int, bool> OnCoinsChange;

	public Action<bool> OnExperienceCollected;
}
