using UnityEngine;

namespace CFBots;

public class CFDetachedPiece : MonoBehaviour
{
	public Mesh mesh;

	public string character;

	private void OnDestroy()
	{
		if ((bool)mesh)
		{
			Object.Destroy(mesh);
		}
	}
}
