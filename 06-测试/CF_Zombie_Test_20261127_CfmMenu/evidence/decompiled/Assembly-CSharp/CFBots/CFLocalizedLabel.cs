using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Components;
using UnityEngine.UI;

namespace CFBots;

[DefaultExecutionOrder(32000)]
public sealed class CFLocalizedLabel : MonoBehaviour
{
	private Text legacy;

	private TMP_Text tmp;

	private LocalizeStringEvent localize;

	private string source;

	private string lastWritten;

	private string lastResolved;

	private object[] arguments = new object[1];

	private bool initialized;

	public string Source => source;

	public void Initialize(Text text)
	{
		legacy = text;
		Setup();
	}

	public void Initialize(TMP_Text text)
	{
		tmp = text;
		Setup();
	}

	private void Setup()
	{
		if (!initialized)
		{
			initialized = true;
			source = Read();
			localize = base.gameObject.AddComponent<LocalizeStringEvent>();
			localize.enabled = false;
			localize.StringReference = new LocalizedString("CFUI", "__text");
			localize.StringReference.Arguments = arguments;
			Refresh();
		}
	}

	private string Read()
	{
		if (!legacy)
		{
			if (!tmp)
			{
				return "";
			}
			return tmp.text;
		}
		return legacy.text;
	}

	private void LateUpdate()
	{
		if (!initialized || !CFL10n.Ready)
		{
			return;
		}
		string text = Read();
		if (!(text == lastWritten))
		{
			if (text == source && lastResolved != null)
			{
				Assign(lastResolved);
				return;
			}
			source = text;
			Refresh();
		}
	}

	public void Refresh()
	{
		if ((bool)this && CFL10n.Ready && initialized && (bool)localize && ((bool)legacy || (bool)tmp))
		{
			string text = Read();
			if (text != lastWritten)
			{
				source = text;
			}
			lastResolved = CFL10n.Resolve(source);
			localize.enabled = false;
			Assign(lastResolved);
			ApplyFont(lastResolved);
		}
	}

	public void Assign(string value)
	{
		if ((bool)this)
		{
			if (string.IsNullOrEmpty(source))
			{
				value = "";
			}
			lastWritten = value;
			if ((bool)legacy)
			{
				legacy.text = value;
			}
			else if ((bool)tmp)
			{
				tmp.text = value;
			}
		}
	}

	private void ApplyFont(string value)
	{
		bool num = CFL10n.ContainsHan(value);
		Font font = (num ? CFL10n.GetFont("zh-Hans") : CFL10n.UIFont);
		TMP_FontAsset tMP_FontAsset = (num ? CFL10n.GetTMPFont("zh-Hans") : CFL10n.TMPFont);
		if ((bool)legacy && (bool)font)
		{
			legacy.font = font;
		}
		if ((bool)tmp && (bool)tMP_FontAsset && tmp.font != tMP_FontAsset)
		{
			tmp.font = tMP_FontAsset;
		}
	}
}
