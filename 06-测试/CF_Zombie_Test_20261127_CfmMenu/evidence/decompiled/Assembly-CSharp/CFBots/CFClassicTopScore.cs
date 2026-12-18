using UnityEngine;
using UnityEngine.UI;

namespace CFBots;

[DefaultExecutionOrder(1005)]
public class CFClassicTopScore : MonoBehaviour
{
	private class Numbers
	{
		private RawImage[] images;

		private Rect[] uvs;

		private float width;

		private float height;

		private RectTransform root;

		private bool left;

		private int old = -1;

		private bool oldPadded;

		public Numbers(Transform parent, string name, Vector2 position, Vector2 size, Texture2D atlas, Rect[] glyphs, float w, float h, Color tint, bool alignLeft = false)
		{
			width = w;
			height = h;
			uvs = glyphs;
			left = alignLeft;
			root = CFGameUI.Rect(name, parent, position, size);
			root.anchorMin = (root.anchorMax = (root.pivot = new Vector2(0.5f, 1f)));
			images = new RawImage[4];
			for (int i = 0; i < 4; i++)
			{
				RectTransform rectTransform = CFGameUI.Rect("Digit " + i, root, Vector2.zero, new Vector2(w, h));
				Vector2 anchorMin = (rectTransform.anchorMax = new Vector2(0.5f, 1f));
				rectTransform.anchorMin = anchorMin;
				rectTransform.pivot = new Vector2(0f, 1f);
				RawImage rawImage = rectTransform.gameObject.AddComponent<RawImage>();
				rawImage.texture = atlas;
				rawImage.color = tint;
				rawImage.raycastTarget = false;
				images[i] = rawImage;
			}
		}

		public void Set(int number, bool twoDigits = false)
		{
			number = Mathf.Clamp(number, 0, 9999);
			if (old == number && oldPadded == twoDigits)
			{
				return;
			}
			old = number;
			oldPadded = twoDigits;
			string text = (twoDigits ? number.ToString("00") : number.ToString());
			for (int i = 0; i < images.Length; i++)
			{
				bool flag = i < text.Length;
				images[i].gameObject.SetActive(flag);
				if (flag)
				{
					images[i].uvRect = uvs[text[i] - 48];
					images[i].rectTransform.anchoredPosition = new Vector2((left ? ((0f - root.sizeDelta.x) / 2f) : ((float)(-text.Length) * width / 2f)) + (float)i * width, 0f);
				}
			}
		}
	}

	private CFMatchFlow flow;

	private CFBotMatch match;

	private CFClassicMatchArt art;

	private RawImage plate;

	private Text ownLabel;

	private Text enemyLabel;

	private Numbers own;

	private Numbers enemy;

	private Numbers target;

	private Numbers minutes;

	private Numbers seconds;

	public int LeftScore { get; private set; }

	public int RightScore { get; private set; }

	public int TargetScore { get; private set; }

	public int DisplayedSeconds { get; private set; }

	private void Start()
	{
		flow = GetComponent<CFMatchFlow>();
		match = GetComponent<CFBotMatch>();
		art = CFClassicMatchArt.Load();
		if (!art)
		{
			Debug.LogError("[CF classic score] presentation asset missing");
			base.enabled = false;
			return;
		}
		Canvas canvas = CFGameUI.Canvas("CF Classic Top Score", 125, new Vector2(800f, 600f));
		canvas.transform.SetParent(base.transform, worldPositionStays: false);
		CanvasScaler component = canvas.GetComponent<CanvasScaler>();
		component.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
		component.scaleFactor = 1f;
		canvas.pixelPerfect = true;
		RectTransform rectTransform = CFGameUI.Rect("Mode_TeamDeath", canvas.transform, new Vector2(2f, -3f), new Vector2(256f, 64f));
		Vector2 vector = (rectTransform.pivot = new Vector2(0.5f, 1f));
		Vector2 anchorMin = (rectTransform.anchorMax = vector);
		rectTransform.anchorMin = anchorMin;
		plate = rectTransform.gameObject.AddComponent<RawImage>();
		plate.raycastTarget = false;
		Label(rectTransform, "Own Team", new Vector2(-96f, -10f), new Color(0.08f, 0.32f, 0.4f), out ownLabel);
		Label(rectTransform, "Enemy Team", new Vector2(91f, -10f), new Color(0.13f, 0.17f, 0.17f), out enemyLabel);
		own = new Numbers(rectTransform, "Score_Left", new Vector2(-46f, -5f), new Vector2(50f, 20f), art.middleWhite, art.middleUV, 12f, 16f, Color.white);
		enemy = new Numbers(rectTransform, "Score_Right", new Vector2(44f, -5f), new Vector2(50f, 20f), art.middleGray, art.middleUV, 12f, 16f, Color.white);
		target = new Numbers(rectTransform, "Round_Target", new Vector2(-1f, -5f), new Vector2(50f, 20f), art.middleWhite, art.middleUV, 12f, 16f, new Color(36f / 85f, 0.5294118f, 0.5372549f));
		minutes = new Numbers(rectTransform, "Minutes", new Vector2(-13f, -25f), new Vector2(20f, 10f), art.smallGray, art.smallUV, 9f, 16f, Color.white, alignLeft: true);
		seconds = new Numbers(rectTransform, "Seconds", new Vector2(15f, -25f), new Vector2(20f, 10f), art.smallGray, art.smallUV, 9f, 16f, Color.white, alignLeft: true);
		Refresh();
	}

	private void Label(Transform parent, string name, Vector2 p, Color color, out Text text)
	{
		Image image = CFGameUI.Image(name + " Plate", parent, p, new Vector2(50f, 17f), color);
		RectTransform rectTransform = image.rectTransform;
		Vector2 anchorMin = (image.rectTransform.anchorMax = new Vector2(0.5f, 1f));
		rectTransform.anchorMin = anchorMin;
		text = CFGameUI.Text(name, image.transform, "", Vector2.zero, new Vector2(50f, 17f), 12);
	}

	private void LateUpdate()
	{
		Refresh();
	}

	public void Refresh()
	{
		if (!(plate == null) && (bool)flow)
		{
			bool flag = match.playerTeam == CFTeam.GR;
			plate.texture = (flag ? art.goalsGR : art.goalsBL);
			ownLabel.text = (flag ? "GR" : "BL");
			enemyLabel.text = (flag ? "BL" : "GR");
			LeftScore = (flag ? match.GRScore : match.BLScore);
			RightScore = (flag ? match.BLScore : match.GRScore);
			TargetScore = flow.scoreLimit;
			DisplayedSeconds = Mathf.CeilToInt(flow.Remaining);
			own.Set(LeftScore);
			enemy.Set(RightScore);
			target.Set(TargetScore);
			minutes.Set(DisplayedSeconds / 60, twoDigits: true);
			seconds.Set(DisplayedSeconds % 60, twoDigits: true);
		}
	}
}
