using UnityEngine;
using UnityEngine.UI;
using cowsins;

namespace CFBots;

public sealed class CFZombieSkillHUD : MonoBehaviour
{
	private sealed class Slot
	{
		public RawImage icon;

		public RawImage key;

		public Text timer;

		public Button button;
	}

	public CFNanoMode mode;

	private Canvas canvas;

	private GameObject root;

	private RawImage passive;

	private CFNanoActor current;

	private int type = -1;

	private Slot[] slots = new Slot[2];

	private void Start()
	{
		canvas = CFGameUI.Canvas("CF Zombie native skill icons", 152, new Vector2(800f, 600f));
		canvas.transform.SetParent(base.transform, worldPositionStays: false);
		canvas.GetComponent<CanvasScaler>().uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
		canvas.pixelPerfect = true;
		root = CFGameUI.Rect("Zombie skills", canvas.transform, Vector2.zero, Vector2.zero).gameObject;
		RectTransform component = root.GetComponent<RectTransform>();
		Vector2 vector = (component.pivot = Vector2.zero);
		Vector2 anchorMin = (component.anchorMax = vector);
		component.anchorMin = anchorMin;
		for (int i = 0; i < 2; i++)
		{
			int slot = i;
			RectTransform rectTransform = CFGameUI.Rect("Native zombie skill " + i, root.transform, new Vector2(106 + 34 * i, 100f), new Vector2(34f, 31f));
			anchorMin = (rectTransform.anchorMax = Vector2.zero);
			rectTransform.anchorMin = anchorMin;
			rectTransform.pivot = new Vector2(0f, 1f);
			RawImage rawImage = rectTransform.gameObject.AddComponent<RawImage>();
			Button button = rectTransform.gameObject.AddComponent<Button>();
			button.targetGraphic = rawImage;
			button.onClick.AddListener(delegate
			{
				current?.ZombieRuntime?.TrySkill(slot);
			});
			RectTransform rectTransform2 = CFGameUI.Rect("Original key", rectTransform, new Vector2(21f, -20f), new Vector2(14f, 13f));
			vector = (rectTransform2.pivot = new Vector2(0f, 1f));
			anchorMin = (rectTransform2.anchorMax = vector);
			rectTransform2.anchorMin = anchorMin;
			RawImage rawImage2 = rectTransform2.gameObject.AddComponent<RawImage>();
			rawImage2.raycastTarget = false;
			Text text = CFGameUI.Text("Cooldown", rectTransform, "", Vector2.zero, new Vector2(34f, 31f), 11);
			text.fontStyle = FontStyle.Bold;
			text.raycastTarget = false;
			Shadow shadow = text.gameObject.AddComponent<Shadow>();
			shadow.effectDistance = new Vector2(1f, -1f);
			shadow.effectColor = Color.black;
			slots[i] = new Slot
			{
				icon = rawImage,
				key = rawImage2,
				timer = text,
				button = button
			};
		}
		RectTransform rectTransform3 = CFGameUI.Rect("Native Demon glide passive", root.transform, new Vector2(174f, 100f), new Vector2(33f, 31f));
		anchorMin = (rectTransform3.anchorMax = Vector2.zero);
		rectTransform3.anchorMin = anchorMin;
		rectTransform3.pivot = new Vector2(0f, 1f);
		passive = rectTransform3.gameObject.AddComponent<RawImage>();
		passive.raycastTarget = false;
		root.SetActive(value: false);
	}

	private void LateUpdate()
	{
		if (!root || !mode)
		{
			return;
		}
		CFNanoActor playerActor = mode.PlayerActor;
		bool flag = (bool)playerActor && playerActor.Alive && playerActor.Zombie && playerActor.ZombieStage != null && !PauseMenu.isPaused && !(mode.GetComponent<CFZombieSelection>()?.SuppressGameplay ?? false);
		root.SetActive(flag);
		if (!flag)
		{
			return;
		}
		current = playerActor;
		CFZombieStage zombieStage = playerActor.ZombieStage;
		CFZombieRuntime zombieRuntime = playerActor.ZombieRuntime;
		passive.enabled = zombieStage.passiveIcon;
		passive.texture = zombieStage.passiveIcon;
		if ((bool)zombieStage.passiveIcon)
		{
			float num = 33f / (float)zombieStage.passiveIcon.width;
			passive.uvRect = new Rect(((object)zombieRuntime != null && zombieRuntime.Demon?.IsGliding == true) ? num : 0f, 0f, num, 1f);
		}
		for (int i = 0; i < 2; i++)
		{
			Slot slot = slots[i];
			CFZombieStage cFZombieStage = (((bool)zombieRuntime && zombieRuntime.UnityClassicTerminator) ? CFZombieCatalog.Load().Get(16) : zombieStage);
			Texture2D texture2D = ((cFZombieStage.icons != null && cFZombieStage.icons.Length > i) ? cFZombieStage.icons[i] : null);
			bool flag2 = (bool)texture2D && zombieStage.skillId >= 0 && (!zombieRuntime || !zombieRuntime.UnityClassicTerminator || i <= 0);
			slot.icon.gameObject.SetActive(flag2);
			if (flag2)
			{
				bool flag3 = zombieStage.resource == "RedNanoClassic";
				slot.icon.rectTransform.sizeDelta = (flag3 ? new Vector2(32f, 32f) : new Vector2(33f, 31f));
				slot.icon.texture = texture2D;
				slot.key.texture = ((zombieStage.keyIcons != null && zombieStage.keyIcons.Length > i) ? zombieStage.keyIcons[i] : null);
				if ((bool)zombieRuntime && zombieRuntime.UnityClassicTerminator)
				{
					slot.key.texture = CFNanoHeroSkillArt.Load()?.keyF;
				}
				slot.key.enabled = slot.key.texture;
				float num2 = (zombieRuntime ? zombieRuntime.Cooldown(i) : 0f);
				bool flag4 = (bool)zombieRuntime && zombieRuntime.Supports(i);
				bool flag5 = flag4 && num2 <= 0f && zombieRuntime.CanAct && (!CFQQDemonRework.IsReworkStage(zombieStage) || i != 0 || ((bool)zombieRuntime.Demon && zombieRuntime.Demon.DiveAvailable)) && (!zombieStage.resource.StartsWith("VoidTerminator") || i == 0 || zombieRuntime.HasWarpPoint);
				if (flag3 && i == 0)
				{
					slot.icon.texture = Resources.Load<Texture2D>("CFZombieHUD/" + (flag5 ? "Classic_GKEYACTIVE" : "Classic_GKEYNOTACTIVE"));
					slot.icon.uvRect = new Rect(0f, 0f, 1f, 1f);
					slot.key.enabled = false;
				}
				else
				{
					float width = ((texture2D.width == 68) ? (33f / (float)texture2D.width) : 0.5f);
					slot.icon.uvRect = new Rect((!flag5) ? 0f : ((texture2D.width == 68) ? (33f / (float)texture2D.width) : 0.5f), 0f, width, 1f);
				}
				slot.icon.color = (flag4 ? Color.white : new Color(0.6f, 0.6f, 0.6f));
				slot.button.interactable = flag5;
				slot.timer.text = ((i == 0 && zombieStage.skillId == 121 && (object)zombieRuntime != null && zombieRuntime.Viper?.BoxMaxCharges > 1 && num2 <= 0f) ? zombieRuntime.Viper.BoxCharges.ToString() : ((CFQQDemonRework.IsReworkStage(zombieStage) && i == 1 && (object)zombieRuntime != null && zombieRuntime.Demon?.DashMaxCharges > 1 && num2 <= 0f) ? zombieRuntime.Demon.DashCharges.ToString() : ((i == 1 && (object)zombieRuntime != null && zombieRuntime.Utility?.DreadCharging == true) ? (Mathf.RoundToInt(zombieRuntime.Utility.DreadCharge * 100f) + "%") : ((i == 1 && zombieStage.skillId == 125 && (object)zombieRuntime != null && zombieRuntime.Utility?.SweepEnergy < 0.99f) ? (Mathf.RoundToInt(zombieRuntime.Utility.SweepEnergy * 100f) + "%") : ((i == 0 && (object)zombieRuntime != null && zombieRuntime.Special?.Charging == true) ? (Mathf.RoundToInt(zombieRuntime.Special.Charge * 100f) + "%") : ((!flag4) ? "?" : ((num2 > 0f) ? Mathf.CeilToInt(num2).ToString() : "")))))));
			}
		}
		type = zombieStage.nanoType;
	}
}
