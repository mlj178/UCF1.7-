using UnityEngine;

namespace cowsins;

public class UIManager : MonoBehaviour
{
	[SerializeField]
	private PauseMenu pauseMenu;

	private IHUDModule[] modules;

	private void OnEnable()
	{
		if (pauseMenu != null)
		{
			pauseMenu.OnPause += UnlockMouse;
			pauseMenu.OnUnPause += LockMouse;
		}
	}

	private void OnDisable()
	{
		if (pauseMenu != null)
		{
			pauseMenu.OnPause -= UnlockMouse;
			pauseMenu.OnUnPause -= LockMouse;
		}
	}

	public void Initialize(PlayerDependencies dependencies)
	{
		modules = GetComponentsInChildren<IHUDModule>(includeInactive: true);
		IHUDModule[] array = modules;
		for (int i = 0; i < array.Length; i++)
		{
			array[i].Initialize(dependencies);
		}
	}

	public void UnlockMouse()
	{
		SetMouseLockState(isLocked: false);
	}

	public void LockMouse()
	{
		if (!PauseMenu.isPaused)
		{
			SetMouseLockState(isLocked: true);
		}
	}

	public void SetMouseLockState(bool isLocked)
	{
		Cursor.lockState = (isLocked ? CursorLockMode.Locked : CursorLockMode.None);
		Cursor.visible = !isLocked;
	}

	private void Update()
	{
		if (Time.timeSinceLevelLoad < 0.1f && !PauseMenu.isPaused)
		{
			LockMouse();
		}
	}
}
