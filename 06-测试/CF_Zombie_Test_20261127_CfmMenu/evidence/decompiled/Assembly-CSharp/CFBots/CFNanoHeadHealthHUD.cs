using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using cowsins;

namespace CFBots;

[DefaultExecutionOrder(1350)]
public sealed class CFNanoHeadHealthHUD : MonoBehaviour
{
	private sealed class Entry
	{
		public RectTransform rect;

		public RawImage fill;

		public Collider crown;
	}

	public CFNanoMode mode;

	public const int FrameWidth = 131;

	public const int FrameHeight = 15;

	public const int FillWidth = 123;

	public const int FillHeight = 7;

	public const int FillInset = 4;

	public const int NativeLeftOffset = 60;

	private readonly Dictionary<CFNanoActor, Entry> entries = new Dictionary<CFNanoActor, Entry>();

	private Canvas canvas;

	private Texture2D atlas;

	private Camera view;

	private RectTransform canvasRect;

	private CFNanoActor displayed;

	private CFNanoActor struck;

	private float visibleUntil;

	public const float HitVisibleSeconds = 2f;

	public const int ExtraTopGap = 24;

	public int VisibleCount { get; private set; }

	public CFNanoActor DisplayedActor => displayed;

	public float Ratio(CFNanoActor a)
	{
		if (!a || !float.IsFinite(a.HP) || !float.IsFinite(a.MaxHP) || !(a.MaxHP > 0f))
		{
			return 0f;
		}
		return Mathf.Clamp01(a.HP / a.MaxHP);
	}

	public static int FilledPixels(float ratio)
	{
		if (!(ratio > 0f))
		{
			return 0;
		}
		return Mathf.Max(1, Mathf.FloorToInt(Mathf.Clamp01(ratio) * 123f));
	}

	private void Start()
	{
		atlas = Resources.Load<Texture2D>("CFNanoHeadHealth/PredatorEyeGauge");
		if (!atlas)
		{
			Debug.LogError("[Nano health] Missing CF Predator Eye atlas");
			base.enabled = false;
			return;
		}
		canvas = CFGameUI.Canvas("CF Predator Eye zombie HP", 139, new Vector2(800f, 600f));
		canvas.transform.SetParent(base.transform, worldPositionStays: false);
		canvas.GetComponent<CanvasScaler>().uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
		canvas.pixelPerfect = true;
		canvasRect = canvas.GetComponent<RectTransform>();
		Object.Destroy(canvas.GetComponent<GraphicRaycaster>());
	}

	private Entry Get(CFNanoActor a)
	{
		if (entries.TryGetValue(a, out var value))
		{
			return value;
		}
		RectTransform rectTransform = CFGameUI.Rect("CF Predator Eye HP · " + a.Index, canvasRect, Vector2.zero, new Vector2(131f, 15f));
		Vector2 anchorMin = (rectTransform.anchorMax = Vector2.zero);
		rectTransform.anchorMin = anchorMin;
		rectTransform.pivot = new Vector2(0f, 1f);
		RawImage rawImage = rectTransform.gameObject.AddComponent<RawImage>();
		rawImage.texture = atlas;
		rawImage.uvRect = new Rect(0f, 1f - 15f / (float)atlas.height, 131f / (float)atlas.width, 15f / (float)atlas.height);
		rawImage.raycastTarget = false;
		RectTransform rectTransform2 = CFGameUI.Rect("CF yellow HP crop", rectTransform, Vector2.zero, new Vector2(123f, 7f));
		Vector2 vector = (rectTransform2.pivot = new Vector2(0f, 1f));
		anchorMin = (rectTransform2.anchorMax = vector);
		rectTransform2.anchorMin = anchorMin;
		rectTransform2.anchoredPosition = new Vector2(4f, -4f);
		RawImage rawImage2 = rectTransform2.gameObject.AddComponent<RawImage>();
		rawImage2.texture = atlas;
		rawImage2.raycastTarget = false;
		value = new Entry
		{
			rect = rectTransform,
			fill = rawImage2
		};
		entries.Add(a, value);
		return value;
	}

	public void Damage(CFNanoActor victim, CFNanoActor attacker)
	{
		if ((bool)mode && mode.Fighting && (bool)victim && victim.Alive && victim.Zombie && (bool)attacker && attacker.IsPlayer && attacker.Alive && !attacker.Zombie && !(attacker.Mode != mode))
		{
			struck = victim;
			visibleUntil = Time.time + 2f;
		}
	}

	private void Hide()
	{
		if ((bool)displayed && entries.TryGetValue(displayed, out var value) && (bool)value.rect)
		{
			value.rect.gameObject.SetActive(value: false);
		}
		displayed = null;
		VisibleCount = 0;
	}

	public void ResetRound()
	{
		foreach (Entry value in entries.Values)
		{
			if ((bool)value.rect)
			{
				Object.Destroy(value.rect.gameObject);
			}
		}
		entries.Clear();
		displayed = (struck = null);
		visibleUntil = 0f;
		VisibleCount = 0;
	}

	public bool IsVisible(CFNanoActor a)
	{
		if ((bool)canvas && canvas.enabled && (bool)a && a == displayed && entries.TryGetValue(a, out var value) && (bool)value.rect)
		{
			return value.rect.gameObject.activeSelf;
		}
		return false;
	}

	private void LateUpdate()
	{
		if (!canvas || !mode)
		{
			return;
		}
		CFNanoActor playerActor = mode.PlayerActor;
		bool flag = (bool)playerActor && playerActor.Alive && !playerActor.Zombie && mode.Fighting && !PauseMenu.isPaused;
		canvas.enabled = flag;
		if (!flag)
		{
			Hide();
			struck = null;
			return;
		}
		if (!view && (bool)playerActor.Player)
		{
			view = playerActor.Player.GetComponent<WeaponController>().MainCamera;
		}
		if (!view)
		{
			Hide();
			return;
		}
		CFNanoActor cFNanoActor = struck;
		if (!cFNanoActor || Time.time >= visibleUntil || !cFNanoActor.Alive || !cFNanoActor.Zombie || cFNanoActor.Hidden || cFNanoActor == playerActor || Ratio(cFNanoActor) <= 0f)
		{
			Hide();
			struck = null;
			return;
		}
		if (Physics.Linecast(view.transform.position, cFNanoActor.AimPoint, CFNanoBrain.WorldMask, QueryTriggerInteraction.Ignore) || CFZombieSmoke.Occludes(view.transform.position, cFNanoActor.AimPoint))
		{
			Hide();
			return;
		}
		Entry entry = Get(cFNanoActor);
		if (!entry.crown)
		{
			CFNanoHitbox[] componentsInChildren = cFNanoActor.GetComponentsInChildren<CFNanoHitbox>();
			foreach (CFNanoHitbox cFNanoHitbox in componentsInChildren)
			{
				if (cFNanoHitbox.zone == CFHitZone.Head && (bool)cFNanoHitbox.shape && cFNanoHitbox.gameObject.activeInHierarchy)
				{
					entry.crown = cFNanoHitbox.shape;
					break;
				}
			}
		}
		float num = Vector3.Distance(view.transform.position, cFNanoActor.transform.position);
		Vector3 position = (((bool)cFNanoActor.Visual && (bool)cFNanoActor.Visual.Head) ? cFNanoActor.Eye : (cFNanoActor.transform.position + Vector3.up * 1.3f));
		if ((bool)entry.crown)
		{
			position.y = Mathf.Max(position.y, entry.crown.bounds.max.y);
		}
		position += Vector3.up * (num * 0.05f);
		Vector3 vector = view.WorldToScreenPoint(position);
		if (vector.z <= view.nearClipPlane || vector.x < 0f || vector.x > (float)Screen.width || vector.y < 0f || vector.y > (float)Screen.height)
		{
			Hide();
			return;
		}
		if (displayed != cFNanoActor)
		{
			Hide();
		}
		displayed = cFNanoActor;
		VisibleCount = 1;
		entry.rect.gameObject.SetActive(value: true);
		RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, vector, null, out var localPoint);
		entry.rect.localPosition = new Vector3(Mathf.Floor(localPoint.x) - 60f, Mathf.Floor(localPoint.y) + 24f, 0f);
		int num2 = FilledPixels(Ratio(cFNanoActor));
		entry.fill.rectTransform.sizeDelta = new Vector2(num2, 7f);
		entry.fill.uvRect = new Rect(0f, 1f - 23f / (float)atlas.height, (float)num2 / (float)atlas.width, 7f / (float)atlas.height);
	}
}
