using UnityEngine;

namespace CFBots;

[DefaultExecutionOrder(1290)]
public class CFNezhaFxTarget : MonoBehaviour
{
	public Transform target;

	public Transform proxy;

	public Transform[] originals;

	public Transform[] frames;

	public CFHeroFxPlayback playback;

	public bool hideRenderers;

	public void CopyFrames()
	{
		if (!target || !proxy)
		{
			return;
		}
		proxy.SetPositionAndRotation(target.position, target.rotation);
		proxy.localScale = Vector3.one;
		for (int i = 0; i < frames.Length; i++)
		{
			if ((bool)originals[i] && (bool)frames[i])
			{
				frames[i].SetPositionAndRotation(originals[i].position, originals[i].rotation);
				frames[i].localScale = Vector3.one;
			}
		}
	}

	private void LateUpdate()
	{
		if (!target)
		{
			base.gameObject.SetActive(value: false);
			Object.Destroy(base.gameObject);
			return;
		}
		CopyFrames();
		if ((bool)playback)
		{
			playback.Advance(0f);
		}
		if (hideRenderers)
		{
			Renderer[] componentsInChildren = GetComponentsInChildren<Renderer>(includeInactive: true);
			for (int i = 0; i < componentsInChildren.Length; i++)
			{
				componentsInChildren[i].forceRenderingOff = true;
			}
		}
	}
}
