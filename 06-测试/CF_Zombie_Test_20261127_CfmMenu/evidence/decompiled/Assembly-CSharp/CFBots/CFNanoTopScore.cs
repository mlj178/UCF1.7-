using System;
using UnityEngine;
using UnityEngine.UI;

namespace CFBots;

public sealed class CFNanoTopScore : MonoBehaviour
{
	[Serializable]
	private class NativeNumber
	{
		private RawImage[] digits = new RawImage[4];

		private int old = -1;

		private bool padded;

		private float step;

		private float atlasStep;

		private float width;

		private float height;

		private float spacing;

		private Texture2D atlas;

		private Rect[] glyphs;

		public NativeNumber(Transform parent, string name, Vector2 pos, Texture2D texture, float sourceStep, float width, float height, Rect[] nativeUV = null, float spacing = -2f)
		{
			this.spacing = spacing;
			glyphs = nativeUV;
			atlas = texture;
			atlasStep = sourceStep;
			this.width = width;
			this.height = height;
			step = width + spacing;
			RectTransform rectTransform = CFGameUI.Rect(name, parent, pos, new Vector2(60f, height));
			rectTransform.anchorMin = (rectTransform.anchorMax = (rectTransform.pivot = new Vector2(0.5f, 1f)));
			for (int i = 0; i < 4; i++)
			{
				RectTransform rectTransform2 = CFGameUI.Rect("Native glyph " + i, rectTransform, Vector2.zero, new Vector2(width, height));
				Vector2 anchorMin = (rectTransform2.anchorMax = new Vector2(0.5f, 1f));
				rectTransform2.anchorMin = anchorMin;
				rectTransform2.pivot = new Vector2(0f, 1f);
				digits[i] = rectTransform2.gameObject.AddComponent<RawImage>();
				digits[i].texture = atlas;
				digits[i].raycastTarget = false;
			}
		}

		public void Set(int value, bool pad = false)
		{
			value = Mathf.Clamp(value, 0, 9999);
			if (old == value && padded == pad)
			{
				return;
			}
			old = value;
			padded = pad;
			string text = value.ToString(pad ? "00" : "0");
			for (int i = 0; i < 4; i++)
			{
				digits[i].gameObject.SetActive(i < text.Length);
				if (i < text.Length)
				{
					int num = (text[i] - 48 + 9) % 10;
					digits[i].uvRect = new Rect((float)num * atlasStep / (float)atlas.width, 1f - height / (float)atlas.height, atlasStep / (float)atlas.width, height / (float)atlas.height);
					float num2 = (float)text.Length * width + (float)(text.Length - 1) * spacing;
					digits[i].rectTransform.anchoredPosition = new Vector2((0f - num2) * 0.5f + (float)i * step, 0f);
				}
			}
		}
	}

	public CFNanoMode mode;

	private CFNanoOriginalHudArt art;

	private RawImage plate;

	private NativeNumber left;

	private NativeNumber right;

	private NativeNumber round;

	private NativeNumber target;

	private NativeNumber minutes;

	private NativeNumber seconds;

	public int CurrentRound { get; private set; }

	public int GoalRounds { get; private set; }

	public int LeftScore { get; private set; }

	public int RightScore { get; private set; }

	public int DisplayedSeconds { get; private set; }

	private void Start()
	{
		art = CFNanoOriginalHudArt.Load();
		if (!art || !art.topBoard || !art.topMiddleDigits || !art.topMiddleWhiteDigits || !art.topSmallDigits)
		{
			base.enabled = false;
			return;
		}
		Canvas canvas = CFGameUI.Canvas("CF original Nano top scoreboard", 146, new Vector2(800f, 600f));
		canvas.transform.SetParent(base.transform, worldPositionStays: false);
		canvas.pixelPerfect = true;
		canvas.GetComponent<CanvasScaler>().uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
		RectTransform rectTransform = CFGameUI.Rect("GOALSCORE_NANO", canvas.transform, new Vector2(-125f, -3f), new Vector2(245f, 35f));
		Vector2 anchorMin = (rectTransform.anchorMax = new Vector2(0.5f, 1f));
		rectTransform.anchorMin = anchorMin;
		rectTransform.pivot = new Vector2(0f, 1f);
		plate = rectTransform.gameObject.AddComponent<RawImage>();
		plate.texture = art.topBoard.texture;
		plate.raycastTarget = false;
		plate.uvRect = new Rect(0f, 29f / 64f, 0.95703125f, 35f / 64f);
		left = new NativeNumber(rectTransform, "Human or zombie wins", new Vector2(-49f, -5f), art.topMiddleWhiteDigits, 14f, 14f, 10f);
		right = new NativeNumber(rectTransform, "Opponent wins", new Vector2(54.5f, -5f), art.topMiddleWhiteDigits, 14f, 14f, 10f);
		round = new NativeNumber(rectTransform, "Current round", new Vector2(-12.5f, -5f), art.topMiddleDigits, 14f, 14f, 10f);
		target = new NativeNumber(rectTransform, "Goal rounds", new Vector2(17.5f, -5f), art.topMiddleDigits, 14f, 14f, 10f);
		minutes = new NativeNumber(rectTransform, "Native timer minutes", new Vector2(-10.5f, -25f), art.topSmallDigits, 9f, 9f, 7f, null, 0f);
		seconds = new NativeNumber(rectTransform, "Native timer seconds", new Vector2(17.5f, -25f), art.topSmallDigits, 9f, 9f, 7f, null, 0f);
	}

	private void LateUpdate()
	{
		if ((bool)plate && (bool)mode && (bool)mode.PlayerActor)
		{
			bool zombie = mode.PlayerActor.Zombie;
			plate.texture = ((zombie && (bool)art.topBoardZombie) ? art.topBoardZombie : art.topBoard).texture;
			LeftScore = (zombie ? mode.ZombieWins : mode.HumanWins);
			RightScore = (zombie ? mode.HumanWins : mode.ZombieWins);
			DisplayedSeconds = Mathf.CeilToInt(mode.Remaining);
			CurrentRound = Mathf.Min(mode.HumanWins + mode.ZombieWins + 1, mode.config.rounds);
			GoalRounds = mode.config.rounds;
			left.Set(LeftScore);
			right.Set(RightScore);
			round.Set(CurrentRound);
			target.Set(GoalRounds);
			minutes.Set(DisplayedSeconds / 60, pad: true);
			seconds.Set(DisplayedSeconds % 60, pad: true);
		}
	}
}
