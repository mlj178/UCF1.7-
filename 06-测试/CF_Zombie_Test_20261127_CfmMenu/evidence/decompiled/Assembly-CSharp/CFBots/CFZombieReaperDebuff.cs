using UnityEngine;

namespace CFBots;

public sealed class CFZombieReaperDebuff : MonoBehaviour
{
	public float until;

	public float Multiplier
	{
		get
		{
			if (!(Time.time < until))
			{
				return 1f;
			}
			return 0.8f;
		}
	}

	private void Update()
	{
		if (Time.time >= until)
		{
			Object.Destroy(this);
		}
	}
}
