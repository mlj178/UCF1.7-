using System;

namespace CFBots;

public static class CFShotContext
{
	public readonly struct Scope : IDisposable
	{
		private readonly bool previous;

		public Scope(bool value)
		{
			previous = penetrated;
			penetrated = value;
		}

		public void Dispose()
		{
			penetrated = previous;
		}
	}

	[ThreadStatic]
	private static bool penetrated;

	public static bool ThroughWall => penetrated;
}
