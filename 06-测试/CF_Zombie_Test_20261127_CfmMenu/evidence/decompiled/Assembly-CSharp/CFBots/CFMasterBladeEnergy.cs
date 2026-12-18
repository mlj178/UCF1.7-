using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace CFBots;

public sealed class CFMasterBladeEnergy : MonoBehaviour
{
	private Material energy;

	private int count;

	private void LateUpdate()
	{
		if (count > 0 || !GetComponent<CFNativeWeaponPlayer>())
		{
			return;
		}
		SkinnedMeshRenderer[] array = (from r in GetComponentsInChildren<SkinnedMeshRenderer>()
			where r.name == "Object017" || r.name == "Object018"
			select r).ToArray();
		if (array.Length == 2)
		{
			CFHeroFxKey cFHeroFxKey = (CFHeroFxLibrary.Load()?.Find("pv_n_bualKukri_idle"))?.keys.FirstOrDefault((CFHeroFxKey k) => (bool)k.material && (bool)k.material.GetTexture("_BaseMap") && k.material.GetTexture("_BaseMap").name.ToLowerInvariant().Contains("glow"));
			energy = new Material(Shader.Find("CF/Nano/MasterBladeEnergy"))
			{
				name = "CF native Master blade surface energy"
			};
			if (cFHeroFxKey != null)
			{
				energy.SetTexture("_BaseMap", cFHeroFxKey.material.GetTexture("_BaseMap"));
			}
			energy.SetColor("_MainColor", new Color(0.12f, 0.55f, 1f, 0.85f));
			SkinnedMeshRenderer[] array2 = array;
			foreach (SkinnedMeshRenderer skinnedMeshRenderer in array2)
			{
				GameObject obj = new GameObject("CF persistent energy " + skinnedMeshRenderer.name);
				obj.layer = skinnedMeshRenderer.gameObject.layer;
				obj.transform.SetParent(skinnedMeshRenderer.transform, worldPositionStays: false);
				SkinnedMeshRenderer skinnedMeshRenderer2 = obj.AddComponent<SkinnedMeshRenderer>();
				skinnedMeshRenderer2.sharedMesh = skinnedMeshRenderer.sharedMesh;
				skinnedMeshRenderer2.bones = skinnedMeshRenderer.bones;
				skinnedMeshRenderer2.rootBone = skinnedMeshRenderer.rootBone;
				skinnedMeshRenderer2.localBounds = skinnedMeshRenderer.localBounds;
				skinnedMeshRenderer2.updateWhenOffscreen = true;
				skinnedMeshRenderer2.sharedMaterial = energy;
				skinnedMeshRenderer2.shadowCastingMode = ShadowCastingMode.Off;
				skinnedMeshRenderer2.receiveShadows = false;
				count++;
			}
		}
	}

	private void OnDestroy()
	{
		if ((bool)energy)
		{
			Object.Destroy(energy);
		}
	}
}
