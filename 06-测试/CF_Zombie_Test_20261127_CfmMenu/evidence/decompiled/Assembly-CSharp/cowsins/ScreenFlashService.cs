using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace cowsins;

public class ScreenFlashService : MonoBehaviour
{
	[Tooltip("Image overlay used for damage/heal/collect screen flashes")]
	[SerializeField]
	private Image effectImage;

	[SerializeField]
	private float fadeOutTime = 4f;

	private Coroutine _fadeCoroutine;

	public void Flash(Color color)
	{
		if (!(effectImage == null))
		{
			effectImage.color = color;
			if (_fadeCoroutine != null)
			{
				StopCoroutine(_fadeCoroutine);
			}
			_fadeCoroutine = StartCoroutine(FadeOut());
		}
	}

	private IEnumerator FadeOut()
	{
		if (!(effectImage == null))
		{
			while (effectImage.color.a > 0f)
			{
				effectImage.color -= new Color(0f, 0f, 0f, Time.deltaTime * fadeOutTime);
				yield return null;
			}
			_fadeCoroutine = null;
		}
	}
}
