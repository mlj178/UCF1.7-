using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CFBots;

[DefaultExecutionOrder(1105)]
public class CFKillFeed : MonoBehaviour
{
	private struct Entry
	{
		public CFKillNotice data;

		public float until;
	}

	private class Row
	{
		public RectTransform root;

		public Text killer;

		public Text victim;

		public Image weapon;

		public Image head;
	}

	public const float MessageSeconds = 7f;

	public const int Capacity = 4;

	private readonly List<Entry> entries = new List<Entry>(4);

	private readonly Row[] rows = new Row[4];

	private CFBotMatch match;

	private CFCombatHUDArt art;

	public int VisibleCount => entries.Count;

	public CFKillNotice Last
	{
		get
		{
			if (entries.Count <= 0)
			{
				return default(CFKillNotice);
			}
			return entries[entries.Count - 1].data;
		}
	}

	private void Start()
	{
		match = GetComponent<CFBotMatch>();
		art = CFCombatHUDArt.Load();
		if (!art)
		{
			base.enabled = false;
			return;
		}
		Canvas canvas = CFGameUI.Canvas("CF Kill Feed", 127, new Vector2(800f, 600f));
		canvas.transform.SetParent(base.transform, worldPositionStays: false);
		canvas.pixelPerfect = true;
		canvas.GetComponent<CanvasScaler>().uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
		canvas.GetComponent<CanvasScaler>().scaleFactor = 0.78f;
		RectTransform rectTransform = CFGameUI.Rect("HUD_KillMsg", canvas.transform, new Vector2(-16f, -56f), Vector2.zero);
		Vector2 vector = (rectTransform.pivot = Vector2.one);
		Vector2 anchorMin = (rectTransform.anchorMax = vector);
		rectTransform.anchorMin = anchorMin;
		for (int i = 0; i < 4; i++)
		{
			Row row = new Row();
			row.root = CFGameUI.Rect("Message " + i, rectTransform, new Vector2(0f, -i * 32), new Vector2(480f, 32f));
			row.root.pivot = new Vector2(1f, 0.5f);
			row.killer = Text("Killer", row.root);
			row.victim = Text("Victim", row.root);
			row.weapon = CFGameUI.Image("Weapon", row.root, Vector2.zero, new Vector2(64f, 32f), Color.white);
			row.weapon.preserveAspect = true;
			RectTransform rectTransform2 = row.weapon.rectTransform;
			anchorMin = (row.weapon.rectTransform.anchorMax = new Vector2(1f, 0.5f));
			rectTransform2.anchorMin = anchorMin;
			row.weapon.rectTransform.pivot = new Vector2(1f, 0.5f);
			row.head = CFGameUI.Image("Headshot", row.root, Vector2.zero, new Vector2(25f, 25f), Color.white, art.headshot);
			RectTransform rectTransform3 = row.head.rectTransform;
			anchorMin = (row.head.rectTransform.anchorMax = new Vector2(1f, 0.5f));
			rectTransform3.anchorMin = anchorMin;
			row.head.rectTransform.pivot = new Vector2(1f, 0.5f);
			row.root.gameObject.SetActive(value: false);
			rows[i] = row;
		}
		match.KillReported += Add;
		match.RoundRestarted += Clear;
	}

	private Text Text(string name, Transform parent)
	{
		Text text = CFGameUI.Text(name, parent, "", Vector2.zero, new Vector2(160f, 20f), 14, TextAnchor.MiddleRight);
		RectTransform rectTransform = text.rectTransform;
		Vector2 anchorMin = (text.rectTransform.anchorMax = new Vector2(1f, 0.5f));
		rectTransform.anchorMin = anchorMin;
		text.rectTransform.pivot = new Vector2(1f, 0.5f);
		text.gameObject.AddComponent<Outline>().effectColor = Color.black;
		return text;
	}

	private static Color Team(CFTeam team)
	{
		if (team != CFTeam.GR)
		{
			return new Color32(207, 181, 147, byte.MaxValue);
		}
		return new Color32(5, 132, 192, byte.MaxValue);
	}

	public void Add(CFKillNotice notice)
	{
		if (entries.Count == 4)
		{
			entries.RemoveAt(0);
		}
		entries.Add(new Entry
		{
			data = notice,
			until = Time.time + 7f
		});
		Refresh();
	}

	public void Clear()
	{
		entries.Clear();
		if (rows[0] != null)
		{
			Refresh();
		}
	}

	private void Refresh()
	{
		for (int i = 0; i < 4; i++)
		{
			Row row = rows[i];
			bool flag = i < entries.Count;
			row.root.gameObject.SetActive(flag);
			if (flag)
			{
				CFKillNotice data = entries[i].data;
				row.victim.text = data.victim;
				row.victim.color = Team(data.victimTeam);
				row.killer.text = data.killer;
				row.killer.color = (data.hasKiller ? Team(data.killerTeam) : Color.gray);
				float num = Mathf.Min(160f, row.victim.preferredWidth + 2f);
				float num2 = Mathf.Min(160f, row.killer.preferredWidth + 2f);
				row.victim.rectTransform.sizeDelta = new Vector2(num, 20f);
				row.weapon.sprite = (data.iconOverride ? data.iconOverride : art.Icon(data.weapon));
				row.weapon.rectTransform.anchoredPosition = new Vector2(0f - num - 6f, 0f);
				row.killer.rectTransform.anchoredPosition = new Vector2(0f - num - 76f, 0f);
				row.killer.rectTransform.sizeDelta = new Vector2(num2, 20f);
				row.head.gameObject.SetActive(data.headshot);
				row.head.rectTransform.anchoredPosition = new Vector2(0f - num - 82f - num2, 0f);
			}
		}
	}

	private void Update()
	{
		bool flag = false;
		while (entries.Count > 0 && Time.time >= entries[0].until)
		{
			entries.RemoveAt(0);
			flag = true;
		}
		if (flag)
		{
			Refresh();
		}
	}

	private void OnDestroy()
	{
		if ((bool)match)
		{
			match.KillReported -= Add;
			match.RoundRestarted -= Clear;
		}
	}
}
