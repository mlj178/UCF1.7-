using System.Collections;
using UnityEngine;

namespace cowsins;

public class Lootbox : Interactable
{
	[Title("LOOTBOX", true, 8f)]
	[SerializeField]
	[Min(0f)]
	private int price;

	[SerializeField]
	private GameObject[] loot;

	[SerializeField]
	private float delayToReceiveLoot;

	[SerializeField]
	private float minSpawnAngle;

	[SerializeField]
	private float maxSpawnAngle;

	[SerializeField]
	private float spawnDistance;

	[SerializeField]
	private bool directionDependsOnPlayerPosition;

	private Animation anim;

	private AudioSource audioSource;

	private string baseInteractText;

	public int Price => price;

	public float SpawnDistance => spawnDistance;

	public float MinSpawnAngle => minSpawnAngle;

	public float MaxSpawnAngle => maxSpawnAngle;

	public bool DirectionDependsOnPlayer => directionDependsOnPlayerPosition;

	public float DelayToReceiveLoot => delayToReceiveLoot;

	public GameObject SelectRandomLoot()
	{
		if (loot == null || loot.Length == 0)
		{
			return null;
		}
		return loot[Random.Range(0, loot.Length)];
	}

	public void PlayOpenFeedback()
	{
		if (anim != null)
		{
			anim.Play();
		}
		if (audioSource != null)
		{
			audioSource.Play();
		}
		base.enabled = false;
		base.gameObject.layer = LayerMask.NameToLayer("Default");
	}

	public void ResetBox()
	{
		base.enabled = true;
		base.gameObject.layer = LayerMask.NameToLayer("Interactable");
		alreadyInteracted = false;
	}

	private void Start()
	{
		anim = GetComponent<Animation>();
		audioSource = GetComponent<AudioSource>();
		baseInteractText = interactText;
		if (price != 0)
		{
			interactText += $" [{price}]";
		}
	}

	public override void Highlight(Transform player)
	{
		if (price != 0)
		{
			PlayerDependencies componentInParent = player.GetComponentInParent<PlayerDependencies>();
			if (componentInParent != null && componentInParent.ProgressionManager.coinService.CheckIfEnoughCoins(price))
			{
				interactText = baseInteractText + "<color=#" + ColorUtility.ToHtmlStringRGB(Color.green) + ">" + $" [{price}]" + "</color>";
			}
			else
			{
				interactText = "<color=#" + ColorUtility.ToHtmlStringRGB(Color.red) + ">" + $" [{price}]" + "</color>";
			}
		}
	}

	public override void Interact(Transform player)
	{
		PlayerDependencies componentInParent = player.GetComponentInParent<PlayerDependencies>();
		if ((price != 0 && componentInParent != null && componentInParent.ProgressionManager.UseCoins && componentInParent.ProgressionManager.coinService.CheckIfEnoughCoins(price)) || price == 0)
		{
			base.Interact(player);
			StartCoroutine(GetLoot(player));
		}
	}

	private IEnumerator GetLoot(Transform player)
	{
		if (price != 0)
		{
			PlayerDependencies componentInParent = player.GetComponentInParent<PlayerDependencies>();
			componentInParent.ProgressionManager.coinService.RemoveCoins(price, updateCoinsPanel: false);
			componentInParent.ProgressionManager.Events.OnCoinsChange?.Invoke(componentInParent.ProgressionManager.coinService.coins, arg2: false);
		}
		yield return new WaitForSeconds(delayToReceiveLoot);
		GameObject gameObject = loot[Random.Range(0, loot.Length)];
		SpawnSelectedLoot(gameObject, player);
		anim.Play();
		audioSource.Play();
		Object.Destroy(GetComponent<Lootbox>());
		base.gameObject.layer = LayerMask.NameToLayer("Default");
		StopAllCoroutines();
	}

	private void SpawnSelectedLoot(GameObject loot, Transform player)
	{
		float y = Random.Range(minSpawnAngle, maxSpawnAngle);
		Quaternion quaternion = Quaternion.Euler(0f, y, 0f);
		player = GameObject.FindGameObjectWithTag("Player").transform;
		Vector3 vector = (directionDependsOnPlayerPosition ? ((player.position - base.transform.position).normalized * spawnDistance) : (quaternion * -base.transform.right));
		Vector3 position = base.transform.position + vector * spawnDistance;
		if (Object.Instantiate(loot, position, quaternion).TryGetComponent<Identifiable>(out var component))
		{
			component.GenerateUniqueID();
		}
	}

	private void OnDrawGizmosSelected()
	{
		if (!directionDependsOnPlayerPosition)
		{
			Gizmos.color = Color.blue;
			Vector3 vector = -base.transform.right * spawnDistance;
			Vector3 vector2 = Quaternion.Euler(0f, minSpawnAngle, 0f) * vector;
			Vector3 vector3 = Quaternion.Euler(0f, maxSpawnAngle, 0f) * vector;
			Gizmos.DrawLine(base.transform.position, base.transform.position + vector2);
			Gizmos.DrawLine(base.transform.position, base.transform.position + vector3);
		}
	}
}
