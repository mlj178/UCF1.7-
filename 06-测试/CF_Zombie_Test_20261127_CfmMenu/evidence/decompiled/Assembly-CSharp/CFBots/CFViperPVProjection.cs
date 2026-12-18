using System;
using System.Linq;
using UnityEngine;

namespace CFBots;

public sealed class CFViperPVProjection : MonoBehaviour
{
	private Camera view;

	private float height;

	public void Initialize(Camera camera, CFHeroFxTimeline timeline)
	{
		view = camera;
		height = (from k in timeline.keys
			where k.model
			select (from r in k.model.GetComponentsInChildren<SkinnedMeshRenderer>()
				where r.sharedMesh
				select r.sharedMesh.bounds.size.y).Concat(from f in k.model.GetComponentsInChildren<MeshFilter>()
				where f.sharedMesh
				select f.sharedMesh.bounds.size.y).DefaultIfEmpty(0f).Max() * Mathf.Abs(k.model.transform.localScale.y) * Mathf.Max(1E-05f, k.sizes.Evaluate(0.5f))).DefaultIfEmpty(0.036f).Max();
		height = Mathf.Max(0.0001f, height);
		LateUpdate();
	}

	private void LateUpdate()
	{
		if ((bool)view)
		{
			float num = Mathf.Max(0.05f, view.nearClipPlane + 0.01f);
			base.transform.localPosition = Vector3.forward * num;
			base.transform.localRotation = Quaternion.identity;
			base.transform.localScale = Vector3.one * (2f * num * Mathf.Tan(view.fieldOfView * 0.5f * (MathF.PI / 180f)) / height);
		}
	}
}
