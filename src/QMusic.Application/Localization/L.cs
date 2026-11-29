namespace QMusic.Application.Localization;

public static class L
{
    private static LocalizationService Service => LocalizationService.Instance;

    public static string T(string key) => Service.Get(key);

    public static string F(string key, params object?[] args) => Service.Format(key, args);
}