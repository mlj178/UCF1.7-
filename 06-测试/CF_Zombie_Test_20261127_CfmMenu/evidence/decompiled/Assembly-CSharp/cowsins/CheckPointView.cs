using System.Collections;
using TMPro;
using UnityEngine;

namespace cowsins;

public class CheckPointView : MonoBehaviour
{
	public enum MeasureType
	{
		metres,
		kilometres,
		inches,
		feet,
		yards,
		miles
	}

	[Tooltip("Attach the text where you want the distance to be displayed")]
	[SerializeField]
	private TextMeshProUGUI text;

	[Tooltip("Select a measure unit among the following")]
	[SerializeField]
	private MeasureType measureType;

	[Tooltip("number of decimals to display")]
	[Range(0f, 10f)]
	[SerializeField]
	private int decimals;

	[Tooltip("How fast you want the text to display the new distance")]
	[SerializeField]
	private float updatePeriod;

	private Transform playerTransform;

	private readonly float[] ConversionFactors = new float[6] { 1f, 0.001f, 39.37f, 3.28084f, 1.09361f, 0.0006213712f };

	private readonly string[] UnitLabels = new string[6] { "m", "km", "inch", "feet", "yards", "miles" };

	private void Start()
	{
		playerTransform = GameObject.FindGameObjectWithTag("Player")?.transform;
		StartCoroutine(UpdateValue());
	}

	private IEnumerator UpdateValue()
	{
		WaitForSeconds wait = new WaitForSeconds(updatePeriod);
		while (true)
		{
			UpdateDistanceText();
			yield return wait;
		}
	}

	private void UpdateDistanceText()
	{
		string text = (Vector3.Distance(base.transform.position, playerTransform.position) * ConversionFactors[(int)measureType]).ToString($"F{decimals}") + UnitLabels[(int)measureType];
		if (this.text != null)
		{
			this.text.text = text;
		}
	}
}
