using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace cowsins;

public class Compass : MonoBehaviour, IHUDModule
{
	[SerializeField]
	private Transform cam;

	[SerializeField]
	private TextMeshProUGUI compassText;

	[SerializeField]
	private GameObject compassElementIcon;

	private List<CompassElement> compassElements = new List<CompassElement>();

	private RawImage compass;

	private int lastAngleDisplayed = -1;

	public static Action OnCompassUpdated;

	private static Compass _instance;

	public static Compass Instance
	{
		get
		{
			return _instance;
		}
		set
		{
			_instance = value;
			OnCompassUpdated?.Invoke();
		}
	}

	public void Initialize(PlayerDependencies dependencies)
	{
	}

	private void Awake()
	{
		if (Instance == null)
		{
			Instance = this;
		}
		compass = GetComponent<RawImage>();
	}

	private void OnDestroy()
	{
		if (Instance == this)
		{
			Instance = null;
		}
	}

	private void Update()
	{
		float y = cam.eulerAngles.y;
		compass.uvRect = new Rect(y / 360f, 0f, 1f, 1f);
		int num = Mathf.RoundToInt(y);
		if (num != lastAngleDisplayed)
		{
			lastAngleDisplayed = num;
			compassText.SetText("{0}", num);
		}
		foreach (CompassElement compassElement in compassElements)
		{
			compassElement.image.rectTransform.anchoredPosition = GetElementPositionInCompass(compassElement);
		}
	}

	public void AddCompassElement(CompassElement element)
	{
		GameObject gameObject = UnityEngine.Object.Instantiate(compassElementIcon, compass.transform);
		element.image = gameObject.transform.GetChild(0).GetComponent<Image>();
		element.image.sprite = element.icon;
		compassElements.Add(element);
	}

	public void RemoveCompassElement(CompassElement element)
	{
		compassElements.Remove(element);
		if (element.image != null)
		{
			UnityEngine.Object.Destroy(element.image.transform.parent.gameObject);
			element.image = null;
		}
	}

	private Vector2 GetElementPositionInCompass(CompassElement element)
	{
		Vector2 vector = new Vector2(cam.position.x, cam.position.z);
		return new Vector2(Vector2.SignedAngle(to: new Vector2(cam.forward.x, cam.forward.z), from: element.GetVector2Pos() - vector) * compass.rectTransform.rect.width / 360f, 0f);
	}
}
