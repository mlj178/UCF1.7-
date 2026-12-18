using UnityEngine;
using cowsins;

public class CFPickupBounds : MonoBehaviour
{
	private WeaponPickeable owner;

	private Weapon_SO originalWeapon;

	private BoxCollider rootBox;

	private Vector3 originalCenter;

	private Vector3 originalSize;

	private bool wasRotating;

	private bool wasTranslating;

	private void Start()
	{
		WeaponPickeable componentInParent = GetComponentInParent<WeaponPickeable>();
		if (!componentInParent)
		{
			return;
		}
		Vector3 lossyScale = base.transform.lossyScale;
		base.transform.localScale = Vector3.Scale(base.transform.localScale, new Vector3(1f / lossyScale.x, 1f / lossyScale.y, 1f / lossyScale.z));
		BoxCollider component = componentInParent.GetComponent<BoxCollider>();
		if (!component)
		{
			return;
		}
		owner = componentInParent;
		originalWeapon = componentInParent.weapon;
		rootBox = component;
		originalCenter = component.center;
		originalSize = component.size;
		wasRotating = componentInParent.rotates;
		wasTranslating = componentInParent.translates;
		bool flag = true;
		Bounds bounds = default(Bounds);
		MeshFilter[] componentsInChildren = GetComponentsInChildren<MeshFilter>();
		foreach (MeshFilter meshFilter in componentsInChildren)
		{
			Bounds bounds2 = meshFilter.sharedMesh.bounds;
			for (int j = 0; j < 8; j++)
			{
				Vector3 position = bounds2.center + Vector3.Scale(bounds2.extents, new Vector3(((j & 1) != 0) ? 1 : (-1), ((j & 2) != 0) ? 1 : (-1), ((j & 4) != 0) ? 1 : (-1)));
				Vector3 vector = componentInParent.transform.InverseTransformPoint(meshFilter.transform.TransformPoint(position));
				if (flag)
				{
					bounds = new Bounds(vector, Vector3.zero);
					flag = false;
				}
				else
				{
					bounds.Encapsulate(vector);
				}
			}
		}
		if (!flag)
		{
			component.center = bounds.center;
			component.size = bounds.size + Vector3.one * 0.005f;
			componentInParent.rotates = false;
			componentInParent.translates = false;
		}
	}

	private void OnDestroy()
	{
		if ((bool)owner && (bool)rootBox && !(owner.weapon == originalWeapon))
		{
			rootBox.center = originalCenter;
			rootBox.size = originalSize;
			owner.rotates = wasRotating;
			owner.translates = wasTranslating;
		}
	}
}
