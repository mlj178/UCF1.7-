using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CFBots;

public class CFNanoOptions : MonoBehaviour
{
	private GameObject button;

	private GameObject panel;

	private CFNanoConfig config;

	private readonly List<Action> refresh = new List<Action>();

	public void Build(Transform canvas)
	{
		button = CFGameUI.Button("Nano Mode Options", canvas, "TÙY CHỈNH ZOMBIE V4  ›", new Vector2(-335f, -218f), new Vector2(500f, 38f), Open).gameObject;
		Image image = CFGameUI.Image("Nano Options Modal", canvas, Vector2.zero, new Vector2(3000f, 1800f), new Color(0f, 0f, 0f, 0.85f));
		image.raycastTarget = true;
		panel = image.gameObject;
		Transform root = CFGameUI.Image("Nano Options Panel", image.transform, Vector2.zero, new Vector2(800f, 680f), CFGameUI.Panel).transform;
		CFGameUI.Text("Nano Options Title", root, "ZOMBIE MODE V4 · TERMINATOR", new Vector2(0f, 305f), new Vector2(380f, 40f), 23);
		Button nativeButton = CFGameUI.Button("Original CF rules", root, "", new Vector2(-305f, 305f), new Vector2(160f, 36f), delegate
		{
			config.originalRules = !config.originalRules;
			Refresh();
		});
		nativeButton.GetComponentInChildren<Text>().fontSize = 14;
		refresh.Add(delegate
		{
			nativeButton.GetComponentInChildren<Text>().text = "THÔNG SỐ CF: " + (config.originalRules ? "BẬT" : "TẮT");
		});
		CFGameUI.Button("Choose Hero", root, "CHỌN HERO", new Vector2(305f, 305f), new Vector2(160f, 36f), delegate
		{
			ChooseHero(root);
		});
		Row(root, "Bot count", 245f, () => "Số bot: " + config.bots, delegate(int d)
		{
			config.bots = Mathf.Clamp(config.bots + d, 2, 64);
		});
		Row(root, "Initial infected", 209f, () => "Zombie ban đầu: " + ((config.initialZombies == 0) ? "Tự tính theo số người" : config.initialZombies.ToString()), delegate(int d)
		{
			config.initialZombies = Mathf.Clamp(config.initialZombies + d, 0, 8);
		});
		Row(root, "Countdown", 173f, () => "Đếm ngược biến dị: " + config.countdown + " giây", delegate(int d)
		{
			config.countdown = Mathf.Clamp(config.countdown + d * 5, 5, 60);
		});
		Row(root, "Round length", 137f, () => "Thời gian hiệp: " + config.seconds + " giây", delegate(int d)
		{
			config.seconds = Mathf.Clamp(config.seconds + d * 30, 60, 900);
		});
		Row(root, "Rounds", 101f, () => "Số hiệp: " + config.rounds, delegate(int d)
		{
			config.rounds = Mathf.Clamp(config.rounds + d, 1, 15);
		});
		Row(root, "Zombie HP", 65f, () => "HP Nano: " + config.zombieHP, delegate(int d)
		{
			config.zombieHP = Mathf.Clamp(config.zombieHP + (float)(d * 500), 500f, 20000f);
		});
		Row(root, "Terminator HP", 29f, () => "HP Kẻ Hủy Diệt: " + config.terminatorHP, delegate(int d)
		{
			config.terminatorHP = Mathf.Clamp(config.terminatorHP + (float)(d * 1000), 2000f, 40000f);
		});
		Row(root, "Hero HP", -7f, () => (!config.originalRules) ? ("HP Anh Hùng: " + config.heroHP) : "HP Anh Hùng: Theo từng nhân vật CF", delegate(int d)
		{
			config.heroHP = Mathf.Clamp(config.heroHP + (float)(d * 500), 1000f, 20000f);
		});
		Row(root, "Hero threshold", -43f, () => "Hóa Anh Hùng khi còn: " + (config.heroes ? (config.heroThreshold + " người") : "Tắt"), delegate(int d)
		{
			if (!config.heroes)
			{
				config.heroes = true;
				config.heroThreshold = 2;
			}
			else
			{
				config.heroThreshold += d;
				if (config.heroThreshold < 1 || config.heroThreshold > 3)
				{
					config.heroes = false;
					config.heroThreshold = 2;
				}
			}
		});
		Row(root, "Player outbreak role", -79f, () => "Bạn khởi đầu: " + (new string[3] { "Ngẫu nhiên", "Luôn là người", "Luôn là Terminator" })[config.startRole], delegate(int d)
		{
			config.startRole = (config.startRole + d + 3) % 3;
		});
		Row(root, "Nano type", -115f, () => "Nano lây nhiễm: " + (CFZombieCatalog.Load()?.ChoiceName(config.zombieType) ?? (new string[3] { "Nano đỏ", "Hulk", "Nurse" })[config.species]), delegate(int d)
		{
			config.zombieType = CFZombieCatalog.Load()?.NextChoice(config.zombieType, d) ?? (-2);
		});
		Row(root, "Armor and supply", -151f, () => "Giáp Nano: " + (config.nanoArmor ? "Có" : "Không") + "   ·   Tiếp tế: " + (config.supplies ? "Có" : "Không"), delegate(int d)
		{
			if (d < 0)
			{
				config.nanoArmor = !config.nanoArmor;
			}
			else
			{
				config.supplies = !config.supplies;
			}
		});
		Row(root, "Human damage", -187f, () => (!config.originalRules) ? ("Sát thương chiến binh: x" + config.humanDamage.ToString("0.00")) : "Hỏa lực CF: 340–660% theo người bị hạ", delegate(int d)
		{
			config.humanDamage += (float)d * 0.25f;
		});
		Row(root, "Zombie respawn", -223f, () => (!config.originalRules) ? ("Hồi sinh zombie: " + config.respawn.ToString("0") + " giây") : "Hồi sinh zombie: 1 giây (CF)", delegate(int d)
		{
			config.respawn += d;
		});
		Row(root, "Hero selection time", -259f, () => "Thời gian chọn Hero: " + (config.nativeHeroSelectionTiming ? "5 giây (CF gốc)" : (config.HeroSelectionDuration.ToString("0") + " giây")), delegate(int d)
		{
			if (config.nativeHeroSelectionTiming)
			{
				config.nativeHeroSelectionTiming = false;
				config.heroSelectionSeconds = 20f;
			}
			else
			{
				config.heroSelectionSeconds += d * 5;
				if (config.heroSelectionSeconds < 5f)
				{
					config.nativeHeroSelectionTiming = true;
					config.heroSelectionSeconds = 20f;
				}
			}
		});
		CFGameUI.Button("Save Nano Options", root, "LƯU VÀ ĐÓNG", new Vector2(-180f, -310f), new Vector2(330f, 42f), delegate
		{
			config.Save();
			panel.SetActive(value: false);
			GetComponent<CFMainMenu>().Refresh();
		});
		CFGameUI.Button("Reset Nano Options", root, "KHÔI PHỤC MẶC ĐỊNH", new Vector2(180f, -310f), new Vector2(330f, 42f), delegate
		{
			config = new CFNanoConfig();
			Refresh();
		});
		panel.SetActive(value: false);
		RefreshVisibility();
	}

	private void ChooseHero(Transform root)
	{
		CFNanoHeroCatalog catalog = CFNanoHeroCatalog.Load();
		GameObject modal;
		Transform grid;
		int page;
		int pages;
		Text pageText;
		if ((bool)catalog)
		{
			modal = CFGameUI.Image("Hero selection", root, Vector2.zero, new Vector2(790f, 670f), new Color(0.045f, 0.075f, 0.1f, 1f)).gameObject;
			modal.GetComponent<Image>().raycastTarget = true;
			CFGameUI.Text("Hero title", modal.transform, "CHỌN ANH HÙNG · " + catalog.Count + " LOẠI", new Vector2(0f, 285f), new Vector2(740f, 45f), 25);
			grid = new GameObject("Hero page", typeof(RectTransform)).transform;
			grid.SetParent(modal.transform, worldPositionStays: false);
			((RectTransform)grid).sizeDelta = new Vector2(780f, 500f);
			page = Mathf.Max(0, config.heroChoice) / 8;
			pages = (catalog.Count + 7) / 8;
			pageText = CFGameUI.Text("Hero page number", modal.transform, "", new Vector2(0f, -85f), new Vector2(300f, 38f));
			CFGameUI.Button("Hero Previous Page", modal.transform, "‹ TRƯỚC", new Vector2(-250f, -85f), new Vector2(180f, 38f), delegate
			{
				page = (page + pages - 1) % pages;
				Fill();
			});
			CFGameUI.Button("Hero Next Page", modal.transform, "TIẾP ›", new Vector2(250f, -85f), new Vector2(180f, 38f), delegate
			{
				page = (page + 1) % pages;
				Fill();
			});
			CFGameUI.Button("Hero Random", modal.transform, "NGẪU NHIÊN", new Vector2(-190f, -145f), new Vector2(355f, 52f), delegate
			{
				config.heroChoice = -1;
				config.Save();
				UnityEngine.Object.Destroy(modal);
			});
			CFGameUI.Button("Close Hero selection", modal.transform, "ĐÓNG", new Vector2(190f, -145f), new Vector2(355f, 52f), delegate
			{
				UnityEngine.Object.Destroy(modal);
			});
			CFGameUI.Text("Hero choice info", modal.transform, "Nhấn E khi đủ điều kiện để hóa Anh Hùng.\nF: kỹ năng · R: kỹ năng phụ / nạp đạn\nBot tự chọn đa dạng hero.", new Vector2(0f, -245f), new Vector2(730f, 80f), 16);
			Fill();
		}
		void Fill()
		{
			foreach (Transform item in grid)
			{
				UnityEngine.Object.Destroy(item.gameObject);
			}
			pageText.text = "Trang " + (page + 1) + " / " + pages;
			for (int i = 0; i < 8; i++)
			{
				int choice = page * 8 + i;
				if (choice >= catalog.Count)
				{
					break;
				}
				CFNanoHeroProfile hero = catalog.Get(choice);
				CFGameUI.Button("Hero " + choice, grid, CFNanoHeroSelection.DisplayLabel(hero), new Vector2((i % 2 == 0) ? (-190) : 190, 215 - i / 2 * 72), new Vector2(355f, 60f), delegate
				{
					config.heroChoice = choice;
					config.Save();
					UnityEngine.Object.Destroy(modal);
				});
			}
		}
	}

	private void Row(Transform parent, string name, float y, Func<string> label, Action<int> change)
	{
		Text t = CFGameUI.Text(name, parent, "", new Vector2(0f, y), new Vector2(650f, 38f), 17);
		CFGameUI.Button(name + " Minus", parent, "‹", new Vector2(-355f, y), new Vector2(48f, 36f), delegate
		{
			change(-1);
			config.Clamp();
			Refresh();
		});
		CFGameUI.Button(name + " Plus", parent, "›", new Vector2(355f, y), new Vector2(48f, 36f), delegate
		{
			change(1);
			config.Clamp();
			Refresh();
		});
		if (name == "Bot count")
		{
			t.rectTransform.anchoredPosition = new Vector2(-85f, y);
			t.rectTransform.sizeDelta = new Vector2(420f, 38f);
			InputField input = CFMenuNumberInput.Create("Nano Options Bot Count Input", parent, new Vector2(190f, y), new Vector2(120f, 34f), delegate(string value)
			{
				if (int.TryParse(value, out var result))
				{
					config.bots = Mathf.Clamp(result, 2, 64);
				}
				Refresh();
			});
			refresh.Add(delegate
			{
				t.text = "Số bot";
				input.SetTextWithoutNotify(config.bots.ToString());
			});
		}
		else
		{
			refresh.Add(delegate
			{
				t.text = label();
			});
		}
	}

	private void Refresh()
	{
		foreach (Action item in refresh)
		{
			item();
		}
		if (config == null || !panel)
		{
			return;
		}
		Button[] componentsInChildren = panel.GetComponentsInChildren<Button>(includeInactive: true);
		foreach (Button button in componentsInChildren)
		{
			if (button.name.StartsWith("Hero HP ") || button.name.StartsWith("Human damage ") || button.name.StartsWith("Zombie respawn "))
			{
				button.interactable = !config.originalRules;
			}
		}
	}

	public void RefreshVisibility()
	{
		if ((bool)button)
		{
			button.SetActive(CFGameSession.Mode == 2);
		}
	}

	public void Open()
	{
		config = CFNanoConfig.Read();
		panel.transform.SetAsLastSibling();
		panel.SetActive(value: true);
		Refresh();
	}

	public static void AdjustBots(int d)
	{
		CFNanoConfig cFNanoConfig = CFNanoConfig.Read();
		cFNanoConfig.bots = Mathf.Clamp(cFNanoConfig.bots + d, 2, 64);
		cFNanoConfig.Save();
	}

	public static void AdjustInitial(int d)
	{
		CFNanoConfig cFNanoConfig = CFNanoConfig.Read();
		cFNanoConfig.initialZombies = Mathf.Clamp(cFNanoConfig.initialZombies + d, 0, 8);
		cFNanoConfig.Save();
	}
}
