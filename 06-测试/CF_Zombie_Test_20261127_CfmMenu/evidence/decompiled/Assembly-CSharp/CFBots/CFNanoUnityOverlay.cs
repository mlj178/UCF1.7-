using UnityEngine;
using UnityEngine.UI;
using cowsins;

namespace CFBots;

public sealed class CFNanoUnityOverlay : MonoBehaviour
{
	private RawImage[] images;

	private Rect[] uvs;

	private float clock;

	private void Start()
	{
		images = GetComponentsInChildren<RawImage>();
		uvs = new Rect[images.Length];
		for (int i = 0; i < images.Length; i++)
		{
			uvs[i] = images[i].uvRect;
		}
	}

	private void Update()
	{
		if (PauseMenu.isPaused)
		{
			return;
		}
		clock += Time.deltaTime;
		for (int i = 0; i < images.Length; i++)
		{
			if ((bool)images[i])
			{
				Rect uvRect = uvs[i];
				uvRect.y += clock * 0.25f;
				images[i].uvRect = uvRect;
			}
		}
	}
}
