using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;

namespace CFBots;

[ExecuteAlways]
[DefaultExecutionOrder(-30000)]
public sealed class CFNavMeshEditPreview : MonoBehaviour
{
	public NavMeshData data;

	public NavMeshLink editorLink;

	public string profileJumpId;

	[HideInInspector]
	public Vector3 authoredStart;

	[HideInInspector]
	public Vector3 authoredEnd;

	[HideInInspector]
	public bool authoredTwoWay = true;

	[HideInInspector]
	public bool authoredActive = true;

	private NavMeshDataInstance instance;

	private void OnEnable()
	{
		if (Application.isPlaying)
		{
			if ((bool)editorLink)
			{
				editorLink.enabled = false;
			}
		}
		else if ((bool)data)
		{
			instance = NavMesh.AddNavMeshData(data);
		}
	}

	private void OnDisable()
	{
		if (instance.valid)
		{
			instance.Remove();
		}
	}
}
