using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CFBots;

public class CFGraphicsMenu : MonoBehaviour
{
	private GameObject panel;

	private Text resolution;

	private Text quality;

	private Text mode;

	private Text note;

	private Text applyLabel;

	private Button apply;

	private readonly List<Button> controls = new List<Button>();

	private Vector2Int[] sizes;

	private CFDisplaySettings.Config selected;

	private CFDisplaySettings.Config previous;

	private float deadline;

	public bool PendingConfirmation { get; private set; }

	public void Build(Transform canvas)
	{
		CFGameUI.Button("Graphics Settings", canvas, "ĐỒ HỌA  ›", new Vector2(-335f, -168f), new Vector2(500f, 44f), Open);
		Image image = CFGameUI.Image("Graphics Modal", canvas, Vector2.zero, new Vector2(3000f, 1800f), new Color(0f, 0f, 0f, 0.82f));
		image.raycastTarget = true;
		panel = image.gameObject;
		Transform transform = CFGameUI.Image("Graphics Panel", image.transform, Vector2.zero, new Vector2(640f, 520f), CFGameUI.Panel).transform;
		CFGameUI.Text("Graphics Title", transform, "THIẾT LẬP ĐỒ HỌA", new Vector2(0f, 210f), new Vector2(580f, 46f), 28);
		resolution = Row(transform, "Resolution", 125f, delegate(int d)
		{
			CycleResolution(d);
		});
		quality = Row(transform, "Quality", 60f, delegate(int d)
		{
			selected.quality = (selected.quality + d + QualitySettings.names.Length) % QualitySettings.names.Length;
			Refresh();
		});
		mode = Row(transform, "Display Mode", -5f, delegate
		{
			selected.fullscreen = !selected.fullscreen;
			Refresh();
		});
		note = CFGameUI.Text("Graphics Note", transform, "", new Vector2(0f, -80f), new Vector2(570f, 75f), 16);
		apply = CFGameUI.Button("Apply Graphics", transform, "ÁP DỤNG", new Vector2(-145f, -160f), new Vector2(270f, 45f), ApplySelection);
		apply.GetComponent<Image>().color = CFGameUI.Accent;
		applyLabel = apply.GetComponentInChildren<Text>();
		CFGameUI.Button("Close Graphics", transform, "ĐÓNG / HỦY", new Vector2(145f, -160f), new Vector2(270f, 45f), Close);
		controls.Add(CFGameUI.Button("Default Graphics", transform, "Mặc định: Ultra + độ phân giải màn hình", new Vector2(0f, -218f), new Vector2(570f, 34f), delegate
		{
			selected = CFDisplaySettings.NativeDefault();
			Refresh();
		}));
		panel.SetActive(value: false);
	}

	private Text Row(Transform p, string name, float y, Action<int> change)
	{
		controls.Add(CFGameUI.Button(name + " Previous", p, "‹", new Vector2(-260f, y), new Vector2(50f, 44f), delegate
		{
			change(-1);
		}));
		controls.Add(CFGameUI.Button(name + " Next", p, "›", new Vector2(260f, y), new Vector2(50f, 44f), delegate
		{
			change(1);
		}));
		return CFGameUI.Text(name + " Value", p, "", new Vector2(0f, y), new Vector2(460f, 44f), 19);
	}

	private IEnumerator Start()
	{
		yield return null;
		Debug.Log("[CF Graphics] " + Screen.width + "x" + Screen.height + "; quality=" + QualitySettings.names[QualitySettings.GetQualityLevel()] + "; textureMipLimit=" + QualitySettings.globalTextureMipmapLimit + "; mode=" + Screen.fullScreenMode);
	}

	public void Open()
	{
		sizes = CFDisplaySettings.Resolutions();
		selected = CFDisplaySettings.Read();
		panel.transform.SetAsLastSibling();
		panel.SetActive(value: true);
		Refresh();
	}

	public void CycleResolution(int direction)
	{
		int b = Array.IndexOf(sizes, new Vector2Int(selected.width, selected.height));
		Vector2Int vector2Int = sizes[(Mathf.Max(0, b) + direction + sizes.Length) % sizes.Length];
		selected.width = vector2Int.x;
		selected.height = vector2Int.y;
		Refresh();
	}

	public void ApplySelection()
	{
		if (PendingConfirmation)
		{
			Keep();
			return;
		}
		previous = CFDisplaySettings.Read();
		CFDisplaySettings.Apply(selected);
		if (previous.width != selected.width || previous.height != selected.height || previous.fullscreen != selected.fullscreen)
		{
			PendingConfirmation = true;
			deadline = Time.unscaledTime + 15f;
		}
		else
		{
			CFDisplaySettings.Save(selected);
		}
		Refresh();
	}

	public void Keep()
	{
		if (PendingConfirmation)
		{
			CFDisplaySettings.Save(selected);
			PendingConfirmation = false;
			Refresh();
		}
	}

	public void Revert()
	{
		if (PendingConfirmation)
		{
			CFDisplaySettings.Apply(previous);
			selected = previous;
			PendingConfirmation = false;
			Refresh();
		}
	}

	public void Close()
	{
		Revert();
		panel.SetActive(value: false);
	}

	private void OnDestroy()
	{
		if (PendingConfirmation)
		{
			CFDisplaySettings.Apply(previous);
		}
	}

	private void Update()
	{
		if (PendingConfirmation)
		{
			if (Time.unscaledTime >= deadline)
			{
				Revert();
			}
			else
			{
				Refresh();
			}
		}
	}

	private void Refresh()
	{
		resolution.text = "Độ phân giải: " + selected.width + " × " + selected.height + ((selected.width == 2560 && selected.height == 1440) ? " (2K)" : "");
		quality.text = "Chất lượng: " + QualitySettings.names[selected.quality];
		mode.text = (selected.fullscreen ? "Toàn màn hình" : "Cửa sổ");
		foreach (Button control in controls)
		{
			control.interactable = !PendingConfirmation;
		}
		applyLabel.text = (PendingConfirmation ? ("GIỮ THIẾT LẬP (" + Mathf.CeilToInt(deadline - Time.unscaledTime) + "s)") : "ÁP DỤNG");
		note.text = (PendingConfirmation ? "Hình ảnh có hiển thị đúng không?\nTự khôi phục thiết lập cũ sau 15 giây." : "Render scale 100% • Lưu thiết lập cho lần chơi sau.\n2K 2560 × 1440 có trong danh sách khi màn hình hỗ trợ.");
	}
}
