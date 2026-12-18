using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace cowsins;

public class PauseMenu : MonoBehaviour
{
	[SerializeField]
	private PlayerDependencies playerDependencies;

	[SerializeField]
	private GameObject playerUI;

	[SerializeField]
	private Selectable firstSelectedItem;

	[SerializeField]
	private bool disablePlayerUIWhilePaused;

	[SerializeField]
	private CanvasGroup menu;

	[SerializeField]
	private float fadeSpeed;

	[SerializeField]
	private UnityEvent onPauseEvents;

	[SerializeField]
	private UnityEvent onUnpauseEvents;

	private Coroutine fadeCoroutine;

	private IPlayerControlProvider playerControlProvider;

	private IPlayerStatsProvider playerStatsProvider;

	private InputManager inputManager;

	public static PauseMenu Instance { get; private set; }

	public static bool isPaused { get; private set; }

	public event Action OnPause;

	public event Action OnUnPause;

	private void Start()
	{
		playerControlProvider = playerDependencies.PlayerControl;
		playerStatsProvider = playerDependencies.PlayerStats;
		inputManager = playerDependencies.InputManager;
		if (Instance != null && Instance != this)
		{
			UnityEngine.Object.Destroy(base.gameObject);
			return;
		}
		Instance = this;
		isPaused = false;
		menu.gameObject.SetActive(value: false);
		menu.alpha = 0f;
		if (EventSystem.current == null)
		{
			CowsinsUtilities.LogError("No <b><color=cyan>EventSystem</color></b> object found in the scene. Please create a new Empty GameObject and assign the EventSystem component to it to fix this error.");
		}
	}

	private void OnEnable()
	{
		if (inputManager == null && playerDependencies != null)
		{
			inputManager = playerDependencies.InputManager;
		}
		if (inputManager != null)
		{
			inputManager.OnTogglePause += TogglePause;
		}
	}

	private void OnDisable()
	{
		if (inputManager != null)
		{
			inputManager.OnTogglePause -= TogglePause;
		}
	}

	private IEnumerator HandlePause()
	{
		if (disablePlayerUIWhilePaused && !playerStatsProvider.IsDead)
		{
			playerUI.SetActive(value: false);
		}
		menu.gameObject.SetActive(value: true);
		while (menu.alpha < 1f)
		{
			menu.alpha += Time.deltaTime * fadeSpeed;
			yield return null;
		}
		menu.alpha = 1f;
	}

	private IEnumerator HandleUnpause()
	{
		playerUI.SetActive(value: true);
		while (menu.alpha > 0f)
		{
			menu.alpha -= Time.deltaTime * fadeSpeed;
			yield return null;
		}
		menu.alpha = 0f;
		menu.gameObject.SetActive(value: false);
	}

	public void TogglePause()
	{
		isPaused = !isPaused;
		if (fadeCoroutine != null)
		{
			StopCoroutine(fadeCoroutine);
		}
		if (isPaused)
		{
			playerControlProvider.LoseControl();
			fadeCoroutine = StartCoroutine(HandlePause());
			this.OnPause?.Invoke();
			onPauseEvents?.Invoke();
			if (Gamepad.current != null)
			{
				EventSystem.current?.SetSelectedGameObject(firstSelectedItem.gameObject);
			}
		}
		else
		{
			UnPause();
		}
	}

	public void UnPause()
	{
		isPaused = false;
		playerControlProvider.CheckIfCanGrantControl();
		if (fadeCoroutine != null)
		{
			StopCoroutine(fadeCoroutine);
		}
		fadeCoroutine = StartCoroutine(HandleUnpause());
		this.OnUnPause?.Invoke();
		onUnpauseEvents?.Invoke();
	}

	public void QuitGame()
	{
		Application.Quit();
	}
}
