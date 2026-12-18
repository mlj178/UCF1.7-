using System.Text;
using TMPro;
using UnityEngine;

namespace cowsins;

public class GetGameInformation : MonoBehaviour, IHUDModule
{
	[Title("FPS", true, 0f)]
	public bool showFPS;

	public bool showAverageFrameRate;

	public bool showMaximumFrameRate;

	[SerializeField]
	[Range(0.01f, 1f)]
	private float fpsRefreshRate = 0.5f;

	[SerializeField]
	private TextMeshProUGUI fpsObject;

	[Title("Color", true, 0f)]
	[SerializeField]
	private Color appropriateValueColor;

	[SerializeField]
	private Color intermediateValueColor;

	[SerializeField]
	private Color badValueColor;

	private float fpsTimer;

	private float fps;

	private float avgFPS;

	private float maxFps;

	private int lastFrameIndex;

	private float[] frameDeltaTimeArray;

	private static readonly StringBuilder sb = new StringBuilder(128);

	public void Initialize(PlayerDependencies dependencies)
	{
		if (showFPS)
		{
			fpsTimer = fpsRefreshRate;
		}
		else
		{
			Object.Destroy(fpsObject);
		}
		frameDeltaTimeArray = new float[50];
	}

	private void Update()
	{
		if (!showFPS || frameDeltaTimeArray == null)
		{
			return;
		}
		frameDeltaTimeArray[lastFrameIndex] = Time.deltaTime;
		lastFrameIndex = (lastFrameIndex + 1) % frameDeltaTimeArray.Length;
		fps = CalculateFramerate();
		fpsTimer -= Time.deltaTime;
		if (fpsTimer <= 0f)
		{
			avgFPS = (float)Time.frameCount / Time.time;
			if (fps > maxFps)
			{
				maxFps = fps;
			}
			fpsTimer = fpsRefreshRate;
			sb.Clear();
			AppendFPS("Current FPS: ", fps);
			if (showAverageFrameRate)
			{
				AppendFPS("\nAvg FPS: ", avgFPS);
			}
			if (showMaximumFrameRate)
			{
				AppendFPS("\nMax FPS: ", maxFps);
			}
			fpsObject.text = sb.ToString();
		}
	}

	private float CalculateFramerate()
	{
		float num = 0f;
		float[] array = frameDeltaTimeArray;
		foreach (float num2 in array)
		{
			num += num2;
		}
		return (float)frameDeltaTimeArray.Length / num;
	}

	private void AppendFPS(string label, float fpsValue)
	{
		Color color = ((fpsValue < 15f) ? badValueColor : ((fpsValue < 45f) ? intermediateValueColor : appropriateValueColor));
		sb.Append(label).Append("<color=#");
		AppendColorHex(sb, color);
		sb.Append(">").Append(Mathf.RoundToInt(fpsValue)).Append("</color>");
	}

	private static void AppendColorHex(StringBuilder sb, Color color)
	{
		int b = (int)(color.r * 255f);
		int b2 = (int)(color.g * 255f);
		int b3 = (int)(color.b * 255f);
		AppendHexByte(sb, b);
		AppendHexByte(sb, b2);
		AppendHexByte(sb, b3);
	}

	private static void AppendHexByte(StringBuilder sb, int b)
	{
		sb.Append("0123456789ABCDEF"[(b >> 4) & 0xF]);
		sb.Append("0123456789ABCDEF"[b & 0xF]);
	}
}
