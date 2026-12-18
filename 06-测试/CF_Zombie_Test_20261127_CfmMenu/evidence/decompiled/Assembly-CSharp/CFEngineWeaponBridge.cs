using System;
using System.Collections.Generic;
using CFBots;
using UnityEngine;
using cowsins;

[DefaultExecutionOrder(1000)]
public class CFEngineWeaponBridge : MonoBehaviour
{
	public CFNativeWeaponPlayer native;

	private float externalActionUntil;

	public Vector3 viewOffset = new Vector3(0.0175f, -0.008f, 0f);

	public Vector3 viewEuler = new Vector3(0f, -4f, 0f);

	public float viewModelFOV = 60f;

	public float fireAnimationSpeed = 1f;

	public string fireAnimationName;

	public string postFireAnimationName;

	public float postFireAnimationSpeed = 1f;

	public Renderer[] reloadOnlyRenderers;

	public Vector3[] rifleWalkOffsets;

	public Quaternion[] rifleWalkRotations;

	public float rifleWalkDuration;

	public Vector3 rifleWalkPivot;

	[Header("Viewmodel motion")]
	public bool weaponLag = true;

	[Header("Viewmodel motion")]
	public bool weaponSway = true;

	[Range(0f, 2f)]
	public float lagStrength = 1f;

	[Range(0f, 2f)]
	public float swayStrength = 1f;

	private Vector3 motionPosition;

	private Vector3 motionEuler;

	private Vector3 lagAngles;

	private Vector3 lagVelocity;

	private Vector3 lastAngles;

	private Vector3 lastVelocity;

	private float swayPhase;

	private bool motionReady;

	private WeaponController controller;

	private Rigidbody body;

	private Camera weaponCamera;

	private bool burst;

	private bool fireRecoveryPending;

	private float lastShot = -100f;

	private string idle;

	private string run;

	private string fire;

	private string reload;

	private string select;

	private string postFire;

	private string[] reloadQueue;

	private int reloadIndex;

	private int comboIndex;

	private bool reloadStepApplied;

	private float walkPhase;

	private float walkWeight;

	private bool drawing;

	public Vector3 MotionOffset => motionPosition;

	public Vector3 MotionAngles => motionEuler;

	public bool DrawComplete { get; private set; }

	public bool ReloadComplete { get; private set; } = true;

	public bool ReloadsPerShell => reloadQueue != null;

	public bool UsesPerShellReload
	{
		get
		{
			if (native != null && native.motion != null && Find("reload") == null)
			{
				return Find("reload_1") != null;
			}
			return false;
		}
	}

	private bool Equipped
	{
		get
		{
			if ((bool)controller && (bool)controller.Id)
			{
				return controller.Id.gameObject == base.gameObject;
			}
			return false;
		}
	}

	public bool PlayExternalAction(string clip, float seconds)
	{
		if (!native || !Equipped || string.IsNullOrEmpty(clip))
		{
			return false;
		}
		externalActionUntil = Time.time + seconds;
		burst = false;
		fireRecoveryPending = false;
		native.speed = 1f;
		native.Play(clip);
		return true;
	}

	private void Start()
	{
		controller = GetComponentInParent<WeaponController>();
		if (!controller)
		{
			controller = UnityEngine.Object.FindAnyObjectByType<WeaponController>();
		}
		if (!controller || !native)
		{
			return;
		}
		body = controller.GetComponent<Rigidbody>();
		Camera[] componentsInChildren = controller.MainCamera.GetComponentsInChildren<Camera>();
		foreach (Camera camera in componentsInChildren)
		{
			if (camera != controller.MainCamera)
			{
				weaponCamera = camera;
			}
		}
		idle = Find("idle_0") ?? Find("idle");
		run = Find("run");
		fire = ((!string.IsNullOrWhiteSpace(fireAnimationName)) ? Find(fireAnimationName) : null) ?? Find("prefire") ?? Find("fire");
		reload = Find("reload");
		select = Find("select");
		native.speed = 1f;
		postFire = (string.IsNullOrWhiteSpace(postFireAnimationName) ? null : Find(postFireAnimationName));
		UpdateReloadProps();
		CFWeaponSoundPlayer component = native.GetComponent<CFWeaponSoundPlayer>();
		if ((bool)component && (bool)component.soundSet)
		{
			CFWeaponSoundEntry[] sourceClips = component.soundSet.sourceClips;
			foreach (CFWeaponSoundEntry cFWeaponSoundEntry in sourceClips)
			{
				if ((bool)cFWeaponSoundEntry.clip)
				{
					cFWeaponSoundEntry.clip.LoadAudioData();
				}
			}
		}
		controller.Events.OnShootHitscanProjectile.AddListener(OnFire);
		controller.Events.OnStartReload.AddListener(OnReload);
		controller.Events.OnFinishReload.AddListener(OnIdle);
		controller.Events.OnCancelReload.AddListener(OnIdle);
		controller.Events.OnUnholster.AddListener(OnDraw);
		BeginDraw();
	}

	private string Find(string name)
	{
		CFSourceAnimation[] animations = native.motion.animations;
		foreach (CFSourceAnimation cFSourceAnimation in animations)
		{
			if (string.Equals(cFSourceAnimation.name, name, StringComparison.OrdinalIgnoreCase))
			{
				return cFSourceAnimation.name;
			}
		}
		return null;
	}

	private void OnDraw(bool autoReload, bool playAnimation)
	{
		if (Equipped)
		{
			BeginDraw(playAnimation);
		}
	}

	private void BeginDraw(bool playAnimation = true)
	{
		burst = false;
		fireRecoveryPending = false;
		reloadQueue = null;
		ReloadComplete = true;
		native.speed = 1f;
		drawing = playAnimation && select != null;
		DrawComplete = !drawing;
		if (drawing)
		{
			native.Play(select);
		}
		else
		{
			native.Play(idle, repeat: true);
		}
	}

	private void OnFire()
	{
		if (Time.time < externalActionUntil || !Equipped)
		{
			return;
		}
		CFSpecialWeapon component = GetComponent<CFSpecialWeapon>();
		if (!component || (!component.OwnsAnimation && component.kind != CFSpecialKind.C4))
		{
			lastShot = Time.time;
			burst = true;
			fireRecoveryPending = postFire != null;
			string text = fire;
			if (text == null)
			{
				text = Find((comboIndex++ % 2 == 0) ? "combo_1" : "combo_2") ?? Find("bigshot");
			}
			if (text != null)
			{
				native.speed = Mathf.Max(0.01f, fireAnimationSpeed);
				native.Play(text);
			}
		}
	}

	private void OnReload()
	{
		if (!Equipped)
		{
			return;
		}
		burst = false;
		fireRecoveryPending = false;
		drawing = false;
		DrawComplete = true;
		ReloadComplete = false;
		reloadQueue = null;
		native.speed = 1f;
		if (reload != null)
		{
			native.Play(reload);
			return;
		}
		string text = Find("reload_0");
		string text2 = Find("reload_1");
		string text3 = Find("reload_2");
		if (text2 != null)
		{
			List<string> list = new List<string>();
			if (text != null)
			{
				list.Add(text);
			}
			int num = Mathf.Clamp(Mathf.Min(controller.Id.totalBullets, controller.Id.magazineSize - controller.Id.bulletsLeftInMagazine), 1, controller.Id.magazineSize);
			for (int i = 0; i < num; i++)
			{
				list.Add(text2);
			}
			if (text3 != null)
			{
				list.Add(text3);
			}
			reloadQueue = list.ToArray();
			reloadIndex = 0;
			reloadStepApplied = false;
			float num2 = 0f;
			string[] array = reloadQueue;
			foreach (string text4 in array)
			{
				CFSourceAnimation[] animations = native.motion.animations;
				foreach (CFSourceAnimation cFSourceAnimation in animations)
				{
					if (cFSourceAnimation.name == text4)
					{
						num2 += (float)cFSourceAnimation.times[cFSourceAnimation.times.Length - 1] * 0.001f;
					}
				}
			}
			controller.Id.reloadTime = (controller.Id.emptyReloadTime = num2 + (float)reloadQueue.Length / 60f);
			native.Play(reloadQueue[0]);
		}
		else
		{
			ReloadComplete = true;
			native.Play(idle, repeat: true);
		}
	}

	private void OnIdle()
	{
		if (!(Time.time < externalActionUntil) && Equipped)
		{
			burst = false;
			fireRecoveryPending = false;
			reloadQueue = null;
			ReloadComplete = true;
			native.speed = 1f;
			native.Play(idle, repeat: true);
		}
	}

	private void LateUpdate()
	{
		if (!controller || !native)
		{
			return;
		}
		try
		{
			Transform transform = controller.MainCamera.transform;
			UpdateViewMotion(transform);
			native.transform.SetPositionAndRotation(transform.position + transform.TransformVector(viewOffset + motionPosition), transform.rotation * Quaternion.Euler(viewEuler) * Quaternion.Euler(motionEuler));
			if (rifleWalkOffsets != null && rifleWalkOffsets.Length > 1 && rifleWalkDuration > 0f)
			{
				bool flag = Equipped && (bool)body && new Vector2(body.linearVelocity.x, body.linearVelocity.z).magnitude > 0.2f && native.loop && !controller.IsReloading && !controller.IsAiming && !burst;
				walkWeight = Mathf.MoveTowards(walkWeight, flag ? 1 : 0, Time.deltaTime * 8f);
				if (flag)
				{
					walkPhase += Time.deltaTime;
				}
				float num = Mathf.Repeat(walkPhase / rifleWalkDuration, 1f) * (float)(rifleWalkOffsets.Length - 1);
				int num2 = (int)num;
				int num3 = Mathf.Min(num2 + 1, rifleWalkOffsets.Length - 1);
				float t = num - (float)num2;
				Vector3 vector = Vector3.Lerp(rifleWalkOffsets[num2], rifleWalkOffsets[num3], t) * walkWeight;
				Quaternion quaternion = Quaternion.Slerp(Quaternion.identity, Quaternion.Slerp(rifleWalkRotations[num2], rifleWalkRotations[num3], t), walkWeight);
				native.transform.position += native.transform.rotation * (vector + rifleWalkPivot - quaternion * rifleWalkPivot);
				native.transform.rotation *= quaternion;
			}
			if ((bool)weaponCamera)
			{
				weaponCamera.fieldOfView = viewModelFOV;
			}
			if (Time.time < externalActionUntil)
			{
				return;
			}
			if (drawing)
			{
				if (native.playing)
				{
					return;
				}
				drawing = false;
				DrawComplete = true;
			}
			if (controller.IsReloading)
			{
				CFNanoActor component = controller.GetComponent<CFNanoActor>();
				if ((bool)component)
				{
					CFNanoUnityRoundRules cFNanoUnityRoundRules = CFNanoUnityRoundRules.Of(component);
					if ((object)cFNanoUnityRoundRules != null && cFNanoUnityRoundRules.Has(component, 15) && component.Role == CFNanoRole.Soldier)
					{
						native.speed = 2.5f;
					}
				}
				if (native.playing || ReloadComplete)
				{
					return;
				}
				if (reloadQueue == null)
				{
					ReloadComplete = true;
					return;
				}
				if (!reloadStepApplied && reloadQueue[reloadIndex] == "reload_1")
				{
					reloadStepApplied = true;
					if (controller.Id.totalBullets > 0 && controller.Id.bulletsLeftInMagazine < controller.Id.magazineSize)
					{
						controller.Id.bulletsLeftInMagazine++;
						controller.Id.totalBullets--;
						controller.Events.OnAmmoChanged.Invoke(arg0: false);
					}
				}
				if (reloadIndex + 1 < reloadQueue.Length)
				{
					native.Play(reloadQueue[++reloadIndex]);
					reloadStepApplied = false;
				}
				else
				{
					ReloadComplete = true;
				}
				return;
			}
			CFSpecialWeapon component2 = GetComponent<CFSpecialWeapon>();
			if ((bool)component2 && component2.OwnsAnimation)
			{
				return;
			}
			if (burst)
			{
				if (Time.time - lastShot < controller.Id.fireRate && (postFire == null || native.playing))
				{
					return;
				}
				burst = false;
			}
			if (!native.playing)
			{
				native.speed = 1f;
				if (fireRecoveryPending && postFire != null)
				{
					fireRecoveryPending = false;
					native.speed = Mathf.Max(0.01f, postFireAnimationSpeed);
					native.Play(postFire);
					return;
				}
				native.Play(idle, repeat: true);
			}
			if (native.loop)
			{
				string text = (((bool)body && new Vector2(body.linearVelocity.x, body.linearVelocity.z).magnitude > 0.2f && run != null && (rifleWalkOffsets == null || rifleWalkOffsets.Length < 2)) ? run : idle);
				if (native.currentAnimation != text)
				{
					native.Play(text, repeat: true);
				}
			}
		}
		finally
		{
			UpdateReloadProps();
		}
	}

	private void OnEnable()
	{
		ResetViewMotion();
	}

	private void OnDisable()
	{
		ResetViewMotion();
	}

	private void ResetViewMotion()
	{
		motionReady = false;
		motionPosition = (motionEuler = (lagAngles = (lagVelocity = (lastVelocity = Vector3.zero))));
	}

	private void UpdateViewMotion(Transform view)
	{
		float num = Mathf.Min(Time.deltaTime, 0.05f);
		Vector3 eulerAngles = view.eulerAngles;
		Vector3 vector = (body ? body.linearVelocity : Vector3.zero);
		if (!motionReady)
		{
			lastAngles = eulerAngles;
			lastVelocity = vector;
			motionReady = true;
		}
		float num2 = Mathf.Clamp(Mathf.DeltaAngle(lastAngles.y, eulerAngles.y) / Mathf.Max(0.0001f, num), -220f, 220f);
		float num3 = Mathf.Clamp(Mathf.DeltaAngle(lastAngles.x, eulerAngles.x) / Mathf.Max(0.0001f, num), -220f, 220f);
		Vector3 vector2 = view.InverseTransformDirection((vector - lastVelocity) / Mathf.Max(0.0001f, num));
		lastAngles = eulerAngles;
		lastVelocity = vector;
		if (PauseMenu.isPaused || CFViewmodelTuner.IsAnyOpen || !Equipped)
		{
			motionPosition = (motionEuler = (lagAngles = (lagVelocity = Vector3.zero)));
			return;
		}
		float num4 = (controller.IsAiming ? 0.12f : ((controller.IsReloading || drawing) ? 0.25f : 1f));
		Vector3 vector3 = (weaponLag ? (new Vector3((0f - num3) * 0.012f, (0f - num2) * 0.012f, 0f) * lagStrength) : Vector3.zero);
		lagAngles = Vector3.SmoothDamp(lagAngles, Vector3.ClampMagnitude(vector3, 3f), ref lagVelocity, 0.085f, 100f, num);
		float num5 = (body ? new Vector2(vector.x, vector.z).magnitude : 0f);
		swayPhase += num * ((num5 > 0.2f) ? 8f : 1.8f);
		Vector3 vector4 = (weaponSway ? (new Vector3((0f - num2) * 1.8E-05f, num3 * 1.2E-05f + Mathf.Sin(swayPhase) * ((num5 > 0.2f) ? 0.0007f : 0.00025f), (0f - Mathf.Clamp(vector2.z, -20f, 20f)) * 8E-05f) * swayStrength) : Vector3.zero);
		motionPosition = Vector3.Lerp(motionPosition, Vector3.ClampMagnitude(vector4, 0.006f) * num4, 1f - Mathf.Exp(-14f * num));
		float value = (weaponSway ? ((0f - view.InverseTransformDirection(vector).x) * 0.15f * swayStrength) : 0f);
		motionEuler = lagAngles * num4 + new Vector3(0f, 0f, Mathf.Clamp(value, -1f, 1f) * num4);
	}

	private void UpdateReloadProps()
	{
		if (reloadOnlyRenderers == null)
		{
			return;
		}
		bool flag = (bool)native && native.currentAnimation == "reload_1" && native.playing;
		Renderer[] array = reloadOnlyRenderers;
		foreach (Renderer renderer in array)
		{
			if ((bool)renderer)
			{
				renderer.enabled = flag;
			}
		}
	}

	private void OnDestroy()
	{
		if ((bool)controller)
		{
			controller.Events.OnShootHitscanProjectile.RemoveListener(OnFire);
			controller.Events.OnStartReload.RemoveListener(OnReload);
			controller.Events.OnFinishReload.RemoveListener(OnIdle);
			controller.Events.OnCancelReload.RemoveListener(OnIdle);
			controller.Events.OnUnholster.RemoveListener(OnDraw);
		}
	}
}
