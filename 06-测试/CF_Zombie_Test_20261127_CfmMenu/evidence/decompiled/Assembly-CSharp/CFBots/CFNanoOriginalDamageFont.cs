using System.Globalization;
using UnityEngine;
using UnityEngine.UI;

namespace CFBots;

public sealed class CFNanoOriginalDamageFont
{
	public struct Motion
	{
		public float fraction;

		public float scale;

		public float alpha;

		public Motion(float p, float s, float a)
		{
			fraction = p;
			scale = s;
			alpha = a;
		}
	}

	private sealed class Entry
	{
		public RectTransform root;

		public RawImage[] glyphs;

		public CanvasGroup alpha;

		public float born;

		public int count;

		public float width;

		public float height;

		public Vector2 start;

		public Vector2 end;

		public bool active;
	}

	private readonly Entry[] entries = new Entry[32];

	private readonly Texture2D atlas;

	private readonly Texture2D hongEr;

	public int EmittedCount { get; private set; }

	public int ActiveCount
	{
		get
		{
			int num = 0;
			Entry[] array = entries;
			for (int i = 0; i < array.Length; i++)
			{
				if (array[i].active)
				{
					num++;
				}
			}
			return num;
		}
	}

	public bool Available => atlas;

	public static Motion Sample(float age)
	{
		if (age < 0.1f)
		{
			float num = Mathf.Clamp01(age / 0.1f);
			return new Motion(0f, 1f + 0.8f * num, num);
		}
		if (age < 0.45f)
		{
			float num2 = Mathf.Clamp01((age - 0.1f) / 0.35f);
			return new Motion(num2 * num2, 1.8f - 0.8f * num2, 1f);
		}
		return new Motion(1f, 1f, 1f - Mathf.Clamp01((age - 0.45f) / 0.55f));
	}

	public CFNanoOriginalDamageFont(Transform canvas)
	{
		atlas = Resources.Load<Texture2D>("CFNanoDamageFont/DamageFont_Nano_Ability");
		hongEr = Resources.Load<Texture2D>("CFNanoDamageFont/DamageFont_Nano_Ability_HongEr");
		for (int i = 0; i < entries.Length; i++)
		{
			RectTransform rectTransform = CFGameUI.Rect("CF source numeric damage " + i, canvas, Vector2.zero, new Vector2(200f, 30f));
			Vector2 anchorMin = (rectTransform.anchorMax = new Vector2(0.5f, 0.5f));
			rectTransform.anchorMin = anchorMin;
			rectTransform.pivot = new Vector2(0f, 1f);
			Entry entry = new Entry
			{
				root = rectTransform,
				alpha = rectTransform.gameObject.AddComponent<CanvasGroup>(),
				glyphs = new RawImage[10]
			};
			CanvasGroup alpha = entry.alpha;
			bool blocksRaycasts = (entry.alpha.interactable = false);
			alpha.blocksRaycasts = blocksRaycasts;
			for (int j = 0; j < 10; j++)
			{
				RectTransform rectTransform2 = CFGameUI.Rect("Native damage digit " + j, rectTransform, Vector2.zero, new Vector2(20f, 30f));
				Vector2 vector2 = (rectTransform2.pivot = new Vector2(0f, 1f));
				anchorMin = (rectTransform2.anchorMax = vector2);
				rectTransform2.anchorMin = anchorMin;
				rectTransform2.anchoredPosition = new Vector2(j * 20, 0f);
				RawImage rawImage = rectTransform2.gameObject.AddComponent<RawImage>();
				rawImage.texture = atlas;
				rawImage.raycastTarget = false;
				entry.glyphs[j] = rawImage;
			}
			rectTransform.gameObject.SetActive(value: false);
			entries[i] = entry;
		}
	}

	public void Emit(float amount, CFNanoDamageStyle style = CFNanoDamageStyle.Normal)
	{
		if (!atlas || !float.IsFinite(amount) || amount < 1f)
		{
			return;
		}
		string text = Mathf.Clamp(Mathf.RoundToInt(amount), 1, 999999999).ToString(CultureInfo.InvariantCulture);
		Entry entry = null;
		Entry[] array = entries;
		foreach (Entry entry2 in array)
		{
			if (!entry2.active)
			{
				entry = entry2;
				break;
			}
		}
		if (entry == null)
		{
			entry = entries[0];
			array = entries;
			foreach (Entry entry3 in array)
			{
				if (entry3.born < entry.born)
				{
					entry = entry3;
				}
			}
		}
		Rect rect = Glyph(style);
		entry.width = rect.width;
		entry.height = rect.height;
		entry.active = true;
		entry.count = text.Length;
		entry.born = Time.time;
		entry.start = new Vector2((int)((float)Random.Range(0, 55) - 27.5f), -(int)((float)Random.Range(0, 41) - 20.5f - 75f));
		entry.end = new Vector2(Random.Range(0, 90) - 45 + 105, -(int)((float)Random.Range(0, 117) - 58.5f - 126.5f));
		for (int j = 0; j < entry.glyphs.Length; j++)
		{
			RawImage rawImage = entry.glyphs[j];
			bool flag = j < text.Length;
			rawImage.gameObject.SetActive(flag);
			if (flag)
			{
				int num = (text[j] - 48 + 9) % 10;
				rawImage.texture = ((style == CFNanoDamageStyle.HongEr && (bool)hongEr) ? hongEr : atlas);
				Texture texture = rawImage.texture;
				rawImage.uvRect = new Rect((float)num * rect.width / (float)texture.width, 1f - (rect.y + rect.height) / (float)texture.height, rect.width / (float)texture.width, rect.height / (float)texture.height);
			}
		}
		entry.start.x = 0f - entry.start.x;
		entry.end.x = 0f - entry.end.x;
		entry.root.anchoredPosition = entry.start;
		entry.root.localScale = Vector3.one;
		entry.alpha.alpha = 0f;
		entry.root.gameObject.SetActive(value: true);
		EmittedCount++;
	}

	public void Tick()
	{
		Entry[] array = entries;
		foreach (Entry entry in array)
		{
			if (!entry.active)
			{
				continue;
			}
			float num = Time.time - entry.born;
			if (num >= 1f)
			{
				entry.active = false;
				entry.root.gameObject.SetActive(value: false);
				continue;
			}
			Motion motion = Sample(num);
			entry.root.anchoredPosition = Vector2.Lerp(entry.start, entry.end, motion.fraction);
			entry.root.localScale = Vector3.one;
			int num2 = (int)(entry.width * 0.5f * motion.scale * (float)entry.count) + ((entry.count > 1) ? ((int)(entry.width * 0.5f)) : 0);
			int num3 = 0;
			for (int j = 0; j < entry.count; j++)
			{
				RectTransform rectTransform = entry.glyphs[j].rectTransform;
				rectTransform.anchoredPosition = new Vector2(-num2 / 2 + num3, (entry.height * motion.scale - entry.height) * 0.5f);
				rectTransform.sizeDelta = new Vector2(entry.width * motion.scale, entry.height * motion.scale);
				num3 = (int)(entry.width * 0.5f * motion.scale + (float)num3);
			}
			entry.alpha.alpha = motion.alpha;
		}
	}

	public static Rect Glyph(CFNanoDamageStyle style)
	{
		switch (style)
		{
		default:
			return new Rect(0f, 36f, 20f, 30f);
		case CFNanoDamageStyle.Head:
			return new Rect(0f, 66f, 20f, 26f);
		case CFNanoDamageStyle.Critical:
		case CFNanoDamageStyle.HongEr:
			return new Rect(0f, 0f, 25f, 36f);
		}
	}

	public static CFNanoDamageStyle Classify(int hitType, int damageKind = 0, bool hongEr = false)
	{
		if (hongEr)
		{
			return CFNanoDamageStyle.HongEr;
		}
		if (damageKind == 412)
		{
			return CFNanoDamageStyle.Critical;
		}
		switch (hitType)
		{
		case 1:
		case 2:
			return CFNanoDamageStyle.Head;
		default:
			return CFNanoDamageStyle.Normal;
		case 9:
			return CFNanoDamageStyle.Critical;
		}
	}

	public void Reset()
	{
		Entry[] array = entries;
		foreach (Entry obj in array)
		{
			obj.active = false;
			obj.root.gameObject.SetActive(value: false);
		}
	}
}
