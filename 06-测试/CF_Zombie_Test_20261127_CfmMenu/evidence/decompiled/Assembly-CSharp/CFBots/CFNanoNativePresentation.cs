using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using cowsins;

namespace CFBots;

public class CFNanoNativePresentation : MonoBehaviour
{
	private Image[] dashLayers;

	private float dashBegan = -10f;

	private bool wasDashing;

	private static readonly AnimationCurve dashAlpha0 = AnimationCurve.Linear(0f, 0f, 0.3f, 0.3f);

	private static readonly AnimationCurve dashAlpha1 = new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.3f, 0f), new Keyframe(0.6f, 0.8f), new Keyframe(0.9f, 0f));

	private Vector2 originalGaugePosition;

	private RectTransform boostGauge;

	private readonly Vector3[] damageCorners = new Vector3[4];

	public CFNanoMode mode;

	private Transform ui;

	private GameObject gauge;

	private GameObject final;

	private GameObject timer;

	private Text power;

	private Text heroes;

	private Text nanos;

	private Text timerText;

	private RawImage[] slots;

	private RawImage heroReadyPortrait;

	private readonly Dictionary<CFNanoSupply, GameObject> signs = new Dictionary<CFNanoSupply, GameObject>();

	private void AlignDamageGauge()
	{
		if (!boostGauge && (bool)mode.AIBoost && (bool)mode.AIBoost.Canvas)
		{
			boostGauge = mode.AIBoost.Canvas.transform.Find("Original AI energy gauge") as RectTransform;
		}
		if ((bool)boostGauge && slots != null && slots.Length != 0)
		{
			slots[slots.Length - 1].rectTransform.GetWorldCorners(damageCorners);
			float x = damageCorners[0].x;
			(heroReadyPortrait.gameObject.activeSelf ? heroReadyPortrait.rectTransform : slots[0].rectTransform).GetWorldCorners(damageCorners);
			float num = damageCorners[2].x;
			if (!heroReadyPortrait.gameObject.activeSelf)
			{
				num -= (damageCorners[2].x - damageCorners[1].x) * 0.3125f;
			}
			slots[0].rectTransform.GetWorldCorners(damageCorners);
			float num2 = damageCorners[1].y - (damageCorners[1].y - damageCorners[0].y) * (43f / 64f) * 0.5f;
			float y = boostGauge.TransformPoint(new Vector3(0f, -22f, 0f)).y;
			gauge.transform.position += new Vector3(ui.position.x - (x + num) * 0.5f, y - num2, 0f);
		}
	}

	private T Node<T>(GameObject root, int id) where T : Component
	{
		return root.GetComponentsInChildren<CFNanoNativeNode>(includeInactive: true).First((CFNanoNativeNode n) => n.sourceID == id).GetComponent<T>();
	}

	private void Start()
	{
		CFNanoNativeAssets native = mode.Native;
		if ((bool)native)
		{
			Canvas canvas = CFGameUI.Canvas("Native CF Nano HUD", 139, new Vector2(800f, 600f));
			canvas.transform.SetParent(base.transform, worldPositionStays: false);
			canvas.GetComponent<CanvasScaler>().uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
			ui = canvas.transform;
			dashLayers = new Image[2];
			for (int i = 0; i < 2; i++)
			{
				dashLayers[i] = CFGameUI.Image("Source Hero speed layer " + i, ui, Vector2.zero, new Vector2(Screen.width, Screen.height), Color.clear, mode.assets.ScreenOverlay("PVScreenHeroSpeedup_" + i));
				dashLayers[i].raycastTarget = false;
				RectTransform rectTransform = dashLayers[i].rectTransform;
				rectTransform.anchorMin = Vector2.zero;
				rectTransform.anchorMax = Vector2.one;
				Vector2 offsetMin = (rectTransform.offsetMax = Vector2.zero);
				rectTransform.offsetMin = offsetMin;
			}
			gauge = Object.Instantiate(native.humanGauge, ui, worldPositionStays: false);
			originalGaugePosition = gauge.GetComponent<RectTransform>().anchoredPosition;
			final = Object.Instantiate(native.finalBattle, ui, worldPositionStays: false);
			timer = Object.Instantiate(native.supplyTimer, ui, worldPositionStays: false);
			power = Node<Text>(gauge, 4490);
			heroes = Node<Text>(final, 4534);
			nanos = Node<Text>(final, 4520);
			timerText = Node<Text>(timer, 5859);
			heroReadyPortrait = Node<RawImage>(gauge, 4495);
			heroReadyPortrait.gameObject.SetActive(value: false);
			RawImage rawImage = Node<RawImage>(gauge, 4488);
			slots = new RawImage[10];
			slots[0] = rawImage;
			for (int j = 1; j < slots.Length; j++)
			{
				slots[j] = Object.Instantiate(rawImage, rawImage.transform.parent, worldPositionStays: false);
				slots[j].rectTransform.anchoredPosition = rawImage.rectTransform.anchoredPosition + Vector2.left * (j * 22);
			}
		}
	}

	private void LateUpdate()
	{
		if (!ui || !mode.PlayerActor)
		{
			return;
		}
		CFNanoNativeAssets native = mode.Native;
		CFNanoActor playerActor = mode.PlayerActor;
		bool flag = Keyboard.current != null && Keyboard.current.tabKey.isPressed;
		bool flag2 = mode.GetComponent<CFNanoHeroSelection>()?.IsOpen ?? false;
		bool flag3 = mode.Fighting && playerActor.Alive && !flag && !flag2;
		bool flag4 = flag3 && playerActor.Role == CFNanoRole.Hero && Time.time < playerActor.SpeedUntil;
		if (flag4 && !wasDashing)
		{
			dashBegan = Time.time;
		}
		wasDashing = flag4;
		float num = Time.time - dashBegan;
		for (int i = 0; i < 2; i++)
		{
			float a = 0f;
			if (flag4 && num >= 0f && num < 0.9f)
			{
				a = ((i != 0) ? ((num < 0.3f) ? 0f : ((num < 0.6f) ? Mathf.Lerp(0f, 0.8f, (num - 0.3f) / 0.3f) : Mathf.Lerp(0.8f, 0f, (num - 0.6f) / 0.3f))) : ((num < 0.3f) ? Mathf.Lerp(0f, 0.3f, num / 0.3f) : ((num < 0.6f) ? Mathf.Lerp(0.3f, 0f, (num - 0.3f) / 0.3f) : 0f)));
			}
			dashLayers[i].color = new Color(1f, 1f, 1f, a);
			dashLayers[i].transform.localScale = Vector3.one * ((i == 0 && num < 0.3f) ? Mathf.Lerp(1.2f, 1.1f, Mathf.Clamp01((num - 0.1f) / 0.2f)) : ((i == 0) ? 1.1f : 1f));
		}
		gauge.SetActive(flag3 && !playerActor.Zombie && playerActor.Role == CFNanoRole.Soldier);
		gauge.GetComponent<RectTransform>().anchoredPosition = originalGaugePosition;
		gauge.transform.localScale = Vector3.one;
		heroReadyPortrait.gameObject.SetActive(flag3 && playerActor.CanChooseHero);
		AlignDamageGauge();
		power.text = "SÁT THƯƠNG " + Mathf.RoundToInt(mode.HumanMultiplier * ((Time.time < playerActor.DamageBonusUntil) ? 1.5f : 1f) * CFAIZombieBoost.DamageFor(playerActor) * 100f) + "%";
		int num2 = Mathf.Clamp(Mathf.RoundToInt(mode.config.originalRules ? ((mode.HumanMultiplier - 3.4f) / 3.2f * 10f) : ((mode.HumanMultiplier - mode.config.humanDamage) / 0.75f * 10f)), 0, 10);
		for (int j = 0; j < slots.Length; j++)
		{
			slots[j].texture = ((j < num2) ? native.slotOn : native.slotOff);
		}
		final.SetActive(mode.HeroReady && playerActor.Alive && !flag && !flag2);
		heroes.text = mode.Humans.ToString();
		nanos.text = mode.LivingZombies.ToString();
		timer.SetActive(flag3 && mode.config.supplies);
		timerText.text = Mathf.CeilToInt(mode.SupplySeconds) + "s";
		KeyValuePair<CFNanoSupply, GameObject>[] array = signs.ToArray();
		for (int k = 0; k < array.Length; k++)
		{
			KeyValuePair<CFNanoSupply, GameObject> keyValuePair = array[k];
			if (!keyValuePair.Key)
			{
				Object.Destroy(keyValuePair.Value);
				signs.Remove(keyValuePair.Key);
			}
		}
		Camera mainCamera = playerActor.Player.GetComponent<WeaponController>().MainCamera;
		foreach (CFNanoSupply supply in mode.Supplies)
		{
			if ((bool)supply)
			{
				if (!signs.TryGetValue(supply, out var value))
				{
					Image image = CFGameUI.Image("Native supply projection", ui, Vector2.zero, new Vector2(42f, 42f), Color.white, supply.Red ? native.zombieSign : native.humanSign);
					image.preserveAspect = true;
					image.raycastTarget = false;
					value = image.gameObject;
					CFGameUI.Text("Distance", value.transform, "", new Vector2(0f, -25f), new Vector2(90f, 18f), 12);
					signs[supply] = value;
				}
				Vector3 vector = mainCamera.WorldToScreenPoint(supply.transform.position + Vector3.up * 1.5f);
				bool flag5 = flag3 && supply.Red == playerActor.Zombie && vector.z > 0f && vector.x > 0f && vector.x < (float)Screen.width && vector.y > 0f && vector.y < (float)Screen.height;
				value.SetActive(flag5);
				if (flag5)
				{
					value.transform.position = new Vector3(vector.x, vector.y, 0f);
					value.GetComponentInChildren<Text>().text = Mathf.RoundToInt(Vector3.Distance(playerActor.transform.position, supply.transform.position)) + " m";
				}
			}
		}
	}
}
