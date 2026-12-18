using UnityEngine;
using UnityEngine.InputSystem;

namespace cowsins;

public class UISway : MonoBehaviour
{
	[SerializeField]
	private float amount;

	[SerializeField]
	private float speed;

	private RectTransform rect;

	private void Start()
	{
		rect = GetComponent<RectTransform>();
	}

	private void Update()
	{
		if (Mouse.current != null)
		{
			rect.localPosition = Vector3.Lerp(rect.localPosition, (Vector3)((-Mouse.current.position.ReadValue() + new Vector2(Screen.width / 2, Screen.height / 2)) * amount / 100f), Time.deltaTime * speed);
		}
	}
}
