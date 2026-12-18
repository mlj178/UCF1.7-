using System;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;

namespace CFBots;

[Serializable]
public sealed class CFSavedLocaleSelector : IStartupLocaleSelector
{
	public Locale GetStartupLocale(ILocalesProvider locales)
	{
		return locales.GetLocale(PlayerPrefs.GetString("CF.Language", "vi")) ?? locales.GetLocale("en");
	}
}
