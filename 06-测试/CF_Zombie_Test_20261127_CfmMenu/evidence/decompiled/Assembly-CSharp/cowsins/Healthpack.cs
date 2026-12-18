using UnityEngine;

namespace cowsins;

public class Healthpack : PowerUp
{
	[Tooltip("Amount of health to be restored")]
	[Range(0.1f, 1000f)]
	[SerializeField]
	private float healAmount;

	public override void Interact(PlayerDependencies player)
	{
		IPlayerStatsProvider component = player.GetComponent<IPlayerStatsProvider>();
		if (!component.IsFullyHealed())
		{
			used = true;
			timer = reappearTime;
			component.Heal(healAmount);
		}
	}
}
