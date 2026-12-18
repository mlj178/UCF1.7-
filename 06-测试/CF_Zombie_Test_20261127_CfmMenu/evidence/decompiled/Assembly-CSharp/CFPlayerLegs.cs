using System;
using System.Collections.Generic;
using CFBots;
using UnityEngine;
using UnityEngine.Rendering;
using cowsins;

[DefaultExecutionOrder(1200)]
public sealed class CFPlayerLegs : MonoBehaviour
{
	public CFPlayerLegModel grPrefab;

	public CFPlayerLegModel blPrefab;

	public float backwardOffset = 0.18f;

	private PlayerStats player;

	private PlayerMovement movement;

	private WeaponController weapons;

	private Rigidbody body;

	private CapsuleCollider capsule;

	private CFTeamMember member;

	private readonly Dictionary<CFPlayerLegModel, CFPlayerLegModel> models = new Dictionary<CFPlayerLegModel, CFPlayerLegModel>();

	private float referenceEyeHeight;

	private bool grounded;

	private bool calibrated;

	private readonly List<Material> ownedMaterials = new List<Material>();

	private MaterialPropertyBlock legProperties;

	public CFPlayerLegModel ActiveModel { get; private set; }

	private void Start()
	{
		player = GetComponent<PlayerStats>();
		movement = GetComponent<PlayerMovement>();
		weapons = GetComponent<WeaponController>();
		body = GetComponent<Rigidbody>();
		capsule = GetComponent<CapsuleCollider>();
		member = GetComponent<CFTeamMember>();
		referenceEyeHeight = capsule.bounds.size.y + 0.3f;
		grounded = true;
	}

	private CFPlayerLegModel Create(CFPlayerLegModel prefab)
	{
		CFPlayerLegModel cFPlayerLegModel = UnityEngine.Object.Instantiate(prefab);
		cFPlayerLegModel.name = "CF first person legs " + prefab.name;
		Transform[] componentsInChildren = cFPlayerLegModel.GetComponentsInChildren<Transform>(includeInactive: true);
		for (int i = 0; i < componentsInChildren.Length; i++)
		{
			componentsInChildren[i].gameObject.layer = 2;
		}
		Renderer[] componentsInChildren2 = cFPlayerLegModel.GetComponentsInChildren<Renderer>(includeInactive: true);
		foreach (Renderer obj in componentsInChildren2)
		{
			obj.shadowCastingMode = ShadowCastingMode.Off;
			obj.receiveShadows = true;
		}
		cFPlayerLegModel.animationPlayer.Initialize();
		cFPlayerLegModel.animationPlayer.Locomotion(Vector3.zero, run: false);
		cFPlayerLegModel.rootAnchors = Array.ConvertAll(cFPlayerLegModel.animationPlayer.native.bones, (Transform b) => b.localPosition);
		cFPlayerLegModel.knees = Array.FindAll(cFPlayerLegModel.animationPlayer.native.bones, (Transform b) => b.name == "M-bone L Calf" || b.name == "M-bone R Calf");
		cFPlayerLegModel.rootRotations = Array.ConvertAll(cFPlayerLegModel.animationPlayer.native.bones, (Transform b) => b.localRotation);
		componentsInChildren = cFPlayerLegModel.animationPlayer.native.bones;
		foreach (Transform transform in componentsInChildren)
		{
			if (transform.name == "M-bone Pelvis")
			{
				cFPlayerLegModel.pelvis = transform;
			}
		}
		cFPlayerLegModel.firstPersonRenderers = cFPlayerLegModel.GetComponentsInChildren<Renderer>(includeInactive: true);
		Shader shader = Shader.Find("CF/First Person Legs");
		componentsInChildren2 = cFPlayerLegModel.firstPersonRenderers;
		foreach (Renderer renderer in componentsInChildren2)
		{
			if (!renderer.enabled)
			{
				continue;
			}
			Material[] sharedMaterials = renderer.sharedMaterials;
			for (int num = 0; num < sharedMaterials.Length; num++)
			{
				if ((bool)sharedMaterials[num])
				{
					Material material = new Material(sharedMaterials[num]);
					material.shader = shader;
					material.SetFloat("_Cull", 2f);
					material.name = "CF first-person leg surface";
					sharedMaterials[num] = material;
					ownedMaterials.Add(material);
				}
			}
			renderer.sharedMaterials = sharedMaterials;
		}
		return cFPlayerLegModel;
	}

	private void Update()
	{
		if (!weapons || !grPrefab || !blPrefab)
		{
			return;
		}
		if (!member)
		{
			member = GetComponent<CFTeamMember>();
		}
		bool flag = (bool)member && member.team == CFTeam.BL;
		CFCharacterRoster.Side side = CFCharacterRoster.SelectedSide(flag ? CFTeam.BL : CFTeam.GR);
		CFPlayerLegModel cFPlayerLegModel = ((side != null && (bool)side.legs) ? side.legs : (flag ? blPrefab : grPrefab));
		if (!models.TryGetValue(cFPlayerLegModel, out var value))
		{
			value = Create(cFPlayerLegModel);
			models[cFPlayerLegModel] = value;
		}
		if (ActiveModel != value)
		{
			if ((bool)ActiveModel)
			{
				ActiveModel.gameObject.SetActive(value: false);
			}
			ActiveModel = value;
		}
		bool flag2 = (bool)player && !player.IsDead && (bool)weapons.MainCamera && weapons.MainCamera.enabled;
		ActiveModel.gameObject.SetActive(flag2);
		if (flag2)
		{
			ActiveModel.transform.rotation = Quaternion.Euler(0f, weapons.MainCamera.transform.eulerAngles.y, 0f);
			Vector3 linearVelocity = body.linearVelocity;
			ActiveModel.animationPlayer.SetCrouched(movement.IsCrouching);
			ActiveModel.animationPlayer.Locomotion(new Vector3(linearVelocity.x, 0f, linearVelocity.z), run: false);
			if (grounded && !movement.Grounded)
			{
				ActiveModel.animationPlayer.Jump();
			}
			grounded = movement.Grounded;
		}
	}

	private void LateUpdate()
	{
		if (!ActiveModel || !ActiveModel.gameObject.activeSelf)
		{
			return;
		}
		Transform transform = weapons.MainCamera.transform;
		if (!calibrated && !movement.IsCrouching && movement.Grounded)
		{
			float num = transform.position.y - capsule.bounds.min.y;
			if (num > capsule.bounds.size.y * 0.7f && num < capsule.bounds.size.y * 1.4f)
			{
				referenceEyeHeight = num;
				calibrated = true;
			}
		}
		Transform[] bones = ActiveModel.animationPlayer.native.bones;
		for (int i = 0; i < Mathf.Min(2, bones.Length); i++)
		{
			bones[i].localPosition = ActiveModel.rootAnchors[i];
			bones[i].localRotation = ActiveModel.rootRotations[i];
		}
		Quaternion quaternion = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
		float num2 = (referenceEyeHeight + 0.12f) / ActiveModel.referenceHeight;
		ActiveModel.transform.localScale = Vector3.one * num2;
		Vector3 position = new Vector3(base.transform.position.x, capsule.bounds.min.y, base.transform.position.z) - quaternion * Vector3.forward * backwardOffset;
		ActiveModel.transform.SetPositionAndRotation(position, quaternion);
		if ((bool)ActiveModel.pelvis)
		{
			Vector3 position2 = ActiveModel.pelvis.position;
			ActiveModel.transform.position += new Vector3(position.x - position2.x, 0f, position.z - position2.z);
		}
		Transform[] soles;
		if (movement.Grounded)
		{
			float num3 = float.PositiveInfinity;
			soles = ActiveModel.soles;
			foreach (Transform transform2 in soles)
			{
				if ((bool)transform2)
				{
					num3 = Mathf.Min(num3, transform2.position.y);
				}
			}
			if (!float.IsInfinity(num3))
			{
				ActiveModel.transform.position += Vector3.up * (capsule.bounds.min.y - (num3 - ActiveModel.soleOffset * num2));
			}
		}
		float w = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 0.65f, 0f - transform.forward.y));
		float num4 = Mathf.Min(capsule.bounds.min.y + ActiveModel.referenceHeight * num2 * 0.55f, transform.position.y - 0.7f);
		soles = ActiveModel.knees;
		foreach (Transform transform3 in soles)
		{
			if ((bool)transform3)
			{
				num4 = Mathf.Min(num4, transform3.position.y + 0.035f * num2);
			}
		}
		if (legProperties == null)
		{
			legProperties = new MaterialPropertyBlock();
		}
		legProperties.SetVector("_CFLegsEye", transform.position);
		legProperties.SetVector("_CFLegsForward", quaternion * Vector3.forward);
		legProperties.SetVector("_CFLegsLimits", new Vector4(num4, 0.12f, 0.55f, w));
		legProperties.SetVector("_CFLegsAnchor", new Vector4(base.transform.position.x, 0f, base.transform.position.z, 0.72f));
		Renderer[] firstPersonRenderers = ActiveModel.firstPersonRenderers;
		foreach (Renderer renderer in firstPersonRenderers)
		{
			if ((bool)renderer && renderer.enabled)
			{
				renderer.SetPropertyBlock(legProperties);
			}
		}
	}

	private void OnDisable()
	{
		foreach (CFPlayerLegModel value in models.Values)
		{
			if ((bool)value)
			{
				value.gameObject.SetActive(value: false);
			}
		}
	}

	private void OnDestroy()
	{
		foreach (Material ownedMaterial in ownedMaterials)
		{
			if ((bool)ownedMaterial)
			{
				UnityEngine.Object.Destroy(ownedMaterial);
			}
		}
		foreach (CFPlayerLegModel value in models.Values)
		{
			if ((bool)value)
			{
				UnityEngine.Object.Destroy(value.gameObject);
			}
		}
	}
}
