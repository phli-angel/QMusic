using System.ComponentModel;
using System.Globalization;
using System.Reflection;
using System.Text.Json;

namespace QMusic.Application.Localization;

public sealed class LocalizationService : INotifyPropertyChanged
{
    public const string ChineseSimplified = "zh-CN";
    public const string English = "en-US";

    private readonly Dictionary<string, string> _english;
    private string _currentLanguage = ChineseSimplified;

    private LocalizationService()
    {
        _english = LoadEnglishTranslations();
        ApplyCulture(ChineseSimplified);
    }

    public static LocalizationService Instance { get; } = new();

    public string CurrentLanguage => _currentLanguage;

    public bool IsEnglish => _currentLanguage == English;

    public CultureInfo Culture => CultureInfo.GetCultureInfo(_currentLanguage);

    public event PropertyChangedEventHandler? PropertyChanged;

    public event EventHandler<string>? LanguageChanged;

    public string this[string key] => Translate(key);

    public string Get(string key) => Translate(key);

    public string Format(string key, params object?[] args) =>
        string.Format(Culture, Translate(key), args);

    public void SetLanguage(string? language)
    {
        var normalized = NormalizeLanguage(language);
        if (_currentLanguage == normalized)
        {
            return;
        }

        _currentLanguage = normalized;
        ApplyCulture(normalized);
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(CurrentLanguage)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsEnglish)));
        LanguageChanged?.Invoke(this, normalized);
    }

    public static IReadOnlyList<LanguageInfo> SupportedLanguages { get; } =
    [
        new(ChineseSimplified, "简体中文"),
        new(English, "English")
    ];

    public static string NormalizeLanguage(string? language) =>
        language?.StartsWith("en", StringComparison.OrdinalIgnoreCase) == true
            ? English
            : ChineseSimplified;

    private string Translate(string key)
    {
        if (string.IsNullOrEmpty(key) || _currentLanguage == ChineseSimplified)
        {
            return key;
        }

        return _english.TryGetValue(key, out var translation) ? translation : key;
    }

    private static void ApplyCulture(string language)
    {
        try
        {
            var culture = CultureInfo.GetCultureInfo(language);
            CultureInfo.CurrentCulture = culture;
            CultureInfo.CurrentUICulture = culture;
            CultureInfo.DefaultThreadCurrentCulture = culture;
            CultureInfo.DefaultThreadCurrentUICulture = culture;
        }
        catch (CultureNotFoundException)
        {
        }
    }

    private static Dictionary<string, string> LoadEnglishTranslations()
    {
        try
        {
            var assembly = typeof(LocalizationService).Assembly;
            var resourceName = assembly
                .GetManifestResourceNames()
                .FirstOrDefault(name =>
                    name.EndsWith("en-US.json", StringComparison.OrdinalIgnoreCase));

            if (resourceName is null)
            {
                return [];
            }

            using var stream = assembly.GetManifestResourceStream(resourceName);
            if (stream is null)
            {
                return [];
            }

            return JsonSerializer.Deserialize<Dictionary<string, string>>(stream) ?? [];
        }
        catch (Exception)
        {
            return [];
        }
    }
}

public sealed record LanguageInfo(string Code, string DisplayName);