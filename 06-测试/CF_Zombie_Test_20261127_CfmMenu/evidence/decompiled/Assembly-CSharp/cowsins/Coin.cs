using UnityEngine;

namespace cowsins;

public class Coin : Trigger
{
	[SerializeField]
	private int minCoins;

	[SerializeField]
	private int maxCoins;

	[SerializeField]
	private AudioClip collectCoinSFX;

	public override void TriggerEnter(Collider other)
	{
		int amount = Random.Range(minCoins, maxCoins);
		other.GetComponentInParent<PlayerDependencies>().ProgressionManager.coinService.AddCoins(amount, updateCoinsPanel: true);
		SoundManager.Instance.PlaySound(collectCoinSFX, 0f, 1f, randomPitch: false);
		SpawnService.Despawn(base.gameObject);
	}
}
