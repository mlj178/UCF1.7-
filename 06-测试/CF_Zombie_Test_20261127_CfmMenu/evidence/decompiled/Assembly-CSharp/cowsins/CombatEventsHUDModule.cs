using System;
using TMPro;
using UnityEngine;

namespace cowsins;

public class CombatEventsHUDModule : MonoBehaviour, IHUDModule
{
	[SerializeField]
	private Hitmarker hitmarker;

	[Title("Killfeed", true, 0f)]
	[Tooltip("An object showing death events will be displayed on kill")]
	[SerializeField]
	private bool displayEvents;

	[Tooltip("UI element which contains the killfeed. Where the kilfeed object will be instantiated and parented to")]
	[SerializeField]
	private GameObject killfeedContainer;

	[Tooltip("Object to spawn")]
	[SerializeField]
	private GameObject killfeedObject;

	[SerializeField]
	private string killfeedMessage;

	[Title("Damage Pop Ups", true, 0f)]
	[Tooltip("Add a pop up showing the damage that has been dealt. Recommendation: use the already made pop up included in this package. ")]
	[SerializeField]
	private GameObject damagePopUp;

	[Tooltip("Horizontal randomness variation")]
	[SerializeField]
	private float xVariation;

	[Tooltip("Vertical offset for the damage pop up")]
	[SerializeField]
	private float yOffset;

	[SerializeField]
	private bool useDynamicColorScheme;

	[SerializeField]
	private Color healthColor = Color.white;

	[SerializeField]
	private Color shieldColor = Color.blue;

	[SerializeField]
	private Color critColor = Color.red;

	public void Initialize(PlayerDependencies dependencies)
	{
		UIEvents.onEnemyHit = (Action<bool, bool, Vector3, float, bool>)Delegate.Combine(UIEvents.onEnemyHit, new Action<bool, bool, Vector3, float, bool>(Hitmarker));
		UIEvents.onEnemyKilled = (Action<string>)Delegate.Combine(UIEvents.onEnemyKilled, new Action<string>(AddKillfeed));
	}

	private void OnDestroy()
	{
		UIEvents.onEnemyHit = (Action<bool, bool, Vector3, float, bool>)Delegate.Remove(UIEvents.onEnemyHit, new Action<bool, bool, Vector3, float, bool>(Hitmarker));
		UIEvents.onEnemyKilled = (Action<string>)Delegate.Remove(UIEvents.onEnemyKilled, new Action<string>(AddKillfeed));
	}

	public void AddKillfeed(string name)
	{
		if (displayEvents && !(killfeedContainer == null) && !(killfeedObject == null))
		{
			GameObject fromPool = PoolManager.Instance.GetFromPool(killfeedObject, base.transform.position, Quaternion.identity);
			fromPool.transform.SetParent(killfeedContainer.transform);
			fromPool.transform.GetChild(0).Find("Text").GetComponent<TextMeshProUGUI>()
				.text = killfeedMessage + " " + name;
		}
	}

	public void Hitmarker(bool headshot, bool damagePopUpParam, Vector3 position, float damage, bool isShield)
	{
		if (hitmarker != null)
		{
			hitmarker.Play(headshot);
		}
		if (damagePopUpParam)
		{
			AddDamagePopUp(position, damage, isShield, headshot);
		}
	}

	public void AddDamagePopUp(Vector3 position, float damage, bool isShield, bool isHeadshot = false)
	{
		if (damagePopUp == null)
		{
			return;
		}
		float x = UnityEngine.Random.Range(0f - xVariation, xVariation);
		Vector3 position2 = position + new Vector3(x, yOffset, 0f);
		GameObject fromPool = PoolManager.Instance.GetFromPool(damagePopUp, position2, Quaternion.identity, 0.4f);
		if (fromPool == null)
		{
			return;
		}
		TMP_Text component = fromPool.transform.GetChild(0).GetComponent<TMP_Text>();
		if (damage / (float)Mathf.FloorToInt(damage) == 1f)
		{
			component.text = damage.ToString("F0");
		}
		else
		{
			component.text = damage.ToString("F1");
		}
		if (useDynamicColorScheme)
		{
			if (isHeadshot)
			{
				component.color = critColor;
			}
			else
			{
				component.color = (isShield ? shieldColor : healthColor);
			}
		}
	}
}
