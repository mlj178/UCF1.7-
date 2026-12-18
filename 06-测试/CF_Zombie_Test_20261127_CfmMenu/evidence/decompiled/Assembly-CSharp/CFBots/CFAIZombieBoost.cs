using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using cowsins;

namespace CFBots;

[DefaultExecutionOrder(1400)]
public sealed class CFAIZombieBoost : MonoBehaviour
{
	private sealed class Flight
	{
		public RawImage dot;

		public Vector2 position;

		public Vector2 direction;

		public Vector2 destination;

		public float distance;

		public float timer;

		public float alpha;

		public float scale;

		public float fadeRate;

		public float fadeTarget;

		public int state;

		public bool active => state != 0;
	}

	public const float Capacity = 10000f;

	public const float BoostSeconds = 15f;

	public const float SpeedScale = 1.4f;

	public const float JumpScale = 1.2f;

	public const float DamageScale = 1.5f;

	public const float FireRateScale = 1.5f;

	public CFNanoMode mode;

	public Camera ViewOverride;

	private const int PoolSize = 20;

	private float pendingDamage;

	private float nextMoteAt;

	private Vector2 lastGaugeTop;

	private bool hasGaugeLayout;

	private CFNanoCombatHUD combatHUD;

	private readonly Vector3[] corners = new Vector3[4];

	private WeaponIdentification boostedWeapon;

	private float savedFireRate;

	private Vector3 savedLinesScale;

	private PlayerMovement boostedMovement;

	private float savedJump;

	private float savedLinesThreshold;

	private bool savedUseLines;

	private bool movementBuffApplied;

	private readonly Flight[] pool = new Flight[20];

	private readonly Texture2D[] fillFrames = new Texture2D[3];

	private Texture2D background;

	private Texture2D edge;

	private Texture2D particle;

	private Texture2D key;

	private Texture2D mote;

	private Material keyMaterial;

	private Canvas canvas;

	private RectTransform canvasRect;

	private RectTransform bar;

	private RawImage fill;

	private RawImage glow;

	private RawImage hotspot;

	private RawImage keyImage;

	private AudioSource audioSource;

	private AudioClip fullSound;

	private AudioClip startSound;

	private float until;

	private float shownTarget;

	private float from;

	private float lerpAt;

	private float pulseUntil;

	private int round = -1;

	private int life = -1;

	private int serial;

	private bool wasEligible;

	public float Charge { get; private set; }

	public float DisplayCharge { get; private set; }

	public float SecondsLeft => Mathf.Max(0f, until - Time.time);

	public bool Boosting
	{
		get
		{
			if (Eligible)
			{
				return Time.time < until;
			}
			return false;
		}
	}

	public bool Ready
	{
		get
		{
			if (Eligible && !Boosting)
			{
				return Charge >= 9999.99f;
			}
			return false;
		}
	}

	public int FlightCount { get; private set; }

	public int Arrivals { get; private set; }

	public bool AssetsReady
	{
		get
		{
			if ((bool)background && (bool)fillFrames[0] && (bool)fillFrames[1] && (bool)fillFrames[2] && (bool)particle && (bool)key)
			{
				return mote;
			}
			return false;
		}
	}

	public bool Eligible
	{
		get
		{
			if ((bool)mode && mode.Fighting && (bool)mode.PlayerActor && mode.PlayerActor.Alive)
			{
				return mode.PlayerActor.Role == CFNanoRole.Soldier;
			}
			return false;
		}
	}

	public Canvas Canvas => canvas;

	public Texture2D MoteTexture => mote;

	public int EmittedMotes { get; private set; }

	public float QueuedMoteDamage => pendingDamage;

	private bool CanInput
	{
		get
		{
			if (Eligible && !PauseMenu.isPaused && (bool)mode.PlayerActor.Player && mode.PlayerActor.Player.GetComponent<PlayerControl>().CameraControllable && !mode.Match.MenuOpen && !CFNavigationWorkshop.IsEditing(mode.Match) && !CFViewmodelTuner.IsAnyOpen)
			{
				CFZombieSelection component = mode.GetComponent<CFZombieSelection>();
				if ((object)component == null || !component.SuppressGameplay)
				{
					CFNanoHeroSelection component2 = mode.GetComponent<CFNanoHeroSelection>();
					if ((object)component2 == null || !component2.SuppressGameplay)
					{
						CFNanoHeroTester component3 = mode.GetComponent<CFNanoHeroTester>();
						if ((object)component3 == null || !component3.SuppressGameplay)
						{
							return !(mode.GetComponent<CFNanoBotControls>()?.MenuOpen ?? false);
						}
					}
				}
			}
			return false;
		}
	}

	private Vector2 Destination
	{
		get
		{
			Vector3 vector = canvasRect.InverseTransformPoint(bar.TransformPoint(new Vector3(5 + (int)(156f * Mathf.Clamp01(DisplayCharge / 10000f)), 0f, 0f)));
			return new Vector2(vector.x - canvasRect.rect.xMin, canvasRect.rect.yMax - vector.y);
		}
	}

	private static Texture2D Load(string name)
	{
		return Resources.Load<Texture2D>("CFAIBoost/" + name);
	}

	private void Start()
	{
		background = Load("boosting_bar_bg");
		edge = Load("boosting_bar_effect");
		particle = Load("boosting_bar_bar");
		key = Load("Icon_Boosting_F");
		mote = Load("AIDamageEffect");
		for (int i = 0; i < 3; i++)
		{
			fillFrames[i] = Load("boosting_" + (i + 1));
		}
		if (!background || !edge || !particle || !key || !mote || !fillFrames[0] || !fillFrames[1] || !fillFrames[2])
		{
			Debug.LogError("[CF AI Boost] Missing original AI boost HUD art");
			base.enabled = false;
			return;
		}
		canvas = CFGameUI.Canvas("CF AI boost · Zombie soldier · V", 142, new Vector2(800f, 600f));
		canvas.transform.SetParent(base.transform, worldPositionStays: false);
		canvas.GetComponent<CanvasScaler>().uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
		Object.Destroy(canvas.GetComponent<GraphicRaycaster>());
		canvasRect = canvas.GetComponent<RectTransform>();
		bar = CFGameUI.Rect("Original AI energy gauge", canvasRect, new Vector2(199f, 54f), new Vector2(256f, 64f));
		RectTransform rectTransform = bar;
		Vector2 anchorMin = (bar.anchorMax = Vector2.zero);
		rectTransform.anchorMin = anchorMin;
		bar.pivot = new Vector2(0f, 1f);
		Image("CF original frame", bar, background, Vector2.zero, new Vector2(256f, 64f));
		fill = Image("CF lightning energy · native crop", bar, fillFrames[0], Vector2.zero, new Vector2(256f, 64f));
		hotspot = Image("CF arrival glow", bar, particle, Vector2.zero, new Vector2(256f, 64f));
		glow = Image("CF full gauge border", bar, edge, Vector2.zero, new Vector2(256f, 64f));
		keyImage = Image("CF original boosting keycap · V glyph", bar, key, new Vector2(158f, -4f), new Vector2(48f, 48f));
		keyMaterial = new Material(Shader.Find("CF/UI/AI Boost V Key"))
		{
			name = "CF source F keycap with V print"
		};
		keyMaterial.SetTexture("_LetterTex", Load("IconKey_V"));
		keyImage.material = keyMaterial;
		keyImage.uvRect = new Rect(0.5f, 0f, 0.5f, 1f);
		audioSource = base.gameObject.AddComponent<AudioSource>();
		audioSource.playOnAwake = false;
		audioSource.spatialBlend = 0f;
		fullSound = Resources.Load<AudioClip>("CFAIBoost/ai_boostingfull");
		startSound = Resources.Load<AudioClip>("CFAIBoost/booststart");
		canvas.enabled = false;
	}

	private void EnsureFlightPool()
	{
		if (pool[0] == null)
		{
			for (int i = 0; i < 20; i++)
			{
				RawImage rawImage = Image("CF original AI damage mote " + i, canvasRect, mote, Vector2.zero, new Vector2(56f, 50f));
				rawImage.rectTransform.pivot = new Vector2(0.5f, 0.5f);
				rawImage.color = Color.clear;
				rawImage.gameObject.SetActive(value: false);
				pool[i] = new Flight
				{
					dot = rawImage
				};
			}
		}
	}

	private static RawImage Image(string name, Transform parent, Texture2D texture, Vector2 pos, Vector2 size)
	{
		RectTransform rectTransform = CFGameUI.Rect(name, parent, pos, size);
		Vector2 vector = (rectTransform.pivot = new Vector2(0f, 1f));
		Vector2 anchorMin = (rectTransform.anchorMax = vector);
		rectTransform.anchorMin = anchorMin;
		RawImage rawImage = rectTransform.gameObject.AddComponent<RawImage>();
		rawImage.texture = texture;
		rawImage.raycastTarget = false;
		return rawImage;
	}

	public static float SpeedFor(CFNanoActor a)
	{
		if (!a || !a.IsPlayer || !a.Mode || !a.Mode.AIBoost || !a.Mode.AIBoost.Boosting)
		{
			return 1f;
		}
		return 1.4f;
	}

	public static float DamageFor(CFNanoActor a)
	{
		if (!a || !a.IsPlayer || !a.Mode || !a.Mode.AIBoost || !a.Mode.AIBoost.Boosting)
		{
			return 1f;
		}
		return 1.5f;
	}

	private void ApplyMovementBuff()
	{
		boostedMovement = mode.PlayerActor.Player.GetComponent<PlayerMovement>();
		PlayerMovementSettings playerSettings = boostedMovement.playerSettings;
		savedJump = playerSettings.jumpForce;
		savedUseLines = playerSettings.useSpeedLines;
		savedLinesThreshold = playerSettings.minSpeedToUseSpeedLines;
		movementBuffApplied = true;
		playerSettings.jumpForce = savedJump * 1.2f;
		playerSettings.useSpeedLines = false;
		if ((bool)playerSettings.speedLines)
		{
			savedLinesScale = playerSettings.speedLines.transform.localScale;
		}
		boostedMovement.speedLinesBehaviour?.StopSpeedlines();
		UpdateFireRate();
		(GetComponent<CFAIBoostSourceScreen>() ?? base.gameObject.AddComponent<CFAIBoostSourceScreen>()).owner = this;
	}

	private void UpdateFireRate()
	{
		WeaponIdentification id = mode.PlayerActor.Player.GetComponent<WeaponController>().Id;
		if (id != boostedWeapon)
		{
			RestoreFireRate();
			boostedWeapon = id;
			if ((bool)boostedWeapon)
			{
				savedFireRate = boostedWeapon.fireRate;
			}
		}
		if ((bool)boostedWeapon)
		{
			boostedWeapon.fireRate = savedFireRate / 1.5f;
		}
	}

	private void RestoreFireRate()
	{
		if ((bool)boostedWeapon)
		{
			boostedWeapon.fireRate = savedFireRate;
		}
		boostedWeapon = null;
	}

	private void RestoreMovementBuff()
	{
		if (!movementBuffApplied)
		{
			return;
		}
		movementBuffApplied = false;
		RestoreFireRate();
		if ((bool)boostedMovement)
		{
			PlayerMovementSettings playerSettings = boostedMovement.playerSettings;
			playerSettings.jumpForce = savedJump;
			playerSettings.useSpeedLines = savedUseLines;
			playerSettings.minSpeedToUseSpeedLines = savedLinesThreshold;
			if ((bool)playerSettings.speedLines)
			{
				playerSettings.speedLines.transform.localScale = savedLinesScale;
			}
			boostedMovement.speedLinesBehaviour?.StopSpeedlines();
			boostedMovement.speedLinesBehaviour?.Tick();
		}
	}

	private void PlaceBesideVitals()
	{
		if (!combatHUD)
		{
			combatHUD = mode.GetComponent<CFNanoCombatHUD>();
		}
		if (!combatHUD || !combatHUD.HealthReadout || !combatHUD.ArmorReadout)
		{
			return;
		}
		float num = float.MinValue;
		float num2 = float.MaxValue;
		float num3 = float.MinValue;
		for (int i = 0; i < 2; i++)
		{
			((i == 0) ? combatHUD.HealthReadout : combatHUD.ArmorReadout).GetWorldCorners(corners);
			Vector3[] array = corners;
			foreach (Vector3 position in array)
			{
				Vector3 vector = canvasRect.InverseTransformPoint(position);
				num = Mathf.Max(num, vector.x);
				num2 = Mathf.Min(num2, vector.y);
				num3 = Mathf.Max(num3, vector.y);
			}
		}
		bar.anchoredPosition = new Vector2(num - canvasRect.rect.xMin + 10f, (num3 + num2) * 0.5f - canvasRect.rect.yMin + 20f);
		Vector2 vector2 = new Vector2(Destination.x - 5f - (float)(int)(156f * Mathf.Clamp01(DisplayCharge / 10000f)), Destination.y);
		if (hasGaugeLayout && vector2 != lastGaugeTop)
		{
			Vector2 vector3 = vector2 - lastGaugeTop;
			Flight[] array2 = pool;
			foreach (Flight flight in array2)
			{
				if (flight != null && flight.active)
				{
					flight.destination += vector3;
					if (flight.state == 2)
					{
						Vector2 vector4 = flight.destination - flight.position;
						flight.distance = vector4.magnitude;
						flight.direction = ((flight.distance > 0f) ? (vector4 / flight.distance) : Vector2.zero);
					}
				}
			}
		}
		lastGaugeTop = vector2;
		hasGaugeLayout = true;
	}

	public void ResetRound()
	{
		bool flag = movementBuffApplied;
		RestoreMovementBuff();
		float charge = (DisplayCharge = (shownTarget = (from = (until = 0f))));
		Charge = charge;
		wasEligible = false;
		FlightCount = 0;
		Arrivals = 0;
		pendingDamage = 0f;
		nextMoteAt = 0f;
		EmittedMotes = 0;
		serial = 0;
		Flight[] array = pool;
		foreach (Flight flight in array)
		{
			if (flight != null)
			{
				flight.state = 0;
				flight.dot.gameObject.SetActive(value: false);
			}
		}
		if ((bool)audioSource)
		{
			audioSource.Stop();
		}
		if (flag && (bool)mode && (bool)mode.PlayerActor)
		{
			mode.PlayerActor.ApplyPlayerLocomotion(force: true);
		}
	}

	public void GunDamage(CFNanoActor victim, CFNanoActor attacker, float acceptedDamage)
	{
		if (!Eligible || !AssetsReady || attacker != mode.PlayerActor || !victim || victim.Mode != mode || !victim.Zombie || !float.IsFinite(acceptedDamage) || acceptedDamage <= 0f || Boosting)
		{
			return;
		}
		SynchronizeLife();
		float num = Mathf.Min(acceptedDamage, 10000f - Charge);
		if (!(num <= 0f))
		{
			pendingDamage += num;
			bool num2 = Charge >= 9999.99f;
			Charge += num;
			from = DisplayCharge;
			shownTarget = Charge;
			lerpAt = Time.time;
			if (!num2 && Ready && (bool)audioSource && (bool)fullSound)
			{
				audioSource.PlayOneShot(fullSound, 0.4f);
			}
		}
	}

	private bool EmitNativeMote()
	{
		EnsureFlightPool();
		Flight flight = null;
		for (int i = 0; i < 20; i++)
		{
			serial = (serial + 1) % 20;
			if (!pool[serial].active)
			{
				flight = pool[serial];
				break;
			}
		}
		if (flight == null)
		{
			return false;
		}
		flight.position = canvasRect.rect.size * 0.5f;
		flight.destination = Destination;
		Vector2 vector = flight.position + new Vector2(Random.Range(-50f, 50f), Random.Range(-60f, -30f)) - flight.position;
		flight.distance = Mathf.Sqrt(vector.sqrMagnitude + 1f);
		flight.direction = vector / flight.distance;
		flight.state = 1;
		flight.timer = 0.55f;
		flight.scale = 1f;
		flight.alpha = 0f;
		flight.fadeTarget = 0.1f;
		flight.fadeRate = 0.18181819f;
		flight.dot.gameObject.SetActive(value: true);
		FlightCount++;
		EmittedMotes++;
		return true;
	}

	private void TickNativeMotes(float dt)
	{
		if (!Boosting && pendingDamage >= 100f && Time.time >= nextMoteAt)
		{
			int num = Mathf.Min(4, Mathf.FloorToInt(pendingDamage / 100f));
			while (num-- > 0 && EmitNativeMote())
			{
				pendingDamage -= 100f;
			}
			nextMoteAt = Time.time + 0.025f;
		}
		dt = Mathf.Min(dt, 0.1f);
		Flight[] array = pool;
		foreach (Flight flight in array)
		{
			if (flight == null || !flight.active)
			{
				continue;
			}
			flight.alpha = Mathf.MoveTowards(flight.alpha, flight.fadeTarget, flight.fadeRate * Time.deltaTime);
			if (flight.state == 1 || flight.state == 2)
			{
				flight.position += flight.direction * (dt * flight.distance / ((flight.state == 1) ? 0.55f : 0.25f));
				if (flight.state == 1 && flight.timer <= 0f)
				{
					flight.state = 2;
					flight.timer = 2f;
					Vector2 vector = flight.destination - flight.position;
					flight.distance = vector.magnitude;
					flight.direction = ((flight.distance > 0f) ? (vector / flight.distance) : Vector2.zero);
					flight.fadeTarget = 1f;
					flight.fadeRate = (1f - flight.alpha) / 0.25f;
				}
				if (flight.position.y > flight.destination.y + 25f)
				{
					flight.position = new Vector2(flight.destination.x, flight.destination.y + 25f);
					flight.state = 3;
					flight.timer = 0.5f;
					flight.fadeTarget = 0f;
					flight.fadeRate = flight.alpha / 0.5f;
					Arrivals++;
					pulseUntil = Time.time + 0.5f;
				}
			}
			else if (flight.state == 3)
			{
				flight.scale += dt * 3f;
				if (flight.timer <= 0f)
				{
					flight.state = 0;
					flight.dot.gameObject.SetActive(value: false);
					FlightCount--;
					continue;
				}
			}
			flight.timer -= dt;
			flight.dot.rectTransform.anchoredPosition = new Vector2(flight.position.x, 0f - flight.position.y);
			flight.dot.rectTransform.localScale = Vector3.one * flight.scale;
			flight.dot.color = new Color(1f, 1f, 1f, flight.alpha);
		}
	}

	private void SynchronizeLife()
	{
		CFNanoActor playerActor = mode.PlayerActor;
		if (round != mode.Round || life != playerActor.Deaths || !wasEligible)
		{
			ResetRound();
			round = mode.Round;
			life = playerActor.Deaths;
			wasEligible = true;
		}
	}

	public bool Activate()
	{
		if (!CanInput || !Ready || Time.time < mode.PlayerActor.FrozenUntil)
		{
			return false;
		}
		until = Time.time + 15f;
		pendingDamage = 0f;
		Charge = 0f;
		float num = (DisplayCharge = (shownTarget = 10000f));
		from = num;
		lerpAt = Time.time;
		pulseUntil = Time.time + 0.4f;
		if ((bool)audioSource)
		{
			audioSource.Stop();
			if ((bool)startSound)
			{
				audioSource.PlayOneShot(startSound, 0.55f);
			}
		}
		ApplyMovementBuff();
		mode.PlayerActor.ApplyPlayerLocomotion(force: true);
		return true;
	}

	private void Update()
	{
		if (!canvas)
		{
			return;
		}
		if (!Eligible)
		{
			if (wasEligible || Charge > 0f || until > 0f)
			{
				ResetRound();
			}
			canvas.enabled = false;
			return;
		}
		SynchronizeLife();
		PlaceBesideVitals();
		canvas.enabled = !PauseMenu.isPaused && !mode.Match.MenuOpen && !(Keyboard.current?.tabKey.isPressed ?? false);
		if (PauseMenu.isPaused)
		{
			if (movementBuffApplied)
			{
				boostedMovement.speedLinesBehaviour?.StopSpeedlines();
			}
			return;
		}
		if (CanInput)
		{
			Keyboard current = Keyboard.current;
			if (current != null && current.vKey.wasPressedThisFrame)
			{
				Activate();
			}
		}
		if (until > 0f && Time.time >= until)
		{
			RestoreMovementBuff();
			until = 0f;
			Charge = 0f;
			from = DisplayCharge;
			shownTarget = 0f;
			lerpAt = Time.time;
			mode.PlayerActor.ApplyPlayerLocomotion(force: true);
		}
		if (Boosting && (bool)boostedMovement)
		{
			UpdateFireRate();
		}
		TickNativeMotes(Time.deltaTime);
		float num = (Boosting ? (10000f * SecondsLeft / 15f) : shownTarget);
		DisplayCharge = (Boosting ? num : Mathf.Lerp(from, num, Mathf.Clamp01((Time.time - lerpAt) / 0.2f)));
		float num2 = 4f + 156f * Mathf.Clamp01(DisplayCharge / 10000f);
		fill.texture = fillFrames[Mathf.FloorToInt(Time.time / 0.15f) % 3];
		fill.rectTransform.sizeDelta = new Vector2(num2, 64f);
		fill.uvRect = new Rect(0f, 0f, num2 / 256f, 1f);
		fill.enabled = DisplayCharge > 0.01f;
		glow.color = new Color(1f, 1f, 1f, Mathf.Clamp01((pulseUntil - Time.time) * 2f));
		hotspot.rectTransform.anchoredPosition = new Vector2(num2 - 9f, 0f);
		hotspot.color = new Color(1f, 1f, 1f, (DisplayCharge > 0f) ? 0.8f : 0f);
		keyImage.uvRect = new Rect((Ready && Mathf.FloorToInt(Time.time * 100f) % 40 >= 20) ? 0f : 0.5f, 0f, 0.5f, 1f);
		keyImage.color = Color.white;
	}

	private void OnDestroy()
	{
		if ((bool)keyMaterial)
		{
			Object.Destroy(keyMaterial);
		}
	}

	private void OnDisable()
	{
		ResetRound();
		if ((bool)canvas)
		{
			canvas.enabled = false;
		}
		if ((bool)mode && (bool)mode.PlayerActor)
		{
			mode.PlayerActor.ApplyPlayerLocomotion(force: true);
		}
	}
}
