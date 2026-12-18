using UnityEngine;

namespace cowsins.Settings.UI;

public abstract class SettingUIController : MonoBehaviour
{
	public abstract void Initialize();

	public abstract void Cleanup();
}
