using UnityEngine;
using UnityEngine.UI;

namespace CFBots;

public sealed class CFCfmLabel : MonoBehaviour
{
	private string source;

	public void Setup(string value)
	{
		source = value;
		CFL10n.Changed += Refresh;
		Refresh();
	}

	private void Refresh()
	{
		if ((bool)this)
		{
			Text component = GetComponent<Text>();
			component.font = (CFL10n.UIFont ? CFL10n.UIFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
			component.text = CFCfmStrings.Get(source);
		}
	}

	private void OnDestroy()
	{
		CFL10n.Changed -= Refresh;
	}
}
