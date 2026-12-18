using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using cowsins;

namespace CFBots;

[DefaultExecutionOrder(2600)]
public sealed class CFZombieThirdPerson : MonoBehaviour
{
	public CFZombieSelection tool;

	public float Distance = 4.5f;

	private Camera view;

	private Camera source;

	private Camera overlay;

	private bool sourceWasEnabled;

	private bool overlayWasEnabled;

	private CFNanoVisual shown;

	public bool Active { get; private set; }

	public Camera PreviewCamera => view;

	public static bool IsViewing(CFNanoActor actor)
	{
		if ((bool)actor && actor.IsPlayer && (bool)actor.Mode)
		{
			return actor.Mode.GetComponent<CFZombieThirdPerson>()?.Active ?? false;
		}
		return false;
	}

	public void SetActive(bool value)
	{
		if (value == Active)
		{
			return;
		}
		if (value)
		{
			CFNanoActor cFNanoActor = tool?.mode?.PlayerActor;
			if (!cFNanoActor || !cFNanoActor.Alive || !cFNanoActor.Zombie || !tool.TestModeActive)
			{
				return;
			}
			source = cFNanoActor.Player.GetComponent<WeaponController>().MainCamera;
			if ((bool)source)
			{
				sourceWasEnabled = source.enabled;
				overlay = cFNanoActor.GetComponent<CFNanoHands>()?.ViewCamera;
				if (overlay == source)
				{
					overlay = null;
				}
				if ((bool)overlay)
				{
					overlayWasEnabled = overlay.enabled;
					overlay.enabled = false;
				}
				GameObject gameObject = new GameObject("Zombie test third-person camera");
				gameObject.transform.SetParent(tool.mode.transform, worldPositionStays: false);
				gameObject.tag = "MainCamera";
				view = gameObject.AddComponent<Camera>();
				view.CopyFrom(source);
				view.targetTexture = null;
				view.cullingMask &= -65;
				view.nearClipPlane = 0.05f;
				view.depth = source.depth + 1f;
				view.GetUniversalAdditionalCameraData().renderPostProcessing = source.GetUniversalAdditionalCameraData().renderPostProcessing;
				source.enabled = false;
				Active = true;
			}
		}
		else
		{
			Active = false;
			if ((bool)shown)
			{
				shown.SetTestThirdPerson(visible: false);
			}
			shown = null;
			if ((bool)source)
			{
				source.enabled = sourceWasEnabled;
			}
			if ((bool)overlay)
			{
				overlay.enabled = overlayWasEnabled;
			}
			if ((bool)view)
			{
				Object.Destroy(view.gameObject);
			}
			view = (source = (overlay = null));
		}
	}

	private void LateUpdate()
	{
		if (!Active)
		{
			return;
		}
		CFNanoActor cFNanoActor = tool?.mode?.PlayerActor;
		if (!cFNanoActor || !cFNanoActor.Alive || !cFNanoActor.Zombie || !tool.TestModeActive || !view)
		{
			SetActive(value: false);
			return;
		}
		if (shown != cFNanoActor.Visual)
		{
			if ((bool)shown)
			{
				shown.SetTestThirdPerson(visible: false);
			}
			shown = cFNanoActor.Visual;
			if ((bool)shown)
			{
				shown.GetComponent<CFNanoUnityWorldEffects>()?.InitializePreview();
			}
		}
		if ((bool)shown)
		{
			shown.SetTestThirdPerson(visible: true);
		}
		CapsuleCollider component = cFNanoActor.GetComponent<CapsuleCollider>();
		Vector3 vector = (component ? (component.bounds.center + Vector3.up * (component.bounds.extents.y * 0.65f)) : (cFNanoActor.transform.position + Vector3.up));
		float num = Mouse.current?.scroll.ReadValue().y ?? 0f;
		if (!tool.IsOpen && Mathf.Abs(num) > 0f)
		{
			Distance = Mathf.Clamp(Distance - num * 0.005f, 2.5f, 8f);
		}
		Vector3 eulerAngles = source.transform.eulerAngles;
		Quaternion quaternion = Quaternion.Euler(eulerAngles.x, eulerAngles.y, 0f);
		Vector3 vector2 = -(quaternion * Vector3.forward);
		float num2 = Distance;
		if (Physics.SphereCast(vector, 0.18f, vector2, out var hitInfo, num2, CFNanoBrain.WorldMask, QueryTriggerInteraction.Ignore))
		{
			num2 = Mathf.Max(0.25f, hitInfo.distance - 0.12f);
		}
		view.transform.SetPositionAndRotation(vector + vector2 * num2, quaternion);
	}

	private void OnDisable()
	{
		SetActive(value: false);
	}
}
