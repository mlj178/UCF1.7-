using UnityEngine;

namespace cowsins;

public abstract class PlayerDeathBehaviour : MonoBehaviour
{
	[Tooltip("Direct reference to the PlayerDependencies component on the root of the player prefab.")]
	[SerializeField]
	protected PlayerDependencies playerDependencies;

	protected IPlayerStatsProvider playerStats;

	protected virtual void Awake()
	{
		if (playerDependencies == null)
		{
			Debug.LogError("[PlayerDeathBehaviour] PlayerDependencies reference is missing on " + base.gameObject.name + ". Please assign it in the inspector.");
		}
	}

	protected virtual void Start()
	{
		if (!(playerDependencies == null))
		{
			playerStats = playerDependencies.PlayerStats;
			if (playerStats != null)
			{
				playerStats.AddOnDieListener(HandleDeath);
			}
			if (playerDependencies.PlayerMovementEvents != null)
			{
				playerDependencies.PlayerMovementEvents.Events.OnRespawn.AddListener(HandleRespawnAdapter);
			}
		}
	}

	protected virtual void OnDestroy()
	{
		if (playerStats != null)
		{
			playerStats.RemoveOnDieListener(HandleDeath);
		}
		if (playerDependencies != null && playerDependencies.PlayerMovementEvents != null)
		{
			playerDependencies.PlayerMovementEvents.Events.OnRespawn.RemoveListener(HandleRespawnAdapter);
		}
	}

	private void HandleDeath()
	{
		SetWeaponHolderVisible(visible: false);
		OnDeath();
	}

	private void HandleRespawnAdapter(Vector3 position, Quaternion rotation, bool resetVelocity, bool resetVerticalLook)
	{
		HandleRespawn();
	}

	private void HandleRespawn()
	{
		SetWeaponHolderVisible(visible: true);
		OnRespawn();
	}

	private void SetWeaponHolderVisible(bool visible)
	{
		Transform transform = playerDependencies.WeaponReference?.WeaponHolder;
		if (!(transform == null))
		{
			Renderer[] componentsInChildren = transform.GetComponentsInChildren<Renderer>(includeInactive: true);
			for (int i = 0; i < componentsInChildren.Length; i++)
			{
				componentsInChildren[i].enabled = visible;
			}
		}
	}

	protected abstract void OnDeath();

	protected abstract void OnRespawn();
}
