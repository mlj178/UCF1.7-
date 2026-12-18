using System.Collections.Generic;

namespace CFBots;

public sealed class CFNanoHeadshotChain
{
	private sealed class Entry
	{
		public int target;

		public int deaths;

		public int count;

		public int frame;

		public float at;
	}

	public const float ContinuitySeconds = 1f;

	private readonly Dictionary<int, Entry> entries = new Dictionary<int, Entry>();

	public bool Register(int attacker, int target, int deaths, bool gunHead, float now, int frame)
	{
		if (!gunHead)
		{
			entries.Remove(attacker);
			return false;
		}
		if (!entries.TryGetValue(attacker, out var value) || value.target != target || value.deaths != deaths || now - value.at > 1f)
		{
			value = new Entry
			{
				target = target,
				deaths = deaths,
				count = 1,
				frame = frame,
				at = now
			};
			entries[attacker] = value;
			return false;
		}
		if (frame != value.frame)
		{
			value.count++;
			value.frame = frame;
		}
		value.at = now;
		return value.count >= 2;
	}

	public void Clear()
	{
		entries.Clear();
	}
}
