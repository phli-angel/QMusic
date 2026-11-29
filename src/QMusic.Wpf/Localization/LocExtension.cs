using System.Globalization;
using System.Windows.Data;
using System.Windows.Markup;
using QMusic.Application.Localization;

namespace QMusic.Wpf.Localization;

[MarkupExtensionReturnType(typeof(string))]
public sealed class LocExtension : MarkupExtension
{
    public LocExtension()
    {
    }

    public LocExtension(string key)
    {
        Key = key;
    }

    public string Key { get; set; } = string.Empty;

    public override object ProvideValue(IServiceProvider serviceProvider)
    {
        var binding = new Binding(nameof(LocalizationService.CurrentLanguage))
        {
            Source = LocalizationService.Instance,
            Mode = BindingMode.OneWay,
            Converter = LocalizationConverter.Instance,
            ConverterParameter = Key
        };

        return binding.ProvideValue(serviceProvider);
    }
}

public sealed class LocalizationConverter : IValueConverter
{
    public static LocalizationConverter Instance { get; } = new();

    public object Convert(
        object value,
        Type targetType,
        object parameter,
        CultureInfo culture) =>
        LocalizationService.Instance.Get(parameter as string ?? string.Empty);

    public object ConvertBack(
        object value,
        Type targetType,
        object parameter,
        CultureInfo culture) =>
        throw new NotSupportedException();
}