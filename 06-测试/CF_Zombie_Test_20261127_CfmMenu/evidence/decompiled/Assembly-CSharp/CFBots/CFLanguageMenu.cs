using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using cowsins;

namespace CFBots;

[DefaultExecutionOrder(31900)]
public sealed class CFLanguageMenu : MonoBehaviour
{
	private GameObject root;

	private GameObject popup;

	private Text label;

	private Text status;

	private Button english;

	private Button chinese;

	private bool selecting;

	private void Start()
	{
		Canvas canvas = CFGameUI.Canvas("CF global language menu", 6000, new Vector2(1280f, 720f));
		canvas.transform.SetParent(base.transform, worldPositionStays: false);
		Button button = Button("Language", canvas.transform, "NGÔN NGỮ", new Vector2(430f, -329f), new Vector2(300f, 36f), delegate
		{
			SetOpen(value: true);
		});
		root = button.gameObject;
		label = button.GetComponentInChildren<Text>();
		Image image = CFGameUI.Image("Language popup shade", canvas.transform, Vector2.zero, new Vector2(3000f, 1800f), new Color(0f, 0f, 0f, 0.85f), CFMenuSourceSkin.Sprite("BlackBG"));
		image.raycastTarget = true;
		popup = image.gameObject;
		Image image2 = CFGameUI.Image("CF language panel", image.transform, Vector2.zero, new Vector2(540f, 302f), Color.white, CFMenuSourceSkin.Sprite("POPUPBG", slice: true));
		image2.type = Image.Type.Sliced;
		CFGameUI.Text("Language title", image2.transform, "Select language", new Vector2(0f, 106f), new Vector2(480f, 36f), 26);
		english = Button("Select English", image2.transform, "English", new Vector2(-123f, 31f), new Vector2(228f, 54f), delegate
		{
			Choose("en");
		});
		chinese = Button("Select Chinese", image2.transform, "中文", new Vector2(123f, 31f), new Vector2(228f, 54f), delegate
		{
			Choose("zh-Hans");
		});
		status = CFGameUI.Text("Language scope", image2.transform, "Apply to the entire game immediately", new Vector2(0f, -31f), new Vector2(490f, 38f), 15);
		Button("Close language", image2.transform, "Close", new Vector2(0f, -100f), new Vector2(240f, 40f), delegate
		{
			SetOpen(value: false);
		});
		popup.SetActive(value: false);
		CFL10n.Changed += Refresh;
		Refresh();
	}

	private Button Button(string name, Transform parent, string text, Vector2 pos, Vector2 size, UnityAction action)
	{
		Button button = CFGameUI.Button(name, parent, text, pos, size, action);
		Image component = button.GetComponent<Image>();
		component.sprite = CFMenuSourceSkin.Sprite("BTN_normal_up", slice: true);
		component.type = Image.Type.Sliced;
		component.color = Color.white;
		button.transition = Selectable.Transition.SpriteSwap;
		button.spriteState = new SpriteState
		{
			highlightedSprite = CFMenuSourceSkin.Sprite("BTN_normal_focus", slice: true),
			pressedSprite = CFMenuSourceSkin.Sprite("BTN_normal_down", slice: true)
		};
		return button;
	}

	private void OnDestroy()
	{
		CFL10n.Changed -= Refresh;
	}

	private void Update()
	{
		bool flag = SceneManager.GetActiveScene().path == "Assets/CFGame/Scenes/CF_MainMenu.unity";
		bool flag2 = (flag && !UnityEngine.Object.FindFirstObjectByType<CFCfmMenu>()) || PauseMenu.isPaused;
		if ((bool)root)
		{
			root.SetActive(flag2);
		}
		if ((bool)popup && popup.activeSelf && !flag2)
		{
			SetOpen(value: false);
		}
		if ((bool)root)
		{
			root.GetComponent<RectTransform>().anchoredPosition = new Vector2(430f, flag ? (-329) : (-246));
		}
	}

	public void SetOpen(bool value)
	{
		if (!selecting || value)
		{
			popup.SetActive(value);
			if (value)
			{
				popup.transform.SetAsLastSibling();
				CFL10n.BindAll();
			}
		}
	}

	private async void Choose(string code)
	{
		if (selecting)
		{
			return;
		}
		selecting = true;
		Button button = english;
		bool interactable = (chinese.interactable = false);
		button.interactable = interactable;
		status.text = "Loading language…";
		try
		{
			await CFL10n.Select(code);
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
		}
		finally
		{
			selecting = false;
			Button button2 = english;
			interactable = (chinese.interactable = true);
			button2.interactable = interactable;
			status.text = "Apply to the entire game immediately";
			SetOpen(value: false);
		}
	}

	private void Refresh()
	{
		if ((bool)label)
		{
			label.text = "NGÔN NGỮ";
		}
	}
}
