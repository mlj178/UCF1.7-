using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CFBots;

[DefaultExecutionOrder(-32000)]
public sealed class CFL10n : MonoBehaviour
{
	public const string Preference = "CF.Language";

	public const string Strings = "CFUI";

	public const string Assets = "CFUIAssets";

	private static readonly Dictionary<string, Font> fonts = new Dictionary<string, Font>();

	private static readonly Dictionary<string, TMP_FontAsset> tmpFonts = new Dictionary<string, TMP_FontAsset>();

	private static readonly List<AsyncOperationHandle> fontHandles = new List<AsyncOperationHandle>();

	private static readonly Dictionary<string, string> cache = new Dictionary<string, string>();

	private static readonly Dictionary<string, CFLocalizationEntry> exact = new Dictionary<string, CFLocalizationEntry>();

	private static readonly Dictionary<string, CFLocalizationEntry> parts = new Dictionary<string, CFLocalizationEntry>();

	private static readonly List<(CFLocalizationEntry entry, Regex pattern)> templates = new List<(CFLocalizationEntry, Regex)>();

	private static readonly HashSet<string> untranslated = new HashSet<string>();

	private static Regex fragmentPattern;

	private static Task initialization;

	public static CFL10n Instance { get; private set; }

	public static bool Ready { get; private set; }

	public static string Code
	{
		get
		{
			if (!Ready || !LocalizationSettings.SelectedLocale)
			{
				return "vi";
			}
			return LocalizationSettings.SelectedLocale.Identifier.Code;
		}
	}

	public static Font UIFont => GetFont(Code);

	public static TMP_FontAsset TMPFont => GetTMPFont(Code);

	public static int Resolutions { get; private set; }

	public static int RegisteredLabels
	{
		get
		{
			if (!Application.isPlaying)
			{
				return 0;
			}
			return UnityEngine.Object.FindObjectsByType<CFLocalizedLabel>(FindObjectsInactive.Include).Length;
		}
	}

	public static string[] Untranslated => untranslated.ToArray();

	public static event Action Changed;

	public static Font GetFont(string code)
	{
		if (!fonts.TryGetValue(code, out var value))
		{
			return null;
		}
		return value;
	}

	public static TMP_FontAsset GetTMPFont(string code)
	{
		if (!tmpFonts.TryGetValue(code, out var value))
		{
			return null;
		}
		return value;
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void Reset()
	{
		Instance = null;
		Ready = false;
		CFL10n.Changed = null;
		initialization = null;
		fonts.Clear();
		tmpFonts.Clear();
		fontHandles.Clear();
		exact.Clear();
		parts.Clear();
		templates.Clear();
		cache.Clear();
		untranslated.Clear();
		fragmentPattern = null;
		Resolutions = 0;
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
	private static void Boot()
	{
		if (!Instance)
		{
			new GameObject("CF Localization").AddComponent<CFL10n>();
		}
	}

	private async void Awake()
	{
		if ((bool)Instance && Instance != this)
		{
			UnityEngine.Object.Destroy(base.gameObject);
			return;
		}
		Instance = this;
		UnityEngine.Object.DontDestroyOnLoad(base.gameObject);
		SceneManager.sceneLoaded += SceneLoaded;
		initialization = Initialize();
		try
		{
			await initialization;
			base.gameObject.AddComponent<CFLanguageMenu>();
		}
		catch (Exception exception)
		{
			Debug.LogException(exception);
		}
	}

	private async Task Initialize()
	{
		TextAsset textAsset = Resources.Load<TextAsset>("CFLocalization/Catalog");
		if (!textAsset)
		{
			throw new InvalidOperationException("Missing CF localization catalog");
		}
		CFLocalizationEntry[] entries = JsonUtility.FromJson<CFLocalizationCatalog>(textAsset.text).entries;
		foreach (CFLocalizationEntry cFLocalizationEntry in entries)
		{
			exact[cFLocalizationEntry.source] = cFLocalizationEntry;
			if (cFLocalizationEntry.placeholders != null && cFLocalizationEntry.placeholders.Length != 0)
			{
				if (Regex.Replace(cFLocalizationEntry.source, "\\{[^{}]+\\}|<[^>]+>", "").Any(char.IsLetter))
				{
					string text = Regex.Escape(cFLocalizationEntry.source);
					string[] placeholders = cFLocalizationEntry.placeholders;
					foreach (string text2 in placeholders)
					{
						text = text.Replace(Regex.Escape("{" + text2 + "}"), "(.*?)");
					}
					templates.Add((cFLocalizationEntry, new Regex("^" + text + "$", RegexOptions.Singleline | RegexOptions.CultureInvariant)));
				}
			}
			else if (!string.IsNullOrEmpty(cFLocalizationEntry.source) && cFLocalizationEntry.source.Any(char.IsLetter))
			{
				parts[cFLocalizationEntry.source] = cFLocalizationEntry;
			}
		}
		IEnumerable<string> values = parts.Keys.OrderByDescending((string s) => s.Length).Select(delegate(string s)
		{
			string text3 = Regex.Escape(s);
			if (s.All((char c) => c < '\u0080') && s.Any(char.IsLetter))
			{
				text3 = "(?<![A-Za-z_])" + text3 + "(?![A-Za-z_])";
			}
			return text3;
		});
		fragmentPattern = new Regex(string.Join("|", values), RegexOptions.Compiled | RegexOptions.CultureInvariant);
		await LocalizationSettings.InitializationOperation.Task;
		Locale locale = LocalizationSettings.AvailableLocales.GetLocale(PlayerPrefs.GetString("CF.Language", "vi"));
		if ((bool)locale && LocalizationSettings.SelectedLocale != locale)
		{
			LocalizationSettings.SelectedLocale = locale;
		}
		foreach (Locale locale2 in LocalizationSettings.AvailableLocales.Locales)
		{
			string code = locale2.Identifier.Code;
			await LocalizationSettings.StringDatabase.GetTableAsync("CFUI", locale2).Task;
			AsyncOperationHandle<Font> localizedAssetAsync = LocalizationSettings.AssetDatabase.GetLocalizedAssetAsync<Font>("CFUIAssets", "UIFont", locale2);
			Addressables.ResourceManager.Acquire(localizedAssetAsync);
			fontHandles.Add(localizedAssetAsync);
			string key = code;
			Font value = await localizedAssetAsync.Task;
			fonts[key] = value;
			AsyncOperationHandle<TMP_FontAsset> localizedAssetAsync2 = LocalizationSettings.AssetDatabase.GetLocalizedAssetAsync<TMP_FontAsset>("CFUIAssets", "TMPFont", locale2);
			Addressables.ResourceManager.Acquire(localizedAssetAsync2);
			fontHandles.Add(localizedAssetAsync2);
			key = code;
			TMP_FontAsset value2 = await localizedAssetAsync2.Task;
			tmpFonts[key] = value2;
		}
		Ready = true;
		LocalizationSettings.SelectedLocaleChanged += LocaleChanged;
		ApplyLocale();
		BindAll();
	}

	private void OnDestroy()
	{
		if (Instance != this)
		{
			return;
		}
		SceneManager.sceneLoaded -= SceneLoaded;
		if (Ready)
		{
			LocalizationSettings.SelectedLocaleChanged -= LocaleChanged;
		}
		foreach (AsyncOperationHandle fontHandle in fontHandles)
		{
			if (fontHandle.IsValid())
			{
				Addressables.Release(fontHandle);
			}
		}
		fontHandles.Clear();
		Instance = null;
	}

	private async void SceneLoaded(Scene scene, LoadSceneMode mode)
	{
		await Awaitable.NextFrameAsync();
		await Awaitable.NextFrameAsync();
		BindAll();
	}

	private void LocaleChanged(Locale locale)
	{
		ApplyLocale();
	}

	private static void ApplyLocale()
	{
		cache.Clear();
		untranslated.Clear();
		CFMainMenu[] array = UnityEngine.Object.FindObjectsByType<CFMainMenu>();
		for (int i = 0; i < array.Length; i++)
		{
			array[i].Refresh();
		}
		BindAll();
		CFLocalizedLabel[] array2 = UnityEngine.Object.FindObjectsByType<CFLocalizedLabel>(FindObjectsInactive.Include);
		for (int i = 0; i < array2.Length; i++)
		{
			array2[i].Refresh();
		}
		CFL10n.Changed?.Invoke();
	}

	public static async Task Select(string code)
	{
		if (initialization != null)
		{
			await initialization;
		}
		Locale locale = LocalizationSettings.AvailableLocales.GetLocale(code);
		if (!locale)
		{
			throw new ArgumentException("Unsupported CF locale: " + code);
		}
		if (LocalizationSettings.SelectedLocale != locale)
		{
			LocalizationSettings.SelectedLocale = locale;
		}
		await LocalizationSettings.InitializationOperation.Task;
		PlayerPrefs.SetString("CF.Language", code);
		PlayerPrefs.Save();
		ApplyLocale();
		Debug.Log("[CF Localization] Selected " + code + "; active scene=" + SceneManager.GetActiveScene().name + "; labels=" + RegisteredLabels);
	}

	public static void Bind(Text text)
	{
		if (!Application.isPlaying || !text || (bool)text.GetComponent<CFCfmTextMarker>())
		{
			return;
		}
		InputField componentInParent = text.GetComponentInParent<InputField>(includeInactive: true);
		if ((bool)componentInParent && (componentInParent.textComponent == text || (!componentInParent.textComponent && !text.name.Equals("Placeholder", StringComparison.OrdinalIgnoreCase))))
		{
			if ((bool)GetFont("zh-Hans"))
			{
				text.font = GetFont("zh-Hans");
			}
		}
		else if (!text.GetComponent<CFLocalizedLabel>())
		{
			text.gameObject.AddComponent<CFLocalizedLabel>().Initialize(text);
		}
	}

	public static void Bind(TMP_Text text)
	{
		if (!Application.isPlaying || !text)
		{
			return;
		}
		TMP_InputField componentInParent = text.GetComponentInParent<TMP_InputField>(includeInactive: true);
		if ((bool)componentInParent && (componentInParent.textComponent == text || (!componentInParent.textComponent && !text.name.Equals("Placeholder", StringComparison.OrdinalIgnoreCase))))
		{
			if ((bool)GetTMPFont("zh-Hans"))
			{
				text.font = GetTMPFont("zh-Hans");
			}
		}
		else if (!text.GetComponent<CFLocalizedLabel>())
		{
			text.gameObject.AddComponent<CFLocalizedLabel>().Initialize(text);
		}
	}

	public static void BindAll()
	{
		Text[] array = UnityEngine.Object.FindObjectsByType<Text>(FindObjectsInactive.Include, FindObjectsSortMode.None);
		for (int i = 0; i < array.Length; i++)
		{
			Bind(array[i]);
		}
		TMP_Text[] array2 = UnityEngine.Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None);
		for (int i = 0; i < array2.Length; i++)
		{
			Bind(array2[i]);
		}
	}

	public static string Resolve(string source)
	{
		if (!Ready || string.IsNullOrEmpty(source) || Code == "vi")
		{
			return source;
		}
		if (cache.TryGetValue(source, out var value))
		{
			return value;
		}
		Resolutions++;
		if (exact.TryGetValue(source, out var value2) && value2.placeholders.Length == 0)
		{
			value = Lookup(value2);
		}
		else
		{
			value = null;
			foreach (var template in templates)
			{
				Match match = template.pattern.Match(source);
				if (match.Success)
				{
					object[] array = new object[template.entry.placeholders.Length];
					for (int i = 0; i < array.Length; i++)
					{
						string value3 = match.Groups[i + 1].Value;
						array[i] = (double.TryParse(value3, NumberStyles.Float, CultureInfo.InvariantCulture, out var result) ? ((object)result) : TranslateFragments(value3));
					}
					value = LocalizationSettings.StringDatabase.GetLocalizedString("CFUI", template.entry.id, LocalizationSettings.SelectedLocale, FallbackBehavior.UseProjectSettings, array);
					break;
				}
			}
			if (value == null)
			{
				value = TranslateFragments(source);
			}
		}
		if (cache.Count >= 2048)
		{
			cache.Clear();
		}
		cache[source] = value;
		if (ContainsVietnamese(value))
		{
			untranslated.Add(source);
		}
		return value;
	}

	private static string Lookup(CFLocalizationEntry entry)
	{
		return LocalizationSettings.StringDatabase.GetLocalizedString("CFUI", entry.id, LocalizationSettings.SelectedLocale, FallbackBehavior.UseProjectSettings);
	}

	private static string TranslateFragments(string source)
	{
		CFLocalizationEntry value;
		return fragmentPattern.Replace(source, (Match m) => (!parts.TryGetValue(m.Value, out value)) ? m.Value : Lookup(value));
	}

	public static bool ContainsHan(string s)
	{
		return s?.Any((char c) => c >= '㐀' && c <= '鿿') ?? false;
	}

	public static bool ContainsVietnamese(string s)
	{
		return s?.Any(delegate(char c)
		{
			switch (c)
			{
			default:
				return "ăĂâÂêÊôÔơƠưƯáàãéèíìĩóòõúùũýÁÀÃÉÈÍÌĨÓÒÕÚÙŨÝ".IndexOf(c) >= 0;
			case 'Đ':
			case 'đ':
			case 'Ạ':
			case 'ạ':
			case 'Ả':
			case 'ả':
			case 'Ấ':
			case 'ấ':
			case 'Ầ':
			case 'ầ':
			case 'Ẩ':
			case 'ẩ':
			case 'Ẫ':
			case 'ẫ':
			case 'Ậ':
			case 'ậ':
			case 'Ắ':
			case 'ắ':
			case 'Ằ':
			case 'ằ':
			case 'Ẳ':
			case 'ẳ':
			case 'Ẵ':
			case 'ẵ':
			case 'Ặ':
			case 'ặ':
			case 'Ẹ':
			case 'ẹ':
			case 'Ẻ':
			case 'ẻ':
			case 'Ẽ':
			case 'ẽ':
			case 'Ế':
			case 'ế':
			case 'Ề':
			case 'ề':
			case 'Ể':
			case 'ể':
			case 'Ễ':
			case 'ễ':
			case 'Ệ':
			case 'ệ':
			case 'Ỉ':
			case 'ỉ':
			case 'Ị':
			case 'ị':
			case 'Ọ':
			case 'ọ':
			case 'Ỏ':
			case 'ỏ':
			case 'Ố':
			case 'ố':
			case 'Ồ':
			case 'ồ':
			case 'Ổ':
			case 'ổ':
			case 'Ỗ':
			case 'ỗ':
			case 'Ộ':
			case 'ộ':
			case 'Ớ':
			case 'ớ':
			case 'Ờ':
			case 'ờ':
			case 'Ở':
			case 'ở':
			case 'Ỡ':
			case 'ỡ':
			case 'Ợ':
			case 'ợ':
			case 'Ụ':
			case 'ụ':
			case 'Ủ':
			case 'ủ':
			case 'Ứ':
			case 'ứ':
			case 'Ừ':
			case 'ừ':
			case 'Ử':
			case 'ử':
			case 'Ữ':
			case 'ữ':
			case 'Ự':
			case 'ự':
			case 'Ỳ':
			case 'ỳ':
			case 'Ỵ':
			case 'ỵ':
			case 'Ỷ':
			case 'ỷ':
			case 'Ỹ':
			case 'ỹ':
				return true;
			}
		}) ?? false;
	}
}
