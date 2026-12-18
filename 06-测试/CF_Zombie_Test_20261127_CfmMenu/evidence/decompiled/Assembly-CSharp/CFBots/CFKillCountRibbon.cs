using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using cowsins;

namespace CFBots;

[DefaultExecutionOrder(1110)]
public class CFKillCountRibbon : MonoBehaviour
{
	private CFBotMatch match;

	private RectTransform root;

	private readonly List<Image> marks = new List<Image>();

	private readonly List<int> types = new List<int>();

	private float pulseUntil;

	public int KillCount { get; private set; }

	public int TenBadges => KillCount / 10;

	public int IndividualBadges => KillCount % 10;

	public static Sprite NativeSprite(string key)
	{
		Texture2D texture2D = Resources.Load<Texture2D>("CF13/" + key);
		if (!texture2D)
		{
			return null;
		}
		return Sprite.Create(texture2D, new Rect(0f, 0f, texture2D.width, texture2D.height), new Vector2(0.5f, 0.5f), 100f);
	}

	private void Start()
	{
		match = GetComponent<CFBotMatch>();
		Canvas canvas = CFGameUI.Canvas("CF Kill Count", 126, new Vector2(800f, 600f));
		canvas.transform.SetParent(base.transform, worldPositionStays: false);
		canvas.pixelPerfect = true;
		canvas.GetComponent<CanvasScaler>().uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
		root = CFGameUI.Rect("HUD_KillMarkUnder", canvas.transform, new Vector2(129f, 4f), Vector2.zero);
		RectTransform rectTransform = root;
		Vector2 anchorMin = (root.anchorMax = new Vector2(0.5f, 0f));
		rectTransform.anchorMin = anchorMin;
		match.KillReported += OnKill;
		match.RoundRestarted += Clear;
	}

	private void OnKill(CFKillNotice n)
	{
		if (n.hasKiller && n.killer == "Bạn" && n.killerTeam != n.victimTeam)
		{
			AddKill(n.headshot, (bool)n.weapon && n.weapon.shootStyle == ShootStyle.Melee);
		}
	}

	public void AddKill(bool headshot, bool melee = false)
	{
		KillCount++;
		types.Add(melee ? 1 : (headshot ? 2 : 0));
		Refresh();
		pulseUntil = Time.unscaledTime + 0.18f;
	}

	private void Refresh()
	{
		int num = TenBadges + IndividualBadges;
		while (marks.Count < num)
		{
			Image item = CFGameUI.Image("Kill medal", root, Vector2.zero, new Vector2(24f, 64f), Color.white);
			marks.Add(item);
		}
		for (int i = 0; i < marks.Count; i++)
		{
			bool flag = i < num;
			marks[i].gameObject.SetActive(flag);
			if (!flag)
			{
				continue;
			}
			int num2 = ((i < TenBadges) ? 4 : types[KillCount - IndividualBadges + i - TenBadges]);
			string text = (new string[5] { "3494_KMU_Common", "3416_KMU_Melee", "3493_KMU_Headshot", "3006_KMU_Headshot_Gold", "3451_KMU_Ten" })[num2];
			if (!marks[i].sprite || marks[i].sprite.name != text)
			{
				if ((bool)marks[i].sprite)
				{
					UnityEngine.Object.Destroy(marks[i].sprite);
				}
				Sprite sprite = NativeSprite(text);
				if ((bool)sprite)
				{
					sprite.name = text;
				}
				marks[i].sprite = sprite;
			}
			marks[i].rectTransform.anchoredPosition = new Vector2(-26 * i, 0f);
		}
	}

	private void Update()
	{
		if (marks.Count != 0)
		{
			float num = Mathf.Clamp01((pulseUntil - Time.unscaledTime) / 0.18f);
			int num2 = TenBadges + IndividualBadges - 1;
			if (num2 >= 0 && num2 < marks.Count)
			{
				marks[num2].transform.localScale = Vector3.one * (1f + 0.25f * Mathf.Sin(num * MathF.PI));
			}
		}
	}

	public void Clear()
	{
		KillCount = 0;
		types.Clear();
		Refresh();
	}

	private void OnDestroy()
	{
		if ((bool)match)
		{
			match.KillReported -= OnKill;
			match.RoundRestarted -= Clear;
		}
		foreach (Image mark in marks)
		{
			if ((bool)mark && (bool)mark.sprite)
			{
				UnityEngine.Object.Destroy(mark.sprite);
			}
		}
	}
}
