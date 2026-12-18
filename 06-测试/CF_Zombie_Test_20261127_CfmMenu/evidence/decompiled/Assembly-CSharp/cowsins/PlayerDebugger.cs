using UnityEngine;

namespace cowsins;

public class PlayerDebugger : MonoBehaviour
{
	private const float TopMargin = 130f;

	private const float BoxWidth = 320f;

	private const float LabelHeight = 20f;

	private const float LabelPadding = 5f;

	private PlayerDependencies playerDependencies;

	private PlayerMovement playerMovement;

	private IPlayerStatsProvider playerStatsProvider;

	private IPlayerControlProvider playerControlProvider;

	private IPlayerMovementStateProvider playerMovementProvider;

	private IWeaponReferenceProvider weaponController;

	private IWeaponBehaviourProvider weaponBehaviour;

	private IInteractManagerProvider interactManager;

	private PlayerStates playerStates;

	private WeaponStates weaponStates;

	private Rigidbody rb;

	private InputManager inputManager;

	private void Start()
	{
		playerDependencies = GetComponent<PlayerDependencies>();
		playerStates = GetComponent<PlayerStates>();
		weaponStates = GetComponent<WeaponStates>();
		rb = GetComponent<Rigidbody>();
		playerMovement = GetComponent<PlayerMovement>();
		playerStatsProvider = playerDependencies.PlayerStats;
		playerControlProvider = playerDependencies.PlayerControl;
		playerMovementProvider = playerDependencies.PlayerMovementState;
		weaponController = playerDependencies.WeaponReference;
		weaponBehaviour = playerDependencies.WeaponBehaviour;
		interactManager = playerDependencies.InteractManager;
		inputManager = playerDependencies.InputManager;
	}

	private float BeginBox(string title, ref float currentY)
	{
		float num = currentY;
		currentY += 25f;
		GUI.Box(new Rect(10f, num, 320f, 0f), title);
		return num;
	}

	private void DrawLabel(ref float currentY, string label)
	{
		GUI.Label(new Rect(20f, currentY, 300f, 20f), label);
		currentY += 25f;
	}

	private void EndBox(float boxStartY, float currentY, string title)
	{
		float height = currentY - boxStartY;
		GUI.Box(new Rect(10f, boxStartY, 320f, height), title);
	}
}
