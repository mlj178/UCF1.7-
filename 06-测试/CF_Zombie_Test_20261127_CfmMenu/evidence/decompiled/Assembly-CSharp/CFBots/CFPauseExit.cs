using UnityEngine;
using UnityEngine.SceneManagement;
using cowsins;

namespace CFBots;

public class CFPauseExit : MonoBehaviour
{
	private GameObject button;

	private void Start()
	{
		Canvas canvas = CFGameUI.Canvas("CF Return To Menu", 250, new Vector2(1280f, 720f));
		canvas.transform.SetParent(base.transform, worldPositionStays: false);
		button = CFGameUI.Button("Return To CF Menu", canvas.transform, "VỀ MENU CHỌN TRẬN", new Vector2(430f, -300f), new Vector2(330f, 44f), Exit).gameObject;
		button.SetActive(value: false);
	}

	private void Update()
	{
		if ((bool)button)
		{
			button.SetActive(PauseMenu.isPaused);
		}
	}

	public static void Exit()
	{
		if (PauseMenu.isPaused && (bool)PauseMenu.Instance)
		{
			PauseMenu.Instance.UnPause();
		}
		Time.timeScale = 1f;
		Cursor.lockState = CursorLockMode.None;
		Cursor.visible = true;
		CFGameSession.Pending = false;
		SceneManager.LoadScene("Assets/CFGame/Scenes/CF_MainMenu.unity");
	}
}
