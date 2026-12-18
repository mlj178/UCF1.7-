using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using cowsins;

namespace CFBots;

public sealed class CFNanoUnityRuleHUD : MonoBehaviour
{
	public CFNanoMode mode;

	private Canvas canvas;

	private GameObject attributes;

	private GameObject skill;

	private Image nano;

	private Image human;

	private Text nanoText;

	private Text humanText;

	private Text cooldown;

	private CanvasGroup skillGroup;

	private bool shieldKind;

	private int shownNano = -1;

	private int shownHuman = -1;

	private Sprite nanoSprite;

	private Sprite humanSprite;

	private void Start()
	{
		canvas = CFGameUI.Canvas("Unity Nano4T rules HUD", 147, new Vector2(800f, 600f));
		canvas.transform.SetParent(base.transform, worldPositionStays: false);
		GameObject gameObject = CFNanoUnityFxAssets.Load()?.Find("UnityAttributeHUD");
		if (!gameObject)
		{
			return;
		}
		attributes = Object.Instantiate(gameObject, canvas.transform, worldPositionStays: false);
		nano = CFNanoUnityAttach.Bone(attributes.transform, "Buff_Nano")?.GetComponent<Image>();
		human = CFNanoUnityAttach.Bone(attributes.transform, "Buff_Human")?.GetComponent<Image>();
		nanoText = (nano ? nano.GetComponentInChildren<Text>() : null);
		humanText = (human ? human.GetComponentInChildren<Text>() : null);
		string[] array = new string[4] { "Buff_Battle", "BattleTipBG", "BattleBuffIcon", "Timer_BG" };
		foreach (string text in array)
		{
			Transform transform = CFNanoUnityAttach.Bone(attributes.transform, text);
			if ((bool)transform)
			{
				transform.gameObject.SetActive(value: false);
			}
		}
	}

	private void LateUpdate()
	{
		if (!mode || !canvas)
		{
			return;
		}
		CFNanoActor playerActor = mode.PlayerActor;
		CFNanoUnityRoundRules unityRules = mode.UnityRules;
		bool flag = mode.config.originalRules && (bool)playerActor && !PauseMenu.isPaused;
		canvas.gameObject.SetActive(flag);
		if (!flag)
		{
			return;
		}
		if ((bool)attributes)
		{
			attributes.SetActive(value: true);
			if (shownNano != unityRules.NanoAttribute || shownHuman != unityRules.HumanAttribute)
			{
				shownNano = unityRules.NanoAttribute;
				shownHuman = unityRules.HumanAttribute;
				Bind(nano, nanoText, shownNano, ref nanoSprite);
				Bind(human, humanText, shownHuman, ref humanSprite);
			}
		}
		bool flag2 = playerActor.Alive && unityRules.SharedShield(playerActor);
		bool flag3 = playerActor.Alive && unityRules.SharedSprint(playerActor);
		if (!flag2 && !flag3)
		{
			if ((bool)skill)
			{
				skill.SetActive(value: false);
			}
			return;
		}
		if (!skill || shieldKind != flag2)
		{
			if ((bool)skill)
			{
				Object.Destroy(skill);
			}
			shieldKind = flag2;
			GameObject gameObject = CFNanoUnityFxAssets.Load()?.Find(flag2 ? "UnityGoldShieldButton" : "UnitySPAgentButton");
			if (!gameObject)
			{
				return;
			}
			skill = Object.Instantiate(gameObject, canvas.transform, worldPositionStays: false);
			RectTransform component = skill.GetComponent<RectTransform>();
			Vector2 anchorMin = (component.anchorMax = Vector2.zero);
			component.anchorMin = anchorMin;
			component.pivot = new Vector2(0f, 1f);
			component.anchoredPosition = new Vector2(178f, 100f);
			component.sizeDelta = new Vector2(33f, 31f);
			skillGroup = skill.AddComponent<CanvasGroup>();
			skillGroup.blocksRaycasts = false;
			cooldown = CFGameUI.Text("Original skill cooldown", component, "", Vector2.zero, new Vector2(33f, 31f), 11);
			cooldown.raycastTarget = false;
			CFGameUI.Text("Original skill key", component, flag2 ? "H" : "WW", new Vector2(20f, -20f), new Vector2(20f, 14f), 10).raycastTarget = false;
		}
		skill.SetActive(value: true);
		float num = unityRules.SharedCooldown(playerActor);
		skillGroup.alpha = ((num > 0f) ? 0.55f : 1f);
		cooldown.text = ((num > 0f) ? Mathf.CeilToInt(num).ToString() : "");
	}

	private static void Bind(Image image, Text label, int id, ref Sprite sprite)
	{
		if (!image)
		{
			return;
		}
		CFNanoUnityFxAssets.Attribute attribute = CFNanoUnityFxAssets.Load()?.attributes.FirstOrDefault((CFNanoUnityFxAssets.Attribute x) => x.id == id);
		if (attribute == null)
		{
			image.enabled = false;
			return;
		}
		image.enabled = true;
		if ((bool)sprite)
		{
			Object.Destroy(sprite);
		}
		sprite = Sprite.Create(attribute.icon, new Rect(0f, 0f, attribute.icon.width, attribute.icon.height), new Vector2(0.5f, 0.5f), 100f);
		image.sprite = sprite;
		if ((bool)label)
		{
			label.text = attribute.name;
		}
	}

	private void OnDestroy()
	{
		if ((bool)nanoSprite)
		{
			Object.Destroy(nanoSprite);
		}
		if ((bool)humanSprite)
		{
			Object.Destroy(humanSprite);
		}
		if ((bool)canvas)
		{
			Object.Destroy(canvas.gameObject);
		}
	}
}
