using UnityEngine;

namespace cowsins;

public class ProgressionManager : MonoBehaviour
{
	[Tooltip("Flag to indicate if the game uses coins.")]
	[SerializeField]
	private bool useCoins;

	[Tooltip("Initial amount of coins the player starts with.")]
	[SerializeField]
	private int initialCoins;

	[Tooltip("Flag to indicate if the game uses experience.")]
	[SerializeField]
	private bool useExperience;

	[SerializeField]
	private int[] experienceRequirements;

	public bool UseCoins => useCoins;

	public int InitialCoins => initialCoins;

	public bool UseExperience => useExperience;

	public int[] ExperienceRequirements => experienceRequirements;

	public CoinService coinService { get; private set; }

	public ExperienceService experienceService { get; private set; }

	public ProgressionEvents Events { get; private set; } = new ProgressionEvents();

	private void Awake()
	{
		coinService = new CoinService(this);
		experienceService = new ExperienceService(this);
	}

	private void Start()
	{
		Events.OnCoinsChange?.Invoke(coinService.coins, arg2: false);
	}
}
