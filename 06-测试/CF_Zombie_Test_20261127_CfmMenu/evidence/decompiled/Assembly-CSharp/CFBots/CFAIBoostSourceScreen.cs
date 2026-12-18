using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using cowsins;

namespace CFBots;

public sealed class CFAIBoostSourceScreen : MonoBehaviour
{
	public CFAIZombieBoost owner;

	private Canvas canvas;

	private RawImage effect;

	private Material frameMaterial;

	private float began;

	private bool wasActive;

	public bool AssetsReady
	{
		get
		{
			if ((bool)effect && (bool)effect.texture && (bool)frameMaterial && (bool)frameMaterial.shader)
			{
				return frameMaterial.shader.isSupported;
			}
			return false;
		}
	}

	public bool Visible
	{
		get
		{
			if ((bool)canvas)
			{
				return canvas.enabled;
			}
			return false;
		}
	}

	public float Playhead { get; private set; }

	private void Start()
	{
		Texture2D texture2D = Resources.Load<Texture2D>("CFAIBoost/ElectricFrame_User");
		Material material = Resources.Load<Material>("CFAIBoost/ElectricFrame");
		if (!texture2D || !material)
		{
			Debug.LogError("[CF AI Boost] Missing animated electric-frame assets");
			base.enabled = false;
			return;
		}
		frameMaterial = new Material(material)
		{
			name = "V boost animated electric frame"
		};
		canvas = CFGameUI.Canvas("V boost · animated blue electric border", 129, new Vector2(800f, 600f));
		canvas.transform.SetParent(base.transform, worldPositionStays: false);
		Object.Destroy(canvas.GetComponent<GraphicRaycaster>());
		RectTransform rectTransform = CFGameUI.Rect("Electric border · supplied reference", canvas.transform, Vector2.zero, Vector2.zero);
		rectTransform.anchorMin = Vector2.zero;
		rectTransform.anchorMax = Vector2.one;
		Vector2 offsetMin = (rectTransform.offsetMax = Vector2.zero);
		rectTransform.offsetMin = offsetMin;
		effect = rectTransform.gameObject.AddComponent<RawImage>();
		effect.texture = texture2D;
		effect.material = frameMaterial;
		effect.raycastTarget = false;
		canvas.enabled = false;
	}

	private void LateUpdate()
	{
		if (!canvas)
		{
			return;
		}
		bool flag = (bool)owner && owner.Boosting;
		if (flag && !wasActive)
		{
			began = Time.time;
		}
		wasActive = flag;
		Canvas obj = canvas;
		int num;
		if (flag && !PauseMenu.isPaused)
		{
			Keyboard current = Keyboard.current;
			if (current == null || !current.tabKey.isPressed)
			{
				num = ((!owner.mode.Match.MenuOpen) ? 1 : 0);
				goto IL_008a;
			}
		}
		num = 0;
		goto IL_008a;
		IL_008a:
		obj.enabled = (byte)num != 0;
		if (!flag)
		{
			Playhead = 0f;
			return;
		}
		Playhead = Time.time - began;
		frameMaterial.SetFloat("_EffectTime", Playhead);
		float a = Mathf.SmoothStep(0f, 1f, Playhead / 0.18f) * Mathf.SmoothStep(0f, 1f, owner.SecondsLeft / 0.45f);
		effect.color = new Color(1f, 1f, 1f, a);
	}

	private void OnDisable()
	{
		if ((bool)canvas)
		{
			canvas.enabled = false;
		}
		wasActive = false;
	}

	private void OnDestroy()
	{
		if ((bool)frameMaterial)
		{
			Object.Destroy(frameMaterial);
		}
	}
}
