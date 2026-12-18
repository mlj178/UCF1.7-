using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace cowsins;

public class WeaponsInventoryUISlot : MonoBehaviour
{
	[SerializeField]
	private Image image;

	[SerializeField]
	private Sprite nullWeaponIndicator;

	[SerializeField]
	private TextMeshProUGUI numKeyText;

	private Weapon_SO weapon;

	private Vector3 initScale;

	private CanvasGroup canvasGroup;

	private void OnEnable()
	{
		initScale = base.transform.localScale;
		canvasGroup = GetComponent<CanvasGroup>();
	}

	public void GetImage()
	{
		image.sprite = ((weapon == null) ? nullWeaponIndicator : weapon.icon);
	}

	public void Select()
	{
		base.transform.localScale = initScale * 1.2f;
		canvasGroup.alpha = 1f;
	}

	public void Deselect()
	{
		base.transform.localScale = initScale;
		canvasGroup.alpha = 0.2f;
	}

	public void SetWeapon(Weapon_SO newWeapon)
	{
		weapon = newWeapon ?? null;
		GetImage();
	}

	public void Initialize(int index)
	{
		numKeyText.text = (index + 1).ToString();
	}
}
