using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CFBots;

[DefaultExecutionOrder(1310)]
public sealed class CFNanoOriginalDamageHUD : MonoBehaviour
{
	private class Flight
	{
		public RawImage image;

		public float born;

		public float cancelAt = -100f;

		public Vector3 start;

		public Vector3 end;

		public int slot;

		public bool active;
	}

	private class Merge
	{
		public RawImage image;

		public Vector3 start;

		public Vector3 end;

		public float born;

		public float alpha;

		public bool active;
	}

	public struct Motion
	{
		public float fraction;

		public float scale;

		public float alpha;

		public Motion(float p, float s, float a)
		{
			fraction = p;
			scale = s;
			alpha = a;
		}
	}

	public struct MeterFXMotion
	{
		public Vector2 scale;

		public float alpha;

		public MeterFXMotion(Vector2 s, float a)
		{
			scale = s;
			alpha = a;
		}
	}

	public CFNanoMode mode;

	private GameObject awardRoot;

	private RawImage awardBG;

	private RawImage awardFx;

	private Text awardValue;

	private Text awardDamage;

	private CFNanoOriginalDamageFont numbers;

	private Text meter;

	private Text title;

	private RawImage meterFx;

	private float meterRemainder;

	private float meterPulseAt = -100f;

	private CFNanoOriginalHudArt art;

	private RawImage[] slots;

	private CanvasGroup group;

	private RawImage collect;

	private AudioSource sound;

	private readonly List<Flight> flights = new List<Flight>();

	private readonly List<Merge> merges = new List<Merge>();

	private float[] landed = new float[5];

	private bool[] visible = new bool[5];

	private int small;

	private int pending;

	private float carry;

	private float awardAt = -100f;

	private float popupBlockedUntil;

	private float stackFadeAt = -100f;

	private Vector3 goal;

	private Vector3 collectStart;

	private Transform goalAnchor;

	private bool collecting;

	public bool AwardVisible
	{
		get
		{
			if ((bool)awardRoot)
			{
				return awardRoot.activeSelf;
			}
			return false;
		}
	}

	public bool MeterFxVisible
	{
		get
		{
			if ((bool)meterFx)
			{
				return meterFx.gameObject.activeSelf;
			}
			return false;
		}
	}

	public int DisplayedMeter => Mathf.FloorToInt(meterRemainder / 100f) * 100;

	public int ActiveNumbers => numbers?.ActiveCount ?? 0;

	public int EmittedNumbers => numbers?.EmittedCount ?? 0;

	public bool NumberAtlasAvailable
	{
		get
		{
			if (numbers != null)
			{
				return numbers.Available;
			}
			return false;
		}
	}

	public int SmallCount => small;

	public bool FiveHundredVisible => visible[0];

	public int AwardSoundCount { get; private set; }

	public int ActiveFlights
	{
		get
		{
			int num = (collecting ? 1 : 0);
			foreach (Flight flight in flights)
			{
				if (flight.active)
				{
					num++;
				}
			}
			foreach (Merge merge in merges)
			{
				if (merge.active)
				{
					num++;
				}
			}
			return num;
		}
	}

	public bool FeedbackVisible
	{
		get
		{
			if (ActiveNumbers <= 0 && ActiveFlights <= 0 && !collecting)
			{
				return Time.time - awardAt < 1.3f;
			}
			return true;
		}
	}

	public static Motion HundredMotion(float t)
	{
		if (t < 0.12f)
		{
			float num = Mathf.Clamp01(t / 0.12f);
			return new Motion(0.6f * num, Mathf.Lerp(0.4f, 1.3f, num), Mathf.Lerp(0.5f, 0.8f, num));
		}
		if (t < 0.19f)
		{
			return new Motion(0.6f, 1.3f, 0.8f);
		}
		float t2 = Mathf.Clamp01((t - 0.19f) / 0.1f);
		return new Motion(Mathf.Lerp(0.6f, 1f, t2), Mathf.Lerp(1.3f, 0.4f, t2), Mathf.Lerp(0.8f, 0.5f, t2));
	}

	private RawImage Raw(Transform ui, string name, Vector2 size, Texture tex)
	{
		RawImage rawImage = CFGameUI.Rect(name, ui, Vector2.zero, size).gameObject.AddComponent<RawImage>();
		rawImage.texture = tex;
		rawImage.raycastTarget = false;
		rawImage.material = CFNanoCombatArt.Load().additive;
		rawImage.gameObject.SetActive(value: false);
		return rawImage;
	}

	public void Initialize(CFNanoMode owner, RawImage[] nativeSlots, Transform destination)
	{
		mode = owner;
		slots = nativeSlots;
		goalAnchor = destination;
		goal = destination.position;
		art = CFNanoOriginalHudArt.Load();
		Canvas canvas = CFGameUI.Canvas("CF original 100 500 1000 damage effects", 143, new Vector2(800f, 600f));
		canvas.transform.SetParent(base.transform, worldPositionStays: false);
		canvas.GetComponent<CanvasScaler>().uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
		canvas.pixelPerfect = true;
		group = canvas.gameObject.AddComponent<CanvasGroup>();
		group.blocksRaycasts = false;
		group.interactable = false;
		numbers = new CFNanoOriginalDamageFont(canvas.transform);
		title = CFGameUI.Text("Static_DamageMeter_Title", canvas.transform, "Sát thương", Vector2.zero, new Vector2(84f, 16f), 11, TextAnchor.MiddleRight);
		title.fontStyle = FontStyle.Bold;
		title.color = new Color32(byte.MaxValue, 144, 0, byte.MaxValue);
		PlaceMeter(title.rectTransform, 705f, 488f, 84f, 16f);
		meter = CFGameUI.Text("Static_DamageMeter_Damage", canvas.transform, "0", Vector2.zero, new Vector2(38f, 22f), 16, TextAnchor.MiddleRight);
		PlaceMeter(meter.rectTransform, 751f, 501f, 38f, 22f);
		meter.rectTransform.pivot = new Vector2(1f, 0.25f);
		meter.rectTransform.anchoredPosition = new Vector2(-11f, 82.5f);
		meterFx = Raw(canvas.transform, "Image_DamageMeter_Fx", new Vector2(68f, 32f), Resources.Load<Texture2D>("CFNanoDamageFont/DamageMeter_Fx"));
		RectTransform rectTransform = meterFx.rectTransform;
		Vector2 anchorMin = (meterFx.rectTransform.anchorMax = new Vector2(1f, 0f));
		rectTransform.anchorMin = anchorMin;
		meterFx.rectTransform.pivot = new Vector2(0.5f, 0.5f);
		meterFx.rectTransform.anchoredPosition = new Vector2(-27f, 86f);
		for (int i = 0; i < 5; i++)
		{
			flights.Add(new Flight
			{
				image = Raw(canvas.transform, "Original 100 damage star " + i, new Vector2(54f, 54f), art.damageStar)
			});
			landed[i] = -100f;
			slots[i].texture = ((i == 0) ? art.damage500 : art.damage100);
			slots[i].color = Color.clear;
		}
		for (int j = 0; j < 4; j++)
		{
			merges.Add(new Merge
			{
				image = Raw(canvas.transform, "Original 500 merge " + j, new Vector2(56f, 50f), art.damage100)
			});
		}
		collect = Raw(canvas.transform, "Original 1000 collect", new Vector2(56f, 50f), art.damageCollect);
		BuildAward(canvas.transform);
		sound = base.gameObject.AddComponent<AudioSource>();
		sound.playOnAwake = false;
		sound.spatialBlend = 0f;
	}

	private void BuildAward(Transform canvas)
	{
		awardRoot = CFGameUI.Rect("NANO4ABILITY_DAMAGEMETER_KILL", canvas, Vector2.zero, Vector2.zero).gameObject;
		awardBG = At("Image_DamageMeter_Kill_BG", 303f, 375f, 194f, 39f).gameObject.AddComponent<RawImage>();
		awardBG.raycastTarget = false;
		awardBG.texture = Resources.Load<Texture2D>("CFNanoKill/DamageMeter_Kill_Bg");
		awardValue = CFGameUI.Text("Static_DamageMeter_Kill_Kill", awardRoot.transform, "", Vector2.zero, new Vector2(123f, 20f), 14);
		awardValue.rectTransform.anchoredPosition = new Vector2(10.5f, -87f);
		awardValue.fontStyle = FontStyle.Bold;
		awardValue.color = new Color32(byte.MaxValue, 192, 0, byte.MaxValue);
		awardDamage = CFGameUI.Text("Static_DamageMeter_Kill_Damage", awardRoot.transform, "", Vector2.zero, new Vector2(63f, 14f), 9);
		awardDamage.rectTransform.anchoredPosition = new Vector2(0.5f, -107f);
		awardDamage.color = new Color32(187, 106, 0, byte.MaxValue);
		awardFx = At("Image_DamageMeter_Kill_Fx", 364f, 372f, 68f, 32f).gameObject.AddComponent<RawImage>();
		awardFx.raycastTarget = false;
		awardFx.texture = Resources.Load<Texture2D>("CFNanoKill/DamageMeter_Fx");
		awardFx.material = CFNanoCombatArt.Load().additive;
		awardRoot.SetActive(value: false);
		RectTransform At(string name, float x, float y, float w, float h)
		{
			RectTransform rectTransform = CFGameUI.Rect(name, awardRoot.transform, Vector2.zero, new Vector2(w, h));
			Vector2 vector = (rectTransform.pivot = new Vector2(0.5f, 0.5f));
			Vector2 anchorMin = (rectTransform.anchorMax = vector);
			rectTransform.anchorMin = anchorMin;
			rectTransform.anchoredPosition = new Vector2(x + w * 0.5f - 400f, 300f - y - h * 0.5f);
			return rectTransform;
		}
	}

	private static void PlaceMeter(RectTransform rect, float x, float y, float width, float height)
	{
		Vector2 anchorMin = (rect.anchorMax = new Vector2(1f, 0f));
		rect.anchorMin = anchorMin;
		rect.pivot = new Vector2(0f, 1f);
		rect.anchoredPosition = new Vector2(x - 800f, 600f - y);
		rect.sizeDelta = new Vector2(width, height);
	}

	public static float MeterScale(float age)
	{
		if (!(age < 0.1f))
		{
			if (!(age < 0.2f))
			{
				return 1f;
			}
			return 2.4f - 1.4f * Mathf.Clamp01((age - 0.1f) / 0.1f);
		}
		return 1f + 1.4f * Mathf.Clamp01(age / 0.1f);
	}

	public static MeterFXMotion SampleMeterFX(float age)
	{
		if (age < 0f || age >= 0.4f)
		{
			return new MeterFXMotion(Vector2.one, 0f);
		}
		if (age < 0.2f)
		{
			float num = age / 0.2f;
			return new MeterFXMotion(new Vector2(1f + 2f * num, 1f + num), num);
		}
		float num2 = (age - 0.2f) / 0.2f;
		return new MeterFXMotion(new Vector2(3f + 2f * num2, 2f), 1f - num2);
	}

	public void ResetPresentation()
	{
		if ((bool)awardRoot)
		{
			awardRoot.SetActive(value: false);
		}
		if ((bool)meterFx)
		{
			meterFx.gameObject.SetActive(value: false);
		}
		numbers?.Reset();
		meterRemainder = 0f;
		meterPulseAt = -100f;
		if ((bool)meter)
		{
			meter.text = "0";
			meter.color = Color.white;
			meter.rectTransform.localScale = Vector3.one;
		}
		small = (pending = 0);
		carry = 0f;
		awardAt = (stackFadeAt = -100f);
		collecting = false;
		popupBlockedUntil = 0f;
		if (slots != null)
		{
			for (int i = 0; i < 5; i++)
			{
				visible[i] = false;
				landed[i] = -100f;
				slots[i].color = Color.clear;
			}
		}
		foreach (Flight flight in flights)
		{
			flight.active = false;
			flight.image.gameObject.SetActive(value: false);
		}
		foreach (Merge merge in merges)
		{
			merge.active = false;
			merge.image.gameObject.SetActive(value: false);
		}
		if ((bool)collect)
		{
			collect.gameObject.SetActive(value: false);
		}
	}

	public void Damage(float amount, int points, CFNanoDamageStyle style = CFNanoDamageStyle.Normal)
	{
		if (!art || slots == null || !float.IsFinite(amount) || amount <= 0f)
		{
			return;
		}
		numbers?.Emit(amount, style);
		float num = meterRemainder;
		meterRemainder = Mathf.Repeat(meterRemainder + amount, 1000f);
		if (Mathf.FloorToInt((num + amount) / 100f) > Mathf.FloorToInt(num / 100f))
		{
			meterPulseAt = Time.time;
		}
		carry += amount;
		int num2 = Mathf.FloorToInt(carry / 100f);
		carry -= num2 * 100;
		pending = Mathf.Min(50, pending + num2);
		if (points <= 0)
		{
			return;
		}
		pending = (((bool)mode && (bool)mode.PlayerActor) ? Mathf.FloorToInt(mode.PlayerActor.DamageRemainder / 100f) : (pending % 10));
		small = 0;
		stackFadeAt = Time.time;
		foreach (Flight flight in flights)
		{
			if (flight.active)
			{
				flight.cancelAt = Time.time;
			}
		}
		foreach (Merge merge in merges)
		{
			if (merge.active)
			{
				merge.active = false;
				merge.image.gameObject.SetActive(value: false);
			}
		}
		awardAt = Time.time;
		collectStart = slots[0].transform.position;
		collecting = true;
		collect.transform.position = collectStart;
		collect.gameObject.SetActive(value: true);
		if ((bool)awardRoot)
		{
			awardRoot.SetActive(value: true);
			awardValue.text = "+" + points;
			awardDamage.text = (points * 1000).ToString();
		}
		if ((bool)sound && (bool)art.damage1000Sound)
		{
			sound.PlayOneShot(art.damage1000Sound, 0.85f);
			AwardSoundCount++;
		}
	}

	public void SuppressPopup(float seconds)
	{
		popupBlockedUntil = Time.time + seconds;
	}

	private void Emit(Flight f)
	{
		int num = ((small < 4) ? (++small) : 0);
		if (num == 0)
		{
			small = 0;
		}
		f.active = true;
		f.slot = num;
		f.born = Time.time;
		f.cancelAt = -100f;
		f.start = new Vector3((float)Screen.width * 0.5f, (float)Screen.height * 0.5f);
		f.end = slots[num].transform.position;
		f.image.transform.position = f.start;
		f.image.gameObject.SetActive(value: true);
	}

	private void Land(int slot)
	{
		if (slot == 0)
		{
			for (int i = 1; i < 5; i++)
			{
				Merge merge = merges[i - 1];
				merge.active = visible[i];
				merge.image.gameObject.SetActive(merge.active);
				if (merge.active)
				{
					merge.born = Time.time;
					merge.start = slots[i].transform.position;
					merge.end = slots[0].transform.position;
					merge.alpha = slots[i].color.a;
					merge.image.transform.position = merge.start;
					merge.image.color = new Color(1f, 1f, 1f, merge.alpha);
				}
				visible[i] = false;
				slots[i].color = Color.clear;
			}
		}
		visible[slot] = true;
		landed[slot] = Time.time;
		stackFadeAt = -100f;
	}

	private void LateUpdate()
	{
		if (!art || slots == null || !mode || !mode.PlayerActor)
		{
			return;
		}
		if ((bool)goalAnchor)
		{
			goal = goalAnchor.position;
		}
		bool flag = mode.PlayerActor.Alive && !mode.PlayerActor.Zombie;
		bool flag2 = Keyboard.current != null && Keyboard.current.tabKey.isPressed;
		group.alpha = ((flag && !flag2) ? 1 : 0);
		if (!flag)
		{
			return;
		}
		numbers?.Tick();
		if ((bool)meter)
		{
			meter.text = DisplayedMeter.ToString();
			meter.color = ((DisplayedMeter > 799) ? Color.red : Color.white);
			meter.rectTransform.localScale = Vector3.one * MeterScale(Time.time - meterPulseAt);
		}
		foreach (Flight flight in flights)
		{
			if (!flight.active)
			{
				continue;
			}
			flight.end = slots[flight.slot].transform.position;
			float num = Time.time - flight.born;
			Motion motion = HundredMotion(num);
			flight.image.transform.position = Vector3.Lerp(flight.start, flight.end, motion.fraction);
			flight.image.rectTransform.localScale = Vector3.one * motion.scale;
			float num2 = motion.alpha;
			if (flight.cancelAt > 0f)
			{
				num2 *= 1f - Mathf.Clamp01((Time.time - flight.cancelAt) / 0.2f);
				if (Time.time - flight.cancelAt >= 0.2f)
				{
					flight.active = false;
					flight.image.gameObject.SetActive(value: false);
					continue;
				}
			}
			else if (num >= 0.29f)
			{
				flight.active = false;
				flight.image.gameObject.SetActive(value: false);
				Land(flight.slot);
				continue;
			}
			flight.image.color = new Color(1f, 1f, 1f, num2);
		}
		for (int i = 0; i < 5; i++)
		{
			float num3 = (visible[i] ? Mathf.Clamp01((Time.time - landed[i]) / 0.5f) : 0f);
			if (stackFadeAt > 0f)
			{
				num3 *= 1f - Mathf.Clamp01((Time.time - stackFadeAt) / ((i == 0) ? 0.5f : 0.3f));
			}
			slots[i].color = new Color(1f, 1f, 1f, num3);
		}
		foreach (Merge merge in merges)
		{
			if (merge.active)
			{
				float num4 = Mathf.Clamp01((Time.time - merge.born) / 0.5f);
				merge.image.transform.position = Vector3.Lerp(merge.start, merge.end, num4);
				merge.image.color = new Color(1f, 1f, 1f, Mathf.Lerp(merge.alpha, 0.3f, num4));
				if (num4 >= 1f)
				{
					merge.active = false;
					merge.image.gameObject.SetActive(value: false);
				}
			}
		}
		float num5 = Time.time - awardAt;
		if ((bool)meterFx)
		{
			bool flag3 = num5 >= 0f && num5 < 0.4f;
			meterFx.gameObject.SetActive(flag3);
			if (flag3)
			{
				MeterFXMotion meterFXMotion = SampleMeterFX(num5);
				meterFx.rectTransform.localScale = new Vector3(meterFXMotion.scale.x, meterFXMotion.scale.y, 1f);
				meterFx.color = new Color(1f, 1f, 1f, meterFXMotion.alpha);
			}
		}
		if (collecting)
		{
			float t = Mathf.Clamp01(num5 / 0.6f);
			float num6 = Mathf.Clamp01((num5 - 0.6f) / 0.5f);
			collect.transform.position = Vector3.Lerp(slots[0].transform.position, goal, t);
			collect.rectTransform.localScale = Vector3.one * Mathf.Lerp(1f, 1.5f, num6);
			collect.color = new Color(1f, 1f, 1f, Mathf.Lerp(0.3f, 1f, Mathf.Clamp01(num5 / 0.3f)) * (1f - num6));
			if (num5 >= 1.1f)
			{
				collecting = false;
				collect.gameObject.SetActive(value: false);
			}
		}
		if ((bool)awardRoot)
		{
			bool flag4 = num5 >= 0f && num5 < 1.3f;
			awardRoot.SetActive(flag4);
			if (flag4)
			{
				awardBG.color = new Color(1f, 1f, 1f, Mathf.Clamp01(num5 / 0.2f));
				bool flag5 = num5 < 0.4f;
				awardFx.gameObject.SetActive(flag5);
				if (flag5)
				{
					MeterFXMotion meterFXMotion2 = SampleMeterFX(num5);
					awardFx.color = new Color(1f, 1f, 1f, meterFXMotion2.alpha);
					awardFx.rectTransform.localScale = new Vector3(meterFXMotion2.scale.x, meterFXMotion2.scale.y, 1f);
				}
			}
		}
		if (pending <= 0)
		{
			return;
		}
		foreach (Flight flight2 in flights)
		{
			if (!flight2.active)
			{
				Emit(flight2);
				pending--;
				break;
			}
		}
	}
}
