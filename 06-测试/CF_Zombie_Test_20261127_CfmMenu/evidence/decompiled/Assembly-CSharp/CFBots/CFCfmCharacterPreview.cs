using System;
using CFPort;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace CFBots;

public sealed class CFCfmCharacterPreview : MonoBehaviour
{
	private RawImage target;

	private GameObject studio;

	private GameObject model;

	private Camera view;

	private RenderTexture texture;

	private int fitted;

	public CFPlayerLegModel CurrentModel { get; private set; }

	public Bounds ModelBounds { get; private set; }

	public void Initialize(RawImage image)
	{
		target = image;
		studio = new GameObject("CFM Preview Studio");
		studio.transform.position = new Vector3(0f, -5000f, 0f);
		view = new GameObject("CFM Portrait Camera").AddComponent<Camera>();
		view.transform.SetParent(studio.transform, worldPositionStays: false);
		view.clearFlags = CameraClearFlags.Color;
		view.backgroundColor = Color.clear;
		view.cullingMask = int.MinValue;
		view.nearClipPlane = 0.01f;
		view.farClipPlane = 100f;
		view.fieldOfView = 28f;
		UniversalAdditionalCameraData universalAdditionalCameraData = view.GetUniversalAdditionalCameraData();
		universalAdditionalCameraData.renderPostProcessing = false;
		universalAdditionalCameraData.renderShadows = false;
		texture = new RenderTexture(680, 800, 24, RenderTextureFormat.ARGB32);
		texture.name = "CFM Live Portrait";
		texture.Create();
		view.targetTexture = texture;
		target.texture = texture;
		AddLight("Portrait key", new Vector3(20f, -20f, 0f), 2.5f);
		AddLight("Portrait fill", new Vector3(10f, -35f, 0f), 0.65f);
	}

	private void AddLight(string name, Vector3 angle, float intensity)
	{
		Light light = new GameObject(name).AddComponent<Light>();
		light.transform.SetParent(studio.transform, worldPositionStays: false);
		light.type = LightType.Directional;
		light.transform.localEulerAngles = angle;
		light.intensity = intensity;
		light.cullingMask = int.MinValue;
		light.shadows = LightShadows.None;
	}

	public void Show(CFPlayerLegModel prefab)
	{
		if ((bool)model)
		{
			UnityEngine.Object.Destroy(model);
		}
		fitted = 0;
		if (!prefab)
		{
			return;
		}
		CFCharacterRoster.Side side = CFCharacterRoster.SelectedSide(CFGameSession.Team);
		studio.SetActive(value: false);
		model = (side?.bot ? UnityEngine.Object.Instantiate(side.bot.gameObject, studio.transform) : UnityEngine.Object.Instantiate(prefab.gameObject, studio.transform));
		model.name = "CFM Portrait " + (side?.bot ? side.bot.name : prefab.name);
		MonoBehaviour[] componentsInChildren = model.GetComponentsInChildren<MonoBehaviour>(includeInactive: true);
		foreach (MonoBehaviour monoBehaviour in componentsInChildren)
		{
			if (!(monoBehaviour is CFBotAnimation) && !(monoBehaviour is CFCharacterPlayer))
			{
				monoBehaviour.enabled = false;
			}
		}
		NavMeshAgent[] componentsInChildren2 = model.GetComponentsInChildren<NavMeshAgent>(includeInactive: true);
		for (int i = 0; i < componentsInChildren2.Length; i++)
		{
			componentsInChildren2[i].enabled = false;
		}
		Collider[] componentsInChildren3 = model.GetComponentsInChildren<Collider>(includeInactive: true);
		for (int i = 0; i < componentsInChildren3.Length; i++)
		{
			componentsInChildren3[i].enabled = false;
		}
		CurrentModel = model.GetComponent<CFPlayerLegModel>();
		if (!CurrentModel)
		{
			CurrentModel = model.AddComponent<CFPlayerLegModel>();
		}
		CurrentModel.animationPlayer = model.GetComponentInChildren<CFBotAnimation>();
		CurrentModel.enabled = false;
		model.transform.localPosition = Vector3.zero;
		model.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
		Transform[] componentsInChildren4 = model.GetComponentsInChildren<Transform>(includeInactive: true);
		for (int i = 0; i < componentsInChildren4.Length; i++)
		{
			componentsInChildren4[i].gameObject.layer = 31;
		}
		studio.SetActive(value: true);
		CFBotAnimation animationPlayer = CurrentModel.animationPlayer;
		if ((bool)animationPlayer)
		{
			animationPlayer.Initialize();
			animationPlayer.BeginPreview("M-idle");
		}
		Fit();
		Debug.Log("[CFM Menu] Preview model: " + prefab.name);
	}

	private void Fit()
	{
		if (!model)
		{
			return;
		}
		bool flag = false;
		Bounds modelBounds = default(Bounds);
		Renderer[] componentsInChildren = model.GetComponentsInChildren<Renderer>();
		foreach (Renderer renderer in componentsInChildren)
		{
			if (renderer.enabled)
			{
				renderer.shadowCastingMode = ShadowCastingMode.Off;
				if (!flag)
				{
					modelBounds = renderer.bounds;
					flag = true;
				}
				else
				{
					modelBounds.Encapsulate(renderer.bounds);
				}
			}
		}
		if (flag)
		{
			ModelBounds = modelBounds;
			float num = Mathf.Max(0.1f, modelBounds.size.y);
			Vector3 center = modelBounds.center;
			float num2 = num * 0.56f / Mathf.Tan(view.fieldOfView * (MathF.PI / 180f) * 0.5f);
			view.transform.position = center + new Vector3(0f, num * 0.015f, 0f - num2);
			view.transform.LookAt(center);
			view.nearClipPlane = Mathf.Max(0.01f, num2 - num);
			view.farClipPlane = num2 + num * 3f;
		}
	}

	private void LateUpdate()
	{
		if ((bool)model && fitted++ < 5)
		{
			Fit();
		}
	}

	private void OnDestroy()
	{
		if ((bool)studio)
		{
			UnityEngine.Object.Destroy(studio);
		}
		if ((bool)texture)
		{
			texture.Release();
			UnityEngine.Object.Destroy(texture);
		}
	}
}
