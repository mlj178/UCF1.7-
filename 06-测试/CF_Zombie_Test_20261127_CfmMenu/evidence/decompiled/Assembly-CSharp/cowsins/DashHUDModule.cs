using System.Collections.Generic;
using UnityEngine;

namespace cowsins;

public class DashHUDModule : MonoBehaviour, IHUDModule
{
	[SerializeField]
	[Tooltip("Contains dashUIElements in game.")]
	private Transform dashUIContainer;

	[SerializeField]
	[Tooltip("Displays a dash slot in-game. This keeps stored at dashUIContainer during runtime.")]
	private Transform dashUIElement;

	private List<GameObject> dashElements;

	private IPlayerMovementEventsProvider playerEvents;

	public void Initialize(PlayerDependencies dependencies)
	{
		playerEvents = dependencies.PlayerMovementEvents;
		playerEvents.Events.OnInitializeDash.AddListener(DrawDashUI);
		playerEvents.Events.OnDashUsed.AddListener(DashUsed);
		playerEvents.Events.OnDashGained.AddListener(GainDash);
	}

	private void OnDestroy()
	{
		if (playerEvents != null)
		{
			playerEvents.Events.OnInitializeDash.RemoveListener(DrawDashUI);
			playerEvents.Events.OnDashUsed.RemoveListener(DashUsed);
			playerEvents.Events.OnDashGained.RemoveListener(GainDash);
		}
	}

	private void DrawDashUI(int amountOfDashes)
	{
		if (!(dashUIContainer == null) && !(dashUIElement == null))
		{
			dashElements = new List<GameObject>(amountOfDashes);
			for (int i = 0; i < amountOfDashes; i++)
			{
				GameObject item = Object.Instantiate(dashUIElement.gameObject, dashUIContainer);
				dashElements.Add(item);
			}
		}
	}

	private void GainDash(int dashIndex)
	{
		if (dashElements != null && dashElements.Count > 0)
		{
			dashIndex--;
			if (dashIndex >= 0 && dashIndex < dashElements.Count)
			{
				dashElements[dashIndex].SetActive(value: true);
			}
		}
	}

	private void DashUsed(int dashIndex)
	{
		if (dashElements != null && dashElements.Count > 0 && dashIndex >= 0 && dashIndex < dashElements.Count)
		{
			dashElements[dashIndex].SetActive(value: false);
		}
	}
}
