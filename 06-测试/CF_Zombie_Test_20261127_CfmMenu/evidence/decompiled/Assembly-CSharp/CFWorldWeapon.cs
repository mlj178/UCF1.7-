using CFPort;
using UnityEngine;
using UnityEngine.Rendering;
using cowsins;

[DefaultExecutionOrder(1100)]
public class CFWorldWeapon : MonoBehaviour
{
	public CFCharacterPlayer character;

	public GameObject model;

	public Weapon_SO weapon;

	public WeaponController controller;

	public bool preview;

	public GameObject defaultModelPrefab;

	private Transform right;

	private Transform left;

	private Weapon_SO shownWeapon;

	private bool oneHanded;

	private void Start()
	{
		Transform[] bones = character.bones;
		foreach (Transform transform in bones)
		{
			if (transform.name == "M-bone R Hand")
			{
				right = transform;
			}
			if (transform.name == "M-bone L Hand")
			{
				left = transform;
			}
		}
	}

	private void LateUpdate()
	{
		if (!right || !left)
		{
			return;
		}
		if ((bool)controller && (bool)controller.Weapon && controller.Weapon != shownWeapon && (bool)controller.Id)
		{
			CFArsenalItem component = controller.Id.GetComponent<CFArsenalItem>();
			GameObject gameObject = (((bool)component && (bool)component.worldModel) ? component.worldModel : defaultModelPrefab);
			if ((bool)gameObject)
			{
				if ((bool)model)
				{
					Object.Destroy(model);
				}
				model = Object.Instantiate(gameObject, character.transform);
				model.transform.localScale = Vector3.one / character.transform.lossyScale.x;
				if (!preview)
				{
					Renderer[] componentsInChildren = model.GetComponentsInChildren<Renderer>();
					for (int i = 0; i < componentsInChildren.Length; i++)
					{
						componentsInChildren[i].shadowCastingMode = ShadowCastingMode.ShadowsOnly;
					}
				}
			}
			oneHanded = (bool)component && component.oneHanded;
			shownWeapon = controller.Weapon;
		}
		if (!model)
		{
			return;
		}
		bool flag = (bool)controller && (bool)controller.Weapon && (bool)controller.Id && controller.Id.gameObject.activeInHierarchy;
		if (model.activeSelf != flag)
		{
			model.SetActive(flag);
		}
		if (flag)
		{
			Vector3 forward = (oneHanded ? character.transform.forward : (left.position - right.position));
			if (forward.sqrMagnitude < 0.001f)
			{
				forward = character.transform.forward;
			}
			model.transform.SetPositionAndRotation(right.position, Quaternion.LookRotation(forward, character.transform.up));
		}
	}
}
