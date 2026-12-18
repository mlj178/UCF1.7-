using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace cowsins;

public class PointCapture : Trigger
{
	[Serializable]
	public class PointCaptureEvents
	{
		public UnityEvent OnCapture;
	}

	public PointCaptureEvents captureEvents;

	[Tooltip(" how fast the point will be captured ")]
	[SerializeField]
	private float captureSpeed;

	[Tooltip(" If true, progress will gradually be lost when player leaves the point ")]
	public bool loseProgressIfNotCapturing;

	[Tooltip(" Speed of progress loss ")]
	[SerializeField]
	private float losingProgressCaptureSpeed;

	private bool beingCaptured;

	private bool captured;

	[SaveField]
	private float progress;

	private GameObject ui;

	private void Start()
	{
		progress = 0f;
		captured = false;
	}

	private void Update()
	{
		if (!beingCaptured && progress > 0f && loseProgressIfNotCapturing)
		{
			progress -= Time.deltaTime * losingProgressCaptureSpeed;
		}
	}

	public override void TriggerStay(Collider other)
	{
		if (!captured)
		{
			if (!beingCaptured && ui == null)
			{
				ui = UnityEngine.Object.Instantiate(Resources.Load("PointCaptureUI")) as GameObject;
			}
			beingCaptured = true;
			progress += Time.deltaTime * captureSpeed;
			if (progress >= 100f)
			{
				captured = true;
				OnCapture();
			}
		}
		if (!(ui == null))
		{
			ui.transform.Find("Progress").GetComponent<Slider>().value = progress;
		}
	}

	public override void TriggerExit(Collider other)
	{
		if (!captured)
		{
			beingCaptured = false;
			UnityEngine.Object.Destroy(ui.gameObject);
		}
	}

	public virtual void OnCapture()
	{
		captureEvents.OnCapture.Invoke();
		Debug.Log("You captured the point!");
		UnityEngine.Object.Destroy(ui);
		UnityEngine.Object.Destroy(base.gameObject);
	}
}
